using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace RightClickUninstall
{
    // 首行是当前手动备份库，其余为历史位置。用标识校验移动硬盘换盘符的情况。
    static class Locations
    {
        const string Folder="LiteRemove Backups";
        static string Config {get{return Path.Combine(Program.Home,"locations.txt");}}
        static string[] Entries()
        {
            if(!File.Exists(Config))return new[]{"default"};
            Vault.Guard(Config);
            var lines=File.ReadAllLines(Config);
            if(lines.Length==0)throw new IOException("locations.txt");
            return lines;
        }
        static string PathOf(string entry)
        {
            if(entry=="default")return Vault.Root;
            var fields=entry.Split('|');Guid id;
            if(fields.Length!=2 || !Guid.TryParseExact(fields[0],"N",out id) ||
                !Engine.Local(fields[1]) || Path.GetFullPath(fields[1])!=fields[1] || Path.GetFileName(fields[1])!=Folder)
                throw new IOException("locations.txt");
            return fields[1];
        }
        internal static string Active {get{return PathOf(Entries()[0]);}}
        internal static IEnumerable<string> All()
        {
            yield return Vault.Root;
            foreach(var line in Entries())if(line!="default")yield return PathOf(line);
        }
        internal static bool Known(string path)
        {
            if(path==Vault.Root)return true;
            foreach(string line in Entries())
            {
                if(PathOf(line)!=path)continue;
                var marker=Path.Combine(path,".literemove");
                Vault.Guard(marker);
                return File.ReadAllText(marker)==line.Split('|')[0];
            }
            return false;
        }
        internal static string Destination()
        {
            string dest=Active;
            if(dest==Vault.Root)Directory.CreateDirectory(dest);
            if(!Directory.Exists(dest) || !Known(dest))throw new IOException(Program.T("备份位置不可用，请连接磁盘或更改位置。","Backup location unavailable. Connect the drive or change location."));
            Vault.Guard(dest);return dest;
        }
        internal static void Select(string parent)
        {
            List<string> lines;
            try{lines=Entries().ToList();foreach(string line in lines)PathOf(line);}
            catch(IOException)
            {
                if(parent!=null)throw;
                Vault.Guard(Config);
                File.Copy(Config,Config+"."+Guid.NewGuid().ToString("N")+".bak");
                lines=new List<string>();
            }
            string next="default";
            if(parent!=null)
            {
                if(!Engine.Local(parent) || !Directory.Exists(parent))throw new IOException(parent);
                Vault.Guard(parent);
                string dest=Path.Combine(Path.GetFullPath(parent),Folder);
                if(Engine.Under(dest,Program.Home) || All().Any(p=>Engine.Under(dest,p)))throw new IOException(dest);
                string marker=Path.Combine(dest,".literemove");
                if(!Directory.Exists(dest))
                {
                    Directory.CreateDirectory(dest);Vault.Guard(dest);
                    using(var w=new StreamWriter(new FileStream(marker,FileMode.CreateNew,FileAccess.Write)))w.Write(Guid.NewGuid().ToString("N"));
                }
                Vault.Guard(marker);
                string id=File.ReadAllText(marker);Guid parsed;
                if(!Guid.TryParseExact(id,"N",out parsed))throw new IOException(marker);
                next=id+"|"+dest;
                lines.RemoveAll(x=>x.StartsWith(id+"|") || PathOf(x).Equals(dest,StringComparison.OrdinalIgnoreCase));
            }
            lines.Remove("default");lines.Insert(0,next);
            Directory.CreateDirectory(Program.Home);Vault.Guard(Program.Home);
            var temp=Config+"."+Guid.NewGuid().ToString("N");
            File.WriteAllLines(temp,lines);
            if(File.Exists(Config))File.Replace(temp,Config,null);else File.Move(temp,Config);
        }
    }
}
