r"""PHASE TEST: a boss fight played through ALL its phases in a few minutes, by the game's own code (Haru, 2026-11-30: "running the
battle till we check them will be really long and hard, so is there a way"). TEST-ONLY, like battle_test_script.py: the files go into the
DEPLOYED mod folder for one launch and `battle_test_script.py off` removes them; nothing is saved.

A boss's phases are its own HEALTH checks (the god of control's arms at 90 / 80 / 70 / 60 %, Sae's forms, Shido's, Madarame's copies,
Kamoshida's Plan B). Here every such check is answered by a TURN COUNT instead: the threshold list of the battle, highest first, is
1, 2, 3 ... phases; the boss's own AI counts its calls in a script global this battle never uses (AI_SET_GLOBAL) and a check passes once
the count reaches its phase x STEP. Nothing else changes: the boss's real AI sets its own flags, calls its own parts, and the battle's
event script plays its own cutscenes. The party is healed at every action's end (RECOVERY_ALL, the game's own command - its tutorial
battles and Shido's duel use it) so it outlasts the fight; it guards (battle_live.py record --keys dik:2E,dik:1C).
A check for 0 % (a unit's death) is left as it is: a death still needs real damage.

  python -X utf8 phase_test.py on <decompiled scripts root> SCRIPT_HEX CLOCK_UNIT [UNIT ...] [--step N]
      root = the scratchpad's flow_battle (EN\BATTLE\EVENT\SCRIPT and BASE\BATTLE\SCRIPT\ENEMY under it); CLOCK_UNIT = the boss whose AI
      counts; UNIT = more AIs whose health checks become phases (Shido's forms); --enc 839,769 = the encounters (their units' AIs
      keep their globals). Prints the threshold map.
  python -X utf8 battle_test_script.py off        (ALWAYS after the test)"""
import os, re, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import battle_test_script as bts   # noqa: E402
sys.path.insert(0, os.path.join(HERE, ".."))
ENCS = []

PCT = r"(0x[0-9A-Fa-f]+|\d+)"
AI_CHECKS = [r"AI_CHK_MYHP\(" + PCT + r"\)", r"AI_CHK_FRHP\(" + PCT + r"\)", r"AI_CHK_FRIDHP\([^,()]+, " + PCT + r"\)"]
EV_CHECKS = [r"AI_CHK_ENIDHP\([^,()]+, " + PCT + r"\)", r"AI_CHK_ENHP\(" + PCT + r"\)"]


def thresholds(texts, patterns):
    found = set()
    for t in texts:
        for p in patterns:
            found |= {int(m, 0) for m in re.findall(p, t)}
    return sorted((n for n in found if n > 0), reverse=True)


def free_global(texts):
    used = set()
    for t in texts:
        used |= {int(x, 0) for x in re.findall(r"AI_(?:S|G)ET_GLOBAL\(" + PCT, t)}
    return next((i for i in range(31, -1, -1) if i not in used), None)     # from the top: the low ones are the commonly used


# when every global is taken (the god of control's battle): the phase is a run of story flags no script of the game touches
# (12800 - 12820: checked against every decompiled battle and field script, 2026-11-30), set by the clock's own call count kept in a
# local param its AI does not use - harmless in a test launch that is never saved
BIT_BASE = 12800


def free_local(text):
    used = {int(x, 0) for x in re.findall(r"AI_(?:S|G)ET_LOCAL_PARAM\(" + PCT, text)}
    return next(i for i in range(31, -1, -1) if i not in used)


def rewrite(text, patterns, phase, g, step):
    def rep(m):
        n = int(m.group(m.lastindex), 0)
        if n <= 0:
            return m.group(0)
        return f"(AI_GET_GLOBAL({g}) >= {phase[n] * step})" if g is not None else f"(BIT_CHK({BIT_BASE + phase[n]}) == 1)"
    for p in patterns:
        text = re.sub(p, rep, text)
    return text


def insert_first(text, head, lines):
    i = text.index(head)
    j = text.index("{", i)
    k = text.index("\n", j)
    rest = text[k + 1:]
    decl = re.match(r"((?:\s*int var\d+;\n)*)", rest).group(1)
    return text[:k + 1] + decl + "".join("    " + l + "\n" for l in lines) + rest[len(decl):]


def main():
    a = sys.argv[1:]
    if a[:1] != ["on"]:
        raise SystemExit(__doc__)
    global ENCS
    step, ENCS, gate = 2, [], None
    # --gate COND: count only while COND holds - a form that sits in the battle from the start and WAITS (Sae's second form, 0229:
    # BIT 11360 off = AI_ACT_WAIT through her whole roulette phase) otherwise counts every wait and skips its own phases
    if "--gate" in a:
        gate = a[a.index("--gate") + 1]
        del a[a.index("--gate"):a.index("--gate") + 2]
    if "--enc" in a:
        ENCS = [int(x) for x in a[a.index("--enc") + 1].split(",")]
        del a[a.index("--enc"):a.index("--enc") + 2]
    if "--step" in a:
        step = int(a[a.index("--step") + 1])
        del a[a.index("--step"):a.index("--step") + 2]
    root, script, clock, units = a[1], a[2].upper(), a[3], a[4:]
    ev_dir = os.path.join(root, "EN", "BATTLE", "EVENT", "SCRIPT")
    ai_dir = os.path.join(root, "BASE", "BATTLE", "SCRIPT", "ENEMY")
    ev = open(os.path.join(ev_dir, script + ".flow"), encoding="utf-8").read()
    ais = {u: open(os.path.join(ai_dir, f"BTL_AI{u}.flow"), encoding="utf-8").read() for u in [clock] + units}
    levels = sorted(set(thresholds(ais.values(), AI_CHECKS)) | set(thresholds([ev], EV_CHECKS)), reverse=True)
    phase = {n: i + 1 for i, n in enumerate(levels)}
    # a global none of THIS battle's scripts touch: its event script and the AIs of every unit of its encounters (ENC=n,n options)
    others = []
    for e_ in ENCS:
        import struct, encounters as en
        tbl = en.sections(open(os.path.join(en.EX, "BASE", "BATTLE", "TABLE", "ENCOUNT.TBL"), "rb").read())[0]
        unit = en.sections(open(os.path.join(en.EX, "BASE", "BATTLE", "TABLE", "UNIT.TBL"), "rb").read())[4]
        for x in struct.unpack_from(">5H", tbl, e_ * 0x2C + 8):
            if x:
                p = os.path.join(ai_dir, f"BTL_AI{struct.unpack_from('>H', unit, x * 6)[0]:04d}.flow")
                if os.path.exists(p):
                    others.append(open(p, encoding="utf-8").read())
    g = free_global([ev] + list(ais.values()) + others)
    print(f"{script}: {'global %d' % g if g is not None else 'flags %d+' % BIT_BASE}, step {step}, phases " + ", ".join(f"{n}% -> {phase[n] * step}" for n in levels))
    # the event script: its checks of the boss's health become phases; the party healed at every action's end
    prefix = re.search(r"void (BTL_\w+?)_BTLSTART\(\)", ev).group(1)
    ev2 = rewrite(ev, EV_CHECKS, phase, g, step)
    if f"void {prefix}_ACTEND()" in ev2:
        ev2 = insert_first(ev2, f"void {prefix}_ACTEND()", ["RECOVERY_ALL();"])
    msg = open(os.path.join(ev_dir, script + ".msg"), encoding="utf-8").read()
    bf = bts.compile_flow(script, ev2, msg)
    os.makedirs(bts.DEPLOYED, exist_ok=True)
    shutil.copyfile(bf, os.path.join(bts.DEPLOYED, script + ".BF"))
    print("ON:", script + ".BF")
    for u, t in ais.items():
        t2 = rewrite(t, AI_CHECKS, phase, g, step)
        # EVERY listed form counts: Shido's lion stops acting once its Wings come, and a count kept by the lion alone froze there
        if g is not None:
            lines = [f"AI_SET_GLOBAL({g}, (AI_GET_GLOBAL({g}) + 1));"]
            if gate:
                lines = [f"if ({gate})", "{"] + ["    " + l for l in lines] + ["}"]
            t2 = insert_first(t2, f"void ai{u}_main()", lines)
        else:
            loc = free_local(t)
            lines = [f"AI_SET_LOCAL_PARAM({loc}, (AI_GET_LOCAL_PARAM({loc}) + 1));"]
            for k in sorted(set(phase.values())):
                lines += [f"if (AI_GET_LOCAL_PARAM({loc}) >= {k * step})", "{", f"    BIT_ON({BIT_BASE + k});", "}"]
            if gate:
                lines = [f"if ({gate})", "{"] + ["    " + l for l in lines] + ["}"]
            t2 = insert_first(t2, f"void ai{u}_main()", lines)
        name = f"BTL_AI{u}"
        mp = os.path.join(ai_dir, name + ".msg")
        bf = bts.compile_flow(name, t2, open(mp, encoding="utf-8").read() if os.path.exists(mp) else None)
        os.makedirs(bts.DEPLOYED_AI, exist_ok=True)
        shutil.copyfile(bf, os.path.join(bts.DEPLOYED_AI, name + ".BF"))
        print("ON:", name + ".BF")


if __name__ == "__main__":
    main()
