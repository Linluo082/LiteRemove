using System;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace RightClickUninstall
{
    internal static class ShortcutFlow
    {
        static string T(string zh,string en){return Program.T(zh,en);}
        internal static bool PreferQuiet
        {
            get
            {
                try{using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Integration.Preferences))
                    return k==null || Object.Equals(k.GetValue("PreferQuiet",1),1);}
                catch{return false;}
            }
            set{using(var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Integration.Preferences))
                k.SetValue("PreferQuiet",value?1:0,Microsoft.Win32.RegistryValueKind.DWord);}
        }
        // 仅使用核实的安装框架或登记命令，不拼接任意厂商参数。
        internal static ProcessStartInfo Quiet(ProcessStartInfo normal,string key,string registered)
        {
            if(normal==null)return null;
            Guid id;
            if(normal.FileName==Path.Combine(Environment.SystemDirectory,"msiexec.exe") &&
               Guid.TryParse(key,out id) && normal.Arguments=="/x "+id.ToString("B"))
                return new ProcessStartInfo(normal.FileName,normal.Arguments+" /qn /norestart");
            if(NativePrompt(normal) && String.IsNullOrWhiteSpace(registered))
                return new ProcessStartInfo(normal.FileName,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
            var quiet=Engine.Command(registered);
            if(quiet==null || !String.Equals(normal.FileName,quiet.FileName,StringComparison.OrdinalIgnoreCase) ||
                normal.FileName.EndsWith("\\msiexec.exe",StringComparison.OrdinalIgnoreCase))return null;
            // 仅保留同一厂商登记的免反馈选项，不给未知程序试传参数或干预浏览器。
            var args=Regex.Replace(quiet.Arguments,@"\s+(?:--no-feedback|/nofeedback|--no-survey|/nosurvey)\z","",RegexOptions.IgnoreCase);
            if(Regex.IsMatch(normal.Arguments,@"\A/uninstall\z",RegexOptions.IgnoreCase) &&
                Regex.IsMatch(args,@"\A/uninstall\s+/quiet(?:\s+/norestart)?\z",RegexOptions.IgnoreCase))return quiet;
            if(normal.Arguments.Length!=0)return null;
            // 保留原卸载参数的语义，拒绝额外的数据删除选项。
            if(!Regex.IsMatch(args,@"\A(?:/S|(?i:/silent|/verysilent|/quiet|--silent|--quiet))(?:\s+(?i:/norestart|/suppressmsgboxes|/sp-))*\z"))return null;
            if(args==quiet.Arguments && NativePrompt(normal))quiet.Arguments="/VERYSILENT /SUPPRESSMSGBOXES /NORESTART";
            return quiet;
        }
        internal static bool NativePrompt(ProcessStartInfo plan)
        {
            // 仅将无附加参数、具有配套数据和版本信息的 Inno 卸载器视为可交互
            if(plan==null || plan.Arguments.Length!=0 ||
                !Regex.IsMatch(Path.GetFileName(plan.FileName),@"^unins\d{3}\.exe$",RegexOptions.IgnoreCase) ||
                !File.Exists(Path.ChangeExtension(plan.FileName,".dat")))return false;
            var v=FileVersionInfo.GetVersionInfo(plan.FileName);
            return v.FileDescription=="Setup/Uninstall" && (v.Comments??"").IndexOf("Inno Setup",StringComparison.OrdinalIgnoreCase)>=0;
        }
        internal static void Start(string link)
        {
            try
            {
                if(link.EndsWith(".url",StringComparison.OrdinalIgnoreCase))
                {
                    SteamGames.Open(SteamGames.Match(Engine.Desktop(),SteamGames.Read(link)));return;
                }
                bool executable=Program.IsExe(link);
                var shortcut=executable?new ShortcutInfo{TargetPath=link,Arguments=""}:ShortcutReader.Read(link);
                var target=shortcut.TargetPath;
                var source=executable?null:link;
                if(SelfRemoval.IsSelf(target)){SelfRemoval.Ask(null);return;}
                var apps=Engine.Desktop();
                var label=Path.GetFileNameWithoutExtension(link);
                var matches=Links.Find(apps,target,label,shortcut.Arguments);
                var app=matches.Direct;
                bool manual=app==null;
                if(manual)
                {
                    using(var picker=new LinkPicker(apps,matches.Related,label))
                    {
                        var result=picker.ShowDialog();
                        if(result==DialogResult.Retry){Portable.Show(source,target,null);return;}
                        if(result!=DialogResult.OK || picker.Choice==null)return;
                        app=picker.Choice;
                    }
                }
                else app.Link=source;
                if(SteamGames.Game(app)){SteamGames.Open(app);return;}
                var plan=Engine.Command(app.Entry.UninstallString);
                if(plan==null)
                {
                    if(!manual && Portable.Broken(app,target)){Portable.Show(source,target,app);return;}
                    MessageBox.Show(T("无法确认卸载命令。请在 Windows 设置中卸载。","Unsupported command. Use Windows Settings."),"LiteRemove");return;
                }
                if(!MainWindow.ReviewPlan(app,plan))return;
                int code=Engine.Run(app,plan);
                if(code==Engine.Pending)
                {
                    Journal.Write(app.Name,T("尚未确认卸载，已跳过清理","Removal unverified. Cleanup skipped."));
                    return;
                }
                Journal.Write(app.Name,code==0?T("已卸载","Uninstalled"):T("未完成 ","Incomplete ")+code);
                if(code==1602)return;
                if(code!=0)
                {
                    string reason=code==-5?T("等待超时，卸载程序可能仍在运行。","Timed out. The uninstaller may still be running."):
                        code==3010 || code==1641?T("请重启电脑后核实。","Restart Windows and verify."):
                        T("无法确认成功。请核实软件状态后再尝试普通卸载。","Check app status before retrying in standard mode.");
                    MessageBox.Show(reason+T("\n未清理文件。代码 ","\nNo cleanup. Code ")+code,"LiteRemove");return;
                }
                Journal.Write(app.Name,AutoClean.Finish(app,code));
            }
            catch(Exception ex)
            {
                var win=ex as System.ComponentModel.Win32Exception;
                if(win!=null && win.NativeErrorCode==1223)return;
                MessageBox.Show(T("操作未完成，请先检查软件状态。\n","Check application status before retrying.\n")+ex.Message,"LiteRemove");
            }
        }
    }
}
