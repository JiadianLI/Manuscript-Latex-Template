using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ManuscriptDesk
{
    public sealed class ManuscriptOverview
    {
        public int Figures, Tables, Words;
        public string FigureFolders, TableFolders;
        public readonly List<OutlineEntry> Entries = new List<OutlineEntry>();
        public readonly List<string> Warnings = new List<string>();
    }

    public sealed class OutlineEntry
    {
        public string Title, File, Kind;
        public int Level, Words;
    }

    public static class Overview
    {
        private static HashSet<string> Set(string words)
        {
            return new HashSet<string>(words.Split(' '), StringComparer.OrdinalIgnoreCase);
        }

        private static readonly HashSet<string> FigureExtensions = Set(".pdf .png .jpg .jpeg .eps .ps .svg .tif .tiff .bmp .mps .pgf .tikz");
        private static readonly HashSet<string> TableExtensions = Set(".tex .csv .tsv .tab .txt .dat");
        private static readonly HashSet<string> SourceExtensions = Set(".tex .ltx .bib .bbl .bst .cls .sty .clo .cfg .def .bbx .cbx .lbx .fd .map .enc .cld .dtx .ins .ist .xdy .lua .otf .ttf .pfb .tfm .vf .mf .ldf .dbx .pdf_tex .tikz .pgf .csv .tsv .tab .txt .dat .xml .xmpdata .asy .mp .gnuplot .pygtex .pygstyle");
        private static readonly HashSet<string> SkipDirs = Set("submission .git .github .vs .vscode __MACOSX build out outputs _minted node_modules desktop tools runtime");

        private static string MainPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) throw new FileNotFoundException("Main TeX file was not found.", path);
            return Path.GetFullPath(path);
        }

        private static IEnumerable<string> Files(string path)
        {
            foreach (string file in Directory.EnumerateFiles(path).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
            }
            foreach (string dir in Directory.EnumerateDirectories(path).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0 || SkipDirs.Contains(Path.GetFileName(dir)) ||
                    Path.GetFileName(dir).StartsWith(".", StringComparison.Ordinal)) continue;
                foreach (string file in Files(dir)) yield return file;
            }
        }

        public static ManuscriptOverview Read(string mainTex)
        {
            string main = MainPath(mainTex), root = Path.GetDirectoryName(main);
            var result = new ManuscriptOverview();
            var names=Directory.GetDirectories(root).Select(Path.GetFileName).OrderBy(name=>name).ToArray();
            result.FigureFolders=AssetFolders(names,"figure");
            result.TableFolders=AssetFolders(names,"table");
            foreach (string file in Files(root))
            {
                string relative = file.Substring(root.Length + 1);
                string[] dirs = relative.Split(Path.DirectorySeparatorChar);
                if (dirs.Length < 2) continue;
                string ext = Path.GetExtension(file);
                if ((dirs[0].Equals("figure", StringComparison.OrdinalIgnoreCase) || dirs[0].Equals("figures", StringComparison.OrdinalIgnoreCase)) && FigureExtensions.Contains(ext)) result.Figures++;
                if ((dirs[0].Equals("table", StringComparison.OrdinalIgnoreCase) || dirs[0].Equals("tables", StringComparison.OrdinalIgnoreCase)) && TableExtensions.Contains(ext)) result.Tables++;
            }
            new Reader(root, result).ProcessMain(main);
            result.Words = result.Entries.Sum(row => row.Words);
            return result;
        }

        private static string AssetFolders(string[] names,string singular)
        {
            string folders=String.Join(" · ",names.Where(name=>name.Equals(singular,StringComparison.OrdinalIgnoreCase) ||
                name.Equals(singular+"s",StringComparison.OrdinalIgnoreCase)).Select(name=>name+"/"));
            return folders.Length==0 ? "—" : folders;
        }

        // Select project inputs, omitting the main document's compiled PDF and local build artifacts.
        public static void ExportProject(string mainTex, string outputZip)
        {
            string main = MainPath(mainTex), root = Path.GetDirectoryName(main);
            string destination = Path.GetFullPath(outputZip);
            if (!Path.GetExtension(destination).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Please choose a ZIP file as the destination.");
            string temp = Path.Combine(Path.GetDirectoryName(destination), "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    foreach (string file in Files(root))
                    {
                        string name = Path.GetFileName(file), ext = Path.GetExtension(file);
                        if (name.StartsWith(".", StringComparison.Ordinal) && name != ".latexmkrc") continue;
                        if (name.EndsWith(".synctex.gz", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(file, Path.ChangeExtension(main, ".pdf"), StringComparison.OrdinalIgnoreCase)) continue;
                        if (!SourceExtensions.Contains(ext) && !FigureExtensions.Contains(ext) && name != "latexmkrc" && name != ".latexmkrc") continue;
                        string relative = file.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
                        zip.CreateEntryFromFile(file, relative, CompressionLevel.Optimal);
                    }
                }
                if (File.Exists(destination)) File.Replace(temp, destination, null);
                else File.Move(temp, destination);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private sealed class Reader
        {
            private static readonly Regex Word = new Regex(@"[\u3400-\u9FFF\uF900-\uFAFF]|(?:(?![\u3400-\u9FFF\uF900-\uFAFF])[\p{L}\p{M}\p{Nd}])+(?:['\u2019\-](?:(?![\u3400-\u9FFF\uF900-\uFAFF])[\p{L}\p{M}\p{Nd}])+)*", RegexOptions.Compiled);
            private static readonly Regex DocumentStart = new Regex(@"\\begin\s*\{\s*document\s*\}");
            private static readonly Regex DocumentEnd = new Regex(@"\\end\s*\{\s*document\s*\}");
            private static readonly HashSet<string> SkipEnv = Set("align align* alignat alignat* aligned equation equation* gather gather* multline multline* math displaymath eqnarray eqnarray* flalign flalign* tikzpicture picture figure figure* wrapfigure subfigure table table* wraptable longtable tabular tabular* tabularx array thebibliography bibliography verbatim verbatim* Verbatim lstlisting minted comment filecontents filecontents*");
            private static readonly HashSet<string> IgnoreArg = Set("label ref pageref eqref autoref cref Cref cpageref vref Vref nameref cite citet citep citealp citealt citeauthor citeyear citeyearpar parencite textcite autocite footcite fullcite nocite url path includegraphics includepdf bibliography bibliographystyle addbibresource documentclass usepackage RequirePackage graphicspath externaldocument thispagestyle pagestyle pagenumbering hspace vspace color pagecolor inputencoding index gls glspl acronym captionsetup appendixname chaptermark sectionmark title author date setstretch footnotetext thanks hypersetup geometry linespread");
            private static readonly HashSet<string> IgnoreTwo = Set("setlength addtolength setcounter addtocounter numberwithin counterwithin counterwithout markboth fontsize FloatAboutHere");
            private static readonly HashSet<string> IgnoreThree = Set("addcontentsline definecolor");
            private static readonly Regex AbstractMetadata = new Regex(@"(?im)^\s*(?:\\(?:noindent|par)\s*)*(?:\\(?:textbf|textit|emph)\s*\{\s*)?(?:Key\s*words?|JEL(?:\s+(?:codes?|classification(?:s)?))?)\s*:[^\r\n]*");
            private static readonly HashSet<string> Definitions = Set("newcommand renewcommand providecommand DeclareRobustCommand");
            private readonly string root;
            private readonly ManuscriptOverview result;
            private readonly HashSet<string> active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private OutlineEntry current;
            private bool appendix;
            private string abstractTitle = "Abstract";
            private string referencesTitle = "References";
            private readonly Dictionary<string,bool> knownTests = new Dictionary<string,bool>{{"iftrue",true},{"iffalse",false}};
            private static readonly Regex ConditionalTokens = new Regex(@"\\(if[A-Za-z@]*|else|fi)\b");
            private static readonly HashSet<string> Primitives = Set("if ifcat ifnum ifdim ifodd ifvmode ifhmode ifmmode ifinner ifvoid ifhbox ifvbox ifx ifeof ifcase ifdefined ifcsname iffontchar");

            public Reader(string root, ManuscriptOverview result) { this.root = root; this.result = result; }

            public void ProcessMain(string path) { ProcessFile(path, true, false); }

            private void Warning(string value)
            {
                if (!result.Warnings.Contains(value)) result.Warnings.Add(value);
            }

            private string Relative(string file) { return file.Substring(root.Length + 1).Replace('\\','/'); }

            private void Row(string kind, string title, int level, string file)
            {
                current = new OutlineEntry { Kind = kind, Title = title, Level = level, File = Relative(file) };
                result.Entries.Add(current);
            }

            private void Count(string value, string file)
            {
                int count = Word.Matches(value).Count;
                if (count == 0) return;
                if (current == null) Row("frontmatter", "Front matter", 0, file);
                current.Words += count;
            }

            private void ProcessFile(string file, bool main, bool subfile)
            {
                if (!active.Add(file)) { Warning("Cyclic TeX inclusion: " + Relative(file)); return; }
                try
                {
                    string s = StripComments(File.ReadAllText(file));
                    if (main || subfile)
                    {
                        Match start = DocumentStart.Match(s);
                        if (start.Success)
                        {
                            if(main)
                            {
                                string preamble=s.Substring(0,start.Index);
                                var names=Regex.Matches(preamble,@"\\(?:renewcommand\*?\s*\{\s*\\(abstractname|refname|bibname)\s*\}|def\s*\\(abstractname|refname|bibname))\s*(?=\{)");
                                foreach(Match name in names)
                                {
                                    int position=name.Index+name.Length;
                                    string value=Arg(s,ref position);
                                    if(String.IsNullOrWhiteSpace(value))continue;
                                    if(name.Groups[1].Value+name.Groups[2].Value=="abstractname")abstractTitle=Title(value);
                                    else referencesTitle=Title(value);
                                }
                                foreach(Match flag in Regex.Matches(preamble,@"\\newif\s*\\if([A-Za-z@]+)"))
                                {
                                    string key=flag.Groups[1].Value;
                                    var assignments=Regex.Matches(preamble,@"(?m)^[ \t]*\\"+Regex.Escape(key)+@"(true|false)\b");
                                    knownTests["if"+key]=assignments.Count>0 && assignments[assignments.Count-1].Groups[1].Value=="true";
                                }
                            }
                            s = s.Substring(start.Index + start.Length);
                        }
                        Match finish = DocumentEnd.Match(s);
                        if (finish.Success) s = s.Substring(0, finish.Index);
                    }
                    Scan(s, file);
                }
                finally { active.Remove(file); }
            }

            private static string StripComments(string s)
            {
                var text = new StringBuilder(s.Length);
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i] == '\\' && i + 1 < s.Length) { text.Append(s[i]); text.Append(s[++i]); }
                    else if (s[i] == '%') { while (i + 1 < s.Length && s[i + 1] != '\n') i++; }
                    else text.Append(s[i]);
                }
                return text.ToString();
            }

            private static int White(string s, int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; return i; }

            private static string Group(string s, ref int i, char left, char right)
            {
                int pos = White(s, i);
                if (pos >= s.Length || s[pos] != left) return null;
                int begin = ++pos, depth = 1;
                while (pos < s.Length)
                {
                    char c = s[pos++];
                    if (c == '\\' && pos < s.Length) { pos++; continue; }
                    if (c == left) depth++;
                    if (c == right && --depth == 0) { i = pos; return s.Substring(begin, pos - begin - 1); }
                }
                i = s.Length;
                return s.Substring(begin);
            }

            private static string Arg(string s, ref int i) { return Group(s, ref i, '{','}'); }

            private static void Options(string s, ref int i) { while (Group(s, ref i, '[',']') != null) { } }

            private static string Title(string s)
            {
                s = Regex.Replace(s, @"\\(?:label|ref|cite\w*)\s*\{[^{}]*\}", "");
                s = Regex.Replace(s, @"\\([&%_#{}$])", "$1");
                s = Regex.Replace(s, @"\\[a-zA-Z@]+\*?", "");
                return Regex.Replace(s.Replace("{","").Replace("}","").Replace("~"," "), @"\s+", " ").Trim();
            }

            private void Include(string parent, string name, bool subfile, bool localFirst)
            {
                if (string.IsNullOrWhiteSpace(name)) return;
                name = name.Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar);
                if (name.IndexOfAny(new [] { '{', '}', '#' }) >= 0) { Warning("Unresolved TeX input: " + name); return; }
                if (Path.GetExtension(name).Length == 0) name += ".tex";
                string parentDir = Path.GetDirectoryName(parent);
                foreach (string folder in localFirst ? new[] { parentDir, root } : new[] { root, parentDir })
                {
                    string path;
                    try { path = Path.GetFullPath(Path.Combine(folder, name)); }
                    catch (ArgumentException) { break; }
                    if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) continue;
                    ProcessFile(path, false, subfile);
                    return;
                }
                Warning("Unresolved TeX input: " + name);
            }

            private static int After(string s, int i, string marker)
            {
                int end = s.IndexOf(marker, i, StringComparison.Ordinal);
                return end == -1 ? s.Length : end + marker.Length;
            }

            private void Scan(string s, string file)
            {
                int i = 0;
                while (i < s.Length)
                {
                    if (s[i] == '$') { string d = i + 1 < s.Length && s[i+1] == '$' ? "$$" : "$"; i = After(s, i + d.Length, d); continue; }
                    if (s[i] != '\\')
                    {
                        int start = i++;
                        while (i < s.Length && s[i] != '\\' && s[i] != '$') i++;
                        Count(s.Substring(start, i-start), file); continue;
                    }
                    int begin = ++i;
                    if (i >= s.Length) break;
                    if (!char.IsLetter(s[i]) && s[i] != '@')
                    {
                        char token = s[i++];
                        if (token == '[' || token == '(') i = After(s, i, token == '[' ? @"\]" : @"\)");
                        if (token == '\\') Options(s, ref i);
                        continue;
                    }
                    while (i < s.Length && (char.IsLetter(s[i]) || s[i] == '@')) i++;
                    string cmd = s.Substring(begin, i-begin);
                    if (i < s.Length && s[i] == '*') i++;
                    Options(s, ref i);
                    bool takeFirst;
                    if(knownTests.TryGetValue(cmd,out takeFirst))
                    {
                        int middle=-1,afterElse=-1,nesting=0;
                        for(Match token=ConditionalTokens.Match(s,i);token.Success;token=token.NextMatch())
                        {
                            string test=token.Groups[1].Value;
                            if(test=="fi")
                            {
                                if(nesting>0){nesting--;continue;}
                                if(takeFirst)Scan(s.Substring(i,(middle<0?token.Index:middle)-i),file);
                                else if(afterElse>=0)Scan(s.Substring(afterElse,token.Index-afterElse),file);
                                i=token.Index+token.Length;
                                break;
                            }
                            if(test=="else" && nesting==0){middle=token.Index;afterElse=token.Index+token.Length;}
                            else if(knownTests.ContainsKey(test)||Primitives.Contains(test))nesting++;
                        }
                        continue;
                    }
                    if (cmd == "begin" || cmd == "end")
                    {
                        string env = (Arg(s, ref i) ?? "").Trim();
                        if (cmd == "begin")
                        {
                            if(env=="thebibliography")Row("bibliography",referencesTitle,0,file);
                            if (SkipEnv.Contains(env)) { Match end = Regex.Match(s.Substring(i), @"\\end\s*\{\s*" + Regex.Escape(env) + @"\s*\}"); i = end.Success ? i + end.Index + end.Length : s.Length; }
                            else if (env == "abstract")
                            {
                                Row("abstract",abstractTitle,0,file);
                                Match end = Regex.Match(s.Substring(i), @"\\end\s*\{\s*abstract\s*\}");
                                if (end.Success)
                                {
                                    Scan(AbstractMetadata.Replace(s.Substring(i, end.Index), ""), file);
                                    i += end.Index + end.Length;
                                    current = null;
                                }
                            }
                            else if (env == "appendices") appendix = true;
                            else if (env == "spacing") Arg(s, ref i);
                        }
                        else if (env == "abstract") current = null;
                        else if (env == "appendices") appendix = false;
                        continue;
                    }
                    if (cmd == "appendix") { appendix = true; continue; }
                    if(cmd=="bibliography" || cmd=="printbibliography")
                    {
                        if(cmd=="bibliography")Arg(s,ref i);
                        Row("bibliography",referencesTitle,0,file);
                        continue;
                    }
                    if (cmd == "chapter" || cmd == "section" || cmd == "subsection" || cmd == "subsubsection" || cmd == "paragraph")
                    {
                        string title = Arg(s, ref i);
                        if (title != null)
                        {
                            int level = cmd == "subsection" ? 1 : cmd == "subsubsection" ? 2 : cmd == "paragraph" ? 3 : 0;
                            Row(appendix && level == 0 ? "appendix" : cmd, Title(title), level, file);
                        }
                        continue;
                    }
                    if (cmd == "input" || cmd == "include" || cmd == "subfile" || cmd == "subfileinclude")
                    {
                        string path = Arg(s, ref i);
                        if (path == null && cmd == "input") { int a = White(s,i); i = a; while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '}' && s[i] != '\\') i++; path = s.Substring(a,i-a); }
                        Include(file, path, cmd.StartsWith("subfile"), false); continue;
                    }
                    if (cmd == "import" || cmd == "subimport" || cmd == "inputfrom" || cmd == "subinputfrom" || cmd == "includefrom" || cmd == "subincludefrom")
                    {
                        string basePath = Arg(s, ref i) ?? "", name = Arg(s, ref i) ?? "";
                        Include(file, Path.Combine(basePath, name), false, cmd.StartsWith("sub")); continue;
                    }
                    if (cmd == "verb" && i < s.Length) { i = After(s, i+1, s[i].ToString()); continue; }
                    if (cmd == "href" || cmd == "textcolor" || cmd == "colorbox" || cmd == "hypertarget" || cmd == "hyperlink") { Arg(s, ref i); continue; }
                    if (cmd == "item") continue;
                    if (cmd == "newenvironment" || cmd == "renewenvironment") { Arg(s, ref i); Options(s, ref i); Arg(s, ref i); Arg(s, ref i); continue; }
                    if (Definitions.Contains(cmd)) { Arg(s, ref i); Options(s, ref i); Arg(s, ref i); continue; }
                    if (IgnoreArg.Contains(cmd) || cmd.StartsWith("cite", StringComparison.Ordinal)) { Arg(s, ref i); continue; }
                    if (IgnoreTwo.Contains(cmd)) { Arg(s, ref i); Arg(s, ref i); continue; }
                    if (IgnoreThree.Contains(cmd)) { Arg(s, ref i); Arg(s, ref i); Arg(s, ref i); }
                }
            }
        }
    }
}
