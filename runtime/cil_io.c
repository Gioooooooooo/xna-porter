/* cil_io.c - file I/O behind System.IO.FileStream / File (bcl/corlib/IO.cs), on C stdio.
 * PSL1GHT's newlib routes stdio to the lv2 file system (/dev_hdd0/..., /dev_usb000/...). */
#if defined(_MSC_VER) && !defined(_CRT_SECURE_NO_WARNINGS)
#define _CRT_SECURE_NO_WARNINGS   /* fopen */
#endif
#include "cil_runtime.h"
#include <stdio.h>
#include <stdlib.h>

#define CIL_MAX_FILES 64
static FILE* g_files[CIL_MAX_FILES];

/* Relative paths are taken relative to a root folder (the title folder of a game: XNA titles
   open their files relative to it). lv2 has no current directory, so on the PS3 the program
   sets the root with cil_io_set_root (default /dev_hdd0/tmp/); on a PC the default is the
   current directory, or CIL2C_ROOT if set. Backslashes are turned into slashes. */
#if defined(__PPU__)
#define CIL_REL_ROOT "/dev_hdd0/tmp/"
#else
#define CIL_REL_ROOT ""
#endif

static char g_root[1024] = CIL_REL_ROOT;
static int g_root_init;

void cil_io_set_root(const char* root)
{
    size_t n = root ? strlen(root) : 0;
    g_root_init = 1;
    if (n == 0) { g_root[0] = 0; return; }
    if (n > sizeof(g_root) - 2) n = sizeof(g_root) - 2;
    memcpy(g_root, root, n);
    if (g_root[n - 1] != '/' && g_root[n - 1] != '\\') g_root[n++] = '/';
    g_root[n] = 0;
}

const char* cil_io_root(void)
{
    if (!g_root_init) {
        const char* e = cil_platform_getenv("CIL2C_ROOT");
        g_root_init = 1;
        if (e && *e) cil_io_set_root(e);
    }
    return g_root;
}

static int is_absolute(const uint16_t* c, int32_t n)
{
    if (n > 0 && (c[0] == '/' || c[0] == '\\')) return 1;
    if (n > 1 && c[1] == ':') return 1;   /* C:\... (PC) or dev_hdd0:... style */
    return 0;
}

/* UTF-16 path -> UTF-8 (malloc'd), resolved against the root */
char* cil_io_resolve(cil_string* s)
{
    int32_t i, k = 0;
    const char* root = cil_io_root();
    size_t rl = strlen(root);
    char* p = (char*)malloc((size_t)s->length * 3 + rl + 1);
    if (!p) return NULL;
    if (!is_absolute(s->chars, s->length)) {
        memcpy(p, root, rl);
        k = (int32_t)rl;
    }
    for (i = 0; i < s->length; i++) {
        uint32_t c = s->chars[i];
        if (c == '\\') c = '/';
        if (c < 0x80) p[k++] = (char)c;
        else if (c < 0x800) { p[k++] = (char)(0xC0 | (c >> 6)); p[k++] = (char)(0x80 | (c & 0x3F)); }
        else { p[k++] = (char)(0xE0 | (c >> 12)); p[k++] = (char)(0x80 | ((c >> 6) & 0x3F)); p[k++] = (char)(0x80 | (c & 0x3F)); }
    }
    p[k] = 0;
    return p;
}

#define path_utf8 cil_io_resolve

/* FileMode: CreateNew=1 Create=2 Open=3 OpenOrCreate=4 Truncate=5 Append=6; FileAccess: Read=1 Write=2 ReadWrite=3.
   Returns a handle >= 0, -1 if the file does not exist, -2 on other errors. */
int32_t cil_file_open(cil_string* path, int32_t mode, int32_t access)
{
    char* p;
    FILE* f = NULL;
    int32_t h;
    for (h = 0; h < CIL_MAX_FILES && g_files[h]; h++) { }
    if (h == CIL_MAX_FILES) return -2;
    p = path_utf8((cil_string*)cil_nullchk(path));
    if (!p) return -2;
    switch (mode) {
    case 3: f = fopen(p, access == 1 ? "rb" : "r+b"); if (!f) { free(p); return -1; } break;
    case 1: f = fopen(p, "rb"); if (f) { fclose(f); free(p); return -2; } f = fopen(p, "w+b"); break;
    case 2: case 5: f = fopen(p, "w+b"); break;
    case 4: f = fopen(p, access == 1 ? "rb" : "r+b"); if (!f) f = fopen(p, "w+b"); break;
    case 6: f = fopen(p, "ab"); break;
    default: break;
    }
    free(p);
    if (!f) return -2;
    g_files[h] = f;
    return h;
}

static FILE* file_of(int32_t h)
{
    if (h < 0 || h >= CIL_MAX_FILES || !g_files[h]) cil_throw_kind(CIL_EX_INVALIDOPERATION);
    return g_files[h];
}

int32_t cil_file_read(int32_t h, cil_array* buf, int32_t off, int32_t count)
{
    FILE* f = file_of(h);
    return (int32_t)fread((char*)CIL_ARRAY_DATA(cil_nullchk(buf)) + off, 1, (size_t)count, f);
}

int32_t cil_file_write(int32_t h, cil_array* buf, int32_t off, int32_t count)
{
    FILE* f = file_of(h);
    return (int32_t)fwrite((char*)CIL_ARRAY_DATA(cil_nullchk(buf)) + off, 1, (size_t)count, f);
}

int64_t cil_file_seek(int32_t h, int64_t off, int32_t origin)
{
    FILE* f = file_of(h);
    fseek(f, (long)off, origin == 0 ? SEEK_SET : origin == 1 ? SEEK_CUR : SEEK_END);
    return (int64_t)ftell(f);
}

int64_t cil_file_length(int32_t h)
{
    FILE* f = file_of(h);
    long cur = ftell(f), end;
    fseek(f, 0, SEEK_END);
    end = ftell(f);
    fseek(f, cur, SEEK_SET);
    return (int64_t)end;
}

void cil_file_close(int32_t h)
{
    FILE* f = file_of(h);
    fclose(f);
    g_files[h] = NULL;
}

uint8_t cil_file_exists(cil_string* path)
{
    char* p = path_utf8((cil_string*)cil_nullchk(path));
    FILE* f;
    if (!p) return 0;
    f = fopen(p, "rb");
    free(p);
    if (!f) return 0;
    fclose(f);
    return 1;
}

/* ------------------------------------------------------------------ directories (System.IO.Directory,
   DirectoryInfo, FileInfo, IsolatedStorageFile). Paths go through cil_io_resolve like files. */
#if defined(__PPU__)
#include <sys/file.h>
#elif defined(_WIN32)
#include <io.h>
#include <direct.h>
#include <sys/types.h>
#include <sys/stat.h>
#else
#include <dirent.h>
#include <sys/types.h>
#include <sys/stat.h>
#include <unistd.h>
#endif

/* drops trailing separators (stat on Windows fails on "dir/"), keeps a lone "/" or "C:/" */
static void strip_trailing_sep(char* p)
{
    size_t n = strlen(p);
    while (n > 1 && p[n - 1] == '/' && !(n == 3 && p[1] == ':')) p[--n] = 0;
}

/* 0 missing, 1 file, 2 directory; *size = file size */
static int path_kind(const char* p, int64_t* size)
{
#if defined(__PPU__)
    sysFSStat st;
    if (sysLv2FsStat(p, &st) != 0) return 0;
    if (size) *size = (int64_t)st.st_size;
    return (st.st_mode & 0040000) ? 2 : 1;
#elif defined(_WIN32)
    struct _stat64 st;
    if (_stat64(p, &st) != 0) return 0;
    if (size) *size = (int64_t)st.st_size;
    return (st.st_mode & _S_IFDIR) ? 2 : 1;
#else
    struct stat st;
    if (stat(p, &st) != 0) return 0;
    if (size) *size = (int64_t)st.st_size;
    return S_ISDIR(st.st_mode) ? 2 : 1;
#endif
}

static int make_dir(const char* p)
{
#if defined(__PPU__)
    return sysLv2FsMkdir(p, 0777) == 0;
#elif defined(_WIN32)
    return _mkdir(p) == 0;
#else
    return mkdir(p, 0777) == 0;
#endif
}

/* 0 missing, 1 file, 2 directory */
int32_t cil_path_kind(cil_string* path)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    int k;
    if (!p) return 0;
    strip_trailing_sep(p);
    k = path_kind(p, NULL);
    free(p);
    return k;
}

/* file size, -1 if the file does not exist */
int64_t cil_file_size(cil_string* path)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    int64_t size = -1;
    if (!p) return -1;
    if (path_kind(p, &size) != 1) size = -1;
    free(p);
    return size;
}

uint8_t cil_file_delete(cil_string* path)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    int ok;
    if (!p) return 0;
#if defined(__PPU__)
    ok = sysLv2FsUnlink(p) == 0;
#else
    ok = remove(p) == 0;
#endif
    free(p);
    return (uint8_t)ok;
}

uint8_t cil_dir_delete(cil_string* path)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    int ok;
    if (!p) return 0;
    strip_trailing_sep(p);
#if defined(__PPU__)
    ok = sysLv2FsRmdir(p) == 0;
#elif defined(_WIN32)
    ok = _rmdir(p) == 0;
#else
    ok = rmdir(p) == 0;
#endif
    free(p);
    return (uint8_t)ok;
}

/* creates the directory and its missing parents; 1 if it exists afterwards */
uint8_t cil_dir_create(cil_string* path)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    size_t i, n;
    int ok;
    if (!p) return 0;
    strip_trailing_sep(p);
    n = strlen(p);
    for (i = 1; i < n; i++) {
        if (p[i] != '/' || p[i - 1] == ':' || p[i - 1] == '/') continue;
        p[i] = 0;
        if (path_kind(p, NULL) == 0) make_dir(p);
        p[i] = '/';
    }
    if (path_kind(p, NULL) == 0) make_dir(p);
    ok = path_kind(p, NULL) == 2;
    free(p);
    return (uint8_t)ok;
}

/* growable UTF-8 buffer for cil_dir_list */
typedef struct { char* p; size_t n, cap; } name_buf;
static void name_add(name_buf* b, const char* s)
{
    size_t l = strlen(s);
    if (b->n + l + 2 > b->cap) {
        size_t cap = b->cap ? b->cap * 2 : 1024;
        char* q;
        while (cap < b->n + l + 2) cap *= 2;
        q = (char*)realloc(b->p, cap);
        if (!q) return;
        b->p = q; b->cap = cap;
    }
    if (b->n) b->p[b->n++] = '\n';
    memcpy(b->p + b->n, s, l);
    b->n += l;
    b->p[b->n] = 0;
}

/* Names of the entries of a directory, '\n'-separated (kind 1: files, 2: directories), without
   "." and ".."; NULL if the directory does not exist. Order: as the file system returns them. */
cil_string* cil_dir_list(cil_string* path, int32_t kind)
{
    char* p = cil_io_resolve((cil_string*)cil_nullchk(path));
    name_buf b = { NULL, 0, 0 };
    cil_string* r;
    if (!p) return NULL;
    strip_trailing_sep(p);
    if (path_kind(p, NULL) != 2) { free(p); return NULL; }
#if defined(__PPU__)
    {
        s32 fd;
        sysFSDirent ent;
        u64 got;
        if (sysLv2FsOpenDir(p, &fd) == 0) {
            while (sysLv2FsReadDir(fd, &ent, &got) == 0 && got > 0) {
                int is_dir = ent.d_type == 1;
                if (!strcmp(ent.d_name, ".") || !strcmp(ent.d_name, "..")) continue;
                if ((kind == 2) == is_dir) name_add(&b, ent.d_name);
            }
            sysLv2FsCloseDir(fd);
        }
    }
#elif defined(_WIN32)
    {
        struct _finddata64i32_t fd;
        intptr_t h;
        size_t l = strlen(p);
        char* pat = (char*)malloc(l + 3);
        if (pat) {
            memcpy(pat, p, l);
            if (l && p[l - 1] != '/') pat[l++] = '/';
            pat[l++] = '*';
            pat[l] = 0;
            h = _findfirst64i32(pat, &fd);
            if (h != -1) {
                do {
                    int is_dir = (fd.attrib & _A_SUBDIR) != 0;
                    if (!strcmp(fd.name, ".") || !strcmp(fd.name, "..")) continue;
                    if ((kind == 2) == is_dir) name_add(&b, fd.name);
                } while (_findnext64i32(h, &fd) == 0);
                _findclose(h);
            }
            free(pat);
        }
    }
#else
    {
        DIR* d = opendir(p);
        struct dirent* e;
        if (d) {
            size_t l = strlen(p);
            while ((e = readdir(d)) != NULL) {
                char* full;
                int is_dir;
                if (!strcmp(e->d_name, ".") || !strcmp(e->d_name, "..")) continue;
                full = (char*)malloc(l + strlen(e->d_name) + 2);
                if (!full) continue;
                sprintf(full, "%s/%s", p, e->d_name);
                is_dir = path_kind(full, NULL) == 2;
                free(full);
                if ((kind == 2) == is_dir) name_add(&b, e->d_name);
            }
            closedir(d);
        }
    }
#endif
    free(p);
    r = cil_string_from_utf8(b.p ? b.p : "");
    free(b.p);
    return r;
}