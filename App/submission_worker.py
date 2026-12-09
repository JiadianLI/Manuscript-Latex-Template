"""Local desktop entry point for the template's native diff and flatten scripts."""
import argparse
import importlib.util
import os
from pathlib import Path, PureWindowsPath
import re
import shutil
import stat
import subprocess
import sys
import tempfile
from zipfile import ZIP_DEFLATED, ZipFile


def load_script(name, path):
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise ValueError(f"Missing project script: {path}")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def source_main(path, unpack):
    path = path.resolve(strict=True)
    if path.is_file() and path.suffix.lower() == ".tex":
        return path
    if path.is_file() and path.suffix.lower() == ".zip":
        unpack.mkdir()
        with ZipFile(path) as archive:
            items = archive.infolist()
            if len(items) > 20000 or sum(x.file_size for x in items) > 2 * 1024 ** 3:
                raise ValueError("The source ZIP exceeds the 2 GiB / 20,000 entry extraction limit.")
            seen = set()
            for item in items:
                name = item.filename.replace("\\", "/")
                parts = name.rstrip("/").split("/")
                if (not name or any(p in ("", ".", "..") or p.endswith((".", " "))
                                    or ":" in p or PureWindowsPath(p).is_reserved() for p in parts)
                        or stat.S_ISLNK(item.external_attr >> 16)):
                    raise ValueError(f"Invalid source ZIP entry: {name}")
                file = unpack.joinpath(*parts)
                if not file.resolve().is_relative_to(unpack.resolve()):
                    raise ValueError(f"Invalid source ZIP path: {name}")
                key = str(file).casefold()
                if key in seen:
                    raise ValueError(f"Duplicate source ZIP entry: {name}")
                seen.add(key)
                if item.is_dir():
                    file.mkdir(parents=True, exist_ok=True)
                else:
                    file.parent.mkdir(parents=True, exist_ok=True)
                    with archive.open(item) as src, file.open("xb") as dst:
                        shutil.copyfileobj(src, dst)
        path = unpack
    if not path.is_dir():
        raise ValueError(f"Select a source .tex file, folder, or .zip: {path}")
    candidates = []
    ignored = {"submission", "app", ".git", "__macosx"}
    for directory, children, files in os.walk(path, followlinks=False):
        children[:] = [c for c in children if c.casefold() not in ignored]
        for name in files:
            file = Path(directory) / name
            if file.suffix.casefold() == ".tex" and re.search(
                    r"(?m)^\s*\\documentclass\b", file.read_text(encoding="utf-8-sig")):
                candidates.append(file)
    if len(candidates) != 1:
        raise ValueError(f"Found {len(candidates)} main documents. Select a specific main .tex file.")
    return candidates[0]


class Tools:
    def __init__(self, tree, cache, chinese):
        if tree is not None:
            tree = tree.resolve(strict=True)
        self.tree = tree
        self.chinese = chinese
        self.env = os.environ.copy()
        if tree is not None:
            # Use only this TeX tree, its programs, and the Windows system binaries.
            for key in list(self.env):
                if key.upper().startswith(("TEX", "MIKTEX", "KPSE", "BIBINPUTS", "BSTINPUTS",
                                           "PERL5", "FONTCONFIG_", "VARTEXFONTS", "T1FONTS",
                                           "TTFONTS", "OPENTYPEFONTS")):
                    self.env.pop(key)
            bindir = tree / "bin" / "windows"
            perl = tree / "tlpkg/tlperl/bin"
            win = Path(os.environ["SystemRoot"])
            self.env["PATH"] = os.pathsep.join(map(str, [bindir, perl, win / "System32", win]))
            self.env["TEXMFCNF"] = os.pathsep.join(p.as_posix() for p in [tree, tree / "texmf-dist/web2c"])
            self.env["FONTCONFIG_FILE"] = (tree / "texmf-dist/fonts/conf/fonts.conf").as_posix()
            self.env["XDG_CACHE_HOME"] = cache.as_posix()
            self.env["TEXMFROOT"] = tree.as_posix()
            self.env["TEXMFDIST"] = (tree / "texmf-dist").as_posix()
            self.env["TEXMFSYSVAR"] = (tree / "texmf-var").as_posix()
            self.env["TEXMFSYSCONFIG"] = (tree / "texmf-config").as_posix()
            self.env["TEXMFLOCAL"] = (tree / "texmf-local").as_posix()
            for name, leaf in (("TEXMFHOME", "home"), ("TEXMFVAR", "var"),
                               ("TEXMFCONFIG", "config"), ("TEXMFCACHE", "var")):
                self.env[name] = str(cache / leaf)
                (cache / leaf).mkdir(parents=True, exist_ok=True)
        self.env["openin_any"] = "p"
        self.env["openout_any"] = "p"
        self.env["shell_escape"] = "f"

    def phase(self, en, zh):
        print(zh if self.chinese else en, flush=True)

    def executable(self, name):
        if self.tree is None:
            exe = shutil.which(name, path=self.env["PATH"])
        else:
            exe = self.tree / "bin/windows" / (name + ".exe")
        if not exe or not Path(exe).is_file():
            raise FileNotFoundError(f"Missing TeX tool: {name}")
        return str(exe)

    def run(self, args, directory, log, output=None):
        # File arguments and executable paths always travel as separate arguments.
        with log.open("wb") as diagnostic:
            if output is None:
                result = subprocess.run(args, cwd=directory, env=self.env, stdin=subprocess.DEVNULL,
                                        stdout=diagnostic, stderr=subprocess.STDOUT, timeout=480)
            else:
                with output.open("wb") as stream:
                    result = subprocess.run(args, cwd=directory, env=self.env, stdin=subprocess.DEVNULL,
                                            stdout=stream, stderr=diagnostic, timeout=480)
        if result.returncode:
            lines = log.read_bytes().decode("utf-8", "replace").splitlines()
            match = next((i for i, line in enumerate(lines)
                          if re.search(r"\.tex:\d+:|^! |^xdvipdfmx:fatal:", line)), None)
            excerpt = lines[match:match + 8] + ["…"] if match is not None else []
            message = "\n".join(excerpt + lines[-16:])
            raise RuntimeError(f"{Path(args[0]).name} ({result.returncode})\n{message}")

    def compile(self, directory, filename, engine, log):
        base = (directory / filename).with_suffix("")
        engine_args = [self.executable(engine), "-no-shell-escape", "-interaction=nonstopmode",
                       "-file-line-error", "-halt-on-error", filename]
        state = None
        bib_key = None
        for _ in range(6):
            self.run(engine_args, directory, log)
            aux = (directory / (base.name + ".aux")).read_text(encoding="utf-8", errors="replace")
            bcf = directory / (base.name + ".bcf")
            if bcf.is_file() and bcf.read_bytes() != bib_key:
                bib_key = bcf.read_bytes()
                self.run([self.executable("biber"), base.name], directory, log)
                continue
            directives = re.findall(r"(?m)^\\(?:citation|bibdata|bibstyle)\{[^\n]+", aux)
            if not bcf.is_file() and any(x.startswith(r"\bibdata{") for x in directives) and directives != bib_key:
                self.run([self.executable("bibtex"), base.name], directory, log)
                bib_key = directives
                continue
            # Compare data files actually read on the next pass, including hyperref's .out.
            data_files = [directory / (base.name + ext) for ext in (".aux", ".toc", ".out", ".lof", ".lot")]
            new_state = tuple(file.read_bytes() if file.is_file() else b"" for file in data_files)
            if state == new_state:
                break
            state = new_state
        else:
            raise RuntimeError(f"Cross-references did not settle after six LaTeX passes: {filename}")

    def native_command(self, args, directory, log, output=None):
        if args[0] == "latexdiff":
            self.phase("Comparing manuscript revisions…", "正在比较新旧稿件…")
            if self.tree is None:
                program = [self.executable("latexdiff")]
            else:
                perl = self.tree / "tlpkg/tlperl/bin/perl.exe"
                script = self.tree / "texmf-dist/scripts/latexdiff/latexdiff.pl"
                if perl.is_file() and script.is_file():
                    program = [str(perl), str(script)]
                else:
                    program = [self.executable("latexdiff")]
            self.run(program + args[1:], directory, log, output)
        elif args[0] == "latexmk":
            self.phase("Typesetting the revision PDF…", "正在编译修订对照 PDF…")
            engine = "xelatex" if "-xelatex" in args else "lualatex" if "-lualatex" in args else "pdflatex"
            self.compile(directory, args[-1], engine, log)
        else:
            raise ValueError(f"Unrecognized native tool request: {args[0]}")


def safe_publish(source, output):
    # A failed job cannot truncate a previous successful download.
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=output.parent, prefix=".msdesk-", delete=False) as handle:
        part = Path(handle.name)
    try:
        shutil.copyfile(source, part)
        part.replace(output)
    finally:
        part.unlink(missing_ok=True)


def apply_kai_default(main):
    """Supply the project's CJK default to an unconfigured Chinese manuscript copy."""
    def active(text):
        return re.sub(r"(?m)(?<!\\)%[^\r\n]*", lambda match: " " * len(match[0]), text)

    explicit = re.compile(r"\\(?:setCJKmainfont|CJKfontspec)\b|(?:fontset|CJKmainfont)\s*=")
    original = main.read_text(encoding="utf-8-sig")
    source = active(original)
    if explicit.search(source):
        return
    has_chinese = False
    for file in main.parent.rglob("*.tex"):
        content = source if file == main else active(file.read_text("utf-8-sig",errors="replace"))
        if explicit.search(content):
            return
        if re.search(r"[\u3400-\u9fff\U00020000-\U0002ffff]", content):
            has_chinese = True
    begin = re.search(r"\\begin\s*\{\s*document\s*\}", source)
    if has_chinese and begin:
        setup = "\n" + r"\usepackage{xeCJK}" + "\n" + "\n".join(
            "\\" + family + "[AutoFakeBold=2,AutoFakeSlant=.17]{FandolKai-Regular.otf}"
            for family in ("setCJKmainfont","setCJKsansfont","setCJKmonofont")) + "\n"
        main.write_text(original[:begin.start()] + setup + original[begin.start():],encoding="utf-8")


def compile_manuscript(tools, main, work, output):
    """Build the author's modular project in a private, fresh copy."""
    destination = work / "manuscript"
    build_suffixes = (".aux", ".log", ".fls", ".fdb_latexmk", ".synctex.gz", ".toc", ".out", ".xdv",
                      ".bcf", ".run.xml", ".blg", ".lof", ".lot")
    def ignore(directory, entries):
        return [name for name in entries if name.startswith(".git") or name in {"__pycache__", "__MACOSX"}
                or name.endswith(build_suffixes)
                or (Path(directory)==main.parent and name==main.with_suffix(".pdf").name)]
    shutil.copytree(main.parent, destination, ignore=ignore)
    apply_kai_default(destination / main.name)
    tools.phase("Compiling with XeLaTeX…", "正在使用 XeLaTeX 编译…")
    tools.compile(destination, main.name, "xelatex", work / "compile.log")
    pdf = destination / main.with_suffix(".pdf").name
    if not pdf.is_file() or pdf.stat().st_size == 0:
        raise RuntimeError("XeLaTeX did not produce a manuscript PDF.")
    safe_publish(pdf, output)


def run(args):
    scripts = args.project / "submission"
    flatten = load_script("desktop_flatten", scripts / "flatten subfile/01_flatten.py")
    flatten.print = lambda *args: None  # The desktop UI reports its own phases and output name.
    current = args.current.resolve(strict=True)
    output = args.output.resolve()
    if current == output or (args.previous is not None and args.previous.resolve() == output):
        raise ValueError("Choose an output different from your source.")
    if args.previous is None and args.mode == "diff":
        raise ValueError("Select the previous manuscript.")
    with tempfile.TemporaryDirectory(prefix="msdesk-") as scratch:
        work = Path(scratch)
        tools = Tools(args.tex_root, work / "cache", args.lang == "zh")
        if args.mode == "compile":
            compile_manuscript(tools, source_main(current, work / "source"), work, output)
            return
        if args.mode != "diff":
            tools.phase("Expanding manuscript subfiles…", "正在展开稿件子文件…")
            main = source_main(current, work / "input")
            dest = work / "flat"
            flatten.flatten(main, dest)
            if args.mode == "flat-tex":
                safe_publish(dest / main.name, output)
            else:
                bundle = work / "flattened.zip"
                with ZipFile(bundle, "w", ZIP_DEFLATED, compresslevel=6) as archive:
                    for file in sorted(dest.rglob("*")):
                        if file.is_file():
                            archive.write(file, file.relative_to(dest).as_posix())
                safe_publish(bundle, output)
            return
        native = load_script("desktop_native", scripts / "latex diff/01_native_diff.py")
        native.print = lambda *args: None
        native.command = tools.native_command

        def prepare(path, scratch_dir, side, engine):
            main = source_main(path, scratch_dir / (side + "-input"))
            dest = scratch_dir / side
            flatten.flatten(main, dest)
            source = (dest / main.name).read_text("utf-8-sig")
            magic = re.search(r"(?im)^\s*%\s*!\s*tex\s+(?:program|ts-program)\s*=\s*(xelatex|lualatex|pdflatex)\b", source)
            uses_unicode = re.search(r"\\usepackage\s*(?:\[[^\]]*\])?\s*\{[^}]*\b(?:fontspec|unicode-math)\b", source) or r"\setmainfont" in source
            engine = engine or (magic[1].lower() if magic else "xelatex" if uses_unicode else "pdflatex")
            tools.compile(dest, main.name, engine, scratch_dir / (side + "-compile.log"))
            return dest, main.name, engine

        native.prepare = prepare
        tools.phase("Typesetting the current and previous manuscripts…", "正在编译新旧两版稿件…")
        native.native(args.previous.resolve(strict=True), current, work / "finished", None, None)
        safe_publish(work / "finished/Revision_Records.pdf", output)


if __name__ == "__main__":
    # -I isolates the embedded runtime. Select UTF-8 explicitly for redirected output on Windows.
    sys.stdout.reconfigure(encoding="utf-8", errors="replace", line_buffering=True)
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["compile", "diff", "flat-zip", "flat-tex"])
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--current", required=True, type=Path)
    parser.add_argument("--previous", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--tex-root", type=Path)
    parser.add_argument("--lang", choices=["en", "zh"], default="en")
    try:
        run(parser.parse_args())
    except Exception as error:
        print(error, file=sys.stderr)
        sys.exit(1)
