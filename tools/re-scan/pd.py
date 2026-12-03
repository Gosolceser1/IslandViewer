import struct,sys
d=open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)),'..','Anno1800.exe'),'rb').read()
pe=struct.unpack_from('<I',d,0x3c)[0];opt=pe+24
nsec=struct.unpack_from('<H',d,pe+6)[0];sz=struct.unpack_from('<H',d,pe+20)[0]
secs=[struct.unpack_from('<8sIIII',d,opt+sz+i*40) for i in range(nsec)]
def r2o(r):
  for n,vs,va,rs,ro in secs:
    if va<=r<va+max(vs,rs): return r-va+ro
prva,psz=struct.unpack_from('<II',d,opt+112+3*8)
po=r2o(prva);B=0x140000000
for a in sys.argv[1:]:
  r=int(a,16)-B
  for i in range(psz//12):
    s,e,u=struct.unpack_from('<III',d,po+i*12)
    if s<=r<e:
      # follow chained unwind to primary
      uo=r2o(u)
      while d[uo]>>3 & 4:
        cnt=d[uo+2];off=uo+4+((cnt+1)&~1)*2
        s,e,u=struct.unpack_from('<III',d,off);uo=r2o(u)
      print(a,hex(s+B));break
