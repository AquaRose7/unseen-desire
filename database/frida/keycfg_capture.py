#!/usr/bin/env python3
"""Key Configuration: screenshot whenever (device, category, scroll) changes, log the OK byte (+0x82) and,
for every visible state, the row list with keyboard code / mouse button / GAMEPAD MASK
(*(ushort*)(P+0x3288+0x18+action*2)).   python keycfg_capture.py [seconds] -> keycfg_capture.txt"""
import slot_info as s, struct, subprocess, sys, time
secs=float(sys.argv[1]) if len(sys.argv)>1 else 300
h=s.k32.OpenProcess(0x0410,False,s.pid_of())
q=lambda a: struct.unpack('<Q',s.rd(h,a,8))[0]
tp=q(0x1428C41F8); off=struct.unpack('<I',s.rd(h,tp+0x10,4))[0]
name=lambda i: s.rd(h,tp+off+0x10+i*0x40,0x40).split(b'\0')[0].decode()
log=open("keycfg_capture.txt","w",encoding="utf-8"); t0=time.time(); last=None; lastok=None; n=0
while time.time()-t0<secs:
    P=s.find_work(h,"ConfigKeyConfigMenu")
    if not P: time.sleep(0.1); continue
    b=s.rd(h,P+0x9870,0x100); hd=s.rd(h,P+0x78,0x10)
    if not b or not hd: continue
    dev=struct.unpack('<h',s.rd(h,P+0x96E8,2))[0]; cat=struct.unpack('<h',s.rd(h,P+0x97B0,2))[0]
    scroll=struct.unpack('<h',s.rd(h,P+0x9940,2))[0]
    ok=(hd[0x0A], struct.unpack_from('<H',hd,2)[0])          # +0x82 byte, +0x7A word
    if ok!=lastok:
        log.write(f"{time.time()-t0:6.1f}s OK-ish: +0x82={ok[0]:#x} +0x7A={ok[1]:#x}\n"); log.flush(); lastok=ok
    st=(dev,cat,scroll)
    if st!=last:
        last=st; n+=1; time.sleep(0.6)
        shot=subprocess.run([sys.executable,"screenshot.py",f"kc_d{dev}c{cat}s{scroll}"],capture_output=True,text=True).stdout.strip().splitlines()
        log.write(f"{time.time()-t0:6.1f}s device={dev} category={cat} scroll={scroll} shot={shot[-1].split(chr(92))[-1] if shot else '?'}\n")
        lst=q(P+0x9958); cnt=q(P+0x9960)
        for i in range(min(cnt,60)):
            e=s.rd(h,lst+i*0x10,0x10); act,_,ni=struct.unpack_from('<iiI',e,0)
            mask=struct.unpack('<H',s.rd(h,P+0x3288+0x18+act*2,2))[0]
            log.write(f"        row {i:2} action={act:3} {name(ni):38} flags={e[0xC:0x10].hex()} padmask={mask:#06x}\n")
        log.flush()
    time.sleep(0.04)
log.write("end\n")
