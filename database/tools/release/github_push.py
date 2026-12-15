"""PUSH THE PUBLIC COPY to GitHub (Haru, 2026-12-15: "you can use AquaRose for the release"; only on Haru's word, after
github_export.py wrote the snapshot): creates ACCOUNT/NAME (public) if it is missing, then pushes the export folder's main.

    python database\\tools\\release\\github_push.py            what it would do (the account, the repository, the commit)
    python database\\tools\\release\\github_push.py --go       does it

The sign-in is the one this PC already keeps for ACCOUNT (Windows Credential Manager, the GitHub CLI's target
"gh:github.com:<account>"): read while this runs, handed to git through GIT_ASKPASS for this one push, never printed, logged or
written anywhere. No git credential helper is used for the push (nothing is stored), and the remote's URL carries no secret."""
import ctypes, ctypes.wintypes as wt, json, os, subprocess, sys, tempfile, urllib.error, urllib.request

ACCOUNT, NAME = "AquaRose7", "unseen-desire"
DESCRIPTION = "A screen-reader accessibility mod for Persona 5 Royal (PC, Steam)"
HOMEPAGE = "https://heavenay.com/unseenDesire/"
OUT = r"D:\GitHub\unseen-desire"


class _CRED(ctypes.Structure):
    _fields_ = [("Flags", wt.DWORD), ("Type", wt.DWORD), ("TargetName", wt.LPWSTR), ("Comment", wt.LPWSTR),
                ("LastWritten", wt.FILETIME), ("CredentialBlobSize", wt.DWORD), ("CredentialBlob", ctypes.POINTER(ctypes.c_ubyte)),
                ("Persist", wt.DWORD), ("AttributeCount", wt.DWORD), ("Attributes", ctypes.c_void_p),
                ("TargetAlias", wt.LPWSTR), ("UserName", wt.LPWSTR)]


def _token():
    adv, p = ctypes.windll.advapi32, ctypes.POINTER(_CRED)()
    if not adv.CredReadW(f"gh:github.com:{ACCOUNT}", 1, 0, ctypes.byref(p)):
        sys.exit(f"no GitHub sign-in stored for {ACCOUNT} on this PC (Credential Manager: gh:github.com:{ACCOUNT})")
    try:
        blob = bytes(p.contents.CredentialBlob[i] for i in range(p.contents.CredentialBlobSize))
    finally:
        adv.CredFree(p)
    for enc in ("utf-8", "utf-16-le"):
        try:
            t = blob.decode(enc).strip("\x00").strip()
            if t and t.isascii(): return t
        except UnicodeDecodeError:
            pass
    sys.exit("the stored sign-in could not be read")


def _api(token, method, path, body=None):
    req = urllib.request.Request("https://api.github.com" + path, method=method, data=None if body is None else json.dumps(body).encode(),
                                 headers={"Authorization": f"token {token}", "User-Agent": "unseen-desire-release",
                                          "Accept": "application/vnd.github+json"})
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            return r.status, json.load(r)
    except urllib.error.HTTPError as e:
        return e.code, json.loads(e.read() or b"{}")


def _git(*args, env=None):
    return subprocess.run(["git", *args], cwd=OUT, capture_output=True, text=True, env=env)


def main():
    go = "--go" in sys.argv
    if not os.path.isdir(os.path.join(OUT, ".git")): sys.exit(f"{OUT} is no export yet: run github_export.py <version> first")
    head = _git("log", "-1", "--format=%h %s").stdout.strip()
    token = _token()
    status, me = _api(token, "GET", "/user")
    if status != 200 or me.get("login") != ACCOUNT: sys.exit(f"the stored sign-in is not {ACCOUNT}'s ({status})")
    status, repo = _api(token, "GET", f"/repos/{ACCOUNT}/{NAME}")
    exists = status == 200
    print(f"{ACCOUNT}/{NAME}: {'exists' if exists else 'to be created (public)'}; to push: {head}")
    if not go:
        print("(nothing done: add --go, on Haru's word)"); return
    if not exists:
        status, repo = _api(token, "POST", "/user/repos", {"name": NAME, "description": DESCRIPTION, "homepage": HOMEPAGE,
                                                           "private": False, "has_issues": True, "has_wiki": False, "auto_init": False})
        if status != 201: sys.exit(f"creating the repository failed: {status} {repo.get('message')}")
        print(f"created https://github.com/{ACCOUNT}/{NAME}")
    url = f"https://github.com/{ACCOUNT}/{NAME}.git"
    _git("remote", "remove", "origin")
    _git("remote", "add", "origin", url)
    # the sign-in reaches git only through this askpass, for this push: the env var lives in this process tree alone
    with tempfile.TemporaryDirectory() as tmp:
        ask = os.path.join(tmp, "askpass.cmd")
        open(ask, "w").write("@echo off\r\necho %UD_PUSH_SECRET%\r\n")
        env = dict(os.environ, GIT_ASKPASS=ask, GIT_TERMINAL_PROMPT="0", UD_PUSH_SECRET=token)
        push = _git("-c", "credential.helper=", "push", f"https://{ACCOUNT}@github.com/{ACCOUNT}/{NAME}.git", "main:main", env=env)
    out = (push.stdout + push.stderr).replace(token, "<sign-in>")
    print(out.strip())
    if push.returncode != 0: sys.exit("the push failed")
    _git("fetch", "-q", "origin")   # origin/main for the next run's comparison (a public fetch, no sign-in)
    status, repo = _api(token, "GET", f"/repos/{ACCOUNT}/{NAME}")
    print(f"done: {repo.get('html_url')} - default branch {repo.get('default_branch')}, {'public' if not repo.get('private') else 'PRIVATE'}")


if __name__ == "__main__":
    main()
