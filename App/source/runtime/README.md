# Portable TeX runtime

The desktop application extracts the sibling runtime ZIP volumes into a local cache. They contain a selected Windows x64 TeX Live 2026 tree with XeLaTeX, pdfLaTeX, BibTeX, dvipdfmx, Kpathsea, fonts, Perl and latexdiff. This directory holds the maintainer’s build tools.

## Rebuild

Install a full Windows x64 TeX Live 2026 distribution with documentation and sources and Python 3.9 or newer. Run the following from the template repository. Use an empty output directory and substitute the path to your TeX Live installation.

```powershell
py -3 App/source/runtime/rebuild.py --repo . --texlive 'C:/texlive/2026' --output 'build/runtime'
```

The script copies the shipped examples to a temporary directory, generates the native graphic-aware latexdiff source, and makes recorder builds of the manuscript, response letter and marked revision. The assembler uses each recorder’s `.fls` list, the installed TeX Live package database and dedicated selections of fonts and runtime tools. It creates disjoint ordinary ZIP archives of at most 22 MB and prints SHA-256 digests. Each member path starts at the runtime root. Extract all volumes into the same newly created folder to reconstruct it.

For new features or extra packages, compile the new example with `xelatex -recorder` or `pdflatex -recorder` from the same full installation and pass its recorder file as a further `--trace` to `assemble.py`. The command below illustrates how to use existing traces.

```powershell
py -3 App/source/runtime/assemble.py --texlive 'C:/texlive/2026' --trace manuscript.fls --trace revision.fls --trace letter.fls --output 'build/runtime'
```

Names, contents and package versions may differ with later TeX Live updates. TeX Live’s generated format files must match the engine versions. Copy the entire rebuilt ZIP set and its generated `SHA256SUMS` file together into `App/payload/` in a new release folder. The application uses the manifest to identify the corresponding cache. Run the packaged application on both example versions after any runtime update.

## Checks

Pass the new archives and repository root to the isolated smoke test. It assembles a temporary runtime and clears inherited TeX search paths. The test compiles the modular manuscript twice with XeLaTeX, the response letter twice with pdfLaTeX, and a citation-bearing native latexdiff example with pdfLaTeX and BibTeX. Check the desktop app’s full submission workflow as a separate integration test.

```powershell
py -3 App/source/runtime/check_runtime.py --repo . --payload 'build/runtime'
```

## Upstream components

The redistribution retains original program and package files, component copyrights and licenses. Manuscript Desk selects a subset of the distribution and supplies portable font and path settings and filename indexes. Report desktop packaging issues to the manuscript template repository.

The archive root includes `LICENSE.TL`, `LICENSE.CTAN`, `RUNTIME-NOTICES.txt` and `RUNTIME-FILES.txt`. The included `tlpkg/tlpobj` records contain the upstream package identifiers, revision numbers, distribution file lists and available licensing metadata. Additional component notices are retained under `texmf-dist/doc`, including the LaTeX Project Public License, GUST Font License, SIL Open Font License and latexdiff’s GPL. Package authors and their notices govern each component.

- TeX Live and Windows build sources. [Project](https://tug.org/texlive/), [source repository](https://tug.org/texlive/svn/), [engine and library sources](https://github.com/TeX-Live/texlive-source), [distribution archives](https://tug.org/historic/systems/texlive/).
- TeX Live’s bundled Perl. [Windows Perl sources and build notes](https://tug.org/svn/texlive/trunk/Master/source/tlperl/), [Perl source archives](https://www.cpan.org/src/).
- LaTeX and document packages. [LaTeX Project](https://www.latex-project.org/), [CTAN catalogue](https://ctan.org/pkg), [LaTeX Project Public License](https://www.latex-project.org/lppl/).
- Native revision markup. [latexdiff source](https://github.com/ftilmann/latexdiff).
- Font projects. The desktop runtime ships Fandol Kai Regular for Chinese typesetting with xeCJK. Its GPL and font exception are recorded in the bundled Fandol notices. [Fandol](https://ctan.org/pkg/fandol), [xeCJK](https://ctan.org/pkg/xecjk), [Latin Modern](https://ctan.org/pkg/lm), [TeX Gyre](https://ctan.org/pkg/tex-gyre), [Libertinus](https://ctan.org/pkg/libertinus-fonts), [AMSFonts](https://ctan.org/pkg/amsfonts).
