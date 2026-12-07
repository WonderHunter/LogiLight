"""Builds src/catalog.tsv from G HUB's readable device catalogue (embedded in the exe as a fallback).

Usage: python tools/gen_catalog.py [path to G HUB depots]   (default: %ProgramData%\\LGHUB\\depots)
Only the plain JSON files are read; G HUB's encrypted catalogue files are skipped.
Output, one line per USB / wireless product id: pid<TAB>model<TAB>name<TAB>type<TAB>lighting category
"""
import glob, json, os, re, sys

root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.environ.get("ProgramData", r"C:\ProgramData"), "LGHUB", "depots")
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "src", "catalog.tsv")

rows = {}
for f in glob.glob(os.path.join(root, "*", "core", "data", "devices", "*.json")):
    with open(f, "rb") as fh:
        if fh.read(1) != b"{":
            continue  # encrypted container
    with open(f, encoding="utf-8-sig") as fh:
        data = json.load(fh)
    for d in data.get("devices", []):
        light = ((d.get("capabilities") or {}).get("lightingSupport") or {}).get("deviceCategory", "")
        for mode in d.get("modes", []):
            for itf in mode.get("interfaces", []):
                m = re.search(r"046d_([0-9a-f]{4})", itf.get("id", "").lower())
                if m:
                    rows.setdefault(m.group(1).upper(), (d["modelId"], d.get("displayName", d["modelId"]), d.get("type", ""), light))

with open(out, "w", encoding="utf-8", newline="\n") as fh:
    for pid in sorted(rows):
        fh.write("\t".join((pid,) + rows[pid]) + "\n")
print(len(rows), "ids ->", os.path.normpath(out))
