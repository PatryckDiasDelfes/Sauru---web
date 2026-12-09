import shutil
import struct
import sys
import zipfile
from pathlib import Path
last = Path(sys.argv[1])
parts = [*sorted(last.parent.glob(last.stem + '.z[0-9][0-9]')), last]
output = Path(sys.argv[2])
offsets=[0]
for p in parts: offsets.append(offsets[-1]+p.stat().st_size)
with parts[-1].open('rb') as f:
 end=zipfile._EndRecData(f)
 _,disk,central_disk,_,count,size,start,_,comment,_=end
 assert disk==len(parts)-1 and central_disk==disk
 f.seek(start)
 central=bytearray(f.read(size))
pos=0
for i in range(count):
 assert central[pos:pos+4]==b'PK\x01\x02'
 name,extra,note,volume=struct.unpack_from('<4H',central,pos+28)
 local=struct.unpack_from('<I',central,pos+42)[0]
 struct.pack_into('<H',central,pos+34,0)
 struct.pack_into('<I',central,pos+42,offsets[volume]+local)
 pos+=46+name+extra+note
assert pos==size
with output.open('wb') as out:
 for volume,p in enumerate(parts):
  with p.open('rb') as f:
   if volume==disk:out.write(f.read(start))
   else:shutil.copyfileobj(f,out)
 out.write(central)
 out.write(struct.pack('<4s4H2IH',b'PK\x05\x06',0,0,count,count,size,offsets[disk]+start,len(comment)))
 out.write(comment)
with zipfile.ZipFile(output) as z:
 assert z.testzip() is None
 print('CRC OK',len(z.infolist()))
