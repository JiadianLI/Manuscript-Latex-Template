using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ManuscriptDesk
{
    public sealed partial class Desk
    {
        sealed class PdfState
        {
            public bool Working, Requested;
            public string File, Error;
            public int PageCount;
            public int Page;
            public double Zoom = 1;
        }
        readonly PdfState paperPdf = new PdfState(), responsePdf = new PdfState();
        PdfState displayedPdf;
        PdfState CurrentPdf { get { return view == 3 ? responsePdf : paperPdf; } }
        bool manuscriptWorking { get { return paperPdf.Working || responsePdf.Working; } }
        bool previewVisible, pageRendering;
        DispatcherTimer renderTimer;
        int renderVersion;
        TextBlock compileStatus;
        GridLength editorFraction = new GridLength(.47, GridUnitType.Star);
        GridLength previewFraction = new GridLength(.53, GridUnitType.Star);

        void BuildManuscriptControls()
        {
            BuildPdfControls(paperPdf);
        }

        void BuildPdfControls(PdfState state)
        {
            bool response = state == responsePdf;
            string source = response ? letter : manuscript;
            var actions = new WrapPanel();
            string label = response ? L("Generate response PDF", "生成回复信 PDF") : L("Compile PDF", "编译 PDF");
            var compile = Button(label, () => CompileDocument(state, source), true);
            compile.IsEnabled = !state.Working;
            compile.ToolTip = L("Compile with XeLaTeX", "使用 XeLaTeX 编译");
            actions.Children.Add(compile);
            if (state.File != null)
            {
                actions.Children.Add(Button(L("Save PDF", "保存 PDF"),
                    () => Download(state.File, response ? "Response_Letter.pdf" : Path.GetFileNameWithoutExtension(source) + ".pdf")));
                if (!state.Requested && state.PageCount > 0)
                    actions.Children.Add(Button(L("Show preview", "显示预览"), () => { state.Requested = true; Draw(); }));
            }
            var engine = Text("XeLaTeX", 12, soft);
            engine.Margin = new Thickness(2, 0, 0, 4);
            actions.Children.Add(engine);
            page.Children.Add(actions);
            compileStatus = Text(state.Working ? L("Compiling…", "正在编译…") : "", 12, green);
            if (state.Working)
            {
                compileStatus.Margin = new Thickness(0, 1, 0, 5);
                page.Children.Add(compileStatus);
                page.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 3 });
            }
            if (!String.IsNullOrEmpty(state.Error))
                page.Children.Add(Text(state.Error, 12.5, "#903C2C"));
            page.Children.Add(Rule(7, 13));
        }

        async void CompileDocument(PdfState state, string source)
        {
            if (state.Working) return;
            state.Working = true;
            state.Error = null;
            state.File = null;
            state.Requested = false;
            Draw();
            try
            {
                string file = Path.Combine(session, Guid.NewGuid().ToString("N") + ".pdf");
                await Task.Run(() => Submission.CompileManuscript(source, file, message =>
                    Window.Dispatcher.BeginInvoke(new Action(() => {
                        if ((view==0 || view==3) && CurrentPdf==state && state.Working) compileStatus.Text = message;
                    }))));
                state.File = file;
                try
                {
                    byte[] count = await Task.Run(() => RunPdfRenderer(file, -1, 0));
                    state.PageCount = Int32.Parse(System.Text.Encoding.ASCII.GetString(count), CultureInfo.InvariantCulture);
                    if (state.PageCount < 1) throw new InvalidDataException("The PDF has no pages.");
                    state.Page = 0;
                    state.Zoom = 1;
                    state.Requested = true;
                    if (displayedPdf == state) displayedPdf = null;
                }
                catch (Exception e)
                {
                    state.Requested = false;
                    state.PageCount = 0;
                    state.Error = L("Could not open the PDF preview. ", "无法打开 PDF 预览。") + e.Message;
                }
            }
            catch (Exception e) { state.Error = L("Compilation failed. ", "编译失败。") + e.Message; }
            finally
            {
                state.Working = false;
                if ((view == 0 || view == 3) && CurrentPdf == state) Draw();
            }
        }

        void SyncPreview()
        {
            var state = CurrentPdf;
            var visible = (view == 0 || view == 3) && state.Requested && state.PageCount > 0;
            if (visible && renderTimer == null)
            {
                renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
                renderTimer.Tick += (s, e) => { renderTimer.Stop(); RenderCurrentPage(); };
                Part<ScrollViewer>("PdfScroll").SizeChanged += (s, e) => {
                    if (e.WidthChanged && previewVisible) QueuePageRender();
                };
                Part<Button>("PdfClose").Click += (s, e) => { CurrentPdf.Requested = false; Draw(); };
                Window.Closed += (s, e) => {
                    previewVisible = false; renderVersion++; renderTimer.Stop();
                };
            }
            if (previewVisible != visible)
            {
                var editor = Part<ColumnDefinition>("ManuscriptCol");
                var viewer = Part<ColumnDefinition>("PdfCol");
                if (!visible) { editorFraction = editor.Width; previewFraction = viewer.Width; }
                editor.MinWidth = visible ? 235 : 0;
                viewer.MinWidth = visible ? 210 : 0;
                editor.Width = visible ? editorFraction : Star;
                viewer.Width = visible ? previewFraction : new GridLength(0);
                Part<ColumnDefinition>("SplitterCol").Width = new GridLength(visible ? 5 : 0);
                Part<GridSplitter>("PdfSplitter").Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                Part<Grid>("PdfPane").Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                page.Margin = visible ? new Thickness(16, 20, 15, 22) : new Thickness(32, 27, 32, 30);
                previewVisible = visible;
            }
            if (!visible) return;
            if (displayedPdf != state)
            {
                displayedPdf = state;
                Part<Border>("PdfPaper").Visibility = Visibility.Hidden;
                Part<Image>("PdfImage").Source = null;
                Part<ScrollViewer>("PdfScroll").ScrollToTop();
            }
            Part<TextBlock>("PdfHeading").Text = L("PDF preview", "PDF 预览");
            string hide = L("Hide preview", "收起预览");
            Part<Button>("PdfClose").ToolTip = hide;
            AutomationProperties.SetName(Part<Button>("PdfClose"), hide);
            Part<GridSplitter>("PdfSplitter").ToolTip = L("Drag to resize the preview", "拖动以调整预览宽度");
            SetupPreviewToolbar();
            QueuePageRender();
        }

        Button ToolButton(string caption, string name, Action action, bool enabled = true)
        {
            var b = Button(caption, action);
            b.ToolTip = name;
            AutomationProperties.SetName(b, name);
            b.Margin = new Thickness(0, 2, 4, 2);
            b.Padding = new Thickness(7, 2, 7, 2);
            b.MinHeight = 25;
            b.MinWidth = 26;
            b.IsEnabled = enabled;
            return b;
        }

        void SetupPreviewToolbar()
        {
            var state = CurrentPdf;
            var tools = Part<WrapPanel>("PdfToolbar");
            tools.Children.Clear();
            var pages = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 7, 0) };
            pages.Children.Add(ToolButton("‹", L("Previous page", "上一页"), () => ChangePage(-1), state.Page > 0));
            var indicator = Text((state.Page + 1) + " / " + state.PageCount, 12.5, ink, true);
            indicator.Margin = new Thickness(1, 0, 6, 0);
            pages.Children.Add(indicator);
            pages.Children.Add(ToolButton("›", L("Next page", "下一页"), () => ChangePage(1),
                state.Page + 1 < state.PageCount));
            tools.Children.Add(pages);
            var zoom = new StackPanel { Orientation = Orientation.Horizontal };
            zoom.Children.Add(ToolButton("−", L("Zoom out", "缩小"), () => SetZoom(state.Zoom - .25), state.Zoom > .5));
            zoom.Children.Add(ToolButton("+", L("Zoom in", "放大"), () => SetZoom(state.Zoom + .25), state.Zoom < 3));
            zoom.Children.Add(ToolButton(L("Fit width", "适合宽度"), L("Fit page to pane width", "按窗格宽度显示"),
                () => SetZoom(1)));
            tools.Children.Add(zoom);
        }

        void ChangePage(int step)
        {
            var state = CurrentPdf;
            int next = (int)state.Page + step;
            if (next < 0 || next >= state.PageCount) return;
            state.Page = next;
            Part<ScrollViewer>("PdfScroll").ScrollToTop();
            Part<Border>("PdfPaper").Visibility = Visibility.Hidden;
            SetupPreviewToolbar();
            QueuePageRender();
        }

        void SetZoom(double scale)
        {
            CurrentPdf.Zoom = Math.Max(.5, Math.Min(3, scale));
            SetupPreviewToolbar();
            QueuePageRender();
        }

        double DesiredPageWidth()
        {
            // Reserve space for a vertical scrollbar so fitting a page never creates a horizontal scrollbar.
            var scroll = Part<ScrollViewer>("PdfScroll");
            return Math.Max(72, scroll.ActualWidth - 26 - SystemParameters.VerticalScrollBarWidth) * CurrentPdf.Zoom;
        }

        void QueuePageRender()
        {
            if (!previewVisible || renderTimer == null) return;
            renderVersion++;
            Part<Image>("PdfImage").Width = DesiredPageWidth();
            renderTimer.Stop();
            renderTimer.Start();
        }

        async void RenderCurrentPage()
        {
            var state = CurrentPdf;
            if (!previewVisible || pageRendering || state.PageCount < 1) return;
            pageRendering = true;
            int version = renderVersion;
            var image = Part<Image>("PdfImage");
            var notice = Part<TextBlock>("PdfNotice");
            if (Part<Border>("PdfPaper").Visibility != Visibility.Visible)
            {
                notice.Text = L("Rendering page…", "正在显示页面…");
                notice.Visibility = Visibility.Visible;
            }
            try
            {
                int pixels = (int)Math.Min(4000, Math.Max(320, Math.Ceiling(DesiredPageWidth() * 2)));
                int index = state.Page;
                string file = state.File;
                byte[] encoded = await Task.Run(() => RunPdfRenderer(file, index, pixels));
                if (renderVersion != version || !previewVisible) return;
                var bitmap = new BitmapImage();
                using (var source = new MemoryStream(encoded, false))
                {
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = source;
                    bitmap.EndInit();
                    bitmap.Freeze();
                }
                image.Source = bitmap;
                image.Width = DesiredPageWidth();
                Part<Border>("PdfPaper").Visibility = Visibility.Visible;
                notice.Visibility = Visibility.Collapsed;
            }
            catch (Exception e)
            {
                if (renderVersion == version && previewVisible)
                {
                    notice.Text = L("Could not render this page. ", "无法显示此页。") + e.Message;
                    notice.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                pageRendering = false;
                if (previewVisible && renderVersion != version) { renderTimer.Stop(); renderTimer.Start(); }
            }
        }

        // Keep WinRT PDF objects in their own MTA process. WPF only receives a page image.
        byte[] RunPdfRenderer(string file, int index, int width)
        {
            string exe = Path.Combine(root, @"App\PdfRenderer.exe");
            var info = new ProcessStartInfo(exe, "\"" + file + "\" " +
                index.ToString(CultureInfo.InvariantCulture) + " " + width.ToString(CultureInfo.InvariantCulture)) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true, StandardErrorEncoding = System.Text.Encoding.UTF8
            };
            using (var process = Process.Start(info))
            using (var data = new MemoryStream())
            {
                var output = process.StandardOutput.BaseStream.CopyToAsync(data);
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(90000))
                {
                    process.Kill();
                    process.WaitForExit();
                    throw new TimeoutException(L("PDF rendering timed out.", "PDF 渲染超时。"));
                }
                Task.WaitAll(output, error);
                if (process.ExitCode != 0) throw new IOException(error.Result.Trim());
                return data.ToArray();
            }
        }
    }
}
