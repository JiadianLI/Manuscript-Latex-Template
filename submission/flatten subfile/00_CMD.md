# Flatten a manuscript

```cmd
py -3 "submission\flatten subfile\01_flatten.py"
```

**English**

1. Extract the whole ZIP. In File Explorer, open the project folder that contains the main manuscript `.tex`, the bibliography and the `submission` folder.
2. Click the address bar in File Explorer, type `cmd`, and press Enter. Copy the single command above into that window and press Enter. You need Python 3.9 or newer. If Windows recognizes `python` but not `py`, replace `py -3` with `python`. The script only uses the Python standard library.
3. Open `submission\flatten subfile\02_flattened`. The main file keeps its original name. This folder contains one manuscript `.tex`, its `.bib`, its `.bst`, and the graphics it uses. All active section, appendix, figure and table source files are included in the main `.tex`.
4. Use the modular files for editing. Rerunning the command rebuilds the generated folder. If you want to compile or edit that flat copy, first copy its entire folder elsewhere. This keeps compilation artifacts and edits out of the generated folder.

**中文**

1. 先把整个 ZIP 解压。在文件资源管理器中，打开能同时看到论文主 `.tex`、参考文献和 `submission` 的文件夹。
2. 点击文件资源管理器上方的地址栏，输入 `cmd`，按回车。把上面的整行命令复制到黑色窗口，再按回车。电脑需要安装 Python 3.9 或更高版本。如果只能使用 `python` 命令，把开头的 `py -3` 改为 `python` 即可。脚本使用 Python 自带的库。
3. 打开 `submission\flatten subfile\02_flattened`。里面的主 `.tex` 和原稿同名，所有实际调用的章节、附录、图表子文档都已嵌入。其余文件是论文使用的图片以及 `.bib`、`.bst`。
4. 日常修改请编辑原来的分文件稿。再次运行命令会重新生成展开目录。若要单独编辑或编译展开稿，请先把整个 `02_flattened` 文件夹复制到另一个位置，保留生成目录的干净状态。

## Choose a different manuscript or destination

```cmd
py -3 "submission\flatten subfile\01_flatten.py" --main "D:\My Paper\draft.tex" --output "D:\My Paper\flat copy"
```

**English.** Replace both quoted example paths with your own. The first points to the manuscript's main file. The second is a separate, new or empty folder for the result. The normal project layout uses UTF-8 source, literal project-relative paths in braced `\input` or `\include` commands, local graphics in `\includegraphics`, and one local BibTeX database and style. Use the same TeX engine for both forms. Standard references to system LaTeX packages remain in the preamble.

**中文。** 把两处示例路径替换成你的实际路径，保留双引号。第一处指向论文主文件，第二处指向单独的新文件夹或空文件夹。模板采用 UTF-8 源码。请在 `\input{...}`、`\include{...}` 和 `\includegraphics{...}` 中填写相对于项目根目录的实际文件名，并把一个 BibTeX 数据库和一个样式文件放在项目内。分文件稿和展开稿请使用相同的 TeX 引擎。系统自带的 LaTeX 宏包仍由导言区加载。
