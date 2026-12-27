using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;

namespace RightClickUninstall
{
    // 仅处理能逐个核对的本地文件，不递归删除目录或改写注册表。
    internal sealed class Portable
    {
        internal string Target,Link,Folder,Uninstaller,Reason;
        internal readonly List<Item> Files=new List<Item>();
        static string T(string zh,string en){return Program.T(zh,en);}
        static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static bool SafeFolder(string folder)
        {
            if(!Engine.Local(folder) || folder.Length<=3 || Path.GetFullPath(folder)!=folder ||
                folder.Split('\\').Any(s=>s.TrimEnd(' ','.')!=s) ||
                Regex.IsMatch(folder,@"\\(windows|program files( \(x86\))?|programdata|common files|windowsapps|system volume information|\$recycle\.bin|appdata|temp|system32)(\\|$)|\\(downloads|desktop|users|documents|programs|apps|games|tools|bin|public)$",RegexOptions.IgnoreCase))return false;
            var downloads=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
            if(Eq(folder,downloads) || Eq(folder,Vault.Desktop) || Eq(folder,Program.Home) || Engine.Under(folder,Program.Home))return false;
            foreach(var special in Enum.GetValues(typeof(Environment.SpecialFolder)).Cast<Environment.SpecialFolder>())
                if(Eq(folder,Environment.GetFolderPath(special)))return false;
            return new DriveInfo(Path.GetPathRoot(folder)).DriveType==DriveType.Fixed;
        }
        static bool Overlap(string dir,App a)
        {
            var e=a.Entry;
            return Eq(dir,a.Folder) || Engine.Under(dir,a.Folder) || Engine.Under(a.Folder,dir) ||
                new[]{e.DisplayIcon,e.UninstallString,e.QuietUninstallString}.Any(s=>(s??"").Trim().TrimStart('"').StartsWith(dir+"\\",StringComparison.OrdinalIgnoreCase));
        }
        internal static bool Broken(App a,string target)
        {
            if(a==null || a.Store || !Engine.Local(target) || !String.IsNullOrWhiteSpace(a.Entry.QuietUninstallString))return false;
            var e=a.Entry;
            if(!Eq(a.Folder,Path.GetDirectoryName(target)) && !Eq((e.DisplayIcon??"").Split(',')[0].Trim('"'),target))return false;
            if(String.IsNullOrWhiteSpace(e.UninstallString))return true;
            var m=Regex.Match(e.UninstallString,@"^""?([^""]+?\.exe)""?(?:\s|$)",RegexOptions.IgnoreCase);
            if(!m.Success || !Engine.Local(m.Groups[1].Value) || !Eq(Path.GetDirectoryName(m.Groups[1].Value),Path.GetDirectoryName(target)))return false;
            try{File.GetAttributes(m.Groups[1].Value);return false;}catch(FileNotFoundException){return true;}
        }
        void Add(string file,bool personal)
        {
            Vault.Guard(file);
            var f=new FileInfo(file);
            if(f.Length>536870912 || (f.Attributes&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly))!=0)throw new IOException();
            Files.Add(new Item{Path=file,Name=f.Name,Size=f.Length,Hash=Vault.Digest(file),Manual=personal});
        }
        internal static Portable Scan(string link,string target,List<App> apps,App broken)
        {
            var p=new Portable{Target=target,Link=link,Reason=T("无法确认文件归属。请打开文件夹核对。","Ownership unclear. Inspect the folder first.")};
            if(!Engine.Local(target) || !target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(target) || Path.GetFullPath(target)!=target || SelfRemoval.IsSelf(target))return p;
            Vault.Guard(target);
            p.Folder=Path.GetDirectoryName(target);
            if(!SafeFolder(p.Folder))return p;
            var entries=Directory.EnumerateFileSystemEntries(p.Folder).Take(501).ToArray();
            if(entries.Length>500)return p;
            p.Uninstaller=entries.FirstOrDefault(f=>Regex.IsMatch(Path.GetFileName(f),@"^(unins(tall)?[\w .-]*|卸载[\w .-]*)\.exe$",RegexOptions.IgnoreCase) && File.Exists(f));
            if(p.Uninstaller!=null)
            {
                p.Reason=T("发现可能的卸载器，请在文件夹中核对来源。","Possible uninstaller found. Verify it in the folder.");
                return p;
            }
            var owners=apps.Where(a=>!a.Store && Overlap(p.Folder,a)).ToList();
            if(broken==null ? owners.Count!=0 : owners.Count!=1 || !Eq(owners[0].Entry.SubKeyPath,broken.Entry.SubKeyPath) ||
                owners[0].Entry.Hive!=broken.Entry.Hive || owners[0].Entry.View!=broken.Entry.View || !Broken(owners[0],target))return p;
            string name=Path.GetFileNameWithoutExtension(target);
            if(!Vault.SafeName(name) || !Regex.IsMatch(Path.GetFileName(p.Folder),"^"+Regex.Escape(name)+@"(?:[-_ ](?:portable|v?\d[\d.-]*))?$",RegexOptions.IgnoreCase) ||
                entries.Any(f=>!Eq(f,target) && (f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                (File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)))return p;
            if(link!=null)
            {
                Vault.Guard(link);
                var sc=ShortcutReader.Read(link);
                if(!Eq(sc.TargetPath,target) || !String.IsNullOrWhiteSpace(sc.Arguments))return p;
            }
            p.Add(target,false);
            foreach(string ext in new[]{".dll",".deps.json",".runtimeconfig.json",".ini",".json",".config",".exe.config"})
            {
                string file=Path.Combine(p.Folder,name+ext);
                if(File.Exists(file))p.Add(file,!new[]{".dll",".deps.json",".runtimeconfig.json"}.Contains(ext));
            }
            if(link!=null && Eq(Path.GetDirectoryName(link),Vault.Desktop) && link.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))p.Add(link,false);
            p.Reason=broken==null?T("未找到卸载项。只移除勾选的文件，保留其他内容。","No uninstall entry. Only checked files will be moved."):
                T("卸载器缺失。仅移除文件，Windows 安装记录会保留。","Uninstaller missing. The Windows listing will remain.");
            return p;
        }
        internal static void Verify(Item item)
        {
            Vault.Guard(item.Path);
            if(new FileInfo(item.Path).Length!=item.Size || Vault.Digest(item.Path)!=item.Hash)throw new IOException();
        }
        // 关联检查还需纳入只有图标、没有卸载命令的登记项。
        static List<App> Owners()
        {
            return InstallIndex.LoadAll(true).GroupBy(e=>e.Hive+"|"+e.SubKeyPath+"|"+e.UninstallString)
                .Select(g=>new App{Entry=g.First(),Name=g.First().DisplayName}).ToList();
        }
        internal void Move(Item[] selected,App broken,ref int done)
        {
            if(selected.Length==0 || selected.Any(i=>!Files.Contains(i)))throw new IOException();
            // 先完整备份并校验所有选中项，再重新扫描，防止确认期间文件或登记变化。
            foreach(var item in selected)
            {
                Verify(item);
                if(ManualBackup.Save(item.Path)==null)throw new IOException();
            }
            var fresh=Scan(Link,Target,Owners(),broken);
            if(selected.Any(i=>!fresh.Files.Any(j=>Eq(j.Path,i.Path) && j.Hash==i.Hash)))throw new IOException();
            foreach(var item in selected){Verify(item);Recycle.Send(item.Path);done++;}
        }
        internal static void Show(string link,string target,App broken)
        {
            int done=0;
            try
            {
                var p=Scan(link,target,Owners(),broken);
                if(p.Files.Count==0)
                {
                    if(p.Folder==null){MessageBox.Show(p.Reason,"LiteRemove");return;}
                    if(MessageBox.Show(p.Reason+"\n"+(p.Uninstaller??p.Folder)+"\n"+T("打开所在文件夹？","Open folder?"),"LiteRemove",MessageBoxButtons.YesNo)==DialogResult.Yes)
                        Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+(p.Uninstaller??target)+"\"");
                    return;
                }
                using(var d=new Form{Text=T("移除文件","Remove files")+" · LiteRemove",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(494,344),BackColor=Color.White,Font=SystemFonts.MessageBoxFont,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false})
                {
                    var list=new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false};
                    list.SetBounds(18,84,458,143);
                    foreach(var f in p.Files)list.Items.Add((f.Manual?T("个人设置  ","Settings  "):"")+f.Name+"    "+Vault.Size(f.Size),!f.Manual);
                    var cancel=new Button{Text=T("取消","Cancel"),DialogResult=DialogResult.Cancel,Bounds=new Rectangle(158,286,108,38)};
                    var go=new Button{Text=T("备份并移至回收站","Back up and recycle"),DialogResult=DialogResult.OK,Bounds=new Rectangle(274,286,202,38),BackColor=Color.FromArgb(170,49,46),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
                    d.Controls.AddRange(new Control[]{new Label{Text=p.Reason,Bounds=new Rectangle(18,14,458,35)},new TextBox{Text=p.Folder,ReadOnly=true,Bounds=new Rectangle(18,50,458,26)},list,
                        new Label{Text=T("请先退出软件。设置默认保留。可从回收站或「备份与恢复」找回。","Close the app first. Settings stay by default. Restore from Recycle Bin or Backups."),Bounds=new Rectangle(18,239,458,42)},cancel,go});
                    d.CancelButton=cancel;d.ActiveControl=cancel;
                    if(d.ShowDialog()!=DialogResult.OK || list.CheckedIndices.Count==0)return;
                    var selected=list.CheckedIndices.Cast<int>().Select(i=>p.Files[i]).ToArray();
                    p.Move(selected,broken,ref done);
                }
                string msg=T("已移至回收站的文件数：","Files moved to Recycle Bin: ")+done;
                Journal.Write(Path.GetFileName(target),msg);MessageBox.Show(msg,"LiteRemove");
            }
            catch(Exception)
            {
                MessageBox.Show(T("已停止。已确认移入回收站的文件数：","Stopped. Confirmed recycled files: ")+done+
                    T("。请检查文件、权限和备份位置。可从回收站或「备份与恢复」找回。"," Check files, permissions and backup location. See Recycle Bin or Backups."),"LiteRemove");
            }
        }
    }
}
