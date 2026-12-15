#!/usr/bin/env python3
"""Screenshot the game every time ONE System setting's value changes (enum option capture in one
round: Haru steps the row slowly, this records value -> picture).  python value_capture.py <settingId> [seconds]"""
import slot_info as s, struct, subprocess, sys, time
sid=int(sys.argv[1]); secs=float(sys.argv[2]) if len(sys.argv)>2 else 120
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
log=open(f"value_capture_{sid}.txt","w")
def cur():
    obj=s.find_work(h,"CMP_CONFIG_PROC")
    r=s.rd(h,obj+0x38C+sid*0x20,4) if obj else None
    return struct.unpack('<i',r)[0] if r else None
last=cur(); t0=time.time(); n=0
log.write(f"start value={last}\n"); log.flush()
while time.time()-t0<secs:
    v=cur()
    if v is not None and v!=last:
        last=v; n+=1; time.sleep(0.7)               # let the slide animation finish
        out=subprocess.run([sys.executable,"screenshot.py",f"id{sid}_val{v}_n{n}"],capture_output=True,text=True).stdout.strip().splitlines()
        log.write(f"{time.time()-t0:6.1f}s value={v} shot={out[-1] if out else '?'}\n"); log.flush()
    time.sleep(0.05)
log.write("end\n")
