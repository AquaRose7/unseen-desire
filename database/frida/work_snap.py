#!/usr/bin/env python3
"""Dump a named task's work struct to a file, or diff two such dumps.

Far cheaper than a full 4.4 GB cursor_hunt snapshot when you already KNOW the object:
`work_snap.py TASK out.bin [span]` then `work_snap.py diff a.bin b.bin` shows every u32
that changed. Used to find "which menu level am I on" by diffing list vs sub-screen.
"""
import ctypes, struct, subprocess, sys

HEADS=[(0x142530FB0,0x80),(0x142530FA0,0x70)]
k32=ctypes.windll.kernel32; k32.OpenProcess.restype=ctypes.c_void_p
k32.ReadProcessMemory.argtypes=[ctypes.c_void_p,ctypes.c_void_p,ctypes.c_char_p,ctypes.c_size_t,ctypes.POINTER(ctypes.c_size_t)]

def rpm(h,a,n):
    b=ctypes.create_string_buffer(n); g=ctypes.c_size_t()
    return b.raw if k32.ReadProcessMemory(h,ctypes.c_void_p(a),b,n,ctypes.byref(g)) else None

def cstr(r):
    o=[]
    for b in r:
        if 0x20<=b<0x7F: o.append(chr(b))
        else: break
    return "".join(o)

def find(h,want):
    for head,nx in HEADS:
        r=rpm(h,head,8); node=struct.unpack("<Q",r)[0] if r else 0
        seen=set()
        while node and node not in seen and len(seen)<400:
            seen.add(node)
            blob=rpm(h,node,0x90)
            if not blob: break
            np=struct.unpack_from("<Q",blob,0x18)[0]
            if 0x10000<np<0x7FFFFFFFFFFF:
                nb=rpm(h,np,0x40)
                if nb and cstr(nb)==want:
                    return struct.unpack_from("<Q",blob,0x48)[0]
            node=struct.unpack_from("<Q",blob,nx)[0]
    return 0

if sys.argv[1]=="diff":
    a=open(sys.argv[2],"rb").read(); b=open(sys.argv[3],"rb").read()
    n=min(len(a),len(b)); hits=0
    for o in range(0,n-4,4):
        x=struct.unpack_from("<I",a,o)[0]; y=struct.unpack_from("<I",b,o)[0]
        if x!=y:
            hits+=1
            print("  +0x%04X : %-12s -> %s" % (o, -1 if x==0xFFFFFFFF else x, -1 if y==0xFFFFFFFF else y))
    print("%d changed u32 field(s)" % hits)
    sys.exit()

task, out = sys.argv[1], sys.argv[2]
span = int(sys.argv[3],0) if len(sys.argv)>3 else 0xC00
pid=int(subprocess.check_output(["tasklist","/FI","IMAGENAME eq P5R.exe","/FO","CSV"]).splitlines()[1].split(b'","')[1].strip(b'"'))
h=k32.OpenProcess(0x410,False,pid)
w=find(h,task)
if not w: sys.exit("task %s not found / no work" % task)
data=rpm(h,w,span)
open(out,"wb").write(data)
print("%s work=0x%X -> %s (0x%X bytes)" % (task,w,out,span))
