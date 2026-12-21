"""Prepare a private staging copy. Never edit the regular desktop or Android sources."""
import json
from pathlib import Path
import re
import shutil
import sys

root = Path(__file__).resolve().parents[1]
stage = Path(sys.argv[1])
if stage.exists() or root in stage.resolve().parents:
    raise SystemExit("Expected a fresh external staging directory")
shutil.copytree(root, stage, ignore=shutil.ignore_patterns(".git", "bin", "obj", "out", ".vs"))
games = stage / "gry"
catalog = stage / "PakerMenedzer" / "apps.json"
data = json.loads(catalog.read_text(encoding="utf-8-sig"))
data["apps"] = [a for a in data["apps"] if "oko" not in (a.get("game"), a.get("id"))]
catalog.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
(games / "img" / "oko.png").unlink(missing_ok=True)
def replace_one(name, pattern, replacement):
    path = games / name
    body, count = re.subn(pattern, replacement, path.read_text(encoding="utf-8"), flags=re.S)
    if count != 1 or re.search(r"\b(oko|blackjack)\b", body, re.I):
        raise SystemExit("Review changed game source: " + name)
    path.write_text(body, encoding="utf-8")
replace_one("app.js", r"\boko:\s*\(\) => blackjack\(\),\s*", "")
replace_one("g-cards.js", r"// [^\n]*Oko \(Blackjack\).*?(?=function war\()", "")
replace_one("list.js", r'\{"id":\s*"oko"[^{}]*\},\s*', "")
if "function war()" not in (games/"g-cards.js").read_text(encoding="utf-8"):
    raise SystemExit("Missing War")
