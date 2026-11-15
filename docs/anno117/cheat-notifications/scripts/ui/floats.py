import struct, sys, math

for f in ['notificationsscene.bin', 'ls_characternotificationscene.bin',
          'activetradepopupscene.bin', 'activetradescene.bin']:
    d = open(f, 'rb').read()
    print('===', f, len(d))
    seen = []
    for i in range(len(d) - 3):
        v = struct.unpack_from('<f', d, i)[0]
        if not math.isfinite(v):
            continue
        if v == 0.0:
            continue
        if abs(v) > 1e6:
            continue
        # plausible float: round to 3 decimals with tiny error
        r = round(v, 3)
        if r == 0:
            continue
        if abs(v - r) < 1e-5 and abs(r) >= 0.001:
            seen.append((i, r))
    # de-duplicate consecutive identical
    out = []
    for i, v in seen:
        out.append('0x%04x=%g' % (i, v))
    print('  ', ' '.join(out) if out else '(none)')
