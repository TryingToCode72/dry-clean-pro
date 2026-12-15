# Packs m<size>.png into a Windows .ico: 32-bit BMP frames below 256 (best compatibility), PNG for 256.
import struct, io, sys, os
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'out')
from PIL import Image
sizes=[16,20,24,32,40,48,64,96,128,256]
frames=[]
for s in sizes:
    im=Image.open(os.path.join(D,f'm{s}.png')).convert('RGBA')
    assert im.size==(s,s)
    if s==256:
        b=io.BytesIO(); im.save(b,'PNG',optimize=True); data=b.getvalue()
    else:
        px=im.tobytes('raw','BGRA')
        rows=[px[y*s*4:(y+1)*s*4] for y in range(s)][::-1]   # bottom-up
        xor=b''.join(rows)
        maskrow=((s+31)//32)*4
        andmask=b''
        for y in range(s-1,-1,-1):
            bits=bytearray(maskrow)
            for x in range(s):
                if im.getpixel((x,y))[3]==0: bits[x//8]|=0x80>>(x%8)
            andmask+=bytes(bits)
        hdr=struct.pack('<IiiHHIIiiII',40,s,s*2,1,32,0,len(xor)+len(andmask),0,0,0,0)
        data=hdr+xor+andmask
    frames.append((s,data))
out=struct.pack('<HHH',0,1,len(frames))
off=6+16*len(frames)
body=b''
for s,data in frames:
    out+=struct.pack('<BBBBHHII',0 if s==256 else s,0 if s==256 else s,0,0,1,32,len(data),off+len(body))
    body+=data
open(sys.argv[1],'wb').write(out+body)
print(len(out+body))
