"""Minimal ECMA-335 metadata reader: what the porter needs to know about a CIL assembly.

    info = read_assembly(path)   # or read_assembly_bytes(data)
    info.name, info.version, info.is_exe, info.has_entry_point, info.references

Only the PE/COFF headers, the CLI header, the metadata root, the #~ table stream and the
#Strings heap are read: the Assembly row (name, version) and the AssemblyRef rows (name,
version). Row sizes follow ECMA-335 II.22 and II.24.2.6 (coded index widths from the row
counts, heap index widths from HeapSizes).
"""
from __future__ import annotations

import struct
from dataclasses import dataclass, field

# Tables 0x00..0x2C. Column kinds:
#   int  : fixed width in bytes;  "s"/"g"/"b": #Strings/#GUID/#Blob index;
#   ("t", n): simple index into table n;  ("c", name): coded index.
_TABLES = {
    0x00: [2, "s", "g", "g", "g"],                                  # Module
    0x01: [("c", "ResolutionScope"), "s", "s"],                     # TypeRef
    0x02: [4, "s", "s", ("c", "TypeDefOrRef"), ("t", 0x04), ("t", 0x06)],  # TypeDef
    0x03: [("t", 0x04)],                                            # FieldPtr
    0x04: [2, "s", "b"],                                            # Field
    0x05: [("t", 0x06)],                                            # MethodPtr
    0x06: [4, 2, 2, "s", "b", ("t", 0x08)],                         # MethodDef
    0x07: [("t", 0x08)],                                            # ParamPtr
    0x08: [2, 2, "s"],                                              # Param
    0x09: [("t", 0x02), ("c", "TypeDefOrRef")],                     # InterfaceImpl
    0x0A: [("c", "MemberRefParent"), "s", "b"],                     # MemberRef
    0x0B: [2, ("c", "HasConstant"), "b"],                           # Constant
    0x0C: [("c", "HasCustomAttribute"), ("c", "CustomAttributeType"), "b"],  # CustomAttribute
    0x0D: [("c", "HasFieldMarshal"), "b"],                          # FieldMarshal
    0x0E: [2, ("c", "HasDeclSecurity"), "b"],                       # DeclSecurity
    0x0F: [2, 4, ("t", 0x02)],                                      # ClassLayout
    0x10: [4, ("t", 0x04)],                                         # FieldLayout
    0x11: ["b"],                                                    # StandAloneSig
    0x12: [("t", 0x02), ("t", 0x14)],                               # EventMap
    0x13: [("t", 0x14)],                                            # EventPtr
    0x14: [2, "s", ("c", "TypeDefOrRef")],                          # Event
    0x15: [("t", 0x02), ("t", 0x17)],                               # PropertyMap
    0x16: [("t", 0x17)],                                            # PropertyPtr
    0x17: [2, "s", "b"],                                            # Property
    0x18: [2, ("t", 0x06), ("c", "HasSemantics")],                  # MethodSemantics
    0x19: [("t", 0x02), ("c", "MethodDefOrRef"), ("c", "MethodDefOrRef")],  # MethodImpl
    0x1A: ["s"],                                                    # ModuleRef
    0x1B: ["b"],                                                    # TypeSpec
    0x1C: [2, ("c", "MemberForwarded"), "s", ("t", 0x1A)],          # ImplMap
    0x1D: [4, ("t", 0x04)],                                         # FieldRVA
    0x1E: [4, 4],                                                   # EncLog
    0x1F: [4],                                                      # EncMap
    0x20: [4, 2, 2, 2, 2, 4, "b", "s", "s"],                        # Assembly
    0x21: [4],                                                      # AssemblyProcessor
    0x22: [4, 4, 4],                                                # AssemblyOS
    0x23: [2, 2, 2, 2, 4, "b", "s", "s", "b"],                      # AssemblyRef
    0x24: [4, ("t", 0x23)],                                         # AssemblyRefProcessor
    0x25: [4, 4, 4, ("t", 0x23)],                                   # AssemblyRefOS
    0x26: [4, "s", "b"],                                            # File
    0x27: [4, 4, "s", "s", ("c", "Implementation")],                # ExportedType
    0x28: [4, 4, "s", ("c", "Implementation")],                     # ManifestResource
    0x29: [("t", 0x02), ("t", 0x02)],                               # NestedClass
    0x2A: [2, 2, ("c", "TypeOrMethodDef"), "s"],                    # GenericParam
    0x2B: [("c", "MethodDefOrRef"), "b"],                           # MethodSpec
    0x2C: [("t", 0x2A), ("c", "TypeDefOrRef")],                     # GenericParamConstraint
}

_CODED = {
    "TypeDefOrRef": (2, [0x02, 0x01, 0x1B]),
    "HasConstant": (2, [0x04, 0x08, 0x17]),
    "HasCustomAttribute": (5, [0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14,
                               0x11, 0x1A, 0x1B, 0x20, 0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B]),
    "HasFieldMarshal": (1, [0x04, 0x08]),
    "HasDeclSecurity": (2, [0x02, 0x06, 0x20]),
    "MemberRefParent": (3, [0x02, 0x01, 0x1A, 0x06, 0x1B]),
    "HasSemantics": (1, [0x14, 0x17]),
    "MethodDefOrRef": (1, [0x06, 0x0A]),
    "MemberForwarded": (1, [0x04, 0x06]),
    "Implementation": (2, [0x26, 0x23, 0x27]),
    "CustomAttributeType": (3, [0x06, 0x0A]),
    "ResolutionScope": (2, [0x00, 0x1A, 0x23, 0x01]),
    "TypeOrMethodDef": (1, [0x02, 0x06]),
}


class NotManaged(ValueError):
    """The file is not a PE image with a CLI header."""


@dataclass
class AssemblyRef:
    name: str
    version: tuple

    def __str__(self):
        return "%s %s" % (self.name, ".".join(map(str, self.version)))


@dataclass
class AssemblyInfo:
    name: str
    version: tuple
    is_exe: bool                   # IMAGE_FILE_DLL not set
    entry_point_token: int         # 0x06xxxxxx (MethodDef) or 0
    runtime_version: str           # metadata root version string, e.g. "v4.0.30319"
    references: list = field(default_factory=list)   # [AssemblyRef]
    size: int = 0

    @property
    def has_entry_point(self):
        return (self.entry_point_token >> 24) == 0x06 and (self.entry_point_token & 0xFFFFFF) != 0

    def to_json(self):
        return {"name": self.name, "version": ".".join(map(str, self.version)), "is_exe": self.is_exe,
                "entry_point": "0x%08X" % self.entry_point_token if self.has_entry_point else None,
                "runtime_version": self.runtime_version,
                "references": [str(r) for r in self.references], "size": self.size}


def _pe_sections(d):
    if d[:2] != b"MZ":
        raise NotManaged("no MZ header")
    pe = struct.unpack_from("<I", d, 0x3C)[0]
    if d[pe:pe + 4] != b"PE\0\0":
        raise NotManaged("no PE header")
    characteristics = struct.unpack_from("<H", d, pe + 22)[0]
    nsec = struct.unpack_from("<H", d, pe + 6)[0]
    optsz = struct.unpack_from("<H", d, pe + 20)[0]
    opt = pe + 24
    magic = struct.unpack_from("<H", d, opt)[0]
    dd = opt + (96 if magic == 0x10B else 112)
    ndd = struct.unpack_from("<I", d, dd - 4)[0]
    if ndd <= 14:
        raise NotManaged("no CLI data directory")
    cli_rva, cli_size = struct.unpack_from("<II", d, dd + 14 * 8)
    if not cli_rva or not cli_size:
        raise NotManaged("no CLI header")
    secs = []
    sec = opt + optsz
    for i in range(nsec):
        vsize, vaddr, rawsize, rawptr = struct.unpack_from("<IIII", d, sec + i * 40 + 8)
        secs.append((vaddr, max(vsize, rawsize), rawptr))
    return characteristics, cli_rva, secs


def _rva_to_off(secs, rva):
    for vaddr, size, rawptr in secs:
        if vaddr <= rva < vaddr + size:
            return rva - vaddr + rawptr
    raise NotManaged("RVA 0x%X outside every section" % rva)


def read_assembly_bytes(d: bytes) -> AssemblyInfo:
    characteristics, cli_rva, secs = _pe_sections(d)
    cli = _rva_to_off(secs, cli_rva)
    md_rva, _md_size = struct.unpack_from("<II", d, cli + 8)
    entry = struct.unpack_from("<I", d, cli + 20)[0]
    md = _rva_to_off(secs, md_rva)
    if d[md:md + 4] != b"BSJB":
        raise NotManaged("no metadata root")
    vlen = struct.unpack_from("<I", d, md + 12)[0]
    runtime_version = d[md + 16:md + 16 + vlen].split(b"\0")[0].decode("ascii", "replace")
    p = md + 16 + vlen + 2
    nstreams = struct.unpack_from("<H", d, p)[0]
    p += 2
    streams = {}
    for _ in range(nstreams):
        off, size = struct.unpack_from("<II", d, p)
        p += 8
        e = d.index(b"\0", p)
        name = d[p:e].decode("ascii")
        p = (e + 4) & ~3
        streams[name] = (md + off, size)
    tbl = streams.get("#~") or streams.get("#-")
    if not tbl or "#Strings" not in streams:
        raise NotManaged("metadata without #~ or #Strings")
    t = tbl[0]
    heap_sizes = d[t + 6]
    valid = struct.unpack_from("<Q", d, t + 8)[0]
    q = t + 24
    rows = {}
    for i in range(64):
        if valid >> i & 1:
            rows[i] = struct.unpack_from("<I", d, q)[0]
            q += 4
    if heap_sizes & 0x40:   # "extra data" (uncompressed EnC tables): 4 bytes after the row counts
        q += 4
    widths = {"s": 4 if heap_sizes & 1 else 2, "g": 4 if heap_sizes & 2 else 2, "b": 4 if heap_sizes & 4 else 2}

    def col_width(c):
        if isinstance(c, int):
            return c
        if isinstance(c, str):
            return widths[c]
        kind, arg = c
        if kind == "t":
            return 2 if rows.get(arg, 0) < 0x10000 else 4
        bits, tables = _CODED[arg]
        mx = max(rows.get(x, 0) for x in tables)
        return 2 if mx < (1 << (16 - bits)) else 4

    table_off = {}
    for i in range(64):
        if i not in rows:
            continue
        if i not in _TABLES:
            raise NotManaged("unknown metadata table 0x%02X" % i)
        ws = [col_width(c) for c in _TABLES[i]]
        table_off[i] = (q, ws)
        q += rows[i] * sum(ws)

    strings = streams["#Strings"][0]

    def string_at(idx):
        s = strings + idx
        return d[s:d.index(b"\0", s)].decode("utf-8", "replace")

    def row(table, n):
        off, ws = table_off[table]
        off += n * sum(ws)
        out = []
        for w in ws:
            out.append(struct.unpack_from("<H" if w == 2 else "<I", d, off)[0] if w in (2, 4) else None)
            off += w
        return out

    name, version = "", (0, 0, 0, 0)
    if rows.get(0x20):
        r = row(0x20, 0)
        version = tuple(r[1:5])
        name = string_at(r[7])
    refs = []
    for n in range(rows.get(0x23, 0)):
        r = row(0x23, n)
        refs.append(AssemblyRef(string_at(r[6]), tuple(r[0:4])))
    return AssemblyInfo(name=name, version=version, is_exe=not (characteristics & 0x2000),
                        entry_point_token=entry, runtime_version=runtime_version, references=refs,
                        size=len(d))


def read_assembly(path) -> AssemblyInfo:
    with open(path, "rb") as f:
        return read_assembly_bytes(f.read())


def is_managed(path) -> bool:
    try:
        with open(path, "rb") as f:
            if f.read(2) != b"MZ":
                return False
        read_assembly(path)
        return True
    except (NotManaged, struct.error, ValueError, IndexError, OSError):
        return False


def find_embedded_assemblies(img: bytes, skip_outer=True):
    """(offset, length) of every PE image inside `img` that has a CLI header. XBLA XNA titles
    wrap the game's assembly in a native XEX whose image carries it as an embedded file
    (StubBin.dll in Charlie Murder). The length is the end of the last section's raw data."""
    found = []
    off = 1 if skip_outer else 0
    while True:
        off = img.find(b"MZ", off)
        if off < 0:
            return found
        try:
            pe = off + struct.unpack_from("<I", img, off + 0x3C)[0]
            if img[pe:pe + 4] == b"PE\0\0":
                nsec = struct.unpack_from("<H", img, pe + 6)[0]
                optsz = struct.unpack_from("<H", img, pe + 20)[0]
                sec = pe + 24 + optsz
                end = 0
                for i in range(nsec):
                    rawsize, rawptr = struct.unpack_from("<II", img, sec + i * 40 + 16)
                    end = max(end, rawptr + rawsize)
                if 0 < end <= len(img) - off:
                    try:
                        read_assembly_bytes(img[off:off + end])
                        found.append((off, end))
                        off += end
                        continue
                    except (NotManaged, struct.error, ValueError, IndexError):
                        pass
        except struct.error:
            pass
        off += 2
