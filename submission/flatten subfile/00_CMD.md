# Flatten subfiles

From **Manuscript Desk.exe**, select **Submission → Flatten subfiles**. Confirm the current source and click **Flatten subfiles**, then **Download ZIP**. The ZIP contains a single main TeX file together with the graphics, bibliography, style and compiler configuration needed by the example.

The included **02_flattened/** folder is an editable example of the output. Its main document is **manuscripts.tex** and its compiler is **XeLaTeX**.

For the optional Python 3.9+ command-line workflow, open a terminal in this folder and run

~~~cmd
py -3 01_flatten.py
~~~

To supply a different manuscript and save it to a new folder, use

~~~cmd
py -3 01_flatten.py --main "C:\papers\revision\manuscripts.tex" --output "C:\papers\flat-submission"
~~~

**中文**　在应用的**投稿 → 合并子文件**中点击**一键合并子文件 → 下载 ZIP**。有子目录的原稿可继续编辑，生成的 ZIP 供投稿使用。**02_flattened/** 提供了可直接编译的示例。
