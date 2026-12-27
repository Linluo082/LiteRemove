using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly: AssemblyTitle("LiteRemove")]
[assembly: AssemblyProduct("LiteRemove")]
[assembly: AssemblyVersion("0.8.0.0")]
[assembly: AssemblyFileVersion("0.8.0.0")]
namespace RightClickUninstall
{
    static class Program
    {
#if EN
        internal static bool English = true;
#else
        internal static bool English = false;
#endif
        internal static string T(string zh,string en) { return English ? en : zh; }
        internal static string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RightClickUninstall","v6");
        [STAThread]
        static void Main(string[] args)
        {
            // 自卸载仅允许无路径参数的固定入口，始终先询问
            if(args.Length==1 && args[0]=="--uninstall"){SelfRemoval.Ask(null);return;}
            if(args.Length>1 || (args.Length==1 && !IsLink(args[0]) && !IsExe(args[0]) && !args[0].EndsWith(".url",StringComparison.OrdinalIgnoreCase))) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==1)ShortcutFlow.Start(args[0]);
            else Application.Run(new MainWindow(false));
        }
        // EXE 仅作为匹配输入，不运行用户选中的文件。
        internal static bool IsExe(string path)
        {
            try
            {
                if(!Engine.Local(path) || !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFullPath(path)!=path || !File.Exists(path) ||
                    Engine.Under(path,Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ||
                    new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)return false;
                Vault.Guard(path);return true;
            }
            catch(Exception){return false;}
        }
        internal static bool IsLink(string s)
        {
            return Engine.Local(s) && s.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && File.Exists(s);
        }
    }
    static class Integration
    {
        internal static string Preferences = @"Software\RightClickUninstall";
        // 快捷方式会继承目标的菜单，使用相同动词名以避免显示两次。
        internal static string SteamMenu=@"Software\Classes\SystemFileAssociations\.url\shell\LiteRemove.Steam";
        internal static string ExeMenu=@"Software\Classes\SystemFileAssociations\.exe\shell\UninstallWithClean";
        internal static string Menu = @"Software\Classes\lnkfile\shell\UninstallWithClean";
        // 固定安装目录优先；没有安装版时保留首个仍然存在的便携版
        internal static bool MayRegister(string current,string installed,string registered)
        {
            if(File.Exists(installed))return String.Equals(current,installed,StringComparison.OrdinalIgnoreCase);
            return String.IsNullOrEmpty(registered) || !File.Exists(registered) || String.Equals(current,registered,StringComparison.OrdinalIgnoreCase);
        }
        internal static bool Primary()
        {
            string installed=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","LiteRemove","LiteRemove.exe");
            using(var k=Registry.CurrentUser.OpenSubKey(SelfRemoval.Key))
            {
                string value=k==null?null:k.GetValue("UninstallString") as string;
                string previous=null;
                if(value!=null && value.StartsWith("\"") && value.EndsWith("\" --uninstall"))
                    previous=value.Split('"')[1];
                return MayRegister(Application.ExecutablePath,installed,previous);
            }
        }
        internal static string Owner(string path=null)
        {
            using(var k=Registry.CurrentUser.OpenSubKey((path??Menu)+@"\command"))
                return k==null ? null : k.GetValue("") as string;
        }
        internal static string Command {get{return "\""+Application.ExecutablePath+"\" \"%1\"";}}
        static void Remember(bool enabled)
        {
            using(var k=Registry.CurrentUser.CreateSubKey(Preferences))
                k.SetValue("ShortcutMenu",enabled?1:0,RegistryValueKind.DWord);
        }
        // 首次默认开启，尊重用户关闭选择，不接管其他程序的同名菜单
        internal static void EnsureDefault()
        {
            using(var prefs=Registry.CurrentUser.OpenSubKey(Preferences))
                if(prefs!=null && !Equals(prefs.GetValue("ShortcutMenu",1),1))return;
            string owner=Owner();
            if(owner==Command){EnsureExe();return;}
            using(var k=Registry.CurrentUser.OpenSubKey(Menu))
            {
                if(k!=null)
                {
                    string title=k.GetValue("") as string;
                    if(title!="卸载并清理(&U)" && title!="卸载并清理…" && title!="Uninstall and clean up…")return;
                    if(owner==null || !owner.StartsWith("\"") ||
                       (!owner.EndsWith("\\RightClickUninstall.exe\" \"%1\"",StringComparison.OrdinalIgnoreCase) &&
                        !owner.EndsWith("\\LiteRemove.exe\" \"%1\"",StringComparison.OrdinalIgnoreCase)) ||
                       !Equals(k.GetValue("Icon"),owner.Substring(0,owner.Length-5)+",0"))return;
                }
            }
            if(Owner()==owner)Change(true);
        }
        static void EnsureExe()
        {
            // 与快捷方式入口共用开关，但不接管其他应用已占用的键。
            using(var existing=Registry.CurrentUser.OpenSubKey(SteamMenu))
                if(existing==null)
                using(var s=Registry.CurrentUser.CreateSubKey(SteamMenu))
                {
                    s.SetValue("",Program.T("用 Steam 卸载游戏…","Uninstall game via Steam…"));
                    s.SetValue("MultiSelectModel","Single");
                    s.SetValue("AppliesTo","System.Link.TargetUrl:~<\"steam://rungameid/\"");
                    s.SetValue("Icon","\""+Application.ExecutablePath+"\",0");
                    using(var c=s.CreateSubKey("command"))c.SetValue("",Command);
                }
            using(var existing=Registry.CurrentUser.OpenSubKey(ExeMenu))
                if(existing!=null)return;
            using(var k=Registry.CurrentUser.CreateSubKey(ExeMenu))
            {
                k.SetValue("",Program.T("用 LiteRemove 卸载…","Uninstall with LiteRemove…"));
                k.SetValue("MultiSelectModel","Single");
                k.SetValue("Icon","\""+Application.ExecutablePath+"\",0");
                using(var c=k.CreateSubKey("command"))c.SetValue("",Command);
            }
        }
        internal static void Change(bool install)
        {
            // 仅管理当前用户的快捷方式菜单，不启动任何常驻程序
            if(!install)
            {
                if(Owner()!=Command) throw new InvalidOperationException();
                if(Owner(SteamMenu)==Command)Registry.CurrentUser.DeleteSubKeyTree(SteamMenu,false);
                if(Owner(ExeMenu)==Command)Registry.CurrentUser.DeleteSubKeyTree(ExeMenu,false);
                Registry.CurrentUser.DeleteSubKeyTree(Menu,false);
                Remember(false);
                return;
            }
            using(var k=Registry.CurrentUser.CreateSubKey(Menu))
            {
                k.SetValue("",Program.T("卸载并清理…","Uninstall and clean up…"));
                k.SetValue("Icon","\""+Application.ExecutablePath+"\",0");
                using(var c=k.CreateSubKey("command")) c.SetValue("",Command);
            }
            if(Owner()!=Command) throw new IOException();
            EnsureExe();
            Remember(true);
        }
    }
}
