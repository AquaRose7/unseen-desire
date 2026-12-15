"""The release tools' PRIVATE settings: database\\tools\\release\\private.json, kept in the private project and never in the public
export (github_export.py leaves it out). It holds the website server's ssh login and the extra words build_release.py's scan
refuses in a release (the Windows user name is added by itself). In the public copy the file is missing: the tools still load,
and a send fails at its first ssh call (SERVER is a placeholder)."""
import json, os

_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "private.json")
_DATA = json.load(open(_PATH, encoding="utf-8")) if os.path.exists(_PATH) else {}

SERVER = _DATA.get("server", "user@your-server")
PERSONAL_WORDS = [w for w in _DATA.get("personal_words", []) + [os.environ.get("USERNAME", "")] if w]
