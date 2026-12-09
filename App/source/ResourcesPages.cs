using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace ManuscriptDesk
{
    public sealed partial class Desk
    {
        const string PresentationUrl="https://github.com/JiadianLI/Presentation-Beamer-Template";
        string trackingText="";
        bool trackingJustSaved;
        void PresentationPage()
        {
            Header(L("Presentation","演示文稿"),L("Academic presentations","学术演示文稿"));
            page.Children.Add(Heading(L("Research Seminar Beamer","Research Seminar Beamer 模板")));
            Help(page,L("Use this XeLaTeX Beamer template and its AI agent prompts to turn a manuscript into academic slides. The repository includes a slide deck, a fictional paper and prompts for building and revising a talk.",
                "使用这套 XeLaTeX Beamer 模板和 AI Agent 提示词，可将手稿制作成学术幻灯片。仓库提供示例幻灯片、虚构论文，以及生成和修改报告的提示词。"));
            Help(page,PresentationUrl);
            var row=new WrapPanel();
            row.Children.Add(Button(L("Open GitHub repository  ↗","在 GitHub 打开模板  ↗"),()=>Open(PresentationUrl),true));
            page.Children.Add(row);
        }
        static string TrackingUrl(string value)
        {
            if(String.IsNullOrWhiteSpace(value))return null;
            string address=value.Trim();
            if(address.IndexOfAny(new[]{'\r','\n','\t',' ','\\'})>=0)return null;
            if(!address.Contains("://"))address="https://"+address;
            Uri uri;
            if(!Uri.TryCreate(address,UriKind.Absolute,out uri) ||
               !(uri.Scheme==Uri.UriSchemeHttp || uri.Scheme==Uri.UriSchemeHttps) ||
               String.IsNullOrEmpty(uri.Host) || !String.IsNullOrEmpty(uri.UserInfo) ||
               (uri.HostNameType==UriHostNameType.Dns && !uri.Host.Contains(".")))return null;
            return address;
        }
        void ReadTracking()
        {
            trackingJustSaved=false;
            trackingText=File.Exists(project.TrackingFile) ? File.ReadAllText(project.TrackingFile).Trim() : "";
        }
        void TrackingPage()
        {
            Header(L("Submission / Check (if any)","投稿 / 投稿追踪（如有）"),L("Check (if any)","投稿追踪（如有）"));
            page.Children.Add(Heading(L("Journal tracking link","期刊投稿追踪链接")));
            Help(page,L("Save the tracking URL supplied by your journal. Each time you open this page, your default browser opens the saved link.",
                "填入期刊提供的投稿追踪网址并保存。每次进入本页，应用会用系统默认浏览器打开已保存的链接。"));
            var field=new TextBox{Text=trackingText,FontSize=14,TextWrapping=TextWrapping.Wrap,MinHeight=36,Padding=new Thickness(9,8,9,8),
                BorderBrush=Color(line),Foreground=Color(ink),Margin=new Thickness(0,5,0,10)};
            AutomationProperties.SetName(field,L("Journal tracking URL","期刊投稿追踪网址"));
            page.Children.Add(field);
            var actions=new WrapPanel();
            var status=Text(trackingJustSaved?L("Tracking link saved.","追踪链接已保存。"):"",13,green,true);
            var open=Button(L("Open saved link  ↗","打开已保存的链接  ↗"),()=>{
                string saved=File.Exists(project.TrackingFile)?TrackingUrl(File.ReadAllText(project.TrackingFile)):null;
                if(saved!=null)Open(saved);
            });
            bool savedFile=File.Exists(project.TrackingFile);
            open.IsEnabled=savedFile && TrackingUrl(File.ReadAllText(project.TrackingFile))!=null;
            var save=Button(L("Save link","保存链接"),()=>{
                string address=TrackingUrl(field.Text);
                if(address==null){status.Text=L("Enter a valid journal web address, such as https://journal.example/track.","请输入有效的期刊网址，例如 https://journal.example/track。");status.Foreground=Color("#8B372B");return;}
                ProjectFiles.AtomicSave(project.TrackingFile,address+Environment.NewLine);
                trackingText=address;trackingJustSaved=true;Draw();
            },true);
            field.TextChanged+=(s,e)=>{trackingText=field.Text;trackingJustSaved=false;status.Text="";};
            actions.Children.Add(save);actions.Children.Add(open);
            if(savedFile && !String.IsNullOrWhiteSpace(File.ReadAllText(project.TrackingFile)))
                actions.Children.Add(Button(L("Clear saved link","清除已保存的链接"),()=>{
                    ProjectFiles.AtomicSave(project.TrackingFile,"");trackingText="";trackingJustSaved=false;Draw();
                }));
            page.Children.Add(actions);page.Children.Add(status);
        }
    }
}
