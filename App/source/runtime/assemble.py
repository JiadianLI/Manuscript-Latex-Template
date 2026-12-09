"""Build a relocatable TeX Live runtime from an unmodified installed TeX Live 2026 tree."""
from pathlib import Path, PurePosixPath
import argparse
import collections
import hashlib
import re
import zipfile
import zlib

cli = argparse.ArgumentParser(description=__doc__)
cli.add_argument("--texlive", required=True, type=Path, help="Installed Windows x64 TeX Live 2026 root with tlpkg/texlive.tlpdb")
cli.add_argument("--trace", action="append", type=Path, required=True, help="Recorder (.fls) from a full TeX Live compile, repeatable")
cli.add_argument("--output", required=True, type=Path, help="Directory in which to write tex-NN.zip archives")
args = cli.parse_args()
tl = args.texlive.resolve()
files, metadata, owners = {}, {}, {}
database = (tl / "tlpkg/texlive.tlpdb").read_text("utf-8")
for block in database.split("\n\n"):
    name_match = re.search(r"^name (\S+)", block, re.M)
    if not name_match:
        continue
    name = name_match.group(1)
    metadata[name] = block
    for path in re.findall(r"^ (\S+)", block, re.M):
        owners[path] = name

def add(rel):
    src = tl / rel
    if src.is_file():
        files[rel] = src

def add_glob(pattern):
    for source in tl.glob(pattern):
        if source.is_file():
            add(source.relative_to(tl).as_posix())

def package(name, run=True):
    block = metadata.get(name, "")
    if not block:
        print("Unlisted package:", name)
    if run:
        for region in re.finditer(r"^runfiles[^\n]*\n((?: [^\n]*\n?)*)", block, re.M):
            for line in region.group(1).splitlines():
                path = line.strip().split(" ")[0]
                if path.startswith("texmf-dist/"):
                    add(path)

prefix = tl.as_posix().lower() + "/"
traced = set()
for record in args.trace:
    count = 0
    for line in record.read_text("utf-8", errors="replace").splitlines():
        entry = line[6:].replace("\\", "/")
        if line.startswith("INPUT ") and entry.lower().startswith(prefix):
            rel = entry[len(prefix):]
            add(rel)
            count += 1
            if rel.startswith("texmf-dist/tex/") and rel in owners:
                traced.add(owners[rel])
    if count == 0:
        raise SystemExit("The recorder contains no files from --texlive: " + str(record))
selected = traced | set(("ulem amsfonts amsmath latex-bin latex-fonts cm lm xcolor graphics graphics-def "
                        "dvipsconfig dvipdfmx geometry xkeyval fontspec natbib setspace letltxmacro zref oberdiek atbegshi "
                        "atveryend rerunfilecheck auxhook etoolbox kvsetkeys kvoptions bibtex hyperref "
                        "graphics-cfg pdftexcmds infwarerr pdfescape hycolor epstopdf-pkg grfext "
                        "ltxcmds iftex listings bookmark booktabs tools multirow caption csquotes "
                        "transparent xstring xpatch ulem changepage todonotes soul soulpos xifthen ifmtarg psnfss "
                        "bigintcalc intcalc l3backend fancyvrb fancyhdr appendix "
                        "enumitem footmisc ragged2e adjustbox collectbox titlesec pgf xecjk ctex").split())
# Keep a practical compact subset of very large font distributions.
selected -= {"ec", "cm-super", "tex-gyre"}
for pkg in selected:
    package(pkg)
for pkg in ("kpathsea", "xetex", "pdftex"):
    block = metadata[pkg]
    for path in re.findall(r"^ (texmf-dist/(?:tex|web2c|dvipdfmx)/\S+)", block, re.M):
        add(path)
for pattern in ["texmf-dist/fonts/opentype/public/tex-gyre/texgyreschola-*.otf",
                "texmf-dist/fonts/opentype/public/fandol/FandolKai-Regular.otf",
                "texmf-dist/fonts/misc/xetex/fontmapping/base/tex-text.tec",
                "texmf-dist/fonts/cmap/adobemapping/mapping-resources-pdf/pdf2unicode/Adobe-GB1-UCS2",
                "texmf-dist/fonts/cmap/adobemapping/cmap-resources/Adobe-GB1-5/CMap/UniGB-UTF16-H",
                "texmf-dist/doc/fonts/fandol/COPYING", "texmf-dist/doc/fonts/fandol/README",
                "texmf-dist/fonts/opentype/public/libertinus-fonts/*.otf",
                "texmf-dist/fonts/type1/public/tex-gyre/qcs*.pfb", "texmf-dist/fonts/tfm/public/tex-gyre/*qcs*.tfm",
                "texmf-dist/fonts/enc/dvips/tex-gyre/*", "texmf-dist/tex/latex/tex-gyre/*",
                "texmf-dist/source/latex/base/**/*", "texmf-dist/doc/latex/base/legal.txt",
                "texmf-dist/doc/fonts/lm/GUST-FONT-LICENSE.TXT", "texmf-dist/doc/fonts/tex-gyre/GUST-FONT-LICENSE.txt",
                "texmf-dist/doc/fonts/arev/GPLv2.txt",
                "texmf-dist/fonts/type1/public/amsfonts/cm/*.pfb", "texmf-dist/fonts/type1/public/amsfonts/cmextra/*.pfb",
                "texmf-dist/fonts/type1/public/amsfonts/symbols/*.pfb",
                "texmf-dist/fonts/map/dvips/lm/*", "texmf-dist/fonts/map/dvips/amsfonts/*",
                "texmf-var/fonts/map/dvipdfmx/updmap/kanjix.map", "texmf-var/fonts/map/pdftex/updmap/pdftex.map",
                "texmf-var/fonts/map/dvips/updmap/psfonts.map",
                "texmf-dist/scripts/latexdiff/latexdiff.pl", "tlpkg/tlperl/**/*",
                "texmf-dist/fonts/enc/dvips/base/*", "texmf-dist/fonts/enc/dvips/lm/*",
                "texmf-dist/fonts/map/dvips/cm-super/*", "texmf-dist/fonts/enc/dvips/cm-super/*",
                "texmf-dist/fonts/tfm/jknappen/ec/*", "texmf-dist/fonts/type1/public/cm-super/*1000.pfb",
                "texmf-dist/fonts/type1/public/cm-super/sfrm*.pfb",
                "texmf-dist/fonts/type1/public/cm-super/sfbx*.pfb",
                "texmf-dist/fonts/type1/public/cm-super/sfti*.pfb",
                "texmf-dist/doc/generic/tex-ini-files/*LICENSE*", "texmf-dist/doc/latex/base/lppl*",
                "texmf-dist/doc/support/latexdiff/COPYING", "texmf-var/web2c/xetex/xelatex.fmt",
                "texmf-var/web2c/pdftex/pdflatex.fmt","bin/windows/vcruntime*.dll","bin/windows/msvcp140.dll",
                "LICENSE.*", "release-texlive.txt"]:
    add_glob(pattern)
for name in "xelatex.exe xetex.dll pdflatex.exe pdftex.dll xdvipdfmx.exe dvipdfmx.dll kpsewhich.exe bibtex.exe kpathsealibw64.dll icudt78.dll".split():
    add("bin/windows/" + name)

packages = set(owners[path] for path in files if path in owners)
for name in sorted(packages):
    block = metadata.get(name,"")
    add("tlpkg/tlpobj/" + name + ".tlpobj")
    for path in re.findall(r"^ (\S+)",block,re.M):
        if path.startswith("texmf-dist/doc/") and re.search(r"/(?:copying|licen[cs]e|ofl|gfl|readme|legal|copyright|manifest|lppl|changes\.txt|[^/]*[-_]licen[cs]e)(?:[.\-][^/]*)?$",path,re.I):
            if (tl/path).exists() and (tl/path).stat().st_size < 1000000 and not path.lower().endswith(".pdf"):
                add(path)
files["texmf.cnf"] = b"""% Local settings for the portable Manuscript Desk TeX tree.
TEXMF = {!!$TEXMFSYSVAR,!!$TEXMFDIST}
TEXMFDBS = {!!$TEXMFSYSVAR,!!$TEXMFDIST}
OSFONTDIR = $SystemRoot/fonts//
shell_escape = f
"""
files["texmf-dist/fonts/conf/fonts.conf"] = b"""<?xml version="1.0"?>
<fontconfig>
  <dir prefix="relative">../opentype</dir>
  <dir>WINDOWSFONTDIR</dir>
  <cachedir prefix="xdg">fontconfig</cachedir>
</fontconfig>
"""
# kpathsea uses filename databases so no absolute development-machine path is retained.
for tree in ("texmf-dist", "texmf-var"):
    dirs = collections.defaultdict(set)
    for rel in sorted(files):
        if rel.startswith(tree + "/"):
            path = PurePosixPath(rel[len(tree)+1:])
            for item in (path,*path.parents):
                if item != PurePosixPath("."):
                    dirs[item.parent.as_posix()].add(item.name)
    data = ["% ls-R -- filename database for kpathsea; do not change this line.", ""]
    for folder in sorted(dirs):
        data.append(("./"+folder if folder != "." else ".") + ":")
        data.extend(sorted(dirs[folder]))
        data.append("")
    files[tree+"/ls-R"] = "\n".join(data).encode()
notices = """Manuscript Desk bundles selected Windows x64 components of TeX Live 2026, including
XeTeX, pdfTeX, dvipdfmx, BibTeX, Kpathsea, LaTeX packages, fonts, latexdiff and
TeX Live's Perl interpreter. The binaries and package files are provided as received
from TeX Live. The two local configuration files and filename databases select this
relocatable tree. Each component retains its upstream license and authorship.

See LICENSE.TL, LICENSE.CTAN, the included package notices, and tlpkg/tlpobj/*.tlpobj
for file lists, release identifiers, contact details, source locations and licenses.
Upstream distributions and corresponding source:
https://tug.org/texlive/  https://tug.org/texlive/acquire.html
https://tug.org/texlive/svn/  https://tug.org/svn/texlive/trunk/Build/source/
https://tug.org/svn/texlive/trunk/Master/source/tlperl/
https://github.com/TeX-Live/texlive-source
https://tug.org/texlive/Files/   https://tug.org/historic/systems/texlive/
https://ctan.org/pkg/latexdiff   https://github.com/ftilmann/latexdiff
https://www.perl.org/  https://www.cpan.org/src/
https://ctan.org/pkg/lm  https://ctan.org/pkg/tex-gyre  https://ctan.org/pkg/libertinus-fonts
https://ctan.org/pkg/xecjk  https://ctan.org/pkg/fandol
https://www.latex-project.org/lppl/  https://ctan.org/
https://www.latex-project.org/  https://ctan.org/pkg/latex-base

Contained TeX Live packages (revision and upstream license, when catalogued):
"""
for name in sorted(packages):
    block = metadata[name]
    def param(p):
        m=re.search("^"+p+" (.*)$",block,re.M)
        return m.group(1) if m else "-"
    notices += "{:<36} {:8} {}\n".format(name,param("revision"),param("catalogue-license"))
files["RUNTIME-NOTICES.txt"] = notices.encode()
files["RUNTIME-FILES.txt"] = ("\n".join(sorted(files))+"\nRUNTIME-FILES.txt\n").encode()
payload = args.output.resolve()
payload.mkdir(parents=True,exist_ok=True)
group, used, volume = [], 0, 0
sizes = collections.Counter()
def commit():
    global group, used, volume
    if not group: return
    volume += 1
    target = payload / ("tex-%02d.zip" % volume)
    with zipfile.ZipFile(target,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=6) as out:
        for rel,data in group:
            info = zipfile.ZipInfo(rel,(2026,1,1,0,0,0))
            info.compress_type = zipfile.ZIP_DEFLATED
            out.writestr(info,data,compresslevel=6)
    assert target.stat().st_size <= 22_000_000, target
    print(target.name, target.stat().st_size, len(group),flush=True)
    group,used=[],0
for rel, src in sorted(files.items()):
    data = src if isinstance(src, bytes) else src.read_bytes()
    # Store disjoint ordinary ZIPs under GitHub's browser file limit.
    compressed = len(zlib.compress(data,6)) + len(rel.encode("utf-8"))*2 + 112
    if group and used + compressed > 21_800_000: commit()
    used += compressed
    group.append((rel,data))
    sizes[owners.get(rel,"generated")] += compressed
commit()
for old in payload.glob("tex-*.zip"):
    if int(old.stem.split("-")[1]) > volume:
        raise ValueError("Unexpected old volume in build folder: " + str(old))
print("Selected",len(files),"files from",len(packages),"packages", flush=True)
print(sizes.most_common(15),flush=True)
longest = max(files, key=len)
print("Longest archive path",len(longest),longest)
checksums = []
for archive in sorted(payload.glob("tex-*.zip")):
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    checksums.append(digest + "  " + archive.name)
(payload / "SHA256SUMS").write_bytes(("\n".join(checksums) + "\n").encode("ascii"))
print("\n".join(checksums))
