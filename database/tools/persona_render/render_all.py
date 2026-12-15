r"""Render the Persona looks' picture SHEETS (plan plans\2026-11-05-persona-looks.md, Task 2) — one per model the game draws.

python database\tools\persona_render\render_all.py --models PS0201,EM0006 [--force]
python database\tools\persona_render\render_all.py --all-personas | --all-enemies [--force] [--batch 25]
python database\tools\persona_render\render_all.py --check --all-personas    (no pictures: which models are turned upright or get
                                                                             the close-up from the top)

The models come from database\gamedata\look_models.txt (model_ids.py). Sheets go to database\screenshots\looks\<model>.png
(git-ignored); an existing sheet is skipped unless --force. Blender runs in the background (no window) over a batch of models a
process: its start costs ~30 s of shader compiling, a model then a few seconds. Blender and the add-on live outside the repo:
D:\Downloads\persona_render\ (TOOLS.md "Persona looks").
"""
import os
import queue
import subprocess
import sys
import threading
import time

BLENDER = r"D:\Downloads\persona_render\blender\blender-4.2.23-windows-x64\blender.exe"
EXTRACTED = r"D:\P5R_Extracted\BASE\MODEL\CHARACTER"
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(REPO, "database", "gamedata", "look_models.txt")
OUT = os.path.join(REPO, "database", "screenshots", "looks")
SCRATCH = os.path.join(OUT, "_jobs")
HANG_S = 240        # no answer for a model in this long = hung (a start's shader compiling takes ~30 s, a heavy boss ~20 s)
OPAQUE_PERSONAS = {"PS0130"}   # Kodama: its texture's alpha left only see-through fragments (2026-11-05)


def arg(name, default=None):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default


def wanted():
    models = []
    for line in open(MODELS, encoding="utf-8"):
        if line.startswith("#") or not line.strip():
            continue
        kind, _, model = line.split()
        if model not in models:
            models.append(model)
    if "--models" in sys.argv:
        pick = arg("--models").split(",")
        return [m for m in pick]
    if "--all-personas" in sys.argv:
        return [m for m in models if m.startswith("PS")]
    if "--all-enemies" in sys.argv:
        return [m for m in models if m.startswith("EM")]
    sys.exit(__doc__)


def job(model):
    num = model[2:]
    if model.startswith("PS"):
        folder = os.path.join(EXTRACTED, "PERSONA", num)
        gmd, gap, opaque = f"PS{num}.GMD", f"BPS{num}_000.GAP", "1" if model in OPAQUE_PERSONAS else "0"
    else:
        folder = os.path.join(EXTRACTED, "ENEMY", num)
        gmd, gap, opaque = f"EM{num}.GMD", f"BEM{num}_000.GAP", "1"
    gmd, gap = os.path.join(folder, gmd), os.path.join(folder, gap)
    if not os.path.exists(gmd):
        return None
    return "\t".join((gmd, gap if os.path.exists(gap) else "-", os.path.join(OUT, model + ".png"), opaque))


def main():
    os.makedirs(SCRATCH, exist_ok=True)
    # --check: import and pose only, no pictures — prints which models get turned upright or a close-up from the top (their sheets
    # from before those fixes need --force)
    check = "--check" in sys.argv
    env = dict(os.environ, CHECK_ONLY="1") if check else None
    if "--no-normals" in sys.argv:      # a model whose import hangs in Blender's custom normals (Hecate): smooth shading instead
        env = dict(env or os.environ, NO_NORMALS="1")
    force = "--force" in sys.argv or check
    batch = int(arg("--batch", "25"))
    todo = [m for m in wanted() if force or not os.path.exists(os.path.join(OUT, m + ".png"))]
    jobs = [j for j in (job(m) for m in todo) if j]
    print(f"{len(jobs)} sheets to render ({len(todo) - len(jobs)} without a model file)", flush=True)
    done = failed = 0
    hung = []
    pending, run = list(jobs), 0
    while pending:
        part = pending[:batch]
        path = os.path.join(SCRATCH, f"jobs_{os.getpid()}_{run:04d}.txt")     # two runs at once never share a job file
        run += 1
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(part) + "\n")
        proc = subprocess.Popen([BLENDER, "-b", "--factory-startup", "--python", os.path.join(HERE, "render_model.py"), "--", path],
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace", env=env,
                                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        lines = queue.Queue()
        threading.Thread(target=lambda: [lines.put(l) for l in proc.stdout] and None, daemon=True).start()
        # WATCHDOG: Hecate (PS0214) froze Blender's import for 20 minutes at full CPU (2026-11-05). A model with no answer in
        # HANG_S is stopped and listed; the rest of its batch goes on in a fresh process.
        finished, last = 0, time.monotonic()
        while finished < len(part):
            try:
                line = lines.get(timeout=5)
            except queue.Empty:
                if proc.poll() is not None and lines.empty():
                    break                                       # Blender died: the model it was on is counted below
                if time.monotonic() - last > HANG_S:
                    proc.kill()
                    break
                continue
            if line.startswith(("SHEET", "FAILED")):
                finished += 1
                last = time.monotonic()
                done += line.startswith("SHEET")
                failed += line.startswith("FAILED")
                print(line.rstrip(), flush=True)
        proc.wait()
        if finished < len(part):                                # the model it was on hung or crashed Blender: skip it
            stuck = part[finished].split("\t")[0]
            hung.append(stuck)
            print(f"HUNG {stuck}", flush=True)
            finished += 1
        pending = pending[finished:]
    print(f"done: {done} sheets, {failed} failed, {len(hung)} hung {hung}", flush=True)


if __name__ == "__main__":
    main()
