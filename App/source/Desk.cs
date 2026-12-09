using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using Microsoft.Win32;

namespace ManuscriptDesk
{
    public static class Program
    {
        [STAThread] public static void Main()
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
            try
            {
                var app = new Application();
                var desk = new Desk();
                app.Run(desk.Window);
            }
            catch (Exception error) { MessageBox.Show(error.Message, "Manuscript Desk"); }
        }
    }

    public sealed partial class Desk
    {
        public readonly Window Window;
        readonly string root, session, preferences;
        readonly ProjectFiles project;
        string manuscript { get { return defaults[0]; } }
        string letter { get { return project.Letter; } }
        readonly string[] defaults = new string[3];
        readonly string[] paths = new string[3];
        readonly bool[] unlocked = new bool[3];
        readonly string[] results = new string[2], errors = new string[2], logs = new string[2];
        readonly bool[] working = new bool[2];
        readonly StackPanel nav, languages, page;
        readonly ScrollViewer scroller;
        bool chinese;
        int view;
        TextBlock liveStatus;
        readonly string green = "#214E41", ink = "#1E302A", soft = "#55655D", line = "#D8DFD7";
        public Desk()
        {
            root = AppDomain.CurrentDomain.BaseDirectory;
            project = new ProjectFiles(root);
            RefreshDefaults();
            var appdata = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ManuscriptDesk");
            string key;
            using (var sha = SHA256.Create())
                key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToUpperInvariant()))).Replace("-", "").Substring(0,16);
            preferences = Path.Combine(appdata, "settings-v2", key + ".xml");
            session = Path.Combine(Path.GetTempPath(), "ManuscriptDesk", Guid.NewGuid().ToString("N").Substring(0,12));
            Directory.CreateDirectory(session);
            try
            {
                project.ReadInternal(paths);
                if (File.Exists(preferences))
                {
                    var pref = XElement.Load(preferences);
                    chinese = (string)pref.Element("language") == "zh";
                    for (int i = 0; i < paths.Length; i++)
                    {
                        string custom = (string)pref.Element("path" + i);
                        if (!String.IsNullOrWhiteSpace(custom)) paths[i] = project.Absolute(custom);
                    }
                }
            } catch (System.Xml.XmlException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch(ArgumentException) { }
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))
                Window = (Window)XamlReader.Load(stream);
            Window.Width = Math.Min(Window.Width, SystemParameters.WorkArea.Width);
            Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height);
            nav = Part<StackPanel>("Nav"); languages = Part<StackPanel>("Languages");
            page = Part<StackPanel>("Page"); scroller = Part<ScrollViewer>("Scroller");
            Window.Closing += (s,e) => {
                if (manuscriptWorking || working.Any(job => job))
                {
                    e.Cancel = true;
                    MessageBox.Show(Window, L("A file is being generated. You can close the window when it finishes.", "正在生成文件，完成后即可关闭窗口。"), "Manuscript Desk");
                }
            };
            Window.Closed += (s,e) => {
                try { Directory.Delete(session, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            };
            Draw();
        }

        T Part<T>(string key) where T: class { return Window.FindName(key) as T; }
        string L(string en,string zh) { return chinese ? zh : en; }
        static Brush Color(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        void RefreshDefaults()
        {
            string main=project.Manuscript;
            var next=new[]{main,project.Baseline,main};
            for(int i=0;i<next.Length;i++)
            {
                if(paths[i]==null || String.Equals(paths[i],defaults[i],StringComparison.OrdinalIgnoreCase))paths[i]=next[i];
                defaults[i]=next[i];
            }
        }
        void SavePreferences(bool savePaths=false)
        {
            var pref=new XElement("desk");
            try
            {
                if(File.Exists(preferences))pref=XElement.Load(preferences);
            }catch(System.Xml.XmlException){}catch(IOException){}
            pref.SetElementValue("language",chinese ? "zh":"en");
            if(savePaths)
            {
                for(int i=0;i<paths.Length;i++)paths[i]=project.Absolute(paths[i]);
                var inside=project.InternalOverrides(paths,defaults);
                bool saved=true;
                try {project.SaveInternal(inside);}
                catch(IOException){saved=false;}catch(UnauthorizedAccessException){saved=false;}
                for(int i=0;i<paths.Length;i++)
                {
                    var relative=project.Relative(paths[i]);
                    bool useLocal=!String.Equals(paths[i],defaults[i],StringComparison.OrdinalIgnoreCase) && paths[i].Length>0 && (relative==null||!saved);
                    pref.SetElementValue("path"+i,useLocal?(relative??paths[i]):null);
                }
            }
            try{ProjectFiles.AtomicSave(preferences,pref.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static TextBlock Text(string value, double size, string color, bool bold=false)
        {
            return new TextBlock { Text=value, FontSize=size, Foreground=Color(color), TextWrapping=TextWrapping.Wrap,
                FontWeight=bold ? FontWeights.SemiBold:FontWeights.Normal, VerticalAlignment=VerticalAlignment.Center };
        }
        Button Button(string value,Action handler,bool primary=false)
        {
            var b = new Button {Content=value, VerticalContentAlignment=VerticalAlignment.Center};
            if(primary){b.Background=Color(green);b.Foreground=Brushes.White;b.BorderBrush=Color(green);}
            b.Click+=(s,e)=>{try{handler();}catch(Exception error){ShowError(error);}};return b;
        }
        void ShowError(Exception error)
        {
            MessageBox.Show(Window,error.Message,L("Manuscript Desk · file operation","Manuscript Desk · 文件操作"),MessageBoxButton.OK,MessageBoxImage.Information);
        }
        Border Rule(double top=0,double bottom=0) { return new Border{Height=1,Background=Color(line),Margin=new Thickness(0,top,0,bottom)}; }
        Grid Columns(params GridLength[] sizes)
        {
            var g=new Grid();foreach(var size in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=size});return g;
        }
        static void At(Grid g,UIElement item,int col) { Grid.SetColumn(item,col);g.Children.Add(item); }
        static readonly GridLength Star=new GridLength(1,GridUnitType.Star);
        void OpenView(int target)
        {
            view=target;
            if(view==4)ReadTracking();
            Draw();scroller.ScrollToTop();
            if(view==4 && TrackingUrl(trackingText)!=null)Open(TrackingUrl(trackingText));
            if(view==5)Open(PresentationUrl);
        }
        void Nav(string title,string icon,int target,bool inner=false)
        {
            var b=Button("",()=>OpenView(target));
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            if(!inner){var ico=Text(icon,16,view==target?"#FFEBC3":"#C7D6CC");ico.FontFamily=new FontFamily("Segoe MDL2 Assets");ico.Margin=new Thickness(0,0,11,0);row.Children.Add(ico);}
            row.Children.Add(Text(title,inner ? 13:15,view==target?"#FFFFFF":"#D2DED4",!inner));
            b.Content=row; b.Background=Color(view==target?"#366052":"#193D35"); b.BorderBrush=b.Background;
            b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new Thickness(inner?15:0,0,0,4);
            b.Padding=new Thickness(11,inner?6:11,3,inner?6:11);AutomationProperties.SetName(b,title);nav.Children.Add(b);
        }
        void Locale(string title,bool zh)
        {
            var b=Button(title,()=>{chinese=zh;SavePreferences();Draw();});
            b.Padding=new Thickness(10,4,10,4);b.MinHeight=28;
            b.Background=Color(zh==chinese?"#E7ECDD":"#193D35");b.Foreground=Color(zh==chinese?green:"#DCE7DB");
            b.BorderBrush=Color(zh==chinese?"#E7ECDD":"#537064");languages.Children.Add(b);
        }
        void Draw()
        {
            Submission.Chinese=chinese;
            RefreshDefaults();
            nav.Children.Clear();page.Children.Clear();languages.Children.Clear();liveStatus=null;
            Nav(L("Manuscript","稿件"),"\uE8A5",0);Nav(L("Submission","投稿"),"\uE8B7",1);
            if(view>=1 && view<=4)
            {
                Nav("LaTeX diff","",1,true);Nav(L("Flatten subfiles","合并子文件"),"",2,true);
                Nav(L("Response letter","回复信"),"",3,true);Nav(L("Check (if any)","投稿追踪（如有）"),"",4,true);
            }
            Nav(L("Presentation","演示文稿"),"\uE7F4",5);
            Locale("English",false);Locale("中文",true);
            if(view==0) ManuscriptPage(); else if(view==3) LetterPage(); else if(view==4)TrackingPage(); else if(view==5)PresentationPage(); else SubmissionPage();
            SyncPreview();
        }
        void Header(string breadcrumb,string heading)
        {
            var path=Text(breadcrumb,12,soft);path.Margin=new Thickness(0,0,0,9);page.Children.Add(path);
            var title=Text(heading,35,ink);title.FontFamily=new FontFamily(chinese?"Microsoft YaHei UI":"Georgia");
            title.Margin=new Thickness(0,0,0,14);page.Children.Add(title);page.Children.Add(Rule(0,14));
        }
        TextBlock Heading(string title) { var t=Text(title,20,ink,true);t.Margin=new Thickness(0,0,0,8);return t; }
        void Help(StackPanel host,string value)
        {
            var t=Text(value,12.5,soft);t.LineHeight=19;t.Margin=new Thickness(0,0,0,9);host.Children.Add(t);
        }
        void Stat(Grid row,int col,string label,string name,int value)
        {
            var grid=Columns(Star,GridLength.Auto);var labels=new StackPanel();
            labels.Children.Add(Text(label,15,ink,true));labels.Children.Add(Text(name,12,soft));
            At(grid,labels,0);var amount=Text(value.ToString("N0"),33,green);amount.FontFamily=new FontFamily("Georgia");At(grid,amount,1);
            var tile=new Border{Background=Color("#EDF1E9"),CornerRadius=new CornerRadius(5),Padding=new Thickness(16,9,16,10),Child=grid,Margin=new Thickness(col==0?0:5,0,col==0?5:0,14)};At(row,tile,col);
        }
        void ManuscriptPage()
        {
            Header(project.Display(manuscript),L("Manuscript overview","稿件概览"));
            BuildManuscriptControls();
            try
            {
                var result=Overview.Read(manuscript);
                var stats=Columns(Star,Star);page.Children.Add(stats);Stat(stats,0,L("Figures","插图"),result.FigureFolders,result.Figures);Stat(stats,1,L("Tables","表格"),result.TableFolders,result.Tables);
                var bar=Columns(Star,GridLength.Auto);At(bar,Heading(L("Document outline","稿件目录")),0);
                var refresh=Button(L("Refresh","刷新"),()=>Draw());refresh.Padding=new Thickness(10,4,10,4);refresh.MinHeight=25;At(bar,refresh,1);page.Children.Add(bar);
                var cols=Columns(Star,new GridLength(72));cols.Margin=new Thickness(3,5,4,5);At(cols,Text(L("Section","章节"),12,soft),0);
                var wc=Text(L("Words","词数"),12,soft);wc.TextAlignment=TextAlignment.Right;At(cols,wc,1);page.Children.Add(cols);
                for(int i=0; i<result.Entries.Count; i++)
                {
                    var entry=result.Entries[i];
                    page.Children.Add(Rule());
                    var row=Columns(Star,new GridLength(72));row.Margin=new Thickness(4+entry.Level*15,5,4,5);
                    var label=Text(entry.Title,13.5,ink);label.ToolTip=entry.File;At(row,label,0);
                    int sectionWords=entry.Words;
                    for(int j=i+1; j<result.Entries.Count && result.Entries[j].Level>entry.Level; j++)
                        sectionWords+=result.Entries[j].Words;
                    var n=Text(sectionWords.ToString("N0"),14,ink);n.TextAlignment=TextAlignment.Right;At(row,n,1);page.Children.Add(row);
                }
                page.Children.Add(Rule());var total=Columns(Star,GridLength.Auto);total.Margin=new Thickness(3,8,4,5);
                At(total,Text(L("Total words","总词数"),15,green,true),0);At(total,Text(result.Words.ToString("N0"),17,green,true),1);page.Children.Add(total);
                Help(page,L("Section totals include their subsections. Prose in the abstract, body and appendix counts once. Headings, math and exhibits are excluded.","章节词数包含下级小节。摘要、正文和附录各计入总数一次。标题、公式与图表不计入。"));
                foreach(var warning in result.Warnings) Help(page,warning);
            }
            catch(Exception e){Help(page,L("Unable to read the manuscript. ","无法读取稿件。")+e.Message);}
            page.Children.Add(Rule(4,12));Overleaf(manuscript,false);
        }
        void Overleaf(string main,bool isLetter)
        {
            var bar=Columns(Star,GridLength.Auto);At(bar,Heading("Overleaf"),0);
            var link=Button("overleaf.com/project  ↗",()=>Open("https://www.overleaf.com/project"));
            link.Background=Brushes.Transparent;link.BorderThickness=new Thickness(0);link.Padding=new Thickness(2);link.ToolTip="https://www.overleaf.com/project";At(bar,link,1);page.Children.Add(bar);
            Help(page,L("Open a new project from the current local files, or save a ZIP for upload.","用当前本地文件创建 Overleaf 项目，或保存可供上传的 ZIP。"));
            var buttons=new WrapPanel();buttons.Children.Add(Button(L("Open in Overleaf  ↗","在 Overleaf 中打开  ↗"),()=>Import(main,isLetter),true));
            buttons.Children.Add(Button(isLetter?L("Save letter ZIP","保存回复信 ZIP"):L("Save manuscript ZIP","保存稿件 ZIP"),()=>Export(main,isLetter)));page.Children.Add(buttons);
        }
        void LetterPage()
        {
            Header(L("Submission / Response letter","投稿 / 回复信"),L("Response letter","回复信"));
            BuildPdfControls(responsePdf);
            page.Children.Add(Heading(L("Response to reviewers","审稿意见回复")));
            Help(page,L("The editable example includes a cover letter, a linked contents page, reviewers’ comments and replies, and excerpts from both manuscript versions.","可编辑示例包括投稿回复首页、可点击的目录、审稿意见、作者逐条答复及新旧稿对照片段。"));
            Help(page,project.Display(letter));
            var row=new WrapPanel();
            row.Children.Add(Button(L("View sample PDF","查看示例 PDF"),()=>Open(Path.Combine(root,@"submission\previews\Response_Letter.pdf"))));
            row.Children.Add(Button(L("Open template folder","打开模板文件夹"),()=>Open(Path.GetDirectoryName(letter))));
            page.Children.Add(row);page.Children.Add(Rule(15,15));Overleaf(letter,true);
        }
        void SubmissionPage()
        {
            bool diff=view==1;int job=diff?0:1;
            Header(L("Submission / ","投稿 / ")+(diff?"LaTeX diff":L("Flatten subfiles","合并子文件")),diff?L("LaTeX diff","LaTeX 修订对照"):L("Flatten subfiles","合并子文件"));
            Help(page,diff?L("Compare two source versions and compile the marked changes into a PDF.","对照两版 LaTeX 源文件，编译带修订标记的 PDF。"):L("Combine the manuscript’s TeX inputs into one file and package it with the figures and bibliography.","将各章节合并成一个 TeX 文件，并与图片及参考文献一起打包。"));
            PathRow(diff?0:2,L("Current manuscript","当前稿件"),job);
            if(diff)PathRow(1,L("Previous manuscript","修改前的稿件"),job);
            page.Children.Add(Rule(13,17));
            var row=new WrapPanel();
            var go=Button(diff?L("Generate LaTeX diff PDF","生成 LaTeX diff PDF"):L("Flatten subfiles","一键合并子文件"),()=>RunJob(job),true);
            go.IsEnabled=!working[job];row.Children.Add(go);
            if(results[job]!=null && File.Exists(results[job]))
                row.Children.Add(Button(diff?L("Download PDF","下载 PDF"):L("Download ZIP","下载 ZIP"),()=>Download(results[job],diff?"Revision_Records.pdf":"Flattened_manuscript.zip")));
            page.Children.Add(row);
            if(working[job]) {var p=new ProgressBar{IsIndeterminate=true,Height=3,Margin=new Thickness(0,10,0,8)};page.Children.Add(p);}
            string msg=working[job]?L("Generating…","正在生成…"):results[job]!=null?L("Ready to download.","已生成，可以下载。"):"";
            liveStatus=Text(msg,13.5,green,true);liveStatus.Margin=new Thickness(0,8,0,5);page.Children.Add(liveStatus);
            if(!String.IsNullOrEmpty(errors[job])) {var e=Text(errors[job],13,"#8B372B");e.TextWrapping=TextWrapping.Wrap;page.Children.Add(e);}
            if(!String.IsNullOrEmpty(logs[job])&&!working[job])
            {
                var box=new TextBox{Text=logs[job],IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(8)};
                page.Children.Add(new Expander{Header=L("Build details","运行详情"),Content=box,Margin=new Thickness(0,12,0,0)});
            }
        }
        void PathRow(int id,string title,int job)
        {
            var heading=Text(title,14,ink,true);heading.Margin=new Thickness(0,12,0,5);page.Children.Add(heading);
            var row=Columns(Star,GridLength.Auto,GridLength.Auto);
            var t=new TextBox{Text=paths[id],IsReadOnly=!unlocked[id] || working[job],TextWrapping=TextWrapping.Wrap,
                Padding=new Thickness(9,8,9,8),FontSize=12.5,Foreground=Color(ink),BorderBrush=Color(line),
                Background=Color(unlocked[id]?"#FFFFFF":"#F0F2ED"),VerticalContentAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(t,title);
            t.TextChanged+=(s,e)=>{paths[id]=t.Text;results[job]=null;errors[job]=null;logs[job]=null;};
            At(row,t,0);
            var toggle=Button(unlocked[id]?"\uE785":"\uE72E",()=>{if(unlocked[id])SavePreferences(true);unlocked[id]=!unlocked[id];results[job]=errors[job]=logs[job]=null;Draw();});
            toggle.FontFamily=new FontFamily("Segoe MDL2 Assets");toggle.FontSize=17;toggle.Padding=new Thickness(10,5,10,5);
            string tip=unlocked[id]?L("Lock path","锁定路径"):L("Unlock path","解锁路径");
            toggle.ToolTip=tip;AutomationProperties.SetName(toggle,tip+" · "+title);toggle.IsEnabled=!working[job];
            toggle.Margin=new Thickness(5,0,0,0);At(row,toggle,1);
            if(unlocked[id])
            {
                var browse=Button(L("Browse…","浏览…"),()=>{
                    var dlg=new OpenFileDialog{Filter=L("LaTeX source or ZIP","LaTeX 源文件或 ZIP")+"|*.tex;*.zip",CheckFileExists=true};
                    if(dlg.ShowDialog(Window)==true){paths[id]=dlg.FileName;results[job]=errors[job]=logs[job]=null;SavePreferences(true);Draw();}
                });browse.Margin=new Thickness(5,0,0,0);browse.IsEnabled=!working[job];At(row,browse,2);
            }
            page.Children.Add(row);
        }
        async void RunJob(int job)
        {
            if(working[job]) return;
            try{SavePreferences(true);}catch(Exception e){ShowError(e);return;}
            Array.Clear(unlocked,0,unlocked.Length);
            string current=paths[job==0?0:2].Trim().Trim('"'),previous=paths[1].Trim().Trim('"');
            string dest=Path.Combine(session,Guid.NewGuid().ToString("N")+(job==0?".pdf":".zip"));
            working[job]=true;results[job]=errors[job]=logs[job]=null;Draw();
            Action<string> log = value => Window.Dispatcher.Invoke(new Action(()=>{
                logs[job]=(logs[job]??"")+value+Environment.NewLine;
                if(view==job+1 && liveStatus!=null)liveStatus.Text=value;
            }));
            try{
                await Task.Run(()=>{
                    if(job==0)Submission.BuildDiff(current,previous,dest,log);
                    else Submission.FlattenZip(current,dest,log);
                });
                results[job]=dest;
            }catch(Exception e){errors[job]=L("Generation failed. ","生成失败。")+e.Message;}
            finally{working[job]=false;if(view==job+1)Draw();}
        }
        static void Open(string target) { Process.Start(new ProcessStartInfo(target){UseShellExecute=true}); }
        string ChooseDestination(string name)
        {
            string extension=Path.GetExtension(name);
            var s=new SaveFileDialog{FileName=name,Filter=extension.ToUpperInvariant().Substring(1)+"|*"+extension,DefaultExt=extension,AddExtension=true,OverwritePrompt=false};
            while(s.ShowDialog(Window)==true)
            {
                if(!File.Exists(s.FileName))return s.FileName;
                MessageBox.Show(Window,L("A file with that name already exists. Choose a new name to keep both files.","已有同名文件。请使用新文件名以保留两份文件。"),"Manuscript Desk");
            }return null;
        }
        void Download(string file,string name)
        {
            var dest=ChooseDestination(name);if(dest!=null)File.Copy(file,dest,false);
        }
        void Export(string main,bool isLetter)
        {
            string name=isLetter?"Response_Letter.zip":"Manuscript.zip";
            string dest=ChooseDestination(name);if(dest==null)return;
            string temp=Path.Combine(session,Guid.NewGuid().ToString("N")+".zip");
            Overview.ExportProject(main,temp);File.Copy(temp,dest,false);
        }
        void Import(string main,bool isLetter)
        {
            string token=Guid.NewGuid().ToString("N"),zip=Path.Combine(session,token+".zip");
            Overview.ExportProject(main,zip);
            string html=Path.Combine(session,token+".html");
            string button=L("Continue to Overleaf","继续前往 Overleaf");
            File.WriteAllText(html,"<!doctype html><html><head><meta charset='utf-8'><meta name='referrer' content='no-referrer'><title>Manuscript Desk · Overleaf</title></head><body><form method='post' action='https://www.overleaf.com/docs'><input type='hidden' name='snip_uri' value='data:application/zip;base64,"+
                Convert.ToBase64String(File.ReadAllBytes(zip))+"'><input type='hidden' name='engine' value='"+(isLetter?"pdflatex":"xelatex")+"'><input type='hidden' name='main_document' value='"+WebUtility.HtmlEncode(Path.GetFileName(main))+"'><button>"+button+"</button></form><script>document.forms[0].submit();</script></body></html>",new UTF8Encoding(false));
            Open(html);
        }
    }
}
