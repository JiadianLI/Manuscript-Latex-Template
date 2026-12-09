# Manuscript Desk · Modular LaTeX manuscript template

[English](#english) · [中文](#中文)

**Generate the manuscript PDF, the revision PDF, the response-letter PDF or a flattened submission ZIP with one click in the Windows app.**  
(Windows 10/11 x64 with .NET Framework 4.8. The project includes XeLaTeX, BibTeX, latexdiff, Python, the sample’s LaTeX packages and its Chinese Kai font.)

**在 Windows 应用内一键生成稿件 PDF、修订对照 PDF、回复信 PDF 或合并投稿 ZIP。**  
（需 Windows 10/11 x64 和 .NET Framework 4.8。包内已附 XeLaTeX、BibTeX、latexdiff、Python、示例使用的宏包和中文楷体，完整解压即可运行。）

### Sample PDFs · 示例 PDF

| Document · 文档 | Excerpt · 点击预览可打开完整 PDF |
| --- | --- |
| [Manuscript PDF<br>稿件原文](submission/previews/Manuscript.pdf) | [<img src="App/guide/manuscript-page.png" width="560" alt="Manuscript title page and abstract for Field Notes from the Alder Valley">](submission/previews/Manuscript.pdf) |
| [LaTeX diff PDF<br>修订对照](submission/latex%20diff/02_native/Revision_Records.pdf) | [<img src="App/guide/revision-page.png" width="560" alt="Methods revision showing the added Reedfall (2030) citation and the old and new definitions of waiting time">](submission/latex%20diff/02_native/Revision_Records.pdf) |
| [Response letter PDF<br>审稿回复信](submission/previews/Response_Letter.pdf) | [<img src="App/guide/response-page.png" width="560" alt="Reviewer comment 1.1, the authors’ reply in green and the matching change to Section 2.2">](submission/previews/Response_Letter.pdf) |

## English

Extract the entire ZIP and double-click **Manuscript Desk.exe** at the project root. The app opens in English. Select **中文** in the lower-left corner to switch the controls. Manuscript headings, filenames, paths and tracking URLs retain their source text.

### Manuscript

Select **Compile PDF** in the Manuscript view. XeLaTeX compiles the current source and opens the resulting PDF alongside the outline, with the manuscript controls on the left and the rendered pages on the right. Turn pages, adjust the zoom or choose **Save PDF**. The template uses TeX Gyre Schola for Latin text and Fandol Kai for Chinese text.

![The local Manuscript Desk workspace](App/guide/overview.png)

The outline follows the main TeX document’s included sections and appendices. The supplied fictional study, *Field Notes from the Alder Valley*, contains two figure files, two table files and about 413 prose words. Edit a section, then select **Refresh** to read the new headings and counts. Section totals include their subsections. The overall total counts the abstract, body and appendix once. The active References section appears in the outline with zero prose words. Headings, equations, tables, figures and captions are also excluded. Counts are estimates for ordinary TeX prose.

**Open in Overleaf** imports the current manuscript as a new project through your browser. **Save manuscript ZIP** exports the same local source and assets for manual upload. Use **manuscripts.tex** as the main document and **XeLaTeX** as the compiler. The **overleaf.com/project** link opens your existing projects. [Overleaf ZIP upload guide](https://docs.overleaf.com/managing-projects-and-files/uploading-a-project)

### Submission

| Tool | How to use it |
| --- | --- |
| **LaTeX diff** | Check the current and previous source paths, then choose **Generate LaTeX diff PDF → Download PDF**. The example shows the revised definition of waiting time in Section 2.2 and adds the Reedfall (2030) citation and its bibliography entry. Blue text marks additions and smaller red text marks deletions. |
| **Flatten subfiles** | Choose **Flatten subfiles → Download ZIP**. The archive contains one main TeX file, referenced figures, bibliography files and the template’s compiler configuration. |
| **Response letter** | Edit the template and choose **Generate response PDF → Save PDF** to compile it locally with XeLaTeX. You can also view the sample, save a source ZIP or use **Open in Overleaf**, which selects **main.tex** and **pdfLaTeX**. Each numbered reply cites the corresponding section or exhibit and shows the revision. |
| **Check (if any)** | Enter the journal’s tracking URL and save it. Each time you enter this page, the app opens the saved URL in your default browser. You can replace or remove it when the submission changes. |

### Presentation

Select **Presentation** to open the companion repository in your default browser. It provides a Beamer template and instructions for using an AI agent to generate academic slides. [Presentation-Beamer-Template](https://github.com/JiadianLI/Presentation-Beamer-Template)

### Project files and portability

| Location | Contents |
| --- | --- |
| **Manuscript/manuscripts.tex** | Preamble, title page, abstract and section order |
| **Manuscript/sections/** and **Manuscript/appendices/** | Article and appendix text |
| **Manuscript/figures/** and **Manuscript/tables/** | Figures and editable LaTeX tables |
| **Manuscript/manuscripts.bib** and **Manuscript/references.bst** | Bibliography database and style |
| **submission/latex diff/01_inputs/last submission.zip** | Fictional earlier draft used by the diff workflow |
| **submission/response letter/** | Editable response letter and its exhibit |
| **submission/previews/** | Manuscript and response-letter sample PDFs |
| **App/** | Application source, Python and compressed typesetting tools |

Move or rename the entire project folder, keeping the executable and its sibling folders together. The app resolves its default source paths from the executable’s location and reads the outline from the local manuscript. Use the lock next to a submission input to select a different TeX file or source ZIP. Paths to project files can be resolved relative to the project root. For a file outside the project, select its new location on the other computer.

The optional tracking URL travels with the project in **submission/check/tracking.local.txt**. Git ignores that local file. When sharing a project through a ZIP, leave out your personal tracking file if you want to share just the public template.

The manuscript retains the original A4 page size, one-inch margins, 1.5 line spacing, exhibit styles and appendix numbering.

**Replace the fictional reference.** The bibliography is enabled by default. The methods section cites Tamsin Reedfall’s fictional 2030 article, *A Stop Diary for Short Shuttle Runs*. Replace that record in **Manuscript/manuscripts.bib** with your BibTeX entry. If you change the entry key, update `\citet{reedfall2030diaries}` in **Manuscript/sections/methods.tex** to use the same key. Select **Compile PDF** to rebuild the citation and reference list. [Example BibTeX entry](Manuscript/manuscripts.bib)

### Building and publishing

The first local typesetting job verifies and extracts the bundled tools into **%LOCALAPPDATA%/ManuscriptDesk/tex/**. The samples compile offline. Windows supplies the in-app PDF renderer. If a custom manuscript uses extra LaTeX packages, the app can retry using a complete TeX installation on **PATH**. Rebuilding the executable from **App/source/** also requires the Windows SDK.

For a GitHub source repository, commit the extracted project contents, including **App/** and **.gitattributes**. For a portable download, attach the ZIP to a GitHub Release.

The original LaTeX scaffold and submission scripts are retained. Shiro Takeda’s bibliography style carries its LPPL notice in **references.bst**. [Component credits](App/THIRD-PARTY.md) · [Command-line flatten guide](submission/flatten%20subfile/00_CMD.md) · [Command-line diff guide](submission/latex%20diff/00_CMD.md)

## 中文

将整个 ZIP 解压，双击根目录的 **Manuscript Desk.exe**。首次启动时界面为英文，左下角可切换到**中文**。语言开关只切换按钮、提示等界面文字。稿件中提取的章节标题、文件名、路径及作者填写的网址都保留原文。

### 稿件

在**稿件**页点击**编译 PDF**，应用会用 XeLaTeX 编译当前稿件，并在同一页右侧显示新生成的 PDF。左侧保留目录和操作区，右侧可翻页、缩放，也可点击**保存 PDF**导出文件。模板的西文字体为 TeX Gyre Schola，中文默认采用随包提供的 Fandol 楷体。

目录跟随主 TeX 文件中引入正文和附录的顺序。虚构示例 *Field Notes from the Alder Valley* 有两张图、两张表，正文、摘要及附录合计约 413 词。修改章节后点击**刷新**即可重新读取。父章节包含下级小节，汇总时每个词只计一次。启用的参考文献章节会出现在目录中，词数显示为 0。标题、公式、图表及图注也不计入正文词数。

点击**在 Overleaf 中打开**，可通过浏览器把当前稿件导入为新项目。也可以选择**保存稿件 ZIP**，再手动上传到 Overleaf。正文主文件为 **manuscripts.tex**，编译器选 **XeLaTeX**。**overleaf.com/project** 可用于返回已有项目。

### 投稿

| 工具 | 使用方法 |
| --- | --- |
| **LaTeX diff** | 核对当前稿件和旧稿路径，点击**生成 LaTeX diff PDF → 下载 PDF**。示例除了标出第 2.2 节等待时间定义的修改，还标出新增的 Reedfall（2030）正文引文和文末条目。蓝色为新增，红色小字为删除。 |
| **合并子文件** | 点击**一键合并子文件 → 下载 ZIP**。包内包含展开后的一个主 TeX 文件，以及稿件用到的图片、参考文献和编译配置。 |
| **回复信** | 修改模板后，点击**生成回复信 PDF → 保存 PDF**，即可在本机用 XeLaTeX 编译。也可查看随附示例 PDF、单独保存回复信 ZIP，或导入 Overleaf。回复信在 Overleaf 的主文件为 **main.tex**，编译器为 **pdfLaTeX**。 |
| **投稿追踪（如有）** | 填入投稿期刊的追踪链接并保存。此后每次进入该页面，应用都会用系统默认浏览器打开这个网址。更换期刊时可以更新或清除链接。 |

### 演示文稿

点击侧边栏的 **演示文稿（Presentation）**，系统默认浏览器会打开配套 GitHub 仓库。仓库提供 Beamer 模板，并说明如何使用 AI Agent 生成学术幻灯片。[Presentation-Beamer-Template](https://github.com/JiadianLI/Presentation-Beamer-Template)

### 更换电脑、编辑与发布

将根目录中的 EXE 和同级目录一起复制到新的位置或电脑。应用从 EXE 所在目录定位 **Manuscript/** 和 **submission/**，重新读取稿件并生成目录。需要更换对照稿件时，点击输入框旁的锁，可以选择主 TeX 或源码 ZIP。项目内的文件可按相对路径定位。如果使用项目文件夹之外的稿件，换电脑后选择它的新位置。

**Manuscript/manuscripts.tex** 控制标题页、摘要和章节顺序。**Manuscript/sections/** 与 **Manuscript/appendices/** 放正文、附录，**Manuscript/figures/** 与 **Manuscript/tables/** 放图表。模板保留 A4 版式、一英寸页边距、1.5 倍行距、图表样式和附录编号。

**替换虚构参考文献。** 模板已默认启用参考文献。方法章节引用了 Tamsin Reedfall 的虚构论文 *A Stop Diary for Short Shuttle Runs*（2030）。用自己的 BibTeX 记录替换 **Manuscript/manuscripts.bib** 中的条目。如果更改文献键，同步修改 **Manuscript/sections/methods.tex** 中的 `\citet{reedfall2030diaries}`。点击**编译 PDF**即可更新正文引文和文末参考文献表。[查看示例 BibTeX 条目](Manuscript/manuscripts.bib)

作者保存的追踪链接位于 **submission/check/tracking.local.txt**，随整个文件夹迁移，默认由 Git 忽略。自行打包分享公开模板时，可从 ZIP 中排除个人追踪文件。

首次本地编译会校验并解压内置排版工具。运行示例和查看右侧 PDF 预览均可离线进行。自定义稿件另需宏包时，应用可尝试调用 **PATH** 中已安装的完整 TeX 发行版。由 **App/source/** 重新构建 EXE 还需 Windows SDK。

向 GitHub 提交源码时，请上传解压后的全部项目内容，包括 **App/** 和 **.gitattributes**。发布整包下载时，可直接把 ZIP 作为 GitHub Release 附件。
