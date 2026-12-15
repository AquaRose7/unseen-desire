"""THE MOD'S PAGE on heavenay.com/unseenDesire/ (Haru, 2026-10-30: "the game page in the site but not putting the link for
download yet … in the same layout as the other mods"): site\\page.html with its download section filled in.

  python database\\tools\\release\\site_page.py soon [--upload]   the page before release day: "the download comes here"
  python database\\tools\\release\\site_page.py live [--upload]   the page with the download links (publish_update.py uploads it)
  python database\\tools\\release\\site_page.py preview            as live, with release\\site's version as Testing: to read it before a send

Writes release\\page\\index.html; --upload puts it (and installer\\WHAT-TO-EXPECT.txt as the page what-to-expect.html) into
/opt/heavenay/site/unseenDesire/ — .new, then moved over. The versions and the zips come from the site's own lists: manifest.json
(Stable) and testing\\manifest.json (Testing, when one is up).
"""
import html, json, os, re, subprocess, sys, urllib.parse

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
from private_settings import SERVER   # the ssh login: private.json, never in the public copy
LIVE = "/opt/heavenay/site/unseenDesire"
PUBLIC, MIRROR = "https://heavenay.com/unseenDesire/", "https://fe3h.heavenay.com/"
INSTALLER = "Unseen Desire Installer.exe"

SOON = """        <h2>Download</h2>
        <p>The download comes here on release day.</p>"""

TWO_VERSIONS = """        <p>There are two versions. Stable {stable} has been played the longest. Testing {testing} has the newest fixes and features, and it may have new bugs. The installer asks which one you want. To switch, open it again and choose the other one: your settings and saves stay as they are.</p>
"""

LIVE_BLOCK = """        <h2>Download</h2>
{versions}        <h3>Fast mirror</h3>
        <p>
            <a class="cta" href="{m}{exe}">Download the installer for Windows</a>
{m_zips}
        </p>
        <h3>Heavenay</h3>
        <p>
            <a class="cta" href="{p}{exe}">Download the installer for Windows</a>
{p_zips}
        </p>
        <p>The installer is about {exe_mb} MB and downloads the mod itself; the zip, about {zip_mb} MB, is for a manual install. Both mirrors hold the same files.</p>"""


def ssh(cmd):
    return subprocess.run(["ssh", "-o", "BatchMode=yes", SERVER, cmd], check=True, capture_output=True, text=True).stdout


def scp(src, dest):
    subprocess.run(["scp", "-q", "-o", "BatchMode=yes", src, f"{SERVER}:{dest}"], check=True)


def version_on_site(path):
    text = ssh(f"cat {LIVE}/{path} 2>/dev/null || true")
    return json.loads(text)["version"] if text.strip() else None


def zip_of(version):
    return f"Unseen-Desire-{version}.zip"


def live_block(preview=False):
    "The download section from what the site offers. preview: release\\site's version counts as Testing, its sizes as the site's."
    site = os.path.join(REPO, "release", "site")
    stable, testing = version_on_site("manifest.json"), version_on_site("testing/manifest.json")
    if preview: testing = json.load(open(os.path.join(site, "manifest.json"), encoding="utf-8"))["version"]
    if testing == stable: testing = None

    def size(name):
        local = os.path.join(site, name)
        if preview and os.path.exists(local): return os.path.getsize(local)
        return int(ssh(f"stat -c %s '{LIVE}/{name}' 2>/dev/null || echo 0").strip())

    zips = [(f"Download the Stable {stable} zip", zip_of(stable)), (f"Download the Testing {testing} zip", zip_of(testing))] if testing else [("Download the zip instead", zip_of(stable))]

    def links(base):
        return "\n".join(f'            <a class="cta secondary" href="{base}{urllib.parse.quote(n)}">{label}</a>' for label, n in zips)

    return LIVE_BLOCK.format(versions=TWO_VERSIONS.format(stable=stable, testing=testing) if testing else "",
                             m=MIRROR, p=PUBLIC, exe=urllib.parse.quote(INSTALLER), m_zips=links(MIRROR), p_zips=links(PUBLIC),
                             exe_mb=round(size(INSTALLER) / 1e6), zip_mb=round(max(size(n) for _, n in zips) / 1e6))


def render(mode):
    block = SOON if mode == "soon" else live_block(preview=mode == "preview")
    page = open(os.path.join(os.path.dirname(__file__), "site", "page.html"), encoding="utf-8").read()
    assert "{{DOWNLOAD}}" in page
    page = page.replace("{{DOWNLOAD}}", block)
    out = os.path.join(REPO, "release", "page", "index.html")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    open(out, "w", encoding="utf-8", newline="\n").write(page)
    return out


def expect_page():
    """installer\\WHAT-TO-EXPECT.txt (Haru's page, also in the zip) as a page in the site's layout (Haru, 2026-10-30: "make it
    like the other pages"): its underlined lines = headings, "- " = a list, "1." = steps, the rest paragraphs (wrapped lines
    joined). Writes release\\page\\what-to-expect.html."""
    lines = open(os.path.join(REPO, "installer", "WHAT-TO-EXPECT.txt"), encoding="utf-8").read().splitlines()
    title, body, blocks, cur = lines[0], lines[2:], [], []
    for line in body + [""]:
        if line.strip(): cur.append(line)
        elif cur: blocks.append(cur); cur = []
    out = []
    for block in blocks:
        if len(block) >= 2 and re.fullmatch(r"-{3,}", block[1]):
            out.append(f"        <h2>{html.escape(block[0], quote=False)}</h2>")
            block = block[2:]
        kind, items = None, []
        def flush():
            if not items: return
            if kind == "p": out.append(f"        <p>{html.escape(' '.join(items), quote=False)}</p>")
            else: out.extend([f"        <{kind}>"] + [f"            <li>{html.escape(i, quote=False)}</li>" for i in items] + [f"        </{kind}>"])
        for line in block:
            m = re.match(r"(- |\d+\. )(.*)", line)
            if m:
                k = "ul" if m.group(1) == "- " else "ol"
                if k != kind: flush(); kind, items = k, []
                items.append(m.group(2).strip())
            elif line.startswith(" ") and kind in ("ul", "ol"):
                items[-1] += " " + line.strip()
            elif kind == "p":
                items[-1] += " " + line.strip()
            else:
                flush(); kind, items = "p", [line.strip()]
        flush()
    page = open(os.path.join(os.path.dirname(__file__), "site", "page.html"), encoding="utf-8").read()
    style = re.search(r"    <style>.*?</style>", page, re.S).group(0)
    doc = "\n".join([
        "<!DOCTYPE html>", '<html lang="en">', "<head>", '    <meta charset="utf-8">',
        '    <meta name="viewport" content="width=device-width, initial-scale=1">',
        f"    <title>{html.escape(title, quote=False)}</title>", style, "</head>", "<body>",
        '    <p><a href="https://heavenay.com/unseenDesire/">Back to Persona 5 Royal: Unseen Desire</a></p>',
        f"    <header>\n        <h1>{html.escape(title, quote=False)}</h1>\n    </header>", "", "    <main>"] + out + ["    </main>", "</body>", "</html>", ""])
    path = os.path.join(REPO, "release", "page", "what-to-expect.html")
    open(path, "w", encoding="utf-8", newline="\n").write(doc)
    return path


def upload(path):
    ssh(f"mkdir -p {LIVE} && rm -f {LIVE}/what-to-expect.txt")
    for src, name in ((path, "index.html"), (expect_page(), "what-to-expect.html")):
        scp(src, f"{LIVE}/{name}.new")
        ssh(f"chmod 644 {LIVE}/{name}.new && mv {LIVE}/{name}.new {LIVE}/{name}")


if __name__ == "__main__":
    mode = sys.argv[1] if len(sys.argv) > 1 else ""
    if mode not in ("soon", "live", "preview"):
        sys.exit(__doc__)
    path = render(mode)
    print("->", path)
    if "--upload" in sys.argv and mode != "preview":
        upload(path)
        print("uploaded to", PUBLIC)
