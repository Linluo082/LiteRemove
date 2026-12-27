using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows.Forms;
namespace RightClickUninstall
{
    internal static class SteamGames
    {
        static string T(string zh,string en){return Program.T(zh,en);}
        internal static string Id(string text)
        {
            // 只读 InternetShortcut 的唯一游戏编号，绝不把 URL 当作命令执行。
            string id=null;bool section=false;
            foreach(var raw in text.Split('\n'))
            {
                var line=raw.Trim();
                if(line.StartsWith("["))section=line.Equals("[InternetShortcut]",StringComparison.OrdinalIgnoreCase);
                if(!Regex.IsMatch(line,@"^URL\s*=",RegexOptions.IgnoreCase))continue;
                var match=Regex.Match(line,@"^URL=steam://rungameid/([1-9][0-9]{0,9})$",RegexOptions.IgnoreCase);
                uint n;
                if(id!=null || !section || !match.Success || !UInt32.TryParse(match.Groups[1].Value,out n))return null;
                id=match.Groups[1].Value;
            }
            return id;
        }
        internal static string Read(string path)
        {
            if(!Engine.Local(path) || !path.EndsWith(".url",StringComparison.OrdinalIgnoreCase) ||
                new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return null;
            Vault.Guard(path);
            using(var s=File.OpenRead(path))
            {
                if(s.Length>65536)return null;
                using(var r=new StreamReader(s))return Id(r.ReadToEnd());
            }
        }
        internal static bool Game(App app)
        {
            return !app.Store && app.Entry!=null && (app.Entry.KeyName??"").StartsWith("Steam App ",StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Valid(App app,string id,ProcessStartInfo cmd,string client)
        {
            return Game(app) && id!=null && Regex.IsMatch(id,@"\A[1-9][0-9]{0,9}\z") &&
                app.Entry.KeyName=="Steam App "+id && cmd!=null && cmd.Arguments=="steam://uninstall/"+id &&
                String.Equals(cmd.FileName,client,StringComparison.OrdinalIgnoreCase) &&
                String.Equals(Path.GetFileName(client),"steam.exe",StringComparison.OrdinalIgnoreCase);
        }
        internal static string Client()
        {
            return Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamExe","")).Replace('/','\\');
        }
        internal static App Match(List<App> apps,string id)
        {
            if(id==null)return null;
            var found=apps.Where(a=>Game(a) && a.Entry.KeyName=="Steam App "+id).ToArray();
            return found.Length==1 && Valid(found[0],id,Engine.Command(found[0].Entry.UninstallString),Client())?found[0]:null;
        }
        internal static void Open(App app)
        {
            if(app!=null)
            {
                var id=app.Entry.KeyName.Substring(10);
                var current=Match(Engine.Desktop(),id);
                if(current!=null && current.Entry.UninstallString==app.Entry.UninstallString)
                {
                    var cmd=Engine.Command(current.Entry.UninstallString);
                    if(cmd!=null && Program.IsExe(cmd.FileName))
                    {
                        using(var process=Process.Start(cmd)){}
                        Journal.Write(current.Name,T("已交给 Steam，请在客户端确认。","Sent to Steam for confirmation."));
                        return;
                    }
                }
            }
            MessageBox.Show(T("找不到对应的 Steam 游戏。请在 Steam 游戏库中核对。","No matching Steam game. Check your Steam library."),"LiteRemove");
        }
    }

    internal static class ExitApp
    {
        // 仅接触同一会话、独立安装目录下登记的主窗口，不按模糊进程名结束后台服务。
        internal static bool Eligible(App app,string exe,string uninstaller)
        {
            if(SteamGames.Game(app) || !Program.IsExe(exe) || SelfRemoval.IsSelf(exe) ||
                String.Equals(exe,uninstaller,StringComparison.OrdinalIgnoreCase) || !Engine.Under(exe,app.Folder))return false;
            if(Regex.IsMatch(exe,@"\\(EasyAntiCheat|BattlEye|AntiCheatExpert|WindowsApps|Common Files)\\",RegexOptions.IgnoreCase))return false;
            return !Regex.IsMatch(Path.GetFileName(exe),@"^(steam|chrome|firefox|msedge|brave|opera|explorer|javaw?|pythonw?|cmd|pwsh|powershell|unins.*|setup|.*anticheat.*|.*battleye.*|ace.*)\.exe$",RegexOptions.IgnoreCase);
        }
        internal static bool Close(App app,ProcessStartInfo plan,Func<string,bool> ask=null,int wait=5000)
        {
            var exe=(app.Entry.DisplayIcon??"").Split(',')[0].Trim('"');
            if(!Eligible(app,exe,plan.FileName) || !AutoClean.Exclusive(app,InstallIndex.LoadAll(true)))return true;
            using(var self=Process.GetCurrentProcess())
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            using(p)
            {
                try
                {
                    if(p.Id==self.Id || p.SessionId!=self.SessionId || p.MainWindowHandle==IntPtr.Zero ||
                        !String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))continue;
                    var handle=p.Handle;
                    p.CloseMainWindow();
                    if(p.WaitForExit(wait))continue;
                    if(ask!=null?!ask(exe):MessageBox.Show(Program.T("仍在运行。强制关闭会丢失未保存的工作。强制关闭并继续卸载？","Still running. Force closing loses unsaved work. Force close and uninstall?")+
                        "\n\n"+exe+" (PID "+p.Id+")","LiteRemove",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
                    if(!p.HasExited)
                    {
                        p.Refresh();
                        if(p.MainWindowHandle==IntPtr.Zero || !String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return false;
                        p.Kill();if(!p.WaitForExit(5000))return false;
                    }
                }
                catch(InvalidOperationException){if(!p.HasExited)return false;}
                catch(System.ComponentModel.Win32Exception){return false;}
            }
            return true;
        }
    }
}
