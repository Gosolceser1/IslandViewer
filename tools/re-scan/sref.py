import struct,sys,re
d=open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'..','Anno1800.exe'),'rb').read()
pe=struct.unpack_from('<I',d,0x3c)[0];opt=pe+24
nsec=struct.unpack_from('<H',d,pe+6)[0];sz=struct.unpack_from('<H',d,pe+20)[0]
secs=[struct.unpack_from('<8sIIII',d,opt+sz+i*40) for i in range(nsec)]
B=0x140000000
def o2v(o):
  for n,vs,va,rs,ro in secs:
    if ro<=o<ro+rs: return B+va+o-ro
for s in sys.argv[1:]:
  for m in re.finditer(re.escape(s.encode())+b'\x00',d):
    if d[m.start()-1]!=0: continue
    v=o2v(m.start()); print(s,hex(v))
    for n,vs,va,rs,ro in secs:
      if not n.startswith(b'.text'): continue
      sec=d[ro:ro+rs]
      for mm in re.finditer(rb'[\x48\x4c]\x8d[\x05\x0d\x15\x1d\x25\x2d\x35\x3d]',sec):
        o=mm.start()
        if B+va+o+7+struct.unpack_from('<i',sec,o+3)[0]==v: print('  ref',hex(B+va+o))
