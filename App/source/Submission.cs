using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ManuscriptDesk
{
    /// <summary>Runs the project submission scripts with the embedded Windows Python runtime.</summary>
    public static class Submission
    {
        public static bool Chinese { get; set; }

        public static void BuildDiff(string currentTex, string previousTex, string outputPdf, Action<string> log)
        {
            Typeset("diff", currentTex, previousTex, outputPdf, log);
        }

        public static void CompileManuscript(string source, string outputPdf, Action<string> log)
        {
            Typeset("compile", source, null, outputPdf, log);
        }

        private static void Typeset(string mode, string currentTex, string previousTex, string outputPdf, Action<string> log)
        {
            string tree = PortableRuntime.Resolve(log);
            if (!String.IsNullOrEmpty(tree))
            {
                try
                {
                    Run(mode, currentTex, previousTex, outputPdf, tree, log);
                    return;
                }
                catch (InvalidOperationException ex)
                {
                    bool hasTools = mode == "compile" ? OnPath("xelatex.exe")
                        : OnPath("latexdiff.exe") && (OnPath("xelatex.exe") || OnPath("pdflatex.exe"));
                    if (!hasTools)
                        throw;
                    if (log != null)
                    {
                        log(ex.Message);
                        log(Chinese ? "正在使用本机安装的 TeX 重试…" : "Retrying with the installed TeX distribution…");
                    }
                }
            }
            Run(mode, currentTex, previousTex, outputPdf, null, log);
        }

        public static void Flatten(string currentTex, string outputTex, Action<string> log)
        {
            Run("flat-tex", currentTex, null, outputTex, null, log);
        }

        public static void FlattenZip(string currentTex, string outputZip, Action<string> log)
        {
            Run("flat-zip", currentTex, null, outputZip, null, log);
        }

        private static bool OnPath(string name)
        {
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string path = folder.Trim().Trim('"');
                if (path.Length > 0 && File.Exists(Path.Combine(path, name))) return true;
            }
            return false;
        }

        // The Windows process API accepts one command-line string. Escape backslashes before quotes
        // and the final delimiter according to CommandLineToArgvW, including paths with spaces.
        private static string Quote(string value)
        {
            StringBuilder quoted = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char ch in value)
            {
                if (ch == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (ch == '"')
                {
                    quoted.Append('\\', backslashes * 2 + 1);
                }
                else
                {
                    quoted.Append('\\', backslashes);
                }
                quoted.Append(ch);
                backslashes = 0;
            }
            quoted.Append('\\', backslashes * 2);
            return quoted.Append('"').ToString();
        }

        private static void Run(string mode, string current, string previous, string output,
                                string texRoot, Action<string> log)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            string python = Path.Combine(root, "App", "python", "python.exe");
            string script = Path.Combine(root, "App", "submission_worker.py");
            if (!File.Exists(python) || !File.Exists(script))
                throw new FileNotFoundException(Chinese ? "请完整解压项目，程序需要同一文件夹内的 App 目录。"
                                                        : "Extract the entire project so the App directory is beside the executable.");
            List<string> args = new List<string> {
                "-I", "-B", script, mode, "--project", root, "--current", Path.GetFullPath(current),
                "--output", Path.GetFullPath(output), "--lang", Chinese ? "zh" : "en"
            };
            if (previous != null) args.AddRange(new string[] { "--previous", Path.GetFullPath(previous) });
            if (texRoot != null) args.AddRange(new string[] { "--tex-root", Path.GetFullPath(texRoot) });
            ProcessStartInfo info = new ProcessStartInfo(python,
                String.Join(" ", args.ConvertAll(Quote).ToArray())) {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            StringBuilder error = new StringBuilder();
            using (Process worker = new Process { StartInfo = info })
            {
                worker.OutputDataReceived += delegate(object sender, DataReceivedEventArgs item) {
                    if (item.Data != null && item.Data.Length != 0 && log != null) log(item.Data);
                };
                worker.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs item) {
                    if (item.Data != null && error.Length < 32768) error.AppendLine(item.Data);
                };
                worker.Start();
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
                worker.WaitForExit();  // A TeX subprocess has its own timeout in the worker.
                if (worker.ExitCode != 0)
                {
                    string detail = error.ToString().Trim();
                    throw new InvalidOperationException(detail.Length > 0 ? detail
                        : (Chinese ? "投稿文件生成失败。" : "Submission generation failed."));
                }
            }
            if (!File.Exists(output) || new FileInfo(output).Length == 0)
                throw new IOException(Chinese ? "生成的文件为空。" : "No output file was generated.");
        }
    }
}
