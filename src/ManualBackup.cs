using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
namespace RightClickUninstall
{
    // 手动快照只复制；与卸载后的清理引擎完全分开。
    static class ManualBackup
    {
        static bool Inside(string path,string parent)
        {
            return path.Equals(parent,StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
        static void Validate(string p)
        {
            if(!Engine.Local(p) || Path.GetFullPath(p)!=p || String.IsNullOrEmpty(Path.GetFileName(p)) ||
               Inside(p,Program.Home) || Inside(Program.Home,p) || Locations.All().Any(r=>Inside(p,r) || Inside(r,p)))
                throw new IOException(Program.T("请选择具体的文件或文件夹，不要选择备份目录或它的上级。","Choose a file or folder outside the backup tree."));
        }
        internal static bool ValidEntry(string name)
        {
            if(name.EndsWith("/"))name=name.Substring(0,name.Length-1);
            return name.Split('/').All(part=>part.Length>0 && part.TrimEnd(' ','.')==part &&
                part.IndexOfAny(Path.GetInvalidFileNameChars())<0);
        }
        static string Digest(Stream s)
        {
            using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(s)).Replace("-","");
        }
        static void Add(ZipArchive zip,string source,string relative,Dictionary<string,string> files)
        {
            Vault.Guard(source);
            if(!ValidEntry(relative) || (File.GetAttributes(source)&FileAttributes.Encrypted)!=0)throw new IOException(relative);
            if(Directory.Exists(source))
            {
                zip.CreateEntry(relative+"/");
                foreach(string child in Directory.EnumerateFileSystemEntries(source))
                    Add(zip,child,relative+"/"+Path.GetFileName(child),files);
                return;
            }
            using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                files.Add(relative,Digest(input));input.Position=0;
                var entry=zip.CreateEntry(relative,CompressionLevel.Fastest);
                using(var output=entry.Open())input.CopyTo(output);
            }
        }
        internal static Item Save(string path,bool automatic=false)
        {
            Validate(path);Vault.Guard(path);
            Directory.CreateDirectory(Program.Home);Vault.Guard(Program.Home);
            string id=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
            string dest=Locations.Destination();
            string temp=Path.Combine(dest,"stage-"+id);
            Directory.CreateDirectory(temp);Vault.Guard(temp);
            string file=Path.Combine(temp,"data"),meta=Path.Combine(temp,"item.txt");
            try
            {
                var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))
                using(var zip=new ZipArchive(output,ZipArchiveMode.Create))
                    Add(zip,path,Path.GetFileName(path),hashes);
                // 写入完成后逐项读回校验，全部通过才把快照显示在列表中
                using(var input=File.OpenRead(file))
                using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
                    foreach(var entry in zip.Entries.Where(e=>e.Name.Length>0))
                        using(var s=entry.Open())
                        {
                            if(Digest(s)!=hashes[entry.FullName])throw new IOException(entry.FullName);
                            hashes.Remove(entry.FullName);
                        }
                if(hashes.Count!=0)throw new IOException(path);
                File.WriteAllLines(meta,new[]{automatic?"cleanup-1":"manual-1",path,Vault.Digest(file),"archive"});
                Vault.Guard(dest);
                string final=Path.Combine(dest,id);
                Directory.Move(temp,final);
                return Vault.Load(final);
            }
            finally
            {
                if(Directory.Exists(temp))
                {
                    File.Delete(file);File.Delete(meta);Directory.Delete(temp,false);
                }
            }
        }
        internal static string Restore(Item item,string parent)
        {
            if(!item.Manual || !Engine.Local(parent) || Inside(Path.GetFullPath(parent),Program.Home) || Locations.All().Any(r=>Inside(Path.GetFullPath(parent),r)))throw new IOException(parent);
            Vault.Guard(parent);
            var saved=Vault.Load(Path.GetDirectoryName(item.Backup));
            if(!saved.Manual || saved.Hash!=item.Hash || saved.Backup!=item.Backup)throw new IOException();
            string root=Path.Combine(parent,"LiteRemove-"+Guid.NewGuid().ToString("N").Substring(0,10));
            using(var input=File.OpenRead(saved.Backup))
            {
                if(Digest(input)!=saved.Hash)throw new IOException(Program.T("备份校验失败，未恢复。","Backup verification failed."));
                input.Position=0;
                using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
                {
                    if(zip.Entries.Any(e=>!ValidEntry(e.FullName)))throw new IOException();
                    Directory.CreateDirectory(root);Vault.Guard(root);
                    foreach(var e in zip.Entries)
                    {
                        string path=Path.GetFullPath(Path.Combine(root,e.FullName.Replace('/','\\')));
                        if(!Inside(path,root))throw new IOException();
                        string dir=e.Name==""?path:Path.GetDirectoryName(path);
                        Directory.CreateDirectory(dir);Vault.Guard(dir);
                        if(e.Name=="")continue;
                        using(var s=e.Open())
                        using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))s.CopyTo(output);
                        using(var s=e.Open())if(Digest(s)!=Vault.Digest(path))throw new IOException(path);
                    }
                }
            }
            return root;
        }
    }
}
