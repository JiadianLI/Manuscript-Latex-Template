using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ManuscriptDesk
{
    public static class PortableRuntime
    {
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern uint GetShortPathName(string path,StringBuilder buffer,uint size);
        // TeX subprocesses may use Win32 routines with legacy path limits.
        static string CompilerRoot(string path)
        {
            if(path.Length<115)return path;
            var buffer=new StringBuilder(1024);
            uint count=GetShortPathName(path,buffer,(uint)buffer.Capacity);
            return count>0 && count<buffer.Capacity ? buffer.ToString() : path;
        }
        static string ExtendedPath(string absolute)
        {
            if(absolute.StartsWith(@"\\?\"))return absolute;
            return absolute.StartsWith(@"\\") ? @"\\?\UNC\"+absolute.Substring(2) : @"\\?\"+absolute;
        }
        public static string Resolve(Action<string> log)
        {
            string payload=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"App\payload");
            if(!Directory.Exists(payload))return null;
            string[] bundles=Directory.GetFiles(payload,"*.zip").OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
            if(bundles.Length==0)return null;
            string manifest=Path.Combine(payload,"SHA256SUMS");
            string key;
            using(var hash=SHA256.Create()) key=Hex(hash.ComputeHash(File.ReadAllBytes(manifest))).Substring(0,20);
            var parent=Path.GetFullPath(Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA")??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ManuscriptDesk","tex"));
            var target=Path.Combine(parent,key);
            string ready=Path.Combine(target,".ready");
            if(File.Exists(ready) && File.Exists(Path.Combine(target,@"bin\windows\xelatex.exe")))return CompilerRoot(target);
            using(var mutex=new Mutex(false,@"Local\ManuscriptDesk-Tex-"+key))
            {
                try{mutex.WaitOne();}catch(AbandonedMutexException){}
                try
                {
                    if(File.Exists(ready))return CompilerRoot(target);
                    log(Submission.Chinese?"首次使用，正在准备随附的排版工具…":"Preparing the bundled typesetting tools for first use…");
                    Directory.CreateDirectory(parent);
                    var staging=Path.GetFullPath(Path.Combine(parent,"new-"+Guid.NewGuid().ToString("N").Substring(0,12)));
                    Directory.CreateDirectory(staging);
                    try
                    {
                        var records=File.ReadAllLines(manifest).Where(s=>!String.IsNullOrWhiteSpace(s))
                            .Select(s=>s.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries))
                            .ToDictionary(p=>p[1].TrimStart('*'),p=>p[0],StringComparer.OrdinalIgnoreCase);
                        if(records.Count!=bundles.Length)throw new InvalidDataException("The typesetting payload is incomplete.");
                        foreach(string zip in bundles)
                        {
                            string expected;
                            using(var file=File.OpenRead(zip))using(var hash=SHA256.Create())
                                if(!records.TryGetValue(Path.GetFileName(zip),out expected)||!String.Equals(expected,Hex(hash.ComputeHash(file)),StringComparison.OrdinalIgnoreCase))
                                    throw new InvalidDataException("Incomplete or damaged component: "+Path.GetFileName(zip));
                            using(var file=File.OpenRead(zip))using(var z=new ZipArchive(file,ZipArchiveMode.Read))
                            foreach(var entry in z.Entries)
                            {
                                string name=entry.FullName.Replace('/',Path.DirectorySeparatorChar);
                                if(Path.IsPathRooted(name)||name.Contains(":")||name.Split(Path.DirectorySeparatorChar).Any(part=>part=="." || part==".." || part.EndsWith(".",StringComparison.Ordinal) || part.EndsWith(" ",StringComparison.Ordinal)))
                                    throw new InvalidDataException("Invalid bundled file name: "+entry.FullName);
                                string path=Path.Combine(staging.Length+name.Length>=238 ? ExtendedPath(staging) : staging,name);
                                if(String.IsNullOrEmpty(entry.Name)){Directory.CreateDirectory(path);continue;}
                                Directory.CreateDirectory(Path.GetDirectoryName(path));
                                using(var input=entry.Open())using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
                            }
                        }
                        if(!File.Exists(Path.Combine(staging,@"bin\windows\xelatex.exe")))throw new InvalidDataException("XeLaTeX is missing from the typesetting payload.");
                        File.WriteAllText(Path.Combine(staging,".ready"),key,Encoding.ASCII);
                        Directory.Move(staging,target);
                    } finally {if(Directory.Exists(staging))Directory.Delete(ExtendedPath(staging),true);}
                    return CompilerRoot(target);
                } finally{mutex.ReleaseMutex();}
            }
        }
        static string Hex(byte[] value){return BitConverter.ToString(value).Replace("-","").ToLowerInvariant();}
    }
}
