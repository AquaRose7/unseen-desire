"""perfprobe.py LABEL SECONDS [OUT_DIR] — how heavy the game (and the mod in it) is: samples the running P5R.exe for SECONDS
and writes perf_LABEL.json into OUT_DIR (default: the current folder — keep it out of the repo: the scratchpad). Measures
the process CPU, the CPU of every thread grouped by the MODULE the thread started in (NtQueryInformationThread 9 = its start
address: the .NET runtime's threads — the mod, Reloaded, the other .NET mods, the GC — start in coreclr.dll, the game's in
P5R.exe, the graphics driver's in nvwgf2umx.dll), memory, threads, handles, and the frame rate from the background control
host's input-read counters (stats.dinputCalls per second; the host must serve http://127.0.0.1:8765).
CPU is in % of ONE core (100 % = one thread busy). The recipe and the 2026-10-26 numbers: database\\TOOLS.md "Measuring how
heavy the mod is" and database\\plans\\2026-10-26-full-review.md."""
import ctypes, ctypes.wintypes as w, json, os, sys, time, urllib.request
import psutil

if len(sys.argv) < 3:
    raise SystemExit(__doc__)
label, seconds = sys.argv[1], float(sys.argv[2])
out_dir = sys.argv[3] if len(sys.argv) > 3 else os.getcwd()
k32 = ctypes.WinDLL('kernel32', use_last_error=True)
ntdll = ctypes.WinDLL('ntdll')
psapi = ctypes.WinDLL('psapi')
k32.OpenThread.restype = w.HANDLE
k32.OpenProcess.restype = w.HANDLE

proc = next((p for p in psutil.process_iter(['name']) if (p.info['name'] or '').lower() == 'p5r.exe'), None)
if proc is None:
    raise SystemExit('P5R.exe is not running')
hp = k32.OpenProcess(0x0410, False, proc.pid)


class MODINFO(ctypes.Structure):
    _fields_ = [('base', ctypes.c_void_p), ('size', w.DWORD), ('entry', ctypes.c_void_p)]


def modules():
    arr = (ctypes.c_void_p * 2048)(); need = w.DWORD()
    psapi.EnumProcessModulesEx(hp, arr, ctypes.sizeof(arr), ctypes.byref(need), 3)
    out = []
    for i in range(need.value // ctypes.sizeof(ctypes.c_void_p)):
        if not arr[i]: continue
        mi = MODINFO(); name = ctypes.create_unicode_buffer(260)
        psapi.GetModuleInformation(hp, ctypes.c_void_p(arr[i]), ctypes.byref(mi), ctypes.sizeof(mi))
        psapi.GetModuleBaseNameW(hp, ctypes.c_void_p(arr[i]), name, 260)
        out.append((mi.base or 0, (mi.base or 0) + mi.size, name.value))
    return out


mods = modules()


def module_of(addr):
    for lo, hi, n in mods:
        if lo <= addr < hi: return n
    return '?'


starts = {}


def start_module(tid):
    if tid in starts: return starts[tid]
    h = k32.OpenThread(0x0040 | 0x1000, False, tid)   # QUERY_INFORMATION | QUERY_LIMITED
    m = '?'
    if h:
        addr = ctypes.c_void_p()
        if ntdll.NtQueryInformationThread(h, 9, ctypes.byref(addr), ctypes.sizeof(addr), None) == 0 and addr.value:
            m = module_of(addr.value)
        k32.CloseHandle(h)
    starts[tid] = m
    return m


def stats():
    try: return json.loads(urllib.request.urlopen('http://127.0.0.1:8765/stats', timeout=5).read())
    except Exception as e: return {'error': str(e)}


def counters(s):
    out = {}
    def walk(o, pre=''):
        if isinstance(o, dict):
            for k, v in o.items(): walk(v, pre + k + '.')
        elif isinstance(o, (int, float)) and not isinstance(o, bool): out[pre[:-1]] = o
    walk(s)
    return out


def snap():
    t = {}
    for th in proc.threads():
        start_module(th.id)
        t[th.id] = th.user_time + th.system_time
    return t


s0, c0, t0, w0 = counters(stats()), proc.cpu_times(), snap(), time.perf_counter()
time.sleep(seconds)
s1, c1, t1, w1 = counters(stats()), proc.cpu_times(), snap(), time.perf_counter()
wall = w1 - w0
cpu = (c1.user + c1.system) - (c0.user + c0.system)
mem = proc.memory_full_info()
by_mod, thread_cpu = {}, []
for tid, v in t1.items():
    d = v - t0.get(tid, 0.0)
    m = starts.get(tid, '?')
    by_mod.setdefault(m, [0.0, 0]); by_mod[m][0] += d; by_mod[m][1] += 1
    thread_cpu.append((round(100 * d / wall, 2), m, tid))
rates = {k: round((s1[k] - s0[k]) / wall, 1) for k in s1 if k in s0 and s1[k] != s0[k]}
res = {
    'label': label, 'seconds': round(wall, 1), 'cores': psutil.cpu_count(),
    'process_cpu_pct_of_one_core': round(100 * cpu / wall, 1),
    'process_cpu_pct_of_machine': round(100 * cpu / wall / psutil.cpu_count(), 2),
    'threads': proc.num_threads(), 'handles': proc.num_handles(),
    'working_set_mb': round(mem.rss / 2**20, 1), 'private_mb': round(mem.private / 2**20, 1),
    'cpu_by_start_module_pct_of_one_core': {m: [round(100 * v[0] / wall, 2), v[1]] for m, v in sorted(by_mod.items(), key=lambda x: -x[1][0])},
    'host_rates_per_s': rates,
    'top_threads': sorted(thread_cpu, reverse=True)[:20],
}
out = os.path.join(out_dir, 'perf_%s.json' % label)
json.dump(res, open(out, 'w'), indent=1)
for k in ('label', 'seconds', 'process_cpu_pct_of_one_core', 'process_cpu_pct_of_machine', 'threads', 'handles', 'working_set_mb', 'private_mb'):
    print(k, res[k])
print('fps proxy (keyboard reads / s):', rates.get('stats.dinputCalls'), ' GetAsyncKeyState / s:', rates.get('stats.gaksCalls'),
      ' GetForegroundWindow other / s:', rates.get('stats.GetForegroundWindow.other'))
print('CPU by thread start module (% of one core, threads):')
for m, (p, n) in res['cpu_by_start_module_pct_of_one_core'].items(): print('  %7.2f  %3d  %s' % (p, n, m))
print('top threads:', res['top_threads'][:10])
print('written:', out)
