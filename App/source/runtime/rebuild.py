"""Record repository examples with full TeX Live, then build the smaller desktop runtime."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True, help="Unpacked manuscript template project containing Manuscript/ and submission/")
    parser.add_argument("--texlive", type=Path, required=True, help="Full Windows TeX Live 2026 installation")
    parser.add_argument("--output", type=Path, required=True, help="Empty or new directory for independent ZIP volumes")
    args = parser.parse_args()
    repo = args.repo.resolve()
    tl = args.texlive.resolve()
    output = args.output.resolve()
    if output.exists() and any(output.iterdir()):
        parser.error("--output must name a new or empty directory.")
    env = os.environ.copy()
    env["PATH"] = os.pathsep.join((str(tl/"bin/windows"), str(tl/"tlpkg/tlperl/bin"), env["PATH"]))
    with tempfile.TemporaryDirectory(prefix="mdesk-rt-") as temp:
        work = Path(temp)
        paper = work/"paper"
        letter = work/"letter"
        diff = work/"changes"
        shutil.copytree(repo/"Manuscript", paper)
        shutil.copytree(repo/"submission/response letter", letter)
        subprocess.run([
            sys.executable, str(repo/"submission/latex diff/01_native_diff.py"),
            "--old", str(repo/"submission/latex diff/01_inputs/last submission.zip"),
            "--new", str(paper), "--output", str(diff)
        ], env=env, check=True)
        traces = []
        for folder, engine, document in [(paper,"xelatex","manuscripts"),(diff,"xelatex","Revision_Records"),(letter,"pdflatex","main")]:
            for pass_number in range(3):
                command = [str(tl/"bin/windows"/(engine+".exe")), "-no-shell-escape", "-recorder",
                           "-interaction=nonstopmode","-halt-on-error", document+".tex"]
                result = subprocess.run(command, cwd=folder, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                if result.returncode:
                    print(result.stdout.decode("utf-8", errors="replace")[-5000:])
                    result.check_returncode()
                if pass_number==0 and r"\bibdata{" in (folder/(document+".aux")).read_text(encoding="utf-8"):
                    subprocess.run([str(tl/"bin/windows/bibtex.exe"),document],cwd=folder,env=env,check=True)
            traces.extend(["--trace", str(folder/(document+".fls"))])
        subprocess.run([sys.executable, str(Path(__file__).with_name("assemble.py")), "--texlive", str(tl),
                        "--output", str(output), *traces], env=env, check=True)


if __name__ == "__main__":
    main()
