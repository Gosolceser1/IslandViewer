import sys

path = sys.argv[1]
start = int(sys.argv[2], 16) if len(sys.argv) > 2 else 0
d = open(path, 'rb').read()
for i in range(start, len(d), 32):
    ch = d[i:i+32]
    hexs = ' '.join('%02x' % c for c in ch)
    asc = ''.join(chr(c) if 32 <= c < 127 else '.' for c in ch)
    print('%04x  %-96s  %s' % (i, hexs, asc))
