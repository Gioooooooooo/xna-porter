#!/usr/bin/env python3
"""Extract files from an Xbox 360 STFS package (LIVE / PIRS / CON).

Every data block is checked against the SHA-1 stored in its level-0 hash table,
so a wrong block-address calculation fails loudly instead of producing garbage.

usage:
    python stfs_extract.py PACKAGE OUT_DIR [--list] [--no-verify]
"""
import argparse
import hashlib
import os
import struct
import sys

BLOCK = 0x1000
L0 = 0xAA        # data blocks covered by one level-0 hash table
L1 = 0x70E4      # data blocks covered by one level-1 hash table (0xAA * 0xAA)

# metadata content types (header offset 0x344) that hold XNA games
CONTENT_TYPES = {
    0x000D0000: "Arcade Title",        # Xbox Live Arcade (XBLA), e.g. Charlie Murder
    0x02000000: "Community Game",      # Xbox Live Indie Games (XNA Creators Club)
    0x000E0000: "XNA",
    0x00080000: "Game Demo",
    0x00007000: "Game on Demand",
    0x00004000: "Installed Game",
    0x00000002: "Marketplace Content",
}


def u24le(b, o):
    return b[o] | (b[o + 1] << 8) | (b[o + 2] << 16)


def u24be(b, o):
    return (b[o] << 16) | (b[o + 1] << 8) | b[o + 2]


class Stfs:
    def __init__(self, path):
        self.f = open(path, "rb")
        hdr = self.f.read(0xA000)          # the whole metadata block (header size 0x971A or more)
        self._hdr = hdr
        self.magic = hdr[:4]
        if self.magic not in (b"LIVE", b"PIRS", b"CON "):
            raise ValueError("not an STFS package (magic %r)" % self.magic)
        self.header_size = struct.unpack_from(">I", hdr, 0x340)[0]
        self.content_type = struct.unpack_from(">I", hdr, 0x344)[0]
        vd = hdr[0x379:0x379 + 0x24]
        self.block_sep = vd[2]
        self.ft_block_count = struct.unpack_from("<H", vd, 3)[0]
        self.ft_block = u24le(vd, 5)
        self.allocated = struct.unpack_from(">I", vd, 0x1C)[0]
        # metadata (version 1 layout): title ID, names, thumbnail
        self.title_id = struct.unpack_from(">I", hdr, 0x360)[0]
        self.display_name = self._utf16(hdr, 0x411)
        self.title_name = self._utf16(hdr, 0x1691)
        self.publisher = self._utf16(hdr, 0x1611)
        # "female" packages (bit 0 set) keep one copy of each hash table,
        # "male" packages keep two and pick the active one per table. A header that ends in
        # the 0xB000 block (header size 0xA001..0xB000) is laid out with one copy too
        # (free60's STFS notes; XbligPort's reader does the same).
        self.sex = (~self.block_sep) & 1
        if ((self.header_size + 0xFFF) & 0xF000) == 0xB000:
            self.sex = 0
        self.step = (0xAB, 0x718F) if self.sex == 0 else (0xAC, 0x723A)
        self.base = (self.header_size + 0xFFF) & ~0xFFF
        if self.allocated <= L0:
            self.top_level = 0
        elif self.allocated <= L1:
            self.top_level = 1
        else:
            self.top_level = 2

    @staticmethod
    def _utf16(hdr, off, size=0x80):
        return hdr[off:off + size].decode("utf-16-be", "replace").split("\0")[0].strip()

    def thumbnail(self):
        """The package's thumbnail image (PNG bytes, usually 64x64), or None."""
        size = struct.unpack_from(">I", self._hdr, 0x1712)[0]
        if 0 < size <= 0x4000:
            data = self._hdr[0x171A:0x171A + size]
            if data[:4] == b"\x89PNG":
                return data
        return None

    def info(self):
        """Package metadata as a dict (for the porter's game.json)."""
        return {"magic": self.magic.decode("ascii").strip(), "content_type": "0x%08X" % self.content_type,
                "content_type_name": CONTENT_TYPES.get(self.content_type, "unknown"),
                "title_id": "%08X" % self.title_id, "display_name": self.display_name,
                "title_name": self.title_name, "publisher": self.publisher}

    # --- address arithmetic (data blocks are interleaved with hash tables) ---
    def backing_data_block(self, n):
        s = self.sex
        r = (((n + L0) // L0) << s) + n
        if n < L0:
            return r
        if n < L1:
            return r + (((n + L1) // L1) << s)
        return (1 << s) + r + (((n + L1) // L1) << s)

    def block_addr(self, n):
        return (self.backing_data_block(n) << 12) + self.base

    def level0_table_block(self, n):
        if n < L0:
            return 0
        num = (n // L0) * self.step[0]
        num += ((n // L1) + 1) << self.sex
        if n // L1 == 0:
            return num
        return num + (1 << self.sex)

    def level1_table_block(self, n):
        if n < L1:
            return self.step[0]
        return (1 << self.sex) + (n // L1) * self.step[1]

    def read_at(self, off, size):
        self.f.seek(off)
        return self.f.read(size)

    def hash_entry_addr(self, n):
        addr = (self.level0_table_block(n) << 12) + self.base + (n % L0) * 0x18
        if self.sex == 1:  # male: two copies of each table, pick the active one
            if self.top_level == 0:
                addr += (self.block_sep & 2) << 0xB
            elif self.top_level == 1:
                top = (self.step[0] << 12) + self.base + ((self.block_sep & 2) << 0xB)
                st = self.read_at(top + (n // L0) * 0x18 + 0x14, 1)[0]
                addr += (st & 0x40) << 6
            else:
                top = (self.step[1] << 12) + self.base + ((self.block_sep & 2) << 0xB)
                st2 = self.read_at(top + (n // L1) * 0x18 + 0x14, 1)[0]
                l1 = (self.level1_table_block(n) << 12) + self.base + ((st2 & 0x40) << 6)
                st1 = self.read_at(l1 + ((n // L0) % L0) * 0x18 + 0x14, 1)[0]
                addr += (st1 & 0x40) << 6
        return addr

    def hash_entry(self, n):
        e = self.read_at(self.hash_entry_addr(n), 0x18)
        return e[:0x14], e[0x14], u24be(e, 0x15)

    def read_block(self, n, verify=True):
        data = self.read_at(self.block_addr(n), BLOCK)
        if verify:
            sha, _, _ = self.hash_entry(n)
            if hashlib.sha1(data).digest() != sha:
                raise IOError("SHA-1 mismatch on block 0x%X" % n)
        return data

    def chain(self, start, count, consecutive):
        n = start
        for _ in range(count):
            yield n
            n = n + 1 if consecutive else self.hash_entry(n)[2]

    # --- file table ---
    def entries(self, verify=True):
        out = []
        for blk in self.chain(self.ft_block, self.ft_block_count, False):
            data = self.read_block(blk, verify)
            for i in range(BLOCK // 0x40):
                e = data[i * 0x40:(i + 1) * 0x40]
                flags = e[0x28]
                if flags & 0x3F == 0:
                    continue
                out.append({
                    "name": e[:flags & 0x3F].decode("ascii", "replace"),
                    "dir": bool(flags & 0x80),
                    "consecutive": bool(flags & 0x40),
                    "blocks": u24le(e, 0x29),
                    "start": u24le(e, 0x2F),
                    "parent": struct.unpack_from(">h", e, 0x32)[0],
                    "size": struct.unpack_from(">I", e, 0x34)[0],
                })
        return out

    def path_of(self, entries, idx):
        parts, i = [], idx
        while i != -1:
            parts.append(entries[i]["name"])
            i = entries[i]["parent"]
        return "/".join(reversed(parts))

    def extract(self, out_dir, verify=True, list_only=False, log=print):
        ents = self.entries(verify)
        for idx, e in enumerate(ents):
            rel = self.path_of(ents, idx)
            if e["dir"]:
                if not list_only:
                    os.makedirs(os.path.join(out_dir, rel), exist_ok=True)
                continue
            if log:
                log("%12d  %s" % (e["size"], rel))
            if list_only:
                continue
            dst = os.path.join(out_dir, rel)
            os.makedirs(os.path.dirname(dst) or out_dir, exist_ok=True)
            remaining = e["size"]
            with open(dst, "wb") as w:
                for blk in self.chain(e["start"], e["blocks"], e["consecutive"]):
                    data = self.read_block(blk, verify)
                    w.write(data[:min(BLOCK, remaining)])
                    remaining -= BLOCK
                    if remaining <= 0:
                        break


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("package")
    ap.add_argument("out_dir")
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--no-verify", action="store_true")
    a = ap.parse_args()
    s = Stfs(a.package)
    print("magic=%s content_type=0x%08X (%s) title_id=%08X allocated_blocks=%d top_level=%d %s"
          % (s.magic.decode(), s.content_type, CONTENT_TYPES.get(s.content_type, "unknown"), s.title_id,
             s.allocated, s.top_level, "female" if s.sex == 0 else "male"), file=sys.stderr)
    print("display name %r, title name %r" % (s.display_name, s.title_name), file=sys.stderr)
    s.extract(a.out_dir, verify=not a.no_verify, list_only=a.list)


if __name__ == "__main__":
    main()
