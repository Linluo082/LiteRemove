using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
namespace RightClickUninstall
{
    internal sealed class App
    {
        internal string Name, Publisher, Version, Package, Link;
        internal InstallEntry Entry;
        internal bool Store {get{return Package!=null;}}
        internal string Folder {get{return Store ? "" : (Entry.InstallLocation??"").Trim('"').TrimEnd('\\');}}
        internal string Detail {get{return Store ? Package : Folder;}}
    }
    static class Engine
    {
        internal static bool Local(string p)
        {
            return !String.IsNullOrEmpty(p) && Regex.IsMatch(p,@"^[A-Za-z]:\\") && !p.Substring(2).Contains(":")
                && !p.Contains("/") && !p.Contains("\"") && !p.Contains("\n") && !p.Contains("\r");
        }
        internal static bool Under(string file,string folder)
        {
            return Local(file) && Local(folder) && folder.Length>3 &&
                Path.GetFullPath(file).StartsWith(Path.GetFullPath(folder).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
        internal static List<App> Desktop()
        {
            return InstallIndex.LoadAll().GroupBy(e=>e.Hive+"|"+e.SubKeyPath+"|"+e.UninstallString)
                .Select(g=>g.First()).Select(e=>new App{Name=e.DisplayName,Publisher=e.Publisher,Version=e.DisplayVersion,Entry=e})
                .OrderBy(a=>a.Name).ToList();
        }
        // 只按路径匹配，重名或多个候选交给用户选择
        internal static List<App> Match(List<App> apps,string target)
        {
            return apps.Where(a=>!a.Store && (Under(target,a.Folder) ||
                (Local(target) && String.Equals((a.Entry.DisplayIcon??"").Split(',')[0].Trim('"'),target,StringComparison.OrdinalIgnoreCase)))).ToList();
        }
        internal static ProcessStartInfo Command(string raw)
        {
            // 保留卸载器的交互界面。MSI 仅允许单个产品 GUID
            var s=(raw??"").Trim();
            var m=Regex.Match(s,@"^(?:""?(?:[a-z]:\\[^""]*\\)?msiexec(?:\.exe)?""?)\s+/(?:i|x|package|uninstall)\s*(\{[a-f0-9-]+\})$",RegexOptions.IgnoreCase);
            Guid id;
            if(m.Success && Guid.TryParse(m.Groups[1].Value,out id))
                return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x "+id.ToString("B"));
            m=Regex.Match(s,@"^(?:""([^""]+\.exe)""|([^""]+?\.exe))(?:\s+(.*))?$",RegexOptions.IgnoreCase);
            string exe=m.Groups[1].Value+m.Groups[2].Value;
            if(!m.Success || !Local(exe) || (!s.StartsWith("\"") && exe.Contains(" ") && Regex.IsMatch(exe,@"\.exe\s",RegexOptions.IgnoreCase)) || !File.Exists(exe) ||
                Regex.IsMatch(Path.GetFileName(exe),@"^(cmd|powershell|pwsh|msiexec|wscript|cscript|rundll32|regsvr32|mshta|explorer)\.exe$",RegexOptions.IgnoreCase))
                return null;
            return new ProcessStartInfo(exe,m.Groups[3].Value);
        }
        internal static bool Gone(App a)
        {
            // 权限异常不能被当作卸载成功
            using(var b=RegistryKey.OpenBaseKey(a.Entry.Hive,a.Entry.View))
            using(var k=b.OpenSubKey(a.Entry.SubKeyPath)) return k==null;
        }
        internal static bool CanClean(int code,bool gone) {return code==0 && gone;}
        internal static int Run(App app,ProcessStartInfo plan)
        {
            if(app.Store) return RemoveStore(app.Package);
            if(plan==null || Gone(app)) return -1;
            using(var b=RegistryKey.OpenBaseKey(app.Entry.Hive,app.Entry.View))
            using(var k=b.OpenSubKey(app.Entry.SubKeyPath))
            {
                if(k==null)return -1;
                string raw=Convert.ToString(k.GetValue("UninstallString"));
                Guid guid;
                if(raw=="" && Convert.ToString(k.GetValue("WindowsInstaller"))=="1" && Guid.TryParse(app.Entry.KeyName,out guid))
                    raw="msiexec.exe /x "+app.Entry.KeyName;
                var check=Command(raw);
                if(check==null || check.FileName!=plan.FileName)return -1;
                if(check.Arguments!=plan.Arguments)
                {
                    // 执行前再次核对当前注册表，防止确认期间命令发生变化
                    var quiet=ShortcutFlow.Quiet(check,app.Entry.KeyName,Convert.ToString(k.GetValue("QuietUninstallString")));
                    if(quiet==null || quiet.Arguments!=plan.Arguments)return -1;
                }
            }
            plan.UseShellExecute=true;
            using(var p=Process.Start(plan))
            {
                if(p==null || !p.WaitForExit(600000)) return -5;
                int code=p.ExitCode;
                if(code!=0)return code;
                return CanClean(code,Gone(app)) ? 0 : -6;
            }
        }
        static string Shell(string script)
        {
            // 只执行固定脚本，包标识另行限制字符
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(
                "$ProgressPreference='SilentlyContinue'; $ErrorActionPreference='Stop'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); "+script)));
            info.UseShellExecute=false; info.RedirectStandardOutput=true; info.CreateNoWindow=true; info.StandardOutputEncoding=Encoding.UTF8;
            using(var p=Process.Start(info))
            {
                var result=p.StandardOutput.ReadToEndAsync();
                if(!p.WaitForExit(180000)) throw new TimeoutException();
                if(p.ExitCode!=0 || !result.Wait(3000)) throw new InvalidOperationException(Program.T("商店应用操作失败，请在 Windows 设置中核实。","Store operation failed. Check Windows Settings."));
                return result.Result;
            }
        }
        internal static List<App> StoreApps()
        {
            var apps=new List<App>();
            foreach(var line in Shell("Get-AppxPackage -PackageTypeFilter Main | Where-Object { !$_.NonRemovable -and !$_.IsFramework } | ForEach-Object { $_.Name + [char]9 + $_.PackageFullName + [char]9 + $_.Version }").Split('\n'))
            {
                var f=line.Trim().Split('\t');
                if(f.Length==3 && ValidPackage(f[1])) apps.Add(new App{Name=f[0],Package=f[1],Version=f[2],Publisher="Microsoft Store"});
            }
            return apps.OrderBy(a=>a.Name).ToList();
        }
        internal static bool ValidPackage(string s){return Regex.IsMatch(s,@"\A[A-Za-z0-9._-]+\z");}
        static int RemoveStore(string s)
        {
            if(!ValidPackage(s)) return -1;
            Shell("$p=Get-AppxPackage | Where-Object { $_.PackageFullName -eq '"+s+"' -and !$_.NonRemovable -and !$_.IsFramework }; if(!$p){exit 2}; Remove-AppxPackage -Package '"+s+"'; if(Get-AppxPackage | Where-Object { $_.PackageFullName -eq '"+s+"' }){exit 3}");
            return 0;
        }
    }
}
