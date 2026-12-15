#!/usr/bin/env python3
"""Screenshot the game whenever any of N ints in a task's work struct changes.
   python field_capture.py <task> <offset> <count> [seconds]   -> field_capture_<task>.txt"""
import slot_info as s, struct, subprocess, sys, time
task=sys.argv[1]; off=int(sys.argv[2],0); cnt=int(sys.argv[3]); secs=float(sys.argv[4]) if len(sys.argv)>4 else 150
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
log=open(f"field_capture_{task}.txt","w")
def cur():
    w=s.find_work(h,task); r=s.rd(h,w+off,cnt*4) if w else None
    return struct.unpack(f'<{cnt}i',r) if r else None
last=cur(); t0=time.time(); n=0
log.write(f"start {last}\n"); log.flush()
while time.time()-t0<secs:
    v=cur()
    if v is not None and v!=last:
        last=v; n+=1; time.sleep(0.7)
        out=subprocess.run([sys.executable,"screenshot.py",f"{task[:10]}_n{n}"],capture_output=True,text=True).stdout.strip().splitlines()
        log.write(f"{time.time()-t0:6.1f}s {v} shot={out[-1].split(chr(92))[-1] if out else '?'}\n"); log.flush()
    time.sleep(0.05)
log.write("end\n")
