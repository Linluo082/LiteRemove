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
        // 只接受同一个卸载器登记的明确静默开关，不猜测厂商参数
        internal static ProcessStartInfo Quiet(ProcessStartInfo normal,string key,string registered)
        {
            if(normal==null)return null;
            Guid id;
            if(normal.FileName==Path.Combine(Environment.SystemDirectory,"msiexec.exe") &&
               Guid.TryParse(key,out id) && normal.Arguments=="/x "+id.ToString("B"))
                return new ProcessStartInfo(normal.FileName,normal.Arguments+" /qn /norestart");
            var quiet=Engine.Command(registered);
            if(quiet==null || !String.Equals(normal.FileName,quiet.FileName,StringComparison.OrdinalIgnoreCase) ||
                normal.FileName.EndsWith("\\msiexec.exe",StringComparison.OrdinalIgnoreCase))return null;
            // 限定为独立静默参数，避免携带删除用户数据等额外选项
            if(!Regex.IsMatch(quiet.Arguments,@"\A(?:/S|(?i:/silent|/verysilent|/quiet|--silent|--quiet))(?:\s+(?i:/norestart|/suppressmsgboxes|/sp-))*\z"))return null;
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
                var shortcut=ShortcutReader.Read(link);var target=shortcut.TargetPath;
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
                        if(result==DialogResult.Retry){Portable.Show(link,target,null);return;}
                        if(result!=DialogResult.OK || picker.Choice==null)return;
                        app=picker.Choice;
                    }
                }
                else app.Link=link;
                var plan=Engine.Command(app.Entry.UninstallString);
                if(plan==null)
                {
                    if(!manual && Portable.Broken(app,target)){Portable.Show(link,target,app);return;}
                    MessageBox.Show(T("无法确认卸载命令。请在 Windows 设置中卸载。","Unsupported command. Use Windows Settings."),"LiteRemove");return;
                }
                if((manual || Quiet(plan,app.Entry.KeyName,app.Entry.QuietUninstallString)!=null || !NativePrompt(plan)) &&
                    !MainWindow.ReviewPlan(app,plan))return;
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
                var files=Vault.Scan(app);
                if(files.Count==0)return;
                var chosen=MainWindow.Pick(app,files);
                if(chosen.Length==0)return;
                var done=MainWindow.CleanSelected(chosen);
                Journal.Write(app.Name,T("已清理 ","Cleaned ")+done.Count+"/"+chosen.Length);
                if(done.Count!=chosen.Length)MessageBox.Show(T("清理中止，请检查文件权限或磁盘空间。","Cleanup stopped. Check permissions and disk space."),"LiteRemove");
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
