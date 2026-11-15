"""Validate the Anno 117 tangent rule against the tangents Anno 1800 actually shipped.

Each <BezierPath><Path> carries its own <TangentScale> (two serialised forms in the dumps:
decimal text such as "0.31", and the four float bytes as hex such as "52B89E3E" = 0x3E9EB852
= 0.31). The rule is evaluated with the path's own scale, so no constant is assumed.
"""

import glob
import os
import struct
import sys
import xml.etree.ElementTree as ET

DUMP_ROOT = r"C:\Users\vadim\AppData\Local\Temp\opencode\island-dump"
DEFAULT_SCALE = 1.0 / 6.0  # Reset 0x14227e2e0: 0x3e2aaaab


def parse_scale(text):
    """Both shipped forms: decimal text, or 8 hex digits = the little-endian float bytes."""
    if text is None:
        return None, "absent"
    text = text.strip()
    try:
        return float(text), "text"
    except ValueError:
        pass
    if len(text) == 8:
        try:
            raw = bytes.fromhex(text)
            value = struct.unpack("<f", raw)[0]
        except ValueError:
            return None, "bad"
        if value == value and 0.0 <= value < 100.0:  # finite and plausible
            return value, "hex"
    return None, "bad"


def vec(text):
    if text is None:
        return None
    parts = text.split()
    if len(parts) != 3:
        return None
    try:
        return tuple(float(v) for v in parts)
    except ValueError:
        return None


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def scale(a, s):
    return (a[0] * s, a[1] * s, a[2] * s)


def length(a):
    return (a[0] ** 2 + a[1] ** 2 + a[2] ** 2) ** 0.5


def clamp_length(v, limit):
    ln = length(v)
    if ln <= limit or ln == 0.0:
        return v
    return scale(v, limit / ln)


def dist(a, b):
    return length(sub(a, b))


def predict(points, s):
    out = []
    n = len(points)
    for i, p in enumerate(points):
        has_prev, has_next = i > 0, i < n - 1
        if has_prev and has_next:
            prev, nxt = points[i - 1], points[i + 1]
            tin = clamp_length(sub(prev, nxt), s * dist(prev, p))
            tout = clamp_length(sub(nxt, prev), s * dist(nxt, p))
        elif has_next:
            nxt = points[i + 1]
            tin, tout = scale(sub(p, nxt), s), scale(sub(nxt, p), s)
        elif has_prev:
            prev = points[i - 1]
            tin, tout = scale(sub(prev, p), s), scale(sub(p, prev), s)
        else:
            tin = tout = (0.0, 0.0, 0.0)
        out.append((tin, tout))
    return out


def close(a, b, tol=1e-5):
    return all(abs(a[k] - b[k]) <= tol for k in range(3))


def main():
    files = sorted(glob.glob(os.path.join(DUMP_ROOT, "*", "bundle", "gamedata.xml")))
    curves = points = 0
    curves_ok = 0
    in_ok = out_ok = 0
    with_scale = 0
    scale_forms = {}
    scale_values = {}
    worst = 0.0
    samples = []
    multi_curve_paths = 0
    total_paths = 0
    for path_file in files:
        island = os.path.basename(os.path.dirname(os.path.dirname(path_file)))
        tree = ET.parse(path_file)
        for bez in tree.iter("BezierPath"):
            for path in bez.findall("Path"):
                total_paths += 1
                s_text = path.findtext("TangentScale")
                s, form = parse_scale(s_text)
                if s is None:
                    s = DEFAULT_SCALE
                    form = "default"
                else:
                    with_scale += 1
                scale_forms[form] = scale_forms.get(form, 0) + 1
                key = round(s, 6)
                scale_values[key] = scale_values.get(key, 0) + 1
                curve_nodes = path.findall("BezierCurve")
                if len(curve_nodes) > 1:
                    multi_curve_paths += 1
                for curve in curve_nodes:
                    ordered = []
                    for knot in curve.iter():
                        p = vec(knot.findtext("p"))
                        if p is None:
                            continue
                        ordered.append((p, vec(knot.findtext("i")), vec(knot.findtext("o"))))
                    if len(ordered) < 2:
                        continue
                    curves += 1
                    points += len(ordered)
                    predicted = predict([o[0] for o in ordered], s)
                    ok = True
                    for (p, k_in, k_out), (pin, pout) in zip(ordered, predicted):
                        if k_in is not None:
                            if close(k_in, pin):
                                in_ok += 1
                            else:
                                ok = False
                                worst = max(worst, max(abs(k_in[k] - pin[k]) for k in range(3)))
                                if len(samples) < 5:
                                    samples.append((island, "in", s, p, k_in, pin))
                        if k_out is not None:
                            if close(k_out, pout):
                                out_ok += 1
                            else:
                                ok = False
                                worst = max(worst, max(abs(k_out[k] - pout[k]) for k in range(3)))
                                if len(samples) < 5:
                                    samples.append((island, "out", s, p, k_out, pout))
                    if ok:
                        curves_ok += 1

    print("islands                :", len(files))
    print("BezierPath/Path nodes  :", total_paths, "(", multi_curve_paths, "with >1 BezierCurve )")
    print("TangentScale present   :", with_scale, "forms:", scale_forms)
    print("distinct scales        :", dict(sorted(scale_values.items())))
    print("curves                 :", curves)
    print("points                 :", points)
    print("curves fully matching  :", curves_ok, "(%.2f%%)" % (100.0 * curves_ok / max(curves, 1)))
    print("in  tangents matching  :", in_ok, "of", points, "(%.2f%%)" % (100.0 * in_ok / max(points, 1)))
    print("out tangents matching  :", out_ok, "of", points, "(%.2f%%)" % (100.0 * out_ok / max(points, 1)))
    print("worst component error  : %.8f" % worst)
    for s in samples:
        print("  MISMATCH", s[0], s[1], "scale=", s[2], "p=", s[3])
        print("     stored   ", s[4])
        print("     predicted", s[5])


main()
