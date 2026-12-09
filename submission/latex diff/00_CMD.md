# Native LaTeX revision PDF

From **Manuscript Desk.exe**, select **Submission → LaTeX diff**. The two paths show the working manuscript and previous submission. Unlock either path to change its source. Choose **Generate LaTeX diff PDF**, then **Download PDF**.

The editable previous source is **01_inputs/last submission.zip**. The prebuilt example is **02_native/Revision_Records.pdf**. Its marked TeX, figure assets and bibliography helper are in the same directory. Whole modified tables or figures can appear twice so that readers can inspect both versions.

For the optional command-line workflow, open a terminal in this folder. It uses Python 3.9+, latexdiff, latexmk, XeLaTeX and BibTeX from the system.

~~~cmd
py -3 01_native_diff.py
~~~

To provide your own files and keep a separate output directory, use

~~~cmd
py -3 01_native_diff.py --old "C:\papers\first submission.zip" --new "C:\papers\revision\manuscripts.tex" --output "C:\papers\comparison"
~~~

**中文**　打开应用的**投稿 → LaTeX diff**，查看默认的新旧源码路径。需要更换文件时先解锁，然后点击**生成 LaTeX diff PDF → 下载 PDF**。虚构旧稿在 **01_inputs/**，可预览的示例结果及带标记的源码在 **02_native/**。
