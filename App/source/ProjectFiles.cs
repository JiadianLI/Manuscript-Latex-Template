using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ManuscriptDesk
{
    // Project-owned settings contain relative paths only. External overrides stay in the local profile.
    internal sealed class ProjectFiles
    {
        public readonly string Root;
        public ProjectFiles(string root) { Root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; }
        string InternalSettings { get { return Path.Combine(Root, @"App\local\paths.xml"); } }
        public string TrackingFile { get { return Path.Combine(Root, @"submission\check\tracking.local.txt"); } }
        public string Letter { get { return Document(Path.Combine(Root, @"submission\response letter"), "main.tex"); } }
        public string Manuscript { get { return Document(Path.Combine(Root, "Manuscript"), "manuscripts.tex"); } }
        public string Baseline
        {
            get
            {
                var directory=Path.Combine(Root, @"submission\latex diff\01_inputs");
                var first=Path.Combine(directory,"last submission.zip");
                if(File.Exists(first)||!Directory.Exists(directory))return first;
                var candidates=Directory.GetFiles(directory,"*.zip");
                return candidates.Length==1 ? candidates[0] : first;
            }
        }
        static string Document(string directory,string expected)
        {
            var first=Path.Combine(directory,expected);
            if(File.Exists(first)||!Directory.Exists(directory))return first;
            foreach(string name in new[]{"manuscript.tex","main.tex"})
            {
                var candidate=Path.Combine(directory,name);
                if(File.Exists(candidate))return candidate;
            }
            var candidates=Directory.GetFiles(directory,"*.tex").Where(file=>Regex.IsMatch(
                File.ReadAllText(file),@"(?m)^[ \t]*\\documentclass\b")).Take(2).ToArray();
            return candidates.Length==1 ? candidates[0] : first;
        }
        public string Absolute(string name)
        {
            name=(name??"").Trim().Trim('"');
            if(name.Length==0)return "";
            return Path.GetFullPath(Path.Combine(Root,name));
        }
        public string Relative(string path)
        {
            var absolute=Absolute(path);
            return absolute.StartsWith(Root,StringComparison.OrdinalIgnoreCase) ? absolute.Substring(Root.Length).Replace('\\','/') : null;
        }
        public string Display(string path) { return Relative(path) ?? path; }
        public void ReadInternal(string[] paths)
        {
            if(!File.Exists(InternalSettings))return;
            var doc=XElement.Load(InternalSettings);
            for(int i=0;i<paths.Length;i++)
            {
                var value=(string)doc.Element("path"+i);
                if(!String.IsNullOrWhiteSpace(value) && !Path.IsPathRooted(value) && Relative(value)!=null)
                    paths[i]=Absolute(value);
            }
        }
        public XElement InternalOverrides(string[] paths,string[] defaults)
        {
            var doc=new XElement("paths");
            for(int i=0;i<paths.Length;i++)
            {
                if(String.Equals(paths[i],defaults[i],StringComparison.OrdinalIgnoreCase))continue;
                string relative=Relative(paths[i]);
                if(relative!=null)doc.Add(new XElement("path"+i,relative));
            }
            return doc;
        }
        public void SaveInternal(XElement doc)
        {
            if(!doc.HasElements && !File.Exists(InternalSettings))return;
            AtomicSave(InternalSettings,doc.ToString());
        }
        public static void AtomicSave(string path,string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllText(temp,value,new System.Text.UTF8Encoding(false));
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
