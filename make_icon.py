# -*- coding: utf-8 -*-
"""Generate ToothVibe.ico : tooth glyph on a teal rounded square (32x32 + 16x16)."""
import struct

def clamp(v):
    return max(0, min(255, int(v)))

def lerp(a, b, t):
    return a + (b - a) * t

def in_rounded_rect(x, y, size, radius):
    r = radius
    if x < r and y < r:
        return (x - r) ** 2 + (y - r) ** 2 <= r * r
    if x >= size - r and y < r:
        return (x - (size - r)) ** 2 + (y - r) ** 2 <= r * r
    if x < r and y >= size - r:
        return (x - r) ** 2 + (y - (size - r)) ** 2 <= r * r
    if x >= size - r and y >= size - r:
        return (x - (size - r)) ** 2 + (y - (size - r)) ** 2 <= r * r
    return True

def tooth_sdf(x, y, size):
    """Simple tooth shape: two roots at bottom, wide crown top."""
    s = size
    # normalized coords 0..1
    nx = x / s
    ny = y / s
    # crown: ellipse-ish top area centered x .5, width .56, height .34 (y .2-.54)
    cx, cy = 0.5, 0.38
    dx = (nx - cx) / 0.28
    dy = (ny - cy) / 0.20
    crown = dx * dx + dy * dy - 1.0
    # roots: two overlapping ellipses y .5-.88
    root = 1e9
    for rx in (0.36, 0.64):
        dxr = (nx - rx) / 0.13
        dyr = (ny - 0.68) / 0.22
        root = min(root, dxr * dxr + dyr * dyr - 1.0)
    return min(crown, root)

def render(size):
    bg = (16, 132, 132)      # teal
    bg2 = (10, 100, 104)
    tooth = (255, 255, 255)
    tooth_edge = (205, 235, 235)
    px = []
    for y in range(size):
        row = []
        for x in range(size):
            r = g = b = 0
            a = 0
            if in_rounded_rect(x, y, size, size * 0.22):
                # vertical gradient background
                t = y / size
                r = lerp(bg[0], bg2[0], t)
                g = lerp(bg[1], bg2[1], t)
                b = lerp(bg[2], bg2[2], t)
                a = 255
                # subtle border darkening at edge
                edge = 1.0
                for (ex, ey) in ((x, y), (size - 1 - x, y), (x, size - 1 - y), (size - 1 - x, size - 1 - y)):
                    pass
                d = tooth_sdf(x + 0.5, y + 0.5, size)
                if d < 0:
                    # inside tooth: shade by simple vertical blend + outline
                    if d > -0.35:
                        r, g, b = tooth_edge
                    else:
                        rr, gg, bb = tooth
                        r, g, b = rr, gg, bb
                    r = r * (1.0 - 0.18 * (y / size)) + tooth_edge[0] * 0.18 * (y / size)
                    g = g * (1.0 - 0.18 * (y / size)) + tooth_edge[1] * 0.18 * (y / size)
                    b = b * (1.0 - 0.18 * (y / size)) + tooth_edge[2] * 0.18 * (y / size)
                else:
                    # sparkle top-left
                    if size >= 32 and 5 <= x <= 9 and 5 <= y <= 9 and (x + y) % 3 == 0 and not (0 < d < 0.5):
                        pass
            row.append((clamp(r), clamp(g), clamp(b), clamp(a)))
        px.append(row)
    return px

def ico_bitmaps(size):
    px = render(size)
    # XOR: BGRA bottom-up
    xor = bytearray()
    for y in range(size - 1, -1, -1):
        for x in range(size):
            r, g, b, a = px[y][x]
            xor += struct.pack('<BBBB', b, g, r, a)
        # rows padded to 4 bytes
        pad = (4 - (size * 4) % 4) % 4
        xor += b'\x00' * pad
    # AND mask: 1bpp, bottom-up, 1 = transparent (we use alpha instead, all 0)
    and_row_bytes = (size + 7) // 8
    and_pad = (4 - and_row_bytes % 4) % 4
    and_mask = bytearray()
    for y in range(size):
        and_mask += b'\x00' * and_row_bytes
        and_mask += b'\x00' * and_pad
    return bytes(xor), bytes(and_mask)

def main():
    images = []
    for size in (32, 16):
        xor, andm = ico_bitmaps(size)
        header = struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0,
                              len(xor) + len(andm), 0, 0, 0, 0)
        images.append((size, header + xor + andm))

    # ICONDIR
    out = struct.pack('<HHH', 0, 1, len(images))
    offset = 6 + 16 * len(images)
    for size, data in images:
        w = 0 if size >= 256 else size
        out += struct.pack('<BBBBHHII', w, w, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    for _, data in images:
        out += data
    with open('ToothVibe.ico', 'wb') as f:
        f.write(bytes(out))
    print('ToothVibe.ico written, %d bytes' % len(out))

if __name__ == '__main__':
    main()
