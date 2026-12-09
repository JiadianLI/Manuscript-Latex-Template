"""Run isolated local checks of the TeX runtime and both template projects."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", required=True, type=Path)
    parser.add_argument("--payload", required=True, type=Path)
    args = parser.parse_args()
    repo = args.repo.resolve()
    with tempfile.TemporaryDirectory(prefix="mdq") as temp:
        work = Path(temp)
        runtime = work/"rt"
        runtime.mkdir()
        for volume in sorted(args.payload.glob("tex-*.zip")):
            with zipfile.ZipFile(volume) as archive:
                for entry in archive.infolist():
                    if not (runtime/entry.filename).resolve().is_relative_to(runtime):
                        raise ValueError("Invalid archive path: " + entry.filename)
                    archive.extract(entry, runtime)
        bins = runtime/"bin/windows"
        perl = runtime/"tlpkg/tlperl/bin"
        win = Path(os.environ["SystemRoot"])
        env = {key: value for key, value in os.environ.items()
               if not key.startswith(("TEX","BIB","BST","PERL","FONTCONFIG","SELFAUTO","KPSE","OPENTYPEFONTS"))}
        env.update(PATH=os.pathsep.join(map(str,(bins,perl,win/"System32",win))),
                   TEXMFCNF=runtime.as_posix()+";"+(runtime/"texmf-dist/web2c").as_posix(),
                   FONTCONFIG_FILE=(runtime/"texmf-dist/fonts/conf/fonts.conf").as_posix(),
                   XDG_CACHE_HOME=(work/"cache").as_posix(), LC_ALL="C", LANG="C")

        def run(cmd, cwd, save=None):
            print(Path(cmd[0]).name, cmd[-1], flush=True)
            result = subprocess.run([str(x) for x in cmd], cwd=cwd, env=env,
                                    stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=180)
            if result.returncode:
                print((result.stdout+result.stderr).decode("utf-8","replace")[-4000:])
                result.check_returncode()
            if save:
                save.write_bytes(result.stdout)
            return result.stdout.decode("utf-8","replace").strip()

        def compile_tex(directory, program, main_file):
            run([bins/(program+".exe"), "-no-shell-escape", "-recorder", "-interaction=nonstopmode",
                 "-halt-on-error", main_file+".tex"], directory)
            recorder = (directory/(main_file+".fls")).read_text(encoding="utf-8",errors="replace")
            for line in recorder.splitlines():
                if line.startswith("INPUT ") and "/texmf-" in line.lower().replace("\\","/"):
                    path = Path(line[6:]).resolve()
                    if not path.is_relative_to(runtime):
                        raise AssertionError("An external TeX tree supplied " + str(path))

        for name in ("article.cls","xelatex.fmt","texgyreschola-regular.otf","settobox.sty",
                     "xeCJK.sty","FandolKai-Regular.otf","tex-text.tec"):
            category = ["-format=misc fonts"] if name.endswith(".tec") else []
            found = run([bins/"kpsewhich.exe","-engine=xetex",*category,name],work)
            if not Path(found).resolve().is_relative_to(runtime):
                raise ValueError("Unexpected package location: "+found)
        for source, engine, main_file in [(repo/"Manuscript","xelatex","manuscripts"),
                                           (repo/"submission/response letter","pdflatex","main")]:
            directory = work/source.name
            shutil.copytree(source, directory)
            if engine == "xelatex":
                sample = directory/"appendices/additional.tex"
                with sample.open("a",encoding="utf-8") as stream:
                    stream.write("\n\n中文楷体测试。\n")
            compile_tex(directory,engine,main_file)
            if r"\bibdata{" in (directory/(main_file+".aux")).read_text(encoding="utf-8"):
                run([bins/"bibtex.exe",main_file],directory)
            for pass_number in range(2):
                compile_tex(directory, engine, main_file)
            if engine == "xelatex":
                diagnostics=(directory/(main_file+".log")).read_text(encoding="utf-8",errors="replace")
                if "Missing character:" in diagnostics or "undefined citations" in diagnostics or "undefined references" in diagnostics:
                    raise AssertionError("Missing glyph or unresolved citation/reference in the bilingual manuscript.")
            assert (directory/(main_file+".pdf")).read_bytes().startswith(b"%PDF")

        example = work/"sample"
        example.mkdir()
        article = r"""\documentclass{article}
\usepackage[T1]{fontenc}
\usepackage{lmodern,natbib}
\begin{document}
Observers checked the route twice \citep{map}.
\bibliographystyle{plainnat}
\bibliography{sample}
\end{document}
"""
        (example/"new.tex").write_text(article,encoding="utf-8")
        (example/"old.tex").write_text(article.replace("twice","once"),encoding="utf-8")
        (example/"sample.bib").write_text("@book{map,author={Lark, Mira},title={An Invented Map},publisher={Imaginary Press},year={2031}}\n")
        run([perl/"perl.exe",runtime/"texmf-dist/scripts/latexdiff/latexdiff.pl","old.tex","new.tex"],example,example/"diff.tex")
        compile_tex(example,"pdflatex","diff")
        run([bins/"bibtex.exe","diff"],example)
        for pass_number in range(2):
            compile_tex(example,"pdflatex","diff")
        if "undefined" in (example/"diff.log").read_text(errors="replace").lower():
            raise ValueError("Check unresolved references in the example.")
    print("Passed manuscript, response letter, package lookup, native latexdiff, and BibTeX checks.")


if __name__ == "__main__":
    main()
