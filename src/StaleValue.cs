using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
namespace RightClickUninstall
{
    // 仅支持当前用户的两个固定位置，不根据备份指定任意注册表路径。
    internal sealed class StaleValue
    {
        const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Paths=@"Software\Microsoft\Windows\CurrentVersion\App Paths\";
        internal string Key,Name,Value,Exe;
        internal string Description {get{return "HKCU\\"+Key+(Name==""?"":"  ["+Name+"]");}}
        static bool Eq(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static StaleValue Parse(string key,string name,string value)
        {
            if(String.IsNullOrEmpty(value) || value.Contains("\n") || value.Contains("\r") ||
                name.IndexOfAny(new[]{'\n','\r','\\','\0'})>=0)return null;
            var exe=value.Trim('"');
            if(!Engine.Local(exe) || !exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                (value!=exe && value!="\""+exe+"\"") || Path.GetFullPath(exe)!=exe)return null;
            if(!(key==Run && name.Length>0) && !(key==Paths+Path.GetFileName(exe) && name==""))return null;
            return new StaleValue{Key=key,Name=name,Value=value,Exe=exe};
        }
        static string Read(RegistryKey k,string name)
        {
            if(k==null || !(k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) is string) ||
                k.GetValueKind(name)!=RegistryValueKind.String)return null;
            return (string)k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        }
        internal static List<StaleValue> Capture(RegistryKey root,string exe)
        {
            var list=new List<StaleValue>();
            foreach(string key in new[]{Run,Paths+Path.GetFileName(exe)})
            using(var k=root.OpenSubKey(key))
            {
                if(k==null)continue;
                foreach(string name in k.GetValueNames())
                {
                    var raw=Read(k,name);
                    if(!Eq(raw,exe) && !Eq(raw,"\""+exe+"\""))continue;
                    var v=Parse(key,name,raw);
                    if(v!=null)list.Add(v);
                }
            }
            return list;
        }
        static readonly byte[] Purpose=Encoding.UTF8.GetBytes("LiteRemove.Registry.1");
        internal static StaleValue Decode(string file)
        {
            Vault.Guard(file);
            if(new FileInfo(file).Length>65536)throw new IOException();
            string[] fields=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file),Purpose,DataProtectionScope.CurrentUser)).Split('\n');
            if(fields.Length!=3)throw new IOException();
            var v=Parse(fields[0],fields[1],fields[2]);
            if(v==null)throw new IOException();
            return v;
        }
        internal bool Exists(RegistryKey root)
        {
            using(var k=root.OpenSubKey(Key))return k!=null && k.GetValueNames().Any(n=>Eq(n,Name));
        }
        internal bool Remove(RegistryKey root)
        {
            if(!AutoClean.Missing(Exe))return false;
            using(var k=root.OpenSubKey(Key,true))
            {
                if(Read(k,Name)!=Value)return false;
                Directory.CreateDirectory(Vault.Root);Vault.Guard(Vault.Root);
                var dir=Path.Combine(Vault.Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);Vault.Guard(dir);
                var file=Path.Combine(dir,"data");
                var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(Key+"\n"+Name+"\n"+Value),Purpose,DataProtectionScope.CurrentUser);
                using(var s=new FileStream(file,FileMode.CreateNew,FileAccess.Write))s.Write(bytes,0,bytes.Length);
                File.WriteAllLines(Path.Combine(dir,"item.txt"),new[]{"registry-1",Vault.Digest(file)});
                var copy=Vault.Load(dir).Reg;
                if(copy.Key!=Key || copy.Name!=Name || copy.Value!=Value)throw new IOException();
                if(Read(k,Name)!=Value || !AutoClean.Missing(Exe))return false;
                k.DeleteValue(Name,true);
                return true;
            }
        }
        internal static void Restore(RegistryKey root,Item item)
        {
            var v=Decode(item.Backup);
            if(item.Hash!=Vault.Digest(item.Backup) || item.Reg.Description!=v.Description || item.Reg.Value!=v.Value)throw new IOException();
            using(var k=root.CreateSubKey(v.Key))
            {
                if(k.GetValueNames().Any(n=>Eq(n,v.Name)))throw new IOException();
                k.SetValue(v.Name,v.Value,RegistryValueKind.String);
                if(Read(k,v.Name)!=v.Value)throw new IOException();
            }
        }
    }
}
