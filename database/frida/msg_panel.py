#!/usr/bin/env python3
"""Decode every live MSG_PNL_PROC (system message panel) the way the game does (RE_FINDINGS §16)."""
import slot_info as s, struct
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
def rd(a,n): return s.rd(h,a,n)
def q(a):
    r=rd(a,8); return struct.unpack('<Q',r)[0] if r else 0
def panels():
    out=[]
    for head,nxt in s.HEADS:
        node=q(head); seen=set()
        while node and node not in seen and len(seen)<400:
            seen.add(node); b=rd(node,0x90)
            if not b: break
            np_=struct.unpack_from('<Q',b,0x18)[0]
            nb=rd(np_,0x40) if 0x10000<np_<0x7FFFFFFFFFFF else None
            if nb and nb.split(b'\0')[0]==b'MSG_PNL_PROC': out.append((node,struct.unpack_from('<Q',b,0x48)[0]))
            node=struct.unpack_from('<Q',b,nxt)[0]
    return out
def text_at(a):
    b=rd(a,0x300) or b''; out=[]; i=0
    while i<len(b):
        c=b[i]
        if c==0: break
        if c>=0xF0 and (c&0xF0)==0xF0:            # control token: length = 2*(c & 0x0F)
            i+=2*(c&0x0F) if (c&0x0F) else 1; continue
        if c==0x0A: out.append(' '); i+=1; continue
        if c>=0x80: i+=2; continue                # 2-byte glyph, skipped
        out.append(chr(c)); i+=1
    return ''.join(out).strip()
for node,w in panels():
    b=rd(w,0x10)
    if not b: print(hex(node),"work unreadable"); continue
    flags=struct.unpack_from('<H',b,0)[0]; typ=b[2]; state=b[3]; cur,prev,deflt=struct.unpack_from('<3h',b,4); slot=struct.unpack_from('<b',b,0xA)[0]; msg=struct.unpack_from('<h',b,0xC)[0]
    line=f"panel node={node:#x} work={w:#x} flags={flags:#x} type={typ} state={state} cursor={cur} default={deflt} slot={slot} msg={msg}"
    if state in (1,2) and 0<=slot<0x40:
        ctx=q(0x142952E78+slot*0x40); bmd=q(ctx+8) if ctx else 0
        cnt=struct.unpack('<I',rd(bmd+0x18,4))[0] if bmd else 0
        line+=f" ctx={ctx:#x} bmd={bmd:#x} count={cnt}"
        if 0<=msg<cnt:
            entry=bmd+(msg+4)*8; kind,off=struct.unpack('<II',rd(entry,8))
            rec=entry+off+4
            name=rd(rec,0x18).split(b'\0')[0].decode('ascii','replace')
            line+=f"\n    kind={kind} name={name!r}"
            for label,pc_off,pg_off in (("dialogue-layout",0x18,0x1c),("selection-layout",0x1a,0x20)):
                pc=struct.unpack('<h',rd(rec+pc_off,2))[0]
                if 0<pc<16:
                    pages=[]
                    for i in range(pc):
                        sl=rec+pg_off+i*4; rel=struct.unpack('<I',rd(sl,4))[0]
                        pages.append(text_at(sl+rel) if rel else '')
                    line+=f"\n    {label}: pages={pc} {pages}"
    print(line)
