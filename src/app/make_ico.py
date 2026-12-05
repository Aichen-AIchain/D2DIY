"""把多张 PNG 打包成一个 .ico（Vista+ 支持 PNG 格式的图标项）。
用法: python -I make_ico.py out.ico a16.png a32.png a48.png a256.png
"""
import struct, sys

out, pngs = sys.argv[1], sys.argv[2:]
items = []
for p in pngs:
    data = open(p, "rb").read()
    w, h = struct.unpack(">II", data[16:24])
    items.append((w, h, data))
header = struct.pack("<HHH", 0, 1, len(items))
offset = 6 + 16 * len(items)
entries, blobs = b"", b""
for w, h, data in items:
    entries += struct.pack("<BBBBHHII", w if w < 256 else 0, h if h < 256 else 0, 0, 0, 1, 32, len(data), offset)
    offset += len(data)
    blobs += data
open(out, "wb").write(header + entries + blobs)
print(f"已生成 {out}：{', '.join(f'{w}x{h}' for w, h, _ in items)}")
