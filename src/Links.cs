using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace RightClickUninstall
{
    internal sealed class Links
    {
        internal readonly List<App> Strong=new List<App>(), Related=new List<App>();
        internal App Direct;
        static bool Eq(string x,string y){return !String.IsNullOrWhiteSpace(x) && String.Equals(x,y,StringComparison.OrdinalIgnoreCase);}
        static bool Has(string x,string y){return !String.IsNullOrEmpty(x) && !String.IsNullOrEmpty(y) && y.Length>=2 && x.IndexOf(y,StringComparison.OrdinalIgnoreCase)>=0;}
        static bool Named(string label,App a){return Has(label,a.Name)||Has(a.Name,label);}
        static bool Token(string text,string value)
        {
            return (text??"").Split(new[]{' ','\t','"','='},StringSplitOptions.RemoveEmptyEntries).Any(t=>Eq(t,value));
        }
        // 共享目录及不规范路径不作为直达证据。
        static string Dir(string p)
        {
            if(!Engine.Local(p) || p.Length>255 || p.IndexOfAny(Path.GetInvalidPathChars())>=0 ||
                p.Contains("*") || p.Contains("?"))return null;
            try
            {
                var d=Path.GetDirectoryName(p);
                if(!Eq(p,Path.GetFullPath(p)) || d.Length<=3 ||
                    Regex.IsMatch(d,@"^[a-z]:\\(Windows(\\.*)?|Program Files( \(x86\))?|ProgramData|Users(\\[^\\]+)?)$|\\(Common Files|Downloads|Desktop|Temp|AppData|Local|Roaming|Programs)$",RegexOptions.IgnoreCase))return null;
                return d;
            }
            catch(ArgumentException){return null;}catch(IOException){return null;}catch(NotSupportedException){return null;}
        }
        internal static Links Find(IEnumerable<App> apps,string target,string label,string args="")
        {
            string product=null,company=null;
            if(Dir(target)!=null && File.Exists(target))
            {
                try
                {
                    var info=FileVersionInfo.GetVersionInfo(target);
                    product=info.ProductName;company=info.CompanyName;
                }
                catch(Exception){ /* 无版本信息时仍可核对登记路径 */ }
            }
            return Resolve(apps,target,label,product,company,args);
        }
        internal static Links Resolve(IEnumerable<App> apps,string target,string label,string product,string company,string args="")
        {
            var result=new Links();
            var dir=Dir(target);
            if(dir!=null && (!target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(Path.GetFileName(target),@"^(explorer|cmd|powershell|pwsh|rundll32|wscript|cscript|msiexec|javaw?|pythonw?|chrome_proxy|msedge_proxy)\.exe$",RegexOptions.IgnoreCase)))dir=null;
            // 独立评分仅影响小窗排序。分数永远不能使模糊候选绕过确认。
            var rank=new Dictionary<App,int>();
            var packages=new List<App>();
            var neighbors=new List<App>();
            foreach(var a in apps)
            {
                if(a.Store)continue;
                var e=a.Entry;
                bool named=Named(label,a),identity=Eq(product,a.Name)||Eq(product,e.KeyName);
                int points=(Eq(label,a.Name)?24:named?6:0)+(identity?28:0)+(Eq(company,a.Publisher)?9:0);
                bool path=false,neighbor=false;
                if(dir!=null)
                {
                    var icon=Regex.Replace(e.DisplayIcon??"",@",\s*-?[0-9]+$","").Trim().Trim('"');
                    bool iconDir=Eq(dir,Dir(icon));
                    var root=a.Folder;
                    bool inside=Engine.Local(root) && Dir(root+"\\x.exe")!=null && Engine.Under(target,root);
                    if((e.UninstallString??"").Trim().TrimStart('"').StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase))
                    {
                        var cmd=Engine.Command(e.UninstallString);
                        neighbor=cmd!=null && Eq(dir,Dir(cmd.FileName));
                    }
                    if(neighbor)
                    {
                        neighbors.Add(a);
                        // 仅比较独立包标识，绝不执行快捷方式参数。
                        if(named && Dir(icon)!=null)
                        {
                            var id=Path.GetFileNameWithoutExtension(icon);
                            if(Regex.IsMatch(id,@"^[a-zA-Z][\w-]*(\.[\w-]+){2,}$") &&
                                Token(args,id) && Token(e.UninstallString,id))packages.Add(a);
                        }
                    }
                    bool adjacent=neighbor && (identity || (named && Eq(label,Path.GetFileName(dir)))) &&
                        (root.Length==0 || inside) && (Eq(company,a.Publisher) || iconDir);
                    bool sibling=iconDir && named && Eq(Regex.Replace(Path.GetFileName(target),@"(32|64)\.exe$",".exe",RegexOptions.IgnoreCase),Path.GetFileName(icon));
                    path=Eq(target,icon) || inside || adjacent || sibling;
                    points+=(Eq(target,icon)?90:inside?48:adjacent?36:sibling?32:0)+(neighbor?12:0);
                    if(packages.Contains(a))points+=120;
                }
                if(path)result.Strong.Add(a);
                if(path || neighbor || identity || named){result.Related.Add(a);rank[a]=points;}
            }
            result.Related.Sort((x,y)=>{
                int order=rank[y].CompareTo(rank[x]);
                return order!=0?order:StringComparer.OrdinalIgnoreCase.Compare(x.Name,y.Name);
            });
            // 子应用的包标识优先；路径与名称冲突时不猜测。
            if(packages.Count==1)result.Direct=packages[0];
            else if(packages.Count==0 && result.Strong.Count==1)
            {
                var only=result.Strong[0];
                bool named=Named(label,only);
                bool conflict=!named && result.Related.Any(a=>a!=only && (Named(label,a)||Eq(company,a.Publisher)));
                bool shared=neighbors.Any(a=>a!=only);
                if(!conflict && (!shared || (named && (Eq(product,only.Entry.KeyName)||Eq(product,only.Name)) &&
                    neighbors.Where(a=>a!=only).All(a=>!Named(label,a)))))result.Direct=only;
            }
            return result;
        }
    }
}
