"""Create a native latexdiff comparison from two trusted local manuscript projects."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from zipfile import ZipFile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
FLATTEN = HERE.parent / "flatten subfile" / "01_flatten.py"
ENTRY = re.compile(r"(?m)^\\(harvarditem|bibitem)(?![A-Za-z])")
GRAPHIC = re.compile(r"(\\includegraphics\s*(?:\[[^\]]*\]\s*)?\{)([^{}]+)(\})")


def read(path):
    return path.read_text(encoding="utf-8-sig")


def write(path, text):
    with path.open("w", encoding="utf-8", newline="\n") as stream:
        stream.write(text)


def command(args, directory, log, output=None):
    with log.open("wb") as err:
        if output is None:
            result = subprocess.run(args, cwd=directory, stdout=err, stderr=subprocess.STDOUT)
        else:
            with output.open("wb") as stream:
                result = subprocess.run(args, cwd=directory, stdout=stream, stderr=err)
    if result.returncode:
        lines = log.read_bytes().decode("utf-8", "replace").splitlines()
        errors = [i for i,line in enumerate(lines) if re.search(r"\.tex:\d+:|^! ",line)]
        tail = (lines[errors[0]:errors[0]+6] + [""] if errors else []) + lines[-22:]
        raise RuntimeError(" ".join(map(str, args)) + "\n" + "\n".join(tail))


def find_main(path, temp):
    if path.suffix.lower() == ".tex" and path.is_file():
        return path
    if path.is_file() and path.suffix.lower() == ".zip":
        temp.mkdir()
        with ZipFile(path) as archive:
            for entry in archive.infolist():
                target = (temp / entry.filename.replace("\\", "/")).resolve()
                if not target.is_relative_to(temp) or ":" in entry.filename:
                    raise ValueError(f"Invalid ZIP path: {entry.filename}")
            archive.extractall(temp)
        path = temp
    if not path.is_dir():
        raise ValueError(f"Can't find source at {path}")
    candidates = [p for p in path.rglob("*.tex")
                  if not any(x.lower().lstrip("_") == "submission" for x in p.relative_to(path).parts[:-1])
                  and re.search(r"(?m)^\s*\\documentclass\b", read(p))]
    if len(candidates) != 1:
        raise ValueError(f"Expected one main document, found {len(candidates)}; pass the main .tex file explicitly.")
    return candidates[0]


def prepare(path, work, side, engine):
    main = find_main(path, work / (side + "-input"))
    flat = work / side
    command([sys.executable, str(FLATTEN), "--main", str(main), "--output", str(flat)], work, work / (side + "-flatten.log"))
    source = read(flat / main.name)
    selected = engine or ("xelatex" if r"\usepackage{fontspec}" in source or r"\setmainfont" in source else "pdflatex")
    flag = "-pdf" if selected == "pdflatex" else "-" + selected
    command(["latexmk", flag, "-interaction=nonstopmode", "-halt-on-error", "-file-line-error", main.name],
            flat, work / (side + "-compile.log"))
    return flat, main.name, selected


def take(text, pos, op="{", cl="}"):
    while pos < len(text) and text[pos].isspace():
        pos += 1
    if pos >= len(text) or text[pos] != op:
        raise ValueError(f"Expected {op!r} near {text[pos:pos+50]!r}")
    brace_depth = 0
    depth = 1
    for i in range(pos + 1, len(text)):
        c = text[i]
        if i and text[i-1] == "\\":
            continue
        if op == "[":
            brace_depth += int(c == "{") - int(c == "}")
            if brace_depth:
                continue
        depth += int(c == op) - int(c == cl)
        if not depth:
            return text[pos + 1:i], i + 1
    raise ValueError("Unclosed " + op)


def bib_records(flat, main):
    bbl = (flat / main).with_suffix(".bbl")
    if not bbl.exists():
        return {}
    text = read(bbl)
    matches = list(ENTRY.finditer(text))
    records = {}
    for index, mat in enumerate(matches):
        i = mat.end()
        while text[i].isspace():
            i += 1
        if text[i] == "[":
            _, i = take(text, i, "[", "]")
        for _ in range(3 if mat[1] == "harvarditem" else 1):
            key, i = take(text, i)
        end = matches[index+1].start() if index+1 < len(matches) else text.index(r"\end{thebibliography}", i)
        if key in records:
            raise ValueError(f"Duplicate bibliography key {key} in {bbl}")
        records[key] = (text[mat.start():i], text[i:end].strip())
    if not records and r"\bibitem" in text:
        raise ValueError(f"Unrecognized bibliography entries in {bbl}")
    return records


def bib_data(directory):
    """Ignore field order, capitalization of field names and whitespace for comparison."""
    files = list(directory.glob("*.bib"))
    raw = read(files[0]) if files else ""
    values = {}
    for m in re.finditer(r"(?im)^\s*@([a-z]+)\s*\{([^,{}]+),", raw):
        key = m[2].strip()
        full, _ = take(raw, raw.index("{",m.start()))
        fields = re.split(r"(?im)(?:^|,)\s*([A-Za-z]\w*)\s*=\s*", full[full.find(",")+1:])
        values[key] = (m[1].lower(),sorted((k.lower(), re.sub(r"\s+"," ", v.strip().rstrip(",").strip()))
                                        for k,v in zip(fields[1::2], fields[2::2])))
    return values


def order_keys(old, new):
    keys = list(new)
    previous = list(old)
    for i, key in enumerate(previous):
        if key not in new:
            following = next((k for k in previous[i+1:] if k in new), None)
            keys.insert(keys.index(following) if following else len(keys), key)
    return keys


def bibliography(old, new, databases):
    """Use a common entry skeleton so words can never match across two citation keys."""
    definitions = {}
    versions = [[], []]
    for key in order_keys(old, new):
        header = (new.get(key) or old[key])[0]
        for i, records in enumerate([old, new]):
            versions[i].append(header)
            if key not in records:
                continue
            payload = records[key][1]
            if i == 0 and key in new and key in databases[0] and databases[0][key] == databases[1].get(key):
                payload = new[key][1]
            # Protect each entry as one safe command. There is no text matching
            # within, or between, formatted author/title/year records.
            token = sha256((key + "\0" + payload).encode()).hexdigest()[:24]
            definitions[token] = payload
            versions[i].append(r"\NativeReference{" + token + "}")
    support = [r"\providecommand{\bysame}{\rule[.5ex]{2em}{.3pt}}",
               r"\providecommand{\harvardand}{and}",
               r"\newcommand{\NativeReference}[1]{{\rmfamily\csname nativebib#1\endcsname}}"]
    for token,payload in definitions.items():
        support.append(r"\expandafter\def\csname nativebib"+token+r"\endcsname{"+payload+"}")
    bodies = [r"\begin{thebibliography}{xxx}"+"\n\n"+"\n\n".join(lines)+"\n"+r"\end{thebibliography}" for lines in versions]
    return "\n".join(support), bodies


def source_labels(flat, main):
    aux = read((flat / main).with_suffix(".aux"))
    result = {}
    for m in re.finditer(r"(?m)^\\newlabel\{([^{}]+)\}\{\{",aux):
        number, end = take(aux,m.end()-1)
        page, _ = take(aux,end)
        result[m[1]] = (number,page)
    return result


def protect_tables(body, assets):
    # A tabular alignment is one structural object. Diffing individual '&'
    # and row terminators can mix incompatible column counts or break TeX.
    # Retain both actual alignments as native latexdiff-safe commands.
    scan = re.sub(r"(?m)(?<!\\)%[^\n]*", lambda m: " " * len(m[0]), body)
    pattern = r"\\(begin|end)\{(tabular\*?|tabularx|longtable)\}"
    stack = []
    replacements = []
    for match in re.finditer(pattern,scan):
        if match[1] == "begin":
            stack.append((match[2], match.start()))
        else:
            if not stack or stack[-1][0] != match[2]:
                raise ValueError("Unbalanced alignment: " + match[0])
            _, start = stack.pop()
            if stack:
                continue
            contents = body[start:match.end()]
            token = sha256(contents.encode()).hexdigest()[:24]
            if match[2] != "longtable":
                contents = r"\adjustbox{max width=\linewidth}{" + contents + "}"
            write(assets / ("table-" + token + ".tex"), contents)
            replacements.append((start, match.end(), r"\NativeTable{" + token + "}"))
    if stack:
        raise ValueError("Unclosed tabular alignment")
    for a,b,replacement in reversed(replacements):
        body = body[:a] + replacement + body[b:]
    return body


def protect_floats(body, assets, labels):
    # A figure or table plus its caption, notes and panels is a single unit.
    # Otherwise latexdiff can put both versions' grids/panels inside ONE
    # unbreakable float, clipping the lower rows at the page boundary.
    scan = re.sub(r"(?m)(?<!\\)%[^\n]*", lambda m: " " * len(m[0]), body)
    pattern = r"\\begin\{(figure\*?|table\*?)\}(?:\s*\[[^\]]*\])?(.*?)\\end\{\1\}"
    for match in reversed(list(re.finditer(pattern, scan, re.S))):
        kind = match[1].rstrip("*")
        contents = body[match.start(2):match.end(2)]
        # Source landscape floats can intentionally use 1.5\textwidth of
        # the portrait body. Here the minipage already spans the rotated
        # page width. Cap those relative widths at the available block.
        contents = re.sub(r"(?<![\w.])(\d+(?:\.\d+)?)\s*\\(?:textwidth|linewidth)\b",
                          lambda m: r"\linewidth" if float(m[1]) > 1 else m[0], contents)
        keys = re.findall(r"\\label\{([^{}]+)\}", contents)
        number = next((labels[k][0] for k in keys if k in labels
                       and re.fullmatch(r"(?:[A-Z]\.)?\d+", labels[k][0])), "")
        contents = re.sub(r"\\label\{[^{}]+\}", "", contents)
        source_number = r"\renewcommand{\the"+kind+"}{"+number+"}" if number else ""
        contents = (r"\begingroup\centering\noindent" + "\n"
                    + r"\begin{adjustbox}{max totalsize={\linewidth}{.90\textheight}}"
                    + r"\begin{minipage}{\linewidth}\normalsize" + "\n"
                    + source_number + r"\captionsetup{type="+kind+"}" + "\n"
                    + contents + "\n" + r"\end{minipage}\end{adjustbox}\par\endgroup")
        token = sha256(contents.encode()).hexdigest()[:24]
        write(assets / ("float-" + token + ".tex"), contents)
        body = body[:match.start()] + r"\NativeFloat{"+token+"}" + body[match.end():]
    return body


def normalize_body(text, flat, main, assets, bib):
    # Evaluate the named boolean switch in working copies e.g. a two-branch
    # anonymous title page. Retain unknown TeX conditionals as written.
    preamble, body = text.split(r"\begin{document}", 1)
    for switch in re.findall(r"\\newif\\if([A-Za-z]+)", preamble):
        # Settings inside a \newcommand body take effect only when called.
        # In particular, an available anonymization macro need not be active.
        top_level = []
        depth = 0
        for line in preamble.splitlines():
            line = re.sub(r"(?<!\\)%.*", "", line)
            if depth == 0:
                top_level.append(line)
            depth += len(re.findall(r"(?<!\\)\{",line)) - len(re.findall(r"(?<!\\)\}",line))
        setting = re.findall(r"(?m)^[ \t]*\\"+switch+r"(true|false)\b","\n".join(top_level))
        if not setting:
            continue
        pattern=r"\\if"+switch+r"\b((?:(?!\\(?:if[A-Za-z@]*|else|fi)\b)[\s\S])*?)(?:\\else\b((?:(?!\\(?:if[A-Za-z@]*|fi)\b)[\s\S])*?))?\\fi\b"
        body=re.sub(pattern,lambda m: m[1] if setting[-1]=="true" else m[2] or "",body)
    # TeX assignments may not have latexdiff formatting between the register
    # and the integer. These line-break preferences have no manuscript text.
    body = re.sub(r"\\interlinepenalty\s*=\s*-?\d+\b", "", body)
    body = re.sub(r"\\(?:begin|end)\{centeredpageblock\}", "", body)
    label = source_labels(flat,main)
    def ref(m):
        if m[2] not in label:
            return m[0]
        return label[m[2]][1 if m[1] == "pageref" else 0] if m[1] != "eqref" else "("+label[m[2]][0]+")"
    body = re.sub(r"\\(eqref|ref|pageref)\{([^{}]+)\}",ref,body)
    def float_ref(m):
        if m[2] not in label:
            return m[0]
        return r"\par\smallskip{\centering\small\bfseries ["+("Figure" if m[1]=="f" else "Table")+" "+label[m[2]][0]+r" is about here]\par}\smallskip"
    body = re.sub(r"\\FloatAboutHere\{([tf])\}\{([^{}]+)\}",float_ref,body)
    def graphic(m):
        name = m[2].strip('" ')
        path = flat / name
        if not path.is_file():
            return m[0]  # e.g. commented optional source or a graphic macro
        hashed = sha256(path.read_bytes()).hexdigest()[:24] + path.suffix.lower()
        if not (assets/hashed).exists():
            shutil.copyfile(path, assets/hashed)
        return m[1]+"assets/"+hashed+m[3]
    body=GRAPHIC.sub(graphic,body)
    body=protect_floats(body, assets, label)
    body=re.sub(r"\\bibliography\{[^{}]+\}",lambda _:bib,body)
    body=re.sub(r"\\bibliographystyle\{[^{}]+\}","",body)
    return protect_tables(body, assets)


def native(old, new, dest, engine_old, engine_new):
    with tempfile.TemporaryDirectory(prefix=".native-",dir=str(dest.parent)) as tmp:
        work = Path(tmp).resolve()
        with ThreadPoolExecutor(2) as pool:
            jobs=[pool.submit(prepare, p, work, name, engine) for p,name,engine in
                  [(old,"old",engine_old),(new,"new",engine_new)]]
            clean=[j.result() for j in jobs]
        result=work/"result"
        assets=result/"assets"
        assets.mkdir(parents=True)
        originals=[read(d/m) for d,m,_ in clean]
        records=[bib_records(d,m) for d,m,_ in clean]
        support,bibs=bibliography(*records,[bib_data(d) for d,m,e in clean])
        table_macro = r"""\RequirePackage{adjustbox,caption}
% CFONT's text font switches are only for prose. Preserve the document's
% math alphabet inside align/equation instead of selecting a text font.
\ifdefined\setsansfont
  \setsansfont{LibertinusSans-Regular.otf}[
    BoldFont=LibertinusSans-Bold.otf,ItalicFont=LibertinusSans-Italic.otf]
\fi
\providecommand{\DIFaddtex}[1]{{\color{blue}\ifmmode\else\sffamily\fi #1}}
\providecommand{\DIFdeltex}[1]{{\color{red}\ifmmode\else\scriptsize\fi #1}}
\newcommand{\NativeFloat}[1]{\par\addvspace{.7\baselineskip}%
  \noindent\input{assets/float-#1.tex}\par\addvspace{.7\baselineskip}}
\newcommand{\NativeTable}[1]{%
  \ifinner\else\par\noindent\fi
  \input{assets/table-#1.tex}%
  \ifinner\else\par\fi}"""
        write(result/"references-native.tex",support+"\n"+table_macro)
        preamble=originals[1].split(r"\begin{document}",1)[0]+"\n"+r"\input{references-native.tex}"+"\n"
        for idx,(directory,main,_) in enumerate(clean):
            body=normalize_body(originals[idx],directory,main,assets,bibs[idx])
            write(result/(["old.tex","new.tex"][idx]),preamble+r"\begin{document}"+body)
        # Only layout/bibliography preparation occurs before this command.
        # The published marked TeX is the unedited stdout of native latexdiff.
        opts=["--encoding=utf8","--type=CFONT","--no-label","--math-markup=whole",
              "--graphics-markup=both","--disable-auto-mbox",
              "--append-safecmd=NativeReference,NativeTable,NativeFloat"]
        command(["latexdiff",*opts,"old.tex","new.tex"],result,work/"latexdiff.log",result/"Revision_Records.tex")
        engine=clean[1][2]
        flag="-pdf" if engine=="pdflatex" else "-"+engine
        command(["latexmk",flag,"-interaction=nonstopmode","-file-line-error","-halt-on-error","Revision_Records.tex"],
                result,work/"compile.log")
        log=read(result/"Revision_Records.log")
        if re.search(r"(?:Citation|Reference) \x60[^']+' .*undefined|There were undefined (?:references|citations)",log):
            raise RuntimeError("Unresolved citation or cross-reference. Check the two clean source manuscripts.")
        # Do not publish a partial file on an error, or touch user documents.
        if dest.exists():
            allowed={"Revision_Records.tex","Revision_Records.pdf","assets","references-native.tex"}
            if set(p.name for p in dest.iterdir())-allowed or not (dest/"Revision_Records.tex").is_file():
                raise ValueError(f"Output exists and is not a previous generated result: {dest}")
        staged=work/"ready"
        staged.mkdir()
        for name in ("Revision_Records.tex","Revision_Records.pdf","references-native.tex"):
            shutil.copyfile(result/name,staged/name)
        shutil.copytree(assets, staged/"assets")
        backup=work/"previous"
        if dest.exists():
            dest.rename(backup)
        try:
            staged.rename(dest)
        except OSError:
            if backup.exists():
                backup.rename(dest)
            raise
        print(dest/"Revision_Records.pdf")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--old",type=Path,default=HERE/"01_inputs/last submission.zip")
    parser.add_argument("--new",type=Path,default=ROOT / "Manuscript")
    parser.add_argument("--output",type=Path,default=HERE/"02_native")
    for side in ("old","new"):
        parser.add_argument("--engine-"+side,choices=("pdflatex","xelatex","lualatex"))
    args=parser.parse_args()
    out=args.output.resolve()
    out.parent.mkdir(parents=True,exist_ok=True)
    native(args.old.resolve(),args.new.resolve(),out,args.engine_old,args.engine_new)


if __name__=="__main__":
    main()
