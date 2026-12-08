"""Packs PNG renders into a multi-size .ico (PNG-compressed entries, Windows Vista+).

Usage:  python make_ico.py out.ico in-16.png in-20.png ...   (each PNG must be square)
"""
import struct
import sys


def png_size(data):
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    return struct.unpack(">II", data[16:24])


def main(out, files):
    images = []
    for name in files:
        with open(name, "rb") as fh:
            data = fh.read()
        w, h = png_size(data)
        if w != h or w > 256:
            raise ValueError("%s: %dx%d, need square <= 256" % (name, w, h))
        images.append((w, data))
    images.sort(key=lambda i: i[0])

    header = struct.pack("<HHH", 0, 1, len(images))
    offset = 6 + 16 * len(images)
    entries, blobs = b"", b""
    for w, data in images:
        b = 0 if w == 256 else w
        entries += struct.pack("<BBBBHHII", b, b, 0, 0, 1, 32, len(data), offset)
        blobs += data
        offset += len(data)
    with open(out, "wb") as fh:
        fh.write(header + entries + blobs)
    print("wrote %s (%s)" % (out, ", ".join(str(w) for w, _ in images)))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2:])
