using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace RightClickUninstall
{
    sealed class Item
    {
        public string Path, Hash, Backup, Name;
        public long Size;
        internal bool Manual,Automatic;
        internal StaleValue Reg;
        public override string ToString(){return Name+"   ·   "+Vault.Size(Size)+"    "+Path;}
    }
    static class Vault
    {
        internal static string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        internal static string Root {get{return Path.Combine(Program.Home,"backups");}}
        internal static string Size(long n){return n>=1048576 ? (n/1048576.0).ToString("0.##")+" MB" : Math.Ceiling(n/1024.0)+" KB";}
        internal static bool SafeName(string n)
        {
            return !String.IsNullOrWhiteSpace(n) && n.Length>=3 && n.Length<150 && n.Trim(' ','.')==n &&
                n.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !new[]{"Microsoft","Windows","Packages","Temp","Programs","RightClickUninstall"}.Contains(n,StringComparer.OrdinalIgnoreCase);
        }
        // 不递归清理目录，只接受精确应用名下的缓存文件和用户指定的失效快捷方式
        internal static bool Allowed(string name,string file)
        {
            if(!SafeName(name) || !Engine.Local(file) || Path.GetFullPath(file)!=file) return false;
            string dir=Path.GetDirectoryName(file);
            if(String.Equals(dir,Desktop,StringComparison.OrdinalIgnoreCase)) return file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase);
            return new[]{"Cache","Code Cache","GPUCache"}.Any(n=>String.Equals(dir,Path.Combine(Local,name,n),StringComparison.OrdinalIgnoreCase))
                && new[]{".tmp",".cache",".bin"}.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase);
        }
        internal static void Guard(string path)
        {
            // 逐级拒绝联接点、符号链接及无法读取属性的路径
            for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new IOException(p);
        }
        internal static string Digest(string p)
        {
            using(var s=File.OpenRead(p))
            using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
        }
        internal static Item Inspect(string name,string file)
        {
            if(!Allowed(name,file)) throw new IOException(file);
            Guard(file);
            return new Item{Name=name,Path=file,Size=new FileInfo(file).Length,Hash=Digest(file)};
        }
        internal static List<Item> Scan(App app)
        {
            var list=new List<Item>();
            if(!SafeName(app.Name)) return list;
            foreach(var n in new[]{"Cache","Code Cache","GPUCache"})
            {
                string dir=Path.Combine(Local,app.Name,n);
                if(!Directory.Exists(dir)) continue;
                Guard(dir);
                foreach(var f in Directory.EnumerateFiles(dir))
                    if(Allowed(app.Name,f)) list.Add(Inspect(app.Name,f));
            }
            if(app.Link!=null && File.Exists(app.Link) && Allowed(app.Name,app.Link))
            {
                var target=ShortcutReader.Read(app.Link).TargetPath;
                if(Engine.Local(target) && !File.Exists(target) && Engine.Match(new List<App>{app},target).Count==1)
                    list.Add(Inspect(app.Name,app.Link));
            }
            return list;
        }
        internal static void Save(Item i)
        {
            if(Inspect(i.Name,i.Path).Hash!=i.Hash) throw new IOException(i.Path);
            Directory.CreateDirectory(Root);
            Guard(Root);
            var dir=Path.Combine(Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            Guard(dir);
            var backup=Path.Combine(dir,"data");
            File.Copy(i.Path,backup,false);
            // 数据和清单都能读回且内容一致后，才允许删除这一个源文件
            File.WriteAllLines(Path.Combine(dir,"item.txt"),new[]{i.Name,i.Path,i.Hash});
            Item read=Load(dir);
            if(read.Hash!=i.Hash || read.Path!=i.Path || read.Name!=i.Name || Digest(backup)!=i.Hash || Inspect(i.Name,i.Path).Hash!=i.Hash)
                throw new IOException(i.Path);
            File.Delete(i.Path);
            i.Backup=backup;
        }
        internal static Item Load(string dir)
        {
            var root=Path.GetDirectoryName(dir);
            if(root!=Root && (!Locations.Known(root) || !System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),@"^\d{8}-\d{6}-[a-f0-9]{32}$")))throw new IOException();
            var meta=Path.Combine(dir,"item.txt");
            var file=Path.Combine(dir,"data");
            Guard(meta); Guard(file);
            string[] fields=File.ReadAllLines(meta);
            if(root==Root && fields.Length==2 && fields[0]=="registry-1")
            {
                var v=StaleValue.Decode(file);
                if(Digest(file)!=fields[1])throw new IOException();
                return new Item{Reg=v,Name=v.Name==""?Path.GetFileName(v.Exe):v.Name,Path=v.Description,Backup=file,Hash=fields[1],Size=new FileInfo(file).Length};
            }
            if(fields.Length==4 && (fields[0]=="manual-1" || fields[0]=="cleanup-1") && fields[3]=="archive" && Engine.Local(fields[1]))
                return new Item{Manual=true,Automatic=fields[0]=="cleanup-1",Name=Path.GetFileName(fields[1]),Path=fields[1],Hash=fields[2],Backup=file,Size=new FileInfo(file).Length};
            if(root!=Root || fields.Length!=3 || !Allowed(fields[0],fields[1])) throw new IOException(meta);
            return new Item{Name=fields[0],Path=fields[1],Hash=fields[2],Backup=file,Size=new FileInfo(file).Length};
        }
        internal static void Discard(Item i)
        {
            // 只删除本次选中的备份内容和索引，不递归删除其他文件
            var dir=Path.GetDirectoryName(i.Backup);
            Item record=Load(dir);
            if(record.Hash!=i.Hash || record.Path!=i.Path || record.Backup!=i.Backup)throw new IOException();
            File.Delete(record.Backup);
            File.Delete(Path.Combine(dir,"item.txt"));
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
        }
        internal static void Restore(Item i)
        {
            var saved=Load(Path.GetDirectoryName(i.Backup));
            if(saved.Manual || i.Manual || i.Path!=saved.Path || saved.Hash!=i.Hash || Digest(saved.Backup)!=i.Hash) throw new IOException();
            string dir=Path.GetDirectoryName(i.Path);
            // 仅在原父级存在时恢复，避免沿未知链接创建路径
            Guard(Path.GetDirectoryName(dir));
            Directory.CreateDirectory(dir);
            Guard(dir);
            File.Copy(saved.Backup,i.Path,false);
            if(Digest(i.Path)!=i.Hash) throw new IOException(i.Path);
        }
    }
}
