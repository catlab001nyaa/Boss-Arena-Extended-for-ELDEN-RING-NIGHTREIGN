"""Read-only BAE 1.1.0 review aid. No extraction, assembly loading or network calls."""
import argparse
import hashlib
import json
import uuid
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
EV = ROOT / "evidence"
ZIP_HASH = "2CF214802932DB572EE86738CE654711D5FF44ACE2B494098510A8A5EB2778E8"
LAYOUT = {"NRForge.dll": (25600, 0x5038), "NRForgeHost.dll": (3072, 0x5F8)}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest().upper()


def manifest(filename, count):
    rows = (EV / filename).read_text(encoding="utf-8").splitlines()
    pairs = [line.split("  ", 1) for line in rows]
    entries = {path: digest for digest, path in pairs}
    require(len(rows) == len(entries) == count, "Unexpected manifest count")
    return entries


def inspect(name, data):
    # Exact layout expected from these two legacy compilers, not a general PE parser.
    size, guid_at = LAYOUT[name]
    require(len(data) == size and data[:2] == b"MZ", "Unexpected file or size")
    def number(at, width=4):
        require(0 <= at <= size - width, "Truncated integer")
        return int.from_bytes(data[at:at + width], "little")
    pe = number(0x3C)
    opt = pe + 24
    require(pe == 0x80 and data[pe:pe+4] == b"PE\0\0" and number(pe+4,2) == 0x8664
            and number(opt,2) == 0x20B, "Expected AMD64 PE32+")
    sections = opt + number(pe+20, 2)
    def offset(rva):
        for i in range(number(pe+6, 2)):
            s = sections + i * 40
            delta = rva - number(s+12)
            if 0 <= delta < number(s+16):
                return number(s+20) + delta
        raise ValueError("Unmapped RVA")
    dirs = opt + 112
    clr = offset(number(dirs + 14*8))
    root = offset(number(clr + 8))
    require(data[root:root+4] == b"BSJB", "Invalid metadata root")
    header = root + 16 + number(root+12)
    stream = header + 4
    heaps = {}
    for _ in range(number(header+2,2)):
        end = data.index(b"\0", stream+8)
        heaps[data[stream+8:end]] = (root+number(stream), number(stream+4))
        stream = (end+4) & ~3
    require(heaps[b"#GUID"] == (guid_at,16), "Expected one GUID")
    tables = heaps[b"#~"][0]
    valid = number(tables+8,8)
    module = tables+24+4*bin(valid).count("1")
    require(number(tables+6,1) & 7 == 0 and valid & 1 and number(tables+24) == 1
            and number(module+4,2) == 1, "Unexpected Module.Mvid index")
    guid = uuid.UUID(bytes_le=data[guid_at:guid_at+16])
    require(guid.version == 4, "Unexpected MVID format")
    timestamp = pe+8
    spans = [(timestamp,4,"COFF timestamp"), (guid_at,16,"Module.Mvid")]
    if name == "NRForge.dll":
        start, length = heaps[b"#Strings"]
        prefix = b"<PrivateImplementationDetails>{"
        p = data.index(prefix, start, start+length) + len(prefix)
        require(p == 0x499E and data[p:p+38] == str(guid).upper().encode("ascii")+b"}\0",
                "Expected matching MVID in compiler-generated type name")
        spans.append((p,36,"MVID text in generated type name"))
    else:
        p = offset(number(dirs)) + 4
        require(p == 0x80C and number(p) == number(timestamp), "Export timestamp mismatch")
        spans.append((p,4,"Export timestamp"))
    # Concatenate only the remaining ranges into the digest. Never rewrite a file.
    h = hashlib.sha256()
    cursor = 0
    for start, length, _ in sorted(spans):
        h.update(data[cursor:start])
        cursor = start + length
    h.update(data[cursor:])
    return {"sha256": sha(data), "bytes": size, "mvid": str(guid).upper(),
            "timestamp": number(timestamp), "fixed_sha256": h.hexdigest().upper(),
            "fixed_bytes": size - sum(n for _,n,_ in spans),
            "fields": [[hex(p),n,label] for p,n,label in sorted(spans)]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("build", type=Path, help="Directory with both rebuilt DLLs")
    parser.add_argument("--archive", type=Path, help="Optional local original release ZIP")
    args = parser.parse_args()
    srcs = manifest("SOURCE-SHA256.txt", 6)
    payload = manifest("PAYLOAD-SHA256.txt", 74)
    for name, digest in srcs.items():
        path = (ROOT / name).resolve()
        require(path.parent in (ROOT / "src", ROOT / "launcher"), "Unexpected source path")
        require(sha(path.read_bytes()) == digest, name+" differs")
        if path.parent == ROOT / "launcher":
            require(payload[path.name] == digest, "Launcher differs from payload")
    print("Source inputs and launcher: 6/6")
    refs = json.loads((EV / "rebuild-comparison.json").read_text(encoding="utf-8"))
    if args.archive:
        require(args.archive.stat().st_size == 63470383, "Unexpected ZIP size")
        raw = args.archive.read_bytes()
        require(sha(raw) == ZIP_HASH, "Wrong release ZIP")
        import io
        with zipfile.ZipFile(io.BytesIO(raw)) as z:
            require(len(z.infolist()) == 74 and set(z.namelist()) == set(payload), "ZIP listing")
            for name, digest in payload.items():
                b = z.read(name)
                require(sha(b) == digest, name+" differs")
                if name in LAYOUT:
                    require(inspect(name,b) == refs[name]["release"], "Reference mismatch")
            lines = z.read("SHA256SUMS.txt").decode("utf-8-sig").splitlines()
            require(len(lines) == 73 and {s[66:]:s[:64] for s in lines}
                    == {n:h for n,h in payload.items() if n != "SHA256SUMS.txt"},
                    "Internal release manifest mismatch")
        print("Original ZIP hash, 74/74 files and 73 manifest entries verified")
    else:
        print("Using published reference measurements only. No release ZIP supplied.")
    for name, (size, _) in LAYOUT.items():
        path = args.build / name
        require(path.stat().st_size == size, name+" size mismatch")
        info = inspect(name,path.read_bytes())
        ref = refs[name]["release"]
        require(ref["sha256"] == payload[name], "Release digest mismatch")
        for key in ("fields","fixed_bytes","fixed_sha256"):
            require(info[key] == ref[key], name+" unaccounted difference in "+key)
        print(name, "raw SHA-256",info["sha256"],"byte-identical:",info["sha256"] == ref["sha256"])
        print("Matching bytes outside checked build fields:",info["fixed_bytes"])


if __name__ == "__main__":
    main()
