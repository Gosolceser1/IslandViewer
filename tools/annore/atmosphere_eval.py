"""Evaluate Anno 1800 ambient graphs at a time of day, exactly as 0x141fc95f0 / 0x141fc97e0 do.

Graph key layout (proven, 0x141c6e610 / 0x141fc95f0): {t, r, g, b, a}, stride 0x14.
  EvalFloat4 -> lerp(rgb_i*a_i, rgb_{i+1}*a_{i+1}, f), alpha channel = 1
  EvalScalar -> lerp(a_i, a_{i+1}, f)
"""

import re
import sys
import xml.etree.ElementTree as ET


def parse_graph(text, name):
    # Slice from "<name>" to the next graph element so the nested "</>" soup cannot confuse us.
    start = text.find("<%s>" % name)
    if start < 0:
        return []
    start = text.index(">", start) + 1
    end = len(text)
    for other in re.finditer(r"<(AmbientGraph|DiffuseGraph|ScatteringStartGraph|ScatteringIntensityGraph|"
                             r"ScatteringFallOffGraph|HorizonColorGraph|ZenithColorGraph|"
                             r"HorizonFallOffGraph|SunColorGraph)>", text[start:]):
        end = start + other.start()
        break
    block = text[start:end]
    keys = []
    for item in re.findall(r"<i>(.*?)</>\s*</>", block, re.S):
        t = float(re.search(r"<t>([-\d.eE+]+)", item).group(1))
        r = float(re.search(r"<c\.r>([-\d.eE+]+)", item).group(1))
        g = float(re.search(r"<c\.g>([-\d.eE+]+)", item).group(1))
        b = float(re.search(r"<c\.b>([-\d.eE+]+)", item).group(1))
        a = float(re.search(r"<c\.a>([-\d.eE+]+)", item).group(1))
        keys.append((t, r, g, b, a))
    return keys


def _seg(keys, t):
    if not keys:
        return None
    if t <= keys[0][0]:
        return (0, 0, 0.0)
    if t >= keys[-1][0]:
        return (len(keys) - 1, len(keys) - 1, 0.0)
    for i in range(len(keys) - 1):
        if keys[i][0] <= t <= keys[i + 1][0]:
            span = keys[i + 1][0] - keys[i][0]
            f = 0.0 if span <= 0 else (t - keys[i][0]) / span
            return (i, i + 1, f)
    return (len(keys) - 1, len(keys) - 1, 0.0)


def eval_scalar(keys, t):
    i, j, f = _seg(keys, t)
    return keys[i][4] * (1 - f) + keys[j][4] * f


def eval_float4(keys, t):
    i, j, f = _seg(keys, t)
    a, b = keys[i], keys[j]
    return tuple(a[c] * a[4] * (1 - f) + b[c] * b[4] * f for c in (1, 2, 3)) + (1.0,)


def main():
    global_xml = open(sys.argv[1], encoding="utf-8-sig").read()
    local_xml = open(sys.argv[2], encoding="utf-8-sig").read()
    t = float(re.search(r"<Time>([-\d.eE+]+)", local_xml).group(1))

    def var(name):
        m = re.search(r"<%s><r>([-\d.eE+]+)" % name, local_xml)
        if m is None:
            m = re.search(r"<%s>([-\d.eE+]+)" % name, local_xml)
        return float(m.group(1))

    print(f"time of day            {t:.6f}")
    print()
    rows = [
        ("ScatteringStartGraph", "ScatteringStartVariance", "scalar"),
        ("ScatteringIntensityGraph", "ScatteringIntensityVariance", "scalar"),
        ("ScatteringFallOffGraph", "ScatteringFallOffVariance", "scalar"),
        ("HorizonColorGraph", "HorizonColorVariance", "colour"),
        ("ZenithColorGraph", "ZenithColorVariance", "colour"),
        ("HorizonFallOffGraph", "HorizonFallOffVariance", "scalar"),
    ]
    for graph, variance, kind in rows:
        keys = parse_graph(global_xml, graph)
        v = var(variance)
        if kind == "scalar":
            g = eval_scalar(keys, t)
            print(f"{graph:26} {g:10.6f}  x {v:8.6f} = {g * v:10.6f}")
        else:
            g = eval_float4(keys, t)
            print(f"{graph:26} ({g[0]:.5f},{g[1]:.5f},{g[2]:.5f}) x {v:.6f} = "
                  f"({g[0] * v:.5f},{g[1] * v:.5f},{g[2] * v:.5f})")
    for graph in ("AmbientGraph", "DiffuseGraph", "SunColorGraph"):
        keys = parse_graph(global_xml, graph)
        print(f"{graph:26} scalar {eval_scalar(keys, t):10.6f}   "
              f"float4 ({eval_float4(keys, t)[0]:.5f},{eval_float4(keys, t)[1]:.5f},{eval_float4(keys, t)[2]:.5f})")


if __name__ == "__main__":
    main()
