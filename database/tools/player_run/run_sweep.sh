#!/bin/bash
# Close the running test game, load a slot (retrying the known launch hang), hold Shadows off, run a command. Usage: run_sweep.sh <slot> <out file> <fields...>
SP="$(cd "$(dirname "$0")" && pwd)"
REPO="/c/Program Files (x86)/Steam/steamapps/common/P5R/Persona 5 Royal Access"
slot=$1; outfile=$2; shift 2
if curl -s -m 3 http://127.0.0.1:8765/stats > /dev/null; then
  curl -s -m 20 "http://127.0.0.1:8765/close" > /dev/null
  sleep 6
fi
cd "$REPO" && python database/tools/front_back.py > /dev/null 2>&1
ok=0
for try in 1 2 3 4; do
  python -u "D:\Downloads\game-remote-server\remote_host.py" --exe P5R.exe --auto --parts query,wndproc,keyboard,keys,tolk,trace > "$SP/host_sweep.log" 2>&1 &
  sleep 3
  timeout 280 python "D:\Downloads\game-remote-server\games\p5r\launch.py" "$slot" keys > "$SP/launch.log" 2>&1
  if curl -s -m 8 "http://127.0.0.1:8765/do?t=vk:BC&settle=900" | grep -q "said"; then
    w=$(curl -s -m 8 "http://127.0.0.1:8765/do?t=vk:BC&settle=900" | tr -d '\n' | cut -c1-90)
    echo "launched (try $try): $w"
    ok=1; break
  fi
  echo "launch hung (try $try)"
  pid=$(tasklist //FI "IMAGENAME eq P5R.exe" //FO CSV | tail -1 | cut -d'"' -f4)
  [ -n "$pid" ] && python database/tools/kill_guarded.py "$pid" > /dev/null 2>&1
  python database/tools/front_back.py > /dev/null 2>&1
  sleep 5
done
[ $ok = 1 ] || { echo "no game"; exit 1; }
( cd "$REPO/database/frida" && python -I -u shadows_off.py 30000 > "$SP/shadows_off.txt" 2>&1 & )
cd "$SP"
if [ "$1" = "--bot" ]; then
  python -I -X utf8 -u dungeon_bot.py "$(cygpath -w "$SP/$outfile")" "$2" 2>&1 | cut -c1-200 > "$SP/${outfile%.txt}.console"
else
  python -I -X utf8 -u palace_sweep.py "$(cygpath -w "$SP/$outfile")" "$@" 2>&1 | cut -c1-170 > "$SP/${outfile%.txt}.console"
  echo "sweep finished: $(grep -c . "$SP/$outfile") lines"
  grep -E "totals" "$SP/$outfile" | cut -c1-120
fi
