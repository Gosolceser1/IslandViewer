import struct,re
d=open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'..','Anno1800.exe'),'rb').read()
pe=struct.unpack_from('<I',d,0x3c)[0];opt=pe+24
nsec=struct.unpack_from('<H',d,pe+6)[0];sz=struct.unpack_from('<H',d,pe+20)[0]
B=0x140000000
for i in range(nsec):
  n,vs,va,rs,ro=struct.unpack_from('<8sIIII',d,opt+sz+i*40)
  if not n.startswith(b'.text'): continue
  sec=d[ro:ro+rs]
  for pat,lab in [(rb'\xf3[\x41\x44\x45]?\x0f\x11[\x80-\x87\x88-\x8f\x90-\xbf]\xf0\x00\x00\x00','movss st'),(rb'\xc7[\x80-\x87]\xf0\x00\x00\x00','mov imm'),(rb'\x41\xc7[\x80-\x87]\xf0\x00\x00\x00','mov imm')]:
    for m in re.finditer(pat,sec):
      print(lab,hex(B+va+m.start()),sec[m.start():m.end()+4].hex())
