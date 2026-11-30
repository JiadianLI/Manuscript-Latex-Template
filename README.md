# Modular LaTeX manuscript template

[English](#english) · [中文](#中文)

## English

Write the paper in separate files, submit it as a single TeX source, and show an editor what changed since the last submission. The template includes a short, editable example with a title page, abstract, main section, table, figure and appendix.

### Open and compile

Extract the archive. Open the folder containing `manuscripts.tex` in File Explorer. Type `cmd` in the address bar and press Enter. With a full TeX Live installation on your path, run

```cmd
latexmk -xelatex manuscripts.tex
```

Open `manuscripts.pdf` in the same folder. For Overleaf, upload the archive, choose `manuscripts.tex` as the main document, and select XeLaTeX. To start writing, replace the title, author, affiliation, abstract, keywords and JEL codes in the main file. Replace the placeholder text and exhibits in the four folders below.

| File or folder | What goes here |
| --- | --- |
| `manuscripts.tex` | Main document, preamble, title page and order of sections |
| `manuscripts.bib` | Your references, initially empty |
| `references.bst` | BibTeX formatting style |
| `sections/` | Main text and the file that lays out the exhibits |
| `appendices/` | Appendix text |
| `tables/` | Editable LaTeX tables |
| `figures/` | Figure files |
| `submission/` | Two local workflows, each with instructions, code and generated output |

The preamble sets A4 paper, one-inch margins, TeX Gyre Schola and 1.5 line spacing. It also supplies the caption and note styles, full-page exhibit layout, in-text exhibit placement markers and appendix numbering. To enable the bibliography, add a BibTeX record to `manuscripts.bib`, cite its key in the text and change `\showreferencesfalse` to `\showreferencestrue` in the main file.

### Prepare a submission

1. **Flatten subfiles.** Run the command in [the flatten guide](submission/flatten%20subfile/00_CMD.md). The program expands active TeX inputs recursively, copies the figures and bibliography files, and rewrites their paths. The resulting folder contains one main TeX file, one BIB, one BST and the figures actually used. Compile the entire flat folder with the same XeLaTeX command.
2. **Create a revision record.** Follow [the latexdiff guide](submission/latex%20diff/00_CMD.md) to compare a previous submission with the current draft. This produces the native marked TeX and its PDF. The example includes an earlier fictional draft so that you can try the command before using it on a paper.

The numbered names in both workflows show the order: **00** contains the commands and instructions, **01** contains code or input, and **02** contains the generated result. Keep your working edits in the modular source. The archived example was compiled in modular and flat form. Both four-page PDFs had identical file hashes, text positions and page renderings at 144 dpi.

### Bibliography style credit

`references.bst` is the supplied copy of the `econ-econometrica` style from Shiro Takeda’s `econ-bst`, version 3.3.1, distributed here under a different filename. Its original copyright notice and LaTeX Project Public License 1.3c-or-later terms are retained in the file.

## 中文

这套模板用于分文件写作、生成投稿所需的单一 TeX 主文件，以及对照上一轮投稿生成修订记录。模板内有可替换的标题页、摘要、正文、表、图和附录。

### 开始写作

完整解压后，打开有 `manuscripts.tex` 的文件夹。在文件资源管理器地址栏输入 `cmd` 并按回车。在已安装完整 TeX Live 的电脑上运行

```cmd
latexmk -xelatex manuscripts.tex
```

同一文件夹下的 `manuscripts.pdf` 就是编译结果。使用 Overleaf 时，上传 ZIP，把主文件设为 `manuscripts.tex`，编译器选 XeLaTeX。

在主文件中填写标题、作者、单位、摘要、关键词和 JEL 代码。`sections/` 放正文，`appendices/` 放附录，`tables/` 放 LaTeX 表格，`figures/` 放图片。主文件保留了 A4 版心、一英寸页边距、TeX Gyre Schola 字体、1.5 倍行距，以及图表标题、注记、整页图表、正文插入提示和附录编号的设置。

`manuscripts.bib` 是待填的文献库。添加第一条记录后，在正文引用它的键，并将主文件里的 `\showreferencesfalse` 改成 `\showreferencestrue`。排版样式在 `references.bst` 中，原作者为 Shiro Takeda，版权和许可说明见文件头。

### 准备投稿

1. **合并 TeX 子文件。** 打开[合并说明](submission/flatten%20subfile/00_CMD.md)，按其中的 CMD 命令操作。程序逐层展开正文、表格和附录，把实际使用的图片及参考文献文件复制到同一个输出目录，并更新路径。整套目录可单独编译。
2. **制作原生修订对照。** 打开[修订对照说明](submission/latex%20diff/00_CMD.md)，按步骤指定上次投稿与此次稿件。输出包括 latexdiff 生成的标记源码和 PDF。可以先用随附的虚拟旧稿试跑。

两项任务均按 **00 使用说明 → 01 代码或输入 → 02 生成结果** 排列。日常修改放在分文件稿里。本模板的分文件版与展开版均为四页，已逐页验证文本坐标、144 dpi 渲染，以及整个 PDF 文件的哈希值。
