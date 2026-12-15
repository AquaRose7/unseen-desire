#!/usr/bin/env python3
"""Log the OK-focus flag of whichever Settings sub-screen is open, on every change (RE_FINDINGS §17).
Every list screen's draw code tests (*(uint*)(obj+0x1C) & 0x10), but obj differs per screen:
  Display  obj = *(work+0x80)     Graphics obj = *(work+0x88)
  Sound    obj = *(work+0xC0)     System   obj = *(*(work+0x88)+0x48)  (= CMP_CONFIG_PROC work)
KeyConfig: unknown -> logs every small-int change in P+0x9400..0x9A00.   python ok_watch.py [seconds]"""
import slot_info as s, struct, sys, time
secs=float(sys.argv[1]) if len(sys.argv)>1 else 300
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
PATHS={"ConfigDisplayMenu":[0x80],"ConfigGraphicsMenu":[0x88],"ConfigSoundMenu":[0xC0],"ConfigExMenu":[0x88,0x48]}
log=open("ok_watch.txt","w"); last={}; t0=time.time(); kprev=None
def q(a):
    r=s.rd(h,a,8); return struct.unpack('<Q',r)[0] if r else 0
while time.time()-t0<secs:
    for t,path in PATHS.items():
        w=s.find_work(h,t)
        if not w:
            if last.get(t) is not None: log.write(f"{time.time()-t0:6.1f}s {t}: closed\n"); log.flush(); last[t]=None
            continue
        o=w
        for hop in path:
            o=q(o+hop)
            if not (0x10000<o<0x7FFFFFFFFFFF): o=0; break
        r=s.rd(h,o+0x1c,4) if o else None
        st=hex(struct.unpack('<I',r)[0]&0xFF) if r else None
        if st!=last.get(t):
            log.write(f"{time.time()-t0:6.1f}s {t}: flags={st}\n"); log.flush(); last[t]=st
    w=s.find_work(h,"ConfigKeyConfigMenu")
    if w:
        b=s.rd(h,w+0x9400,0x600)
        if b and kprev is not None and len(kprev)==len(b):
            for o in range(0,0x600,2):
                a=struct.unpack_from('<H',kprev,o)[0]; c=struct.unpack_from('<H',b,o)[0]
                if a!=c and a<0x100 and c<0x100: log.write(f"{time.time()-t0:6.1f}s KeyConfig +{0x9400+o:#x}: {a:#x} -> {c:#x}\n"); log.flush()
        kprev=b
    else:
        if kprev is not None: log.write(f"{time.time()-t0:6.1f}s KeyConfig: closed\n"); log.flush()
        kprev=None
    time.sleep(0.03)
log.write("end\n")
