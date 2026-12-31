import struct
import sys

HEADER = struct.Struct("<IBBhiI")
ENTRY = struct.Struct("<Q40x")


def read_path_hashes(pak_path):
    with open(pak_path, "rb") as pak:
        magic, major, _minor, feature, count, _hash = HEADER.unpack(pak.read(HEADER.size))
        if magic != 0x414B504B or major != 4 or feature != 0:
            raise SystemExit(f"{pak_path} is not an unencrypted version 4 PAK")
        table = pak.read(ENTRY.size * count)
    return sorted(ENTRY.unpack_from(table, i * ENTRY.size)[0] for i in range(count))


def main():
    if len(sys.argv) != 3:
        raise SystemExit("usage: export_main_pak_hashes.py <re_chunk_000.pak> <main_pak_hashes.bin>")
    hashes = read_path_hashes(sys.argv[1])
    with open(sys.argv[2], "wb") as output:
        output.write(struct.pack(f"<{len(hashes)}Q", *hashes))
    print(f"{len(hashes)} path hashes")


if __name__ == "__main__":
    main()
