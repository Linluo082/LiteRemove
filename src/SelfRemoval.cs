using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;
namespace RightClickUninstall
{
    static class SelfRemoval
    {
        internal static string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LiteRemove";
        internal static string Command(string exe){return "\""+exe+"\" --uninstall";}
        internal static bool IsSelf(string target){return String.Equals(target,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);}
        internal static void Register(string exe)
        {
            using(var k=Registry.CurrentUser.CreateSubKey(Key))
            {
                k.SetValue("DisplayName","LiteRemove");
                k.SetValue("DisplayVersion",typeof(Program).Assembly.GetName().Version.ToString(3));
                k.SetValue("Publisher","LiteRemove contributors");
                k.SetValue("DisplayIcon","\""+exe+"\",0");
                k.SetValue("InstallLocation",Path.GetDirectoryName(exe));
                k.SetValue("UninstallString",Command(exe));
                k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
            }
        }
        static string T(string zh,string en){return Program.T(zh,en);}
        internal static void Ask(Form owner)
        {
            try
            {
                if(!Integration.Primary())
                {
                    MessageBox.Show(T("请从 Windows 设置卸载主程序。此副本可以直接删除。","Use Windows Settings to remove the installed app. You can delete this copy."),"LiteRemove");
                    return;
                }
                var exe=Application.ExecutablePath;
                Vault.Guard(exe);
                if(MessageBox.Show(owner,T("确定卸载 LiteRemove 吗？将删除下方程序文件、它的右键菜单和卸载入口。保留下载包、说明和本地记录。","Remove LiteRemove, its shortcut menu and uninstall entry? Downloads, documentation and local history will stay.")+"\n\n"+exe,"LiteRemove",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                bool discard=false;
                if(Directory.Exists(Vault.Root))
                {
                    var choice=MessageBox.Show(owner,T("保留默认位置的备份吗？建议选「是」。选「否」需要再次确认删除。","Keep default backups? Yes is recommended. No requires a second confirmation."),"LiteRemove",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
                    if(choice==DialogResult.Cancel)return;
                    if(choice==DialogResult.No)
                    {
                        if(MessageBox.Show(owner,T("永久删除默认位置的全部备份？自选位置的备份会保留。删除后无法恢复。","Delete all default backups? Custom locations stay intact. This cannot be undone."),"LiteRemove",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                        discard=true;
                    }
                }
                foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                    using(p)if(p.Id!=Process.GetCurrentProcess().Id && IsSelf(p.MainModule.FileName))
                        throw new IOException(T("请先关闭其他 LiteRemove 窗口并等待卸载任务完成。","Close other LiteRemove windows and wait for active tasks to finish."));
                if(discard)
                {
                    Vault.Guard(Vault.Root);
                    foreach(var dir in Directory.GetDirectories(Vault.Root))Vault.Discard(Vault.Load(dir));
                }
                using(var p=Finish(exe,Process.GetCurrentProcess().Id))
                    if(p==null)throw new IOException();
                if(owner!=null)owner.Close();
            }
            catch(Exception ex){MessageBox.Show(owner,T("卸载未完成。\n","Removal incomplete.\n")+ex.Message,"LiteRemove");}
        }
        // 仅传递当前程序自己的路径。等待主进程退出，重新核验文件，再删除单个文件。
        internal static Process Finish(string exe,int pid)
        {
            var body=@"
$ErrorActionPreference='Stop'
try {
  $e=$env:LR_FILE
  $p=Get-Process -Id $env:LR_PID -ErrorAction SilentlyContinue
  if($env:LR_PID -ne '0' -and $p -and !$p.WaitForExit(30000)){throw 'Timeout'}
  $sha=[Security.Cryptography.SHA256]::Create()
  $file=[IO.File]::OpenRead($e)
  try{$hash=[BitConverter]::ToString($sha.ComputeHash($file)).Replace('-','')}finally{$file.Dispose();$sha.Dispose()}
  if($hash -ne $env:LR_HASH){throw 'File changed'}
  $cu=[Microsoft.Win32.Registry]::CurrentUser
  function ReadValue($path,$value){
    $k=$cu.OpenSubKey($path)
    if($k){try{$k.GetValue($value)}finally{$k.Dispose()}}
  }
  [IO.File]::Delete($e)
  if((ReadValue ($env:LR_MENU+'\command') '') -eq $env:LR_CMD){
    $cu.DeleteSubKeyTree($env:LR_MENU,$false)
  }
  if((ReadValue ($env:LR_STEAMMENU+'\command') '') -eq $env:LR_CMD){
    $cu.DeleteSubKeyTree($env:LR_STEAMMENU,$false)
  }
  if((ReadValue ($env:LR_EXEMENU+'\command') '') -eq $env:LR_CMD){
    $cu.DeleteSubKeyTree($env:LR_EXEMENU,$false)
  }
  if((ReadValue $env:LR_KEY 'UninstallString') -eq $env:LR_REMOVE){
    $cu.DeleteSubKeyTree($env:LR_KEY,$false)
    $k=$cu.OpenSubKey($env:LR_PREF,$true)
    if($k){try{$k.DeleteValue('ShortcutMenu',$false);$k.DeleteValue('AutoCleanup',$false);$k.DeleteValue('PreferQuiet',$false)}finally{$k.Dispose()}}
  }
} catch {

  if($env:LR_TEST -ne '1'){Add-Type -AssemblyName System.Windows.Forms;[void][Windows.Forms.MessageBox]::Show($env:LR_ERROR + $_.Exception.Message,'LiteRemove')}
  exit 1
}";
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                "");
            info.UseShellExecute=false;info.CreateNoWindow=true;info.WorkingDirectory=Environment.SystemDirectory;
            info.Arguments="-NoProfile -NonInteractive -Command \""+body+"\"";
            var env=info.EnvironmentVariables;
            env["LR_FILE"]=exe;env["LR_PID"]=pid.ToString();env["LR_KEY"]=Key;
            env["LR_STEAMMENU"]=Integration.SteamMenu;env["LR_EXEMENU"]=Integration.ExeMenu;env["LR_MENU"]=Integration.Menu;env["LR_PREF"]=Integration.Preferences;
            env["LR_CMD"]="\""+exe+"\" \"%1\"";env["LR_REMOVE"]=Command(exe);
            env["LR_TEST"]=Key.StartsWith(@"Software\RCU-Test-",StringComparison.Ordinal)?"1":"0";
            env["LR_ERROR"]=T("未能完成卸载，请检查程序文件和菜单。","Removal incomplete. Check the executable and menu. ");
            using(var sha=System.Security.Cryptography.SHA256.Create())
            using(var file=File.OpenRead(exe))env["LR_HASH"]=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
            return Process.Start(info);
        }
    }
}
