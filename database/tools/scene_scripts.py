#!/usr/bin/env python3
"""WHAT A SCENE READS before it is recorded (2026-10-24, preparing the holidays): for each scene, its own script
(EN\\EVENT_DATA\\SCRIPT\\Ennn\\Ennn_nnn.BF: the flags, counts and Confidant ranks it checks — a girlfriend's bit, the
Valentine count) and its dialogue (EN\\EVENT_DATA\\MESSAGE\\...\\Ennn_nnn.BMD: how many lines, its first two, every
choice with its options). Decompiled once with BfDecompiler / BmdDecompiler, cached in %TEMP%\\p5r_scene_scripts.
A scene that checks nothing plays the same from F8; one that does needs its flags set first (scene_capture.py
"754_10=count 352 10"). Who and what the flags are: RE_FINDINGS §94c.
Usage: python scene_scripts.py E754 E749_101 …   (prefixes)   [--all]  (every check, not the first 240 characters)"""
import os, re, subprocess, sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
BF_TOOL = os.path.join(HERE, "BfDecompiler", "bin", "Release", "net9.0", "BfDecompiler.exe")
BMD_TOOL = os.path.join(HERE, "BmdDecompiler", "bin", "Release", "net9.0", "BmdDecompiler.exe")
GAME = r"D:\P5R_Extracted\EN\EVENT_DATA"
CACHE = os.path.join(os.environ.get("TEMP", "."), "p5r_scene_scripts")
CHECK = re.compile(r"\b(BIT_CHK|BIT_ON|GET_COUNT|SET_COUNT|CMM_GET_LV|EVT_GET_LOCAL_DATA|SEL|CALL_EVENT|CALL_CHAT_DIRECT|CALL_FIELD)"
                   r"\(([^()]*(?:\([^()]*\))?[^()]*)\)")


def decompiled(kind, scene):
    """The scene's decompiled script (kind "SCRIPT") or messages ("MESSAGE"); "" when the game has none."""
    folder = os.path.join(GAME, kind, scene[:2] + "00")
    src = os.path.join(folder, scene + (".BF" if kind == "SCRIPT" else ".BMD"))
    # not "<scene>.msg": BfDecompiler writes the script's own small message file under that name beside its .flow
    out = os.path.join(CACHE, scene + (".flow" if kind == "SCRIPT" else ".bmd.txt"))
    if not os.path.exists(src): return ""
    if not os.path.exists(out):
        os.makedirs(CACHE, exist_ok=True)
        subprocess.run([BF_TOOL if kind == "SCRIPT" else BMD_TOOL, src, out], capture_output=True)
    return open(out, encoding="utf-8", errors="replace").read() if os.path.exists(out) else ""


def text_of(block):
    lines = [l.strip() for l in block.splitlines()]
    return " ".join(l for l in lines if l and l != "<new line>" and not re.match(r"(func_|page \d|option \d)", l))


def messages(msg):
    parts = re.split(r"^\[(Message|Selection) (\w+)\]\s*$", msg, flags=re.M)
    said, choices = [], []
    for i in range(1, len(parts), 3):
        kind, name, body = parts[i:i + 3]
        if kind == "Message": said.append((name, text_of(body)))
        else: choices.append((name, [text_of(o) for o in re.split(r"^\s*option \d+:\s*$", body, flags=re.M)[1:]]))
    return said, choices


def main():
    prefixes = [a.upper() for a in sys.argv[1:] if not a.startswith("--")]
    full = "--all" in sys.argv
    scenes = set()
    for kind, ext in (("SCRIPT", ".BF"), ("MESSAGE", ".BMD")):
        for p in prefixes:
            folder = os.path.join(GAME, kind, p[:2] + "00")
            if os.path.isdir(folder):
                scenes |= {f[:-len(ext)] for f in os.listdir(folder) if f.upper().endswith(ext) and f.upper().startswith(p)}
    for scene in sorted(scenes):
        flow, msg = decompiled("SCRIPT", scene), decompiled("MESSAGE", scene)
        said, choices = messages(msg) if msg else ([], [])
        print(f"## {scene}  {len(said)} lines, {len(choices)} choices" + ("" if flow else ", no script") + ("" if msg else ", no messages"))
        for name, text in said[:2]: print(f"   {name}: {text[:110]}")
        for name, options in choices: print(f"   {name}: " + " / ".join(o[:40] for o in options))
        checks = Counter(m.group(1) + "(" + m.group(2) + ")" for m in CHECK.finditer(flow))
        if checks:
            line = "; ".join(k + (f" x{v}" if v > 1 else "") for k, v in sorted(checks.items()))
            print("   checks: " + (line if full else line[:240]))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
