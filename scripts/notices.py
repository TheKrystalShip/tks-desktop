#!/usr/bin/env python3
"""Writes the notices of everything the app carries that others made: notices.py <file> <page's folder, or nothing> <project>...

A project is a .csproj that has been restored. Its packages are read from what restore wrote (obj/project.assets.json) and from the packages themselves,
and the page's from its node_modules. A package that names no licence stops it, so that none goes out unnoticed.
"""
import json, os, pathlib, re, sys
import xml.etree.ElementTree as xml

# What stands in no package: compiled into a program or carried as a file.
OTHERS = [
    ("whisper.cpp and ggml", "https://github.com/ggml-org/whisper.cpp", "MIT", "Copyright (c) 2023-2026 The ggml authors"),
    ("sqlite-vec", "https://github.com/asg017/sqlite-vec", "MIT", "Copyright (c) 2024 Alex Garcia"),
    ("SQLite", "https://sqlite.org", "Public domain", ""),
    (".NET", "https://github.com/dotnet/runtime", "MIT", "Copyright (c) .NET Foundation and Contributors"),
]
# Packages that name none, and what their own repositories say.
KNOWN = {"opentk.audio.openal": "MIT", "opentk.core": "MIT", "opentk.mathematics": "MIT", "stbimagewritesharp": "Public domain"}
MIT = """Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE."""
OURS = ("thekrystalship.", "@thekrystalship/")
TEXT = re.compile(r"^(licen[sc]e|notice|third.?party.*|copying)(\.(txt|md))?$", re.I)


def texts(folder):
    return [f.read_text("utf-8", "replace").strip() for f in sorted(folder.iterdir()) if f.is_file() and TEXT.match(f.name)] if folder.is_dir() else []


def packages(project):
    assets = json.loads((project.parent / "obj/project.assets.json").read_text("utf-8"))
    roots = [pathlib.Path(p) for p in assets["packageFolders"]]
    for name, about in assets["libraries"].items():
        if about["type"] != "package" or name.lower().startswith(OURS):
            continue
        folder = next(r / about["path"] for r in roots if (r / about["path"]).is_dir())
        spec = xml.parse(next(folder.glob("*.nuspec"))).getroot()
        said = {e.tag.rsplit("}", 1)[-1]: e for e in spec.iter()}
        word = lambda k: (said[k].text or "").strip() if k in said else ""
        named = word("license") if "license" in said and said["license"].get("type") == "expression" else ""
        inside = texts(folder)
        if "license" in said and said["license"].get("type") == "file":
            inside = [(folder / word("license").replace("\\", "/")).read_text("utf-8", "replace").strip()]
        yield name.replace("/", " "), word("projectUrl"), named or KNOWN.get(name.split("/")[0].lower(), "") or ("" if inside else word("licenseUrl")), word("copyright") or word("authors"), inside


def modules(page):
    lock = json.loads((page / "package-lock.json").read_text("utf-8"))["packages"]
    for path, about in lock.items():
        name = path.rsplit("node_modules/", 1)[-1]
        if not path or about.get("dev") or about.get("optional") or name.startswith(OURS) or not (page / path).is_dir():
            continue
        own = json.loads((page / path / "package.json").read_text("utf-8"))
        author = own.get("author") or ""
        author = author.get("name", "") if isinstance(author, dict) else author
        named = own.get("license") or ""
        yield f"{name} {own['version']}", own.get("homepage") or "", named if isinstance(named, str) else named.get("type", ""), author, texts(page / path)


to, page, *projects = map(pathlib.Path, sys.argv[1:])
found = {(n, u): (l, c, t) for n, u, l, c, t in [*((n, u, l, c, []) for n, u, l, c in OTHERS), *(p for project in projects for p in packages(project)), *(modules(page) if page.name else [])]}
nameless = sorted(n for (n, _), (licence, _, inside) in found.items() if not licence and not inside)
if nameless:
    sys.exit("These name no licence: " + ", ".join(nameless))
out = ["TKS Desktop is free software under the GNU General Public License, version 3 (LICENSE). It carries the work of others, under these terms.", ""]
for (name, url), (licence, owner, inside) in sorted(found.items(), key=lambda f: f[0][0].lower()):
    out += ["-" * 100, name, *(x for x in (url, licence and "Licence: " + licence, owner) if x), ""]
    out += [t for text in inside for t in (text, "")] or ([MIT, ""] if licence == "MIT" else [])
to.write_text("\n".join(out), "utf-8", newline="\n")
print(f"{len(found)} notices in {to}; licences: " + ", ".join(sorted({l or "in its text" for l, _, _ in found.values()})))
