#!/usr/bin/env python3
"""Decode the Key Configuration screen from the ConfigKeyConfigMenu work struct (RE_FINDINGS §15)."""
import slot_info as s, struct, sys
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
P=s.find_work(h,"ConfigKeyConfigMenu")
if not P: sys.exit("ConfigKeyConfigMenu not open")
rd=lambda o,f: struct.unpack(f,s.rd(h,P+o,struct.calcsize(f)))[0]
q=lambda a: struct.unpack('<Q',s.rd(h,a,8))[0]
tp=q(0x1428C41F8); off=struct.unpack('<I',s.rd(h,tp+0x10,4))[0]
name=lambda i: s.rd(h,tp+off+0x10+i*0x40,0x40).split(b'\0')[0].decode()
dev=rd(0x96E8,'<h'); cat=rd(0x97B0,'<h'); cur=rd(0x9878,'<h'); scroll=rd(0x9940,'<h'); cnt=rd(0x9960,'<Q')
print(f"device={dev} category={cat} rowWindow={cur} scroll={scroll} -> row {cur+scroll} of {cnt}")
print("widget words: dev",struct.unpack('<4h',s.rd(h,P+0x96E8,8)),"cat",struct.unpack('<4h',s.rd(h,P+0x97B0,8)),"row",struct.unpack('<4h',s.rd(h,P+0x9878,8)))
lst=q(P+0x9958)
for i in range(cnt):
    e=s.rd(h,lst+i*0x10,0x10); act,_,ni=struct.unpack_from('<iiI',e,0)
    kp=q(P+0x33a0+act*0x40); key=struct.unpack('<I',s.rd(h,kp,4))[0] if 0x10000<kp<0x7FFFFFFFFFFF else -1
    mouse=rd(0x53a0+act*2,'<h')
    mark='>' if i==cur+scroll else ' '
    print(f" {mark} row {i:2} action={act:3} {name(ni)!r:40} flags={e[0xC:0x10].hex()} key={key:#x} mouse={mouse}")
