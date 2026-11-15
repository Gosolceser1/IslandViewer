import zlib, itertools, struct

targets = {
 '662db71b','0e7f5a6e','c196d333','ed6797a7','8913ddb0','85ae4f7e','94757d24',
 '7e797a2f','3304cfed','bda146c3','7d6096bb','2113c016','2f8b13c0','1b2f8b13',
 '33d396c1','a79767ed','b0dd1389','7e4fae85','247d5794','2f7a797e','edcf0433',
 '0123b70b','273669b9','32c1a5db','1e5b0d20','7d7a5946','b0936021','4e0dad6e',
}

# extra: 4-byte ids seen in the ls_ file and others
pairs = [
 ('662db71b', 3), ('0e7f5a6e', 3), ('c196d333', 4), ('ed6797a7', 4),
 ('8913ddb0', 2), ('85ae4f7e', 3), ('94757d24', 28), ('7e797a2f', 11),
 ('3304cfed', 9), ('bda146c3', 5),
]

words = """Size Position Rect Rectangle Anchor Anchors Texture Image ImageName Parent Child Children
Name Names Type TypeName Id ID GUID Class Kind Scale Rotation Visible Visibility Alpha Color
Pivot PivotPoint Offset Margin Padding Align Alignment Border Clip Mask Sprite Frame Layout
Width Height X Y W H Left Top Right Bottom Center Centre Radius Diameter Aspect Fit Mode
Stretch Style Template Component Components Property Properties Object Objects Element Elements
Transform Matrix Matrix3x3 Position2D Size2D Extent Bounds BoundingBox BoundingRect Region Area
Layer Depth Order SortOrder ZIndex Index ComponentId Widget WidgetType WidgetClass
Content ContentSize PreferredSize MinimumSize MaximumSize MinSize MaxSize DesignSpace
Canvas Screen DesignSpaceSize ReferenceResolution Resolution Portrait Portrait2D Portrait3D
CharacterPortrait CharacterSummary Notification NotificationType Slot Button Close JumpTo
Rewards RewardList TextData CTextData ImageWidget PictureWidget Quad QuadSize TexCoords
UV UVRect UVScale SpriteName NineSlice SubRect SourceRect DestRect TargetRect
Schema Serialization Scene SceneName Root RootObject Container HostContainer
PropertyBag Attributes Node Nodes Tree Hierarchy Prune Placed Placement
""".split()

extra = []
for w in words:
    extra += [w, w.lower(), w.upper(), w[0].lower()+w[1:]]

# also try known Anno names
extra += ["m_Size","m_Position","m_Name","SizeInDesignUnits","DesignSize","ElementSize"]

def crc32_std(b): return zlib.crc32(b) & 0xffffffff

# crc32 with different init/xorout (btisshy variants) - use table
def make_table(poly):
    t=[]
    for i in range(256):
        c=i
        for _ in range(8):
            c = (c>>1) ^ poly if c & 1 else c>>1
        t.append(c)
    return t

def crc_ref(b, poly, init, xorout):
    t = make_table(poly)
    c = init
    for byte in b:
        c = t[(c ^ byte) & 0xff] ^ (c >> 8)
    return c ^ xorout

def crc_fwd(b, poly, init, xorout):
    t = make_table_f(poly)
    c = init
    for byte in b:
        c = t[((c >> 24) ^ byte) & 0xff] ^ ((c << 8) & 0xffffffff)
    return c ^ xorout

def make_table_f(poly):
    t=[]
    for i in range(256):
        c=i<<24
        for _ in range(8):
            c = ((c<<1) ^ poly) & 0xffffffff if c & 0x80000000 else (c<<1)&0xffffffff
        t.append(c)
    return t

polys_ref = {'crc32':0xEDB88320, 'crc32c':0x82F63B78, 'koopman':0xEB31D82E, 'crc32q':0xD5828281}
polys_fwd = {'crc32b':0x04C11DB7, 'crc32c_f':0x1EDC6F41}

found = {}
for w in set(extra):
    b = w.encode('utf-8')
    cands = {}
    cands['crc32'] = crc32_std(b)
    for nm, poly in polys_ref.items():
        cands[nm+'_i0'] = crc_ref(b, poly, 0, 0)
        cands[nm+'_iFF'] = crc_ref(b, poly, 0xffffffff, 0xffffffff)
    for nm, poly in polys_fwd.items():
        cands[nm+'_i0'] = crc_fwd(b, poly, 0, 0)
        cands[nm+'_iFF'] = crc_fwd(b, poly, 0xffffffff, 0)
    for alg, v in cands.items():
        h = '%08x' % v
        if h in targets:
            found.setdefault(h, []).append((w, alg))

for h in sorted(targets):
    print(h, found.get(h, '--'))
