r"""A TEST-ONLY battle event script that plays EVERY cutscene of a battle in turn at its start (plan 2026-11-29-battle-moments.md).

The battle cutscene builtins read the CALLING script's battle context (ctx + 0x260; RE §146): called from p5rpc.lib's own script they
crashed the game (LOAD, P5R.exe + 0xB32DF8). So they are called where the game calls them: in the battle's own event script. This
tool takes the decompiled EN\BATTLE\EVENT\SCRIPT\<enc>.BF, replaces only BTL_<enc>_BTLSTART with a loop over the battle's cutscenes
(battle_moments.py's JSON: each distinct LOAD / PLAY as its script calls it) - a line "Test: Cutscene <enc> <n>." before each, so the
capture knows which is on screen - compiles it (BfCompiler) and puts it in the DEPLOYED mod's GameFiles for ONE test launch:

  python -X utf8 battle_test_script.py on <decompiled scripts dir> <moments json> [WAIT_FRAMES]
  python -X utf8 battle_test_script.py ai <decompiled ENEMY dir> <unit 4 digits> ACTION ...
        a boss's AI script whose turns do the ACTIONS in order (then the last one again): 449 or 449:rnd = AI_ACT_SKILL(449) on a
        random target (a buff: one of the boss's own side), 449:mine = on himself, 449:x = on anyone but Joker (an attack only: a
        buff aimed so ended the game, 2026-11-30), 449:240 = on unit 240, W187 = AI_ACT_WAIT3(187) (a special
        action: its own BATTLE\SKILL\0187.BED), wait = a pass.
        Every skill animation of a boss in one fight (Haru, 2026-11-29: "short lines for boss skills ... a way so we can get them").
  python -X utf8 battle_test_script.py off          (removes every test script; ALWAYS after the test - a real fight would play it)
  python -X utf8 battle_test_script.py status

⚠ Never committed into p5r.accessibility\GameFiles (it would ship): it lives only in the deployed folder, between `on` and `off`."""
import json, os, re, shutil, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
COMPILER = os.path.join(REPO, r"database\tools\BfCompiler\bin\Release\net9.0\BfCompiler.exe")
# the build copies GameFiles\** to the mod ROOT (csproj Link %(RecursiveDir)): the loader reads <mod>\P5REssentials\CPK\...
CPK = r"D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\P5REssentials\CPK"
DEPLOYED = CPK + r"\EN.CPK\BATTLE\EVENT\SCRIPT"
DEPLOYED_AI = CPK + r"\BASE.CPK\BATTLE\SCRIPT\ENEMY"     # BASE.CPK also holds the mod's own FIELD\FTD: only BATTLE goes
BUILD = os.path.join(os.environ["TEMP"], "battle_test_script")


def replace_body(flow, head, body):
    """flow with the procedure `head`'s body (its "{" to the matching "}") replaced by the lines `body`."""
    i = flow.index(head)
    j = flow.index("{", i)
    depth, k = 0, j
    while True:
        if flow[k] == "{":
            depth += 1
        elif flow[k] == "}":
            depth -= 1
            if depth == 0:
                break
        k += 1
    return flow[:j] + "{\n" + "\n".join(body) + "\n}" + flow[k + 1:]


def compile_flow(name, flow, msg=None):
    os.makedirs(BUILD, exist_ok=True)
    stem = os.path.join(BUILD, name)
    open(stem + ".flow", "w", encoding="utf-8").write(flow)
    if msg is not None:
        open(stem + ".msg", "w", encoding="utf-8").write(msg)
    if os.path.exists(stem + ".BF"):
        os.remove(stem + ".BF")
    r = subprocess.run([COMPILER, stem + ".flow", stem + ".BF"], capture_output=True, text=True)
    if r.returncode != 0 or not os.path.exists(stem + ".BF"):
        raise SystemExit("compile failed:\n" + r.stdout[-2000:] + r.stderr[-2000:])
    return stem + ".BF"


def build_ai_patch(src_dir, unit, lines):
    """The boss's OWN AI script with LINES put first in its main procedure (the rest as the game has it): Kaneshiro waits once his
    guards are out, `if ((AI_CHK_FRID(522) == 1) || (AI_CHK_FRID(523) == 1)) { AI_ACT_WAIT(); return; }` - his fight goes on as the
    game plays it, the party lives to his end."""
    name = f"BTL_AI{unit}"
    flow = open(os.path.join(src_dir, name + ".flow"), encoding="utf-8").read()
    head = f"void ai{unit}_main()"
    i = flow.index(head)
    j = flow.index("{", i)
    k = flow.index("\n", j)
    body = flow[j + 1:k + 1]
    # after the local declarations: the first line that is not "int varN;"
    rest = flow[k + 1:]
    decl = re.match(r"((?:\s*int var\d+;\n)*)", rest).group(1)
    flow = flow[:k + 1] + decl + "\n".join("    " + l for l in lines) + "\n" + rest[len(decl):]
    msg_path = os.path.join(src_dir, name + ".msg")
    return name, compile_flow(name, flow, open(msg_path, encoding="utf-8").read() if os.path.exists(msg_path) else None)


def build_ai(src_dir, unit, actions):
    """The boss's AI script with its main procedure replaced: turn n does actions[n] (the last one from then on). The step count is
    local param 27 (no battle or AI script uses it; 9 was Azathoth's event script's, and that test ended the game, 2026-11-30)."""
    name = f"BTL_AI{unit}"
    flow = open(os.path.join(src_dir, name + ".flow"), encoding="utf-8").read()
    body = ["    int step;", f"    ai{unit}_EXTRA();" if f"void ai{unit}_EXTRA()" in flow else "",
            "    step = AI_GET_LOCAL_PARAM(27);", "    AI_SET_LOCAL_PARAM(27, (step + 1));"]
    for n, a in enumerate(actions):
        cond = f"    if (step == {n})" if n < len(actions) - 1 else f"    if (step >= {n})"
        if a == "wait":
            act = ["AI_ACT_WAIT();"]
        elif a.startswith("W"):
            act = [f"AI_ACT_WAIT3({int(a[1:])});"]
        else:
            skill, _, tar = a.partition(":")
            # mine = himself; x = anyone but Joker (the game's own AI_TAR_NOTID(1), as its Mudo / Hama turns); N = unit N
            target = {"mine": "AI_TAR_MINE();", "x": "AI_TAR_NOTID(1);"}.get(tar) or \
                (f"AI_TAR_ID({int(tar)});" if tar.isdigit() else "AI_TAR_RND();")
            act = [f"AI_ACT_SKILL({int(skill)});", target]
        body += [cond, "    {"] + ["        " + x for x in act] + ["        return;", "    }"]
    body += ["    AI_ACT_WAIT();", "    return;"]
    flow = replace_body(flow, f"void ai{unit}_main()", [b for b in body if b])
    msg_path = os.path.join(src_dir, name + ".msg")
    return name, compile_flow(name, flow, open(msg_path, encoding="utf-8").read() if os.path.exists(msg_path) else None)


def build(src_dir, moments_path, wait_frames=420):
    d = json.load(open(moments_path, encoding="utf-8"))
    enc = d["encounter"]
    flow = open(os.path.join(src_dir, enc + ".flow"), encoding="utf-8").read()
    msg = open(os.path.join(src_dir, enc + ".msg"), encoding="utf-8").read()
    seen, calls, skipped = set(), [], []
    for m in d["moments"]:
        if not m["play"] or not isinstance(m["n"], int):
            continue
        key = (str(m["enc"]), m["n"], tuple(str(p) for p in m["play"]))
        if key in seen:
            continue
        seen.add(key)
        # an argument the extractor could not read (None, Akechi's 030B) is skipped like a computed one
        if any(p is None or isinstance(p, str) and (re.match(r"^var\d+$", p) or "None" in p) for p in m["play"]) \
                or m["enc"] is None or str(m["enc"]).startswith("var"):
            skipped.append((m["proc"], m["n"], m["play"]))   # an argument the script computes on the spot (whose turn it is): later
            continue
        absent = any(isinstance(p, int) and p > 100 for p in m["play"][1:])   # a fixed unit id: summoned later (Kamoshida's players)
        calls.append((absent, m["enc"], m["n"], m["play"]))
    calls.sort(key=lambda c: c[0])
    # the procedures' prefix is the script's own: BTL_0301_..., but Shido's 030F names them BTL_30F_...
    prefix = re.search(r"void (BTL_\w+?)_BTLSTART\(\)", flow).group(1)
    extra = f"    {prefix}_EXTRA();" if f"void {prefix}_EXTRA()" in flow else ""
    body = [f"    int cut;", extra, "    BTL_LETTERBOX_IN(1);"]
    body = [b for b in body if b]
    msgs = []
    for i, (_, e, n, play) in enumerate(calls, 1):
        label = f"CUTTEST_{i:03d}"
        msgs.append(f"[msg {label} [Test]]\n[s]Cutscene {e} {n}.[n][w][e]\n")
        args = ", ".join(str(p) for p in play)
        body += [f"    MSG_WND_DSP();", f"    MSG({label}, 0);", f"    MSG_WND_CLS();",
                 f"    cut = BTL_CUTSCENE_LOAD({e}, {n});", "    BTL_CUTSCENE_LOADSYNC(cut);",
                 f"    BTL_CUTSCENE_PLAY(cut, {args});", f"    WAIT({wait_frames});", "    BTL_CUTSCENE_END(cut);"]
    msgs.append("[msg CUTTEST_END [Test]]\n[s]Cutscenes done.[n][w][e]\n")
    body += ["    MSG_WND_DSP();", "    MSG(CUTTEST_END, 0);", "    MSG_WND_CLS();", "    BTL_LETTERBOX_OUT(1);", "    return;"]
    flow = replace_body(flow, f"void {prefix}_BTLSTART()", body)
    bf = compile_flow(enc, flow, msg.rstrip("\n") + "\n\n" + "\n".join(msgs))
    if skipped:
        print(f"left out {len(skipped)} with a computed argument:", sorted({(p, n) for p, n, _ in skipped})[:8])
    return enc, bf, len(calls), sum(c[0] for c in calls)


def remove(folder, stop):
    """Delete the test files in `folder`, then its parents while empty, up to (not including) the folder named `stop`."""
    gone = []
    if os.path.isdir(folder):
        for f in os.listdir(folder):
            os.remove(os.path.join(folder, f))
            gone.append(f)
        p = folder
        while os.path.basename(p) != stop and os.path.isdir(p) and not os.listdir(p):
            os.rmdir(p)
            p = os.path.dirname(p)
    return gone


def main():
    a = sys.argv[1:]
    if a[:1] == ["on"]:
        enc, bf, n, absent = build(a[1], a[2], int(a[3]) if len(a) > 3 else 420)
        os.makedirs(DEPLOYED, exist_ok=True)
        shutil.copyfile(bf, os.path.join(DEPLOYED, enc + ".BF"))
        print(f"ON: {enc}.BF with {n} cutscenes ({absent} with a later unit, last) -> {DEPLOYED}")
    elif a[:1] == ["ai"]:
        name, bf = build_ai(a[1], a[2], a[3:])
        os.makedirs(DEPLOYED_AI, exist_ok=True)
        shutil.copyfile(bf, os.path.join(DEPLOYED_AI, name + ".BF"))
        print(f"ON: {name}.BF, {len(a) - 3} actions -> {DEPLOYED_AI}")
    elif a[:1] == ["patch"]:          # patch <ENEMY dir> <unit> "<line>;;<line>..."
        name, bf = build_ai_patch(a[1], a[2], a[3].split(";;"))
        os.makedirs(DEPLOYED_AI, exist_ok=True)
        shutil.copyfile(bf, os.path.join(DEPLOYED_AI, name + ".BF"))
        print(f"ON: {name}.BF patched -> {DEPLOYED_AI}")
    elif a[:1] == ["off"]:
        gone = remove(DEPLOYED, "EN.CPK") + remove(DEPLOYED_AI, "BASE.CPK")
        print("OFF:", gone or "nothing was on")
    elif a[:1] == ["status"]:
        on = [f for d in (DEPLOYED, DEPLOYED_AI) if os.path.isdir(d) for f in os.listdir(d)]
        print("ON:", on) if on else print("off")
    else:
        raise SystemExit(__doc__)


if __name__ == "__main__":
    main()
