import struct,re,sys
d=open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'..','Anno1800.exe'),'rb').read()
pe=struct.unpack_from('<I',d,0x3c)[0];opt=pe+24
nsec=struct.unpack_from('<H',d,pe+6)[0];sz=struct.unpack_from('<H',d,pe+20)[0]
B=0x140000000;off=struct.pack('<I',int(sys.argv[1],16))
lo,hi=int(sys.argv[2],16),int(sys.argv[3],16)
for i in range(nsec):
  n,vs,va,rs,ro=struct.unpack_from('<8sIIII',d,opt+sz+i*40)
  if not n.startswith(b'.text'): continue
  sec=d[ro:ro+rs]
  for m in re.finditer(rb'(\xc6[\x80-\x87]|[\x40-\x4f]?\x88[\x80-\xbf]|\xc7[\x80-\x87])'+re.escape(off),sec):
    a=B+va+m.start()
    if lo<=a<hi: print(hex(a),sec[m.start():m.end()+5].hex())
