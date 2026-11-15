import re, sys, os, glob, collections
D = sys.argv[1]; X = sys.argv[2]
tags = collections.Counter()
texts = {}
for f in glob.glob(os.path.join(X, '*.xml')):
    s = open(f, encoding='utf-8', errors='replace').read()
    texts[os.path.basename(f)] = s
    for m in re.finditer(r'<([A-Za-z_][\w.]*)[\s/>]', s):
        tags[m.group(1)] += 1
print('distinct xml tags', len(tags))
LIT = re.compile(r'"((?:[^"\\]|\\.)*)"')
for f in sorted(glob.glob(os.path.join(D, '*.c'))):
    s = open(f, encoding='utf-8', errors='replace').read()
    lits = LIT.findall(s)
    u = sorted(set(l for l in lits if re.fullmatch(r'[A-Za-z_]\w*', l)))
    if not u:
        continue
    found = [l for l in u if tags[l] > 0]
    miss = [l for l in u if tags[l] == 0]
    print(f"{os.path.basename(f)}: literals={len(lits)} identifiers={len(u)} as-xml-tag={len(found)} not={len(miss)}")
    if len(u) < 60:
        print('   found:', ' '.join(f"{l}({tags[l]})" for l in found))
        print('   not:', ' '.join(miss))
    else:
        print('   not (first 80):', ' '.join(miss[:80]))
a = texts['assets.xml']; t = texts['templates.xml']
print('Template BezierPath', a.count('<Template>BezierPath</Template>'), 'Asset', a.count('<Asset>'))
print('<BezierPath /> in assets', a.count('<BezierPath />'), len(re.findall(r'<BezierPath\s*/>', a)))
print('bezierpathstart in templates', t.count('bezierpathstart'))
for k in ('CreatedInPathEditor', 'TransformOnlyStartPoint', 'StartPositionDummyName', 'TangentScale', 'SegmentMinimum', 'SegmentThreshold', 'PathColor', 'AssignDefaultProfile', 'InheritedIndex'):
    print(k, {n: v.count('<' + k) for n, v in texts.items() if v.count('<' + k)})
