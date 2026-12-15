# rc.py "<tokens>" [settle] [repeat] — one /do call on the P5R host (port 8766), prints what was said.
# Names: cat+ / cat- (= / -), next / prev (] / [), where (comma), tp (Shift+Backspace), ok (Enter), sp (Space), back (C),
# up/down/left/right (arrows), w/a/s/d taps; anything else passes through as a host token.
import json, sys, urllib.parse, urllib.request

NAMES = {"cat+": "vk:BB", "cat-": "vk:BD", "next": "vk:DD", "prev": "vk:DB", "where": "vk:BC", "tp": "vkdown:10 vk:08 vkup:10",
         "ok": "dik:1C", "sp": "dik:39", "back": "dik:2E", "up": "dik:C8", "down": "dik:D0", "left": "dik:CB", "right": "dik:CD",
         "esc": "dik:01", "tab": "dik:0F", "q": "dik:10", "e": "dik:12", "r": "dik:13", "t": "dik:14", "f": "dik:21",
         "wkey": "dik:11", "akey": "dik:1E", "skey": "dik:1F", "dkey": "dik:20", "x": "dik:2D", "z": "dik:2C"}
toks = " ".join(NAMES.get(t, t) for t in sys.argv[1].split())
settle = int(sys.argv[2]) if len(sys.argv) > 2 else 800
rep = int(sys.argv[3]) if len(sys.argv) > 3 else 1
for _ in range(rep):
    d = json.loads(urllib.request.urlopen("http://127.0.0.1:8766/do?t=%s&settle=%d" % (urllib.parse.quote(toks), settle),
                                          timeout=120).read().decode("utf-8"))
    print(" | ".join(d["said"]) if d["said"] else "-")
