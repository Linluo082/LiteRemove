using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
namespace RightClickUninstall
{
    internal sealed class AutoClean
    {
        static string T(string zh,string en){return Program.T(zh,en);}
        internal static bool Enabled
        {
            get
            {
                try
                {
                    using(var k=Registry.CurrentUser.OpenSubKey(Integration.Preferences))
                        return k==null || Object.Equals(k.GetValue("AutoCleanup",1),1);
                }
                catch{return false;}
            }
            set{using(var k=Registry.CurrentUser.CreateSubKey(Integration.Preferences))k.SetValue("AutoCleanup",value?1:0,RegistryValueKind.DWord);}
        }
        static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        // 权限不足、卷离线和路径无法核实都不算文件消失。
        internal static bool Missing(string file)
        {
            if(!Engine.Local(file) || new DriveInfo(Path.GetPathRoot(file)).DriveType!=DriveType.Fixed)return false;
            try{File.GetAttributes(file);return false;}
            catch(FileNotFoundException){}
            catch(DirectoryNotFoundException){}
            var parent=Path.GetDirectoryName(file);
            while(parent!=null)
            {
                try{Vault.Guard(parent);return Directory.Exists(parent);}
                catch(DirectoryNotFoundException){}catch(FileNotFoundException){}
                parent=Path.GetDirectoryName(parent);
            }
            return false;
        }
        readonly List<Item> files=new List<Item>();
        readonly List<StaleValue> values=new List<StaleValue>();
        string exe;
        bool installFiles;
        // 精确目标与安装目录分开核验。路径共享时，连目标级清理也跳过。
        bool UniqueTarget(App app,IEnumerable<InstallEntry> entries)
        {
            foreach(var e in entries)
            {
                if(e.Hive==app.Entry.Hive && e.SubKeyPath==app.Entry.SubKeyPath && e.UninstallString==app.Entry.UninstallString)continue;
                if(Eq(app.Name,e.DisplayName) || Eq(exe,(e.DisplayIcon??"").Split(',')[0].Trim('"')) ||
                    Engine.Under(exe,(e.InstallLocation??"").Trim('"').TrimEnd('\\')) ||
                    new[]{e.UninstallString,e.QuietUninstallString}.Any(s=>(s??"").Trim().TrimStart('"').StartsWith(exe,StringComparison.OrdinalIgnoreCase)))return false;
            }
            return true;
        }
        long total;
        void Add(string file)
        {
            Vault.Guard(file);
            var f=new FileInfo(file);
            if(files.Count>=256 || f.Length>16777216 || total+f.Length>67108864 ||
               (f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReadOnly))!=0)return;
            total+=f.Length;
            files.Add(new Item{Path=file,Size=f.Length,Hash=Vault.Digest(file),Name=f.Name});
        }
        internal static bool Exclusive(App app,IEnumerable<InstallEntry> entries)
        {
            var folder=app.Folder;
            if(!Vault.SafeName(app.Name) || !Engine.Local(folder) || folder.Length<5 || Path.GetFullPath(folder)!=folder ||
                !Eq(Path.GetFileName(folder),app.Name) || Eq(folder,Vault.Desktop) || Eq(folder,Vault.Local) ||
                Engine.Under(folder,Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ||
                new[]{"Users","Program Files","Program Files (x86)","ProgramData","Common Files","Downloads","Desktop","Documents","Apps","Games","Tools","System32","bin","Shared"}.Contains(app.Name,StringComparer.OrdinalIgnoreCase))return false;
            foreach(var e in entries)
            {
                if(e.Hive==app.Entry.Hive && e.SubKeyPath==app.Entry.SubKeyPath && e.UninstallString==app.Entry.UninstallString)continue;
                var other=(e.InstallLocation??"").Trim('"').TrimEnd('\\');
                if(Eq(e.DisplayName,app.Name) || Eq(other,folder) || Engine.Under(other,folder) || Engine.Under(folder,other) ||
                    new[]{e.UninstallString,e.DisplayIcon,e.QuietUninstallString}.Any(s=>(s??"").Trim().TrimStart('"').StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase)))return false;
            }
            return true;
        }
        // 只记录卸载前已存在的候选；不递归扫描，也不接受新产生的同名文件。
        internal static AutoClean Prepare(App app)
        {
            if(!Enabled || app.Store)return null;
            try{return Snapshot(app,InstallIndex.LoadAll(true),Registry.CurrentUser);}
            catch{return null;}
        }
        internal static AutoClean Snapshot(App app,IEnumerable<InstallEntry> entries,RegistryKey root)
        {
            if(!Vault.SafeName(app.Name))return null;
            var p=new AutoClean();
            p.exe=(app.Entry.DisplayIcon??"").Split(',')[0].Trim('"');
            if(app.Link!=null)
            {
                Vault.Guard(app.Link);
                var source=ShortcutReader.Read(app.Link);
                if(String.IsNullOrWhiteSpace(source.Arguments) && Engine.Under(source.TargetPath,app.Folder))
                    p.exe=source.TargetPath;
            }
            if(!Engine.Local(p.exe) || !p.exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                Path.GetFullPath(p.exe)!=p.exe || !File.Exists(p.exe) ||
                Engine.Under(p.exe,Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ||
                !p.UniqueTarget(app,entries))return null;
            p.installFiles=Engine.Under(p.exe,app.Folder) && Exclusive(app,entries);
            Vault.Guard(p.exe);
            p.values.AddRange(StaleValue.Capture(root,p.exe));
            var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(p.installFiles)folders.Add(app.Folder);
            if(p.installFiles || Eq(Path.GetFileNameWithoutExtension(p.exe),app.Name) || Eq(Path.GetFileName(Path.GetDirectoryName(p.exe)),app.Name))
                folders.Add(Path.Combine(Vault.Local,app.Name));
            foreach(var parent in folders)
            foreach(var sub in new[]{"Cache","Code Cache","GPUCache"})
            {
                var dir=Path.Combine(parent,sub);
                if(!Directory.Exists(dir))continue;
                Vault.Guard(dir);
                foreach(var file in Directory.EnumerateFiles(dir).Take(512))
                    if(new[]{".tmp",".cache",".bin"}.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase))p.Add(file);
            }
            if(p.installFiles)foreach(var name in new[]{"install.log","uninstall.log","setup.log"})
            {
                var file=Path.Combine(app.Folder,name);
                if(File.Exists(file))p.Add(file);
            }
            if(Directory.Exists(Vault.Desktop))
                foreach(var link in Directory.EnumerateFiles(Vault.Desktop,"*.lnk").Take(256))
                {
                    if(!link.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))continue;
                    try
                    {
                        Vault.Guard(link);
                        var info=ShortcutReader.Read(link);
                        if(Eq(info.TargetPath,p.exe) && String.IsNullOrWhiteSpace(info.Arguments))p.Add(link);
                    }
                    catch{ /* 无法核实的快捷方式保留 */ }
                }
            return p;
        }
        internal int Apply(App app,RegistryKey root,Func<bool> eligible)
        {
            int count=0;
            if(!Enabled || !eligible() || !Missing(exe))return 0;
            foreach(var item in files)
            {
                if(!Enabled || !eligible() || !Missing(exe))break;
                if(!File.Exists(item.Path))continue;
                Vault.Guard(item.Path);
                if(new FileInfo(item.Path).Length!=item.Size || Vault.Digest(item.Path)!=item.Hash)continue;
                if(Vault.Allowed(app.Name,item.Path))
                {
                    item.Name=app.Name;
                    Vault.Save(item);
                }
                else
                {
                    if(ManualBackup.Save(item.Path,true)==null)throw new IOException();
                    Portable.Verify(item);
                    if(!Enabled || !eligible() || !Missing(exe))break;
                    File.Delete(item.Path);
                }
                count++;
            }
            foreach(var v in values)
            {
                if(!Enabled || !eligible())break;
                if(v.Remove(root))count++;
            }
            return count;
        }
        internal static string Finish(App app,int code)
        {
            if(code!=0 || app.Store || !Enabled)return T("未自动清理。","Automatic cleanup skipped.");
            try
            {
                var p=app.Before;
                var entries=InstallIndex.LoadAll(true);
                if(p==null || !Engine.Gone(app) || !p.UniqueTarget(app,entries) || (p.installFiles && !Exclusive(app,entries)))return T("无法确认残留归属，已保留。","Unverified leftovers kept.");
                int n=p.Apply(app,Registry.CurrentUser,()=>Engine.Gone(app));
                return n==0?T("没有可安全清理的残留。","No verified leftovers."):T("已备份并清理 ","Backed up and removed ")+n+T(" 项。"," items.");
            }
            catch{return T("清理已停止。已清理的项目可在「备份与恢复」找回。","Cleanup stopped. See Backups to restore removed items.");}
        }
    }
}
