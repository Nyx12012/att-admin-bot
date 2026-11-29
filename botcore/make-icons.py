import io
import json
import os
import re
import struct
import sys

from PIL import Image

BOX = 96


def squash(s):
    return re.sub(r"[^a-z0-9]", "", str(s or "").lower())


def words(name):
    s = re.sub(r"([a-z])([A-Z])", r"\1 \2", str(name or ""))
    s = re.sub(r"([A-Za-z])([0-9])", r"\1 \2", s)
    return s


def thumb(path, box, colours):
    im = Image.open(path).convert("RGBA")
    bb = im.getbbox()
    if bb:
        im = im.crop(bb)
    im.thumbnail((box, box), Image.LANCZOS)
    if colours:
        im = im.quantize(colors=colours, method=Image.Quantize.FASTOCTREE)
    out = io.BytesIO()
    im.save(out, "PNG", optimize=True)
    return out.getvalue()


def varint(n):
    b = bytearray()
    while True:
        x = n & 0x7F
        n >>= 7
        if n:
            b.append(x | 0x80)
        else:
            b.append(x)
            return bytes(b)


def main():
    if len(sys.argv) < 3:
        print("usage: py -3 make-icons.py <item-images folder> <out.pack> [box] [colours]")
        sys.exit(2)
    src, dst = sys.argv[1], sys.argv[2]
    box = int(sys.argv[3]) if len(sys.argv) > 3 else BOX
    colours = int(sys.argv[4]) if len(sys.argv) > 4 else 0
    index = json.load(open(os.path.join(src, "index.json"), encoding="utf-8"))["items"]
    pics = []
    names = {}
    for key, entry in index.items():
        if not key.isdigit():
            continue
        h = int(key)
        f = entry.get("file")
        if f and os.path.exists(os.path.join(src, f)):
            pics.append((h, os.path.join(src, f)))
    have = {h for h, _ in pics}
    for key, entry in index.items():
        if not key.isdigit() or int(key) not in have:
            continue
        n = squash(words(entry.get("name")))
        if n and n not in names:
            names[n] = int(key)
    pics.sort()
    blobs = []
    for h, p in pics:
        blobs.append((h, thumb(p, box, colours)))
    head = bytearray(b"BCI1")
    head += struct.pack("<i", len(blobs))
    off = 0
    for h, data in blobs:
        head += struct.pack("<Iii", h, off, len(data))
        off += len(data)
    head += struct.pack("<i", len(names))
    for n, h in sorted(names.items()):
        raw = n.encode("utf-8")
        head += varint(len(raw)) + raw + struct.pack("<I", h)
    with open(dst + ".tmp", "wb") as f:
        f.write(head)
        for _, data in blobs:
            f.write(data)
    os.replace(dst + ".tmp", dst)
    print("pictures %d names %d bytes %d" % (len(blobs), len(names), os.path.getsize(dst)))


main()
