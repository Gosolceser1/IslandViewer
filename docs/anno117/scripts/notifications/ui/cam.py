import struct, math

d = open(r'C:\Users\vadim\AppData\Local\Temp\opencode\anno117-ui\cn.portraitcam', 'rb').read()
names = {}
# strings
i = 0
while i < len(d) - 3:
    n = d[i]
    if 3 <= n <= 32 and i + 1 + n <= len(d):
        s = d[i + 1:i + 1 + n]
        if all(0x20 <= c < 0x7f for c in s) and i > 0x80:
            names[i] = s.decode()
    i += 1

# entry pattern: 0C 00 00 00 | <u16 id> 00 00 | <12 bytes>
for off in range(0, len(d) - 16):
    if d[off] == 0x0C and d[off + 1] == 0 and d[off + 2] == 0 and d[off + 3] == 0:
        tid = struct.unpack_from('<H', d, off + 4)[0]
        v = struct.unpack_from('<3f', d, off + 8)
        print('off 0x%03x  tag=0x%04x  (%g, %g, %g)' % (off, tid, *v))
# first entry uses 01 80 00 00
off = d.find(b'\x01\x80\x00\x00')
print('first entry at 0x%02x tag=0x8001 -> %.6f' % (off, struct.unpack_from('<f', d, off + 4)[0]))
for k in sorted(names):
    print('string @0x%03x %r' % (k, names[k]))
