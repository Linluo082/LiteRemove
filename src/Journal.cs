using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
namespace RightClickUninstall
{
    static class Journal
    {
        static string T(string a,string b){return Program.T(a,b);}
        internal static string FileName {get{return Path.Combine(Program.Home,"history.tsv");}}
        // 旧行保留三列。新行追加清理结果、任务 ID、登记项摘要、状态和检查详情。
        internal static List<string[]> Read()
        {
            if(!File.Exists(FileName))return new List<string[]>();
            Vault.Guard(FileName);
            return File.ReadAllLines(FileName).Select(x=>x.Split('\t')).Where(x=>x.Length==3 || x.Length==8).Take(200).ToList();
        }
        static string Safe(string x){return (x??"").Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');}
        internal static bool Write(string name,string result)
        {
            return Save(new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),name,result});
        }
        internal static bool Save(string[] row)
        {
            try
            {
                using(var gate=new Mutex(false,@"Local\LiteRemove.History.v9"))
                {
                    try{if(!gate.WaitOne(3000))return false;}catch(AbandonedMutexException){}
                    try
                    {
                        Directory.CreateDirectory(Program.Home);
                        Vault.Guard(Program.Home);
                        var lines=Read();
                        if(row.Length==8)lines.RemoveAll(x=>x.Length==8 && x[4]==row[4]);
                        lines.Insert(0,row);
                        string temp=FileName+"."+Guid.NewGuid().ToString("N");
                        try
                        {
                            File.WriteAllLines(temp,lines.Take(200).Select(x=>String.Join("\t",x.Select(Safe))));
                            if(File.Exists(FileName))File.Replace(temp,FileName,null);
                            else File.Move(temp,FileName);
                        }
                        finally{if(File.Exists(temp))File.Delete(temp);}
                        return true;
                    }
                    finally{gate.ReleaseMutex();}
                }
            }
            catch(Exception){return false;}
        }
        internal static string Key(InstallEntry e)
        {
            using(var hash=SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(e.Hive+"|"+e.View+"|"+e.SubKeyPath.ToUpperInvariant())));
        }
        internal static bool Pending(string[] row)
        {
            if(row.Length==8)return row[6]=="pending" || row[6]=="running";
            return new[]{"尚未确认卸载","未完成 -6","未确认卸载","请以软件自己的卸载窗口","Removal unverified","Incomplete -6","Not verified","Check the vendor window"}.Any(s=>row[2].StartsWith(s,StringComparison.Ordinal));
        }
        // 检测结果只用于展示。历史数据绝不能作为清理输入。
        internal static string Status(string[] row,HashSet<string> keys,HashSet<string> names)
        {
            if(!Pending(row))return row[2];
            if(row.Length==8 && keys.Contains(row[5]))return T("仍有原卸载项","Entry still present");
            if(names.Contains(row[1]))return T("有同名软件，需核对","Same name found");
            return row.Length==3?T("未找到同名软件","No name match"):T("未找到原卸载项","Entry not found");
        }
        internal static bool Pair(string[] cleanup,string[] previous)
        {
            if(cleanup.Length!=3 || previous.Length!=3 || cleanup[0]!=previous[0] || cleanup[1]!=previous[1])return false;
            if(previous[2]!="已卸载" && previous[2]!="Uninstalled")return false;
            return new[]{"无法确认残留归属","未自动清理","程序文件仍存在","已备份并清理","清理已停止",
                "Unverified leftovers kept","Automatic cleanup skipped","Executable still present","Backed up and cleaned","Cleanup stopped"}
                .Any(s=>cleanup[2].StartsWith(s,StringComparison.Ordinal));
        }
        internal static List<string[]> Review()
        {
            var rows=Read();
            var keys=new HashSet<string>();
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool complete=true;
            if(rows.Any(Pending))
            {
                foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
                foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})
                {
                    const string path=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
                    try
                    {
                        using(var b=RegistryKey.OpenBaseKey(hive,view))
                        using(var root=b.OpenSubKey(path))
                        {
                            if(root==null)continue;
                            foreach(string child in root.GetSubKeyNames())
                            {
                                keys.Add(Key(new InstallEntry{Hive=hive,View=view,SubKeyPath=path+"\\"+child}));
                                using(var k=root.OpenSubKey(child))
                                {
                                    if(k==null){complete=false;continue;}
                                    var name=k.GetValue("DisplayName",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                                    if(!String.IsNullOrWhiteSpace(name))names.Add(name);
                                }
                            }
                        }
                    }
                    catch(Exception){complete=false;}
                }
            }
            var result=new List<string[]>();
            for(int i=0;i<rows.Count;i++)
            {
                var r=rows[i];
                if(i+1<rows.Count && Pair(r,rows[i+1]))
                {
                    result.Add(new[]{r[0],r[1],rows[++i][2],r[2],T("同一秒的两条原始记录","Two entries from the same second")});
                    continue;
                }
                string status=Pending(r) && !complete?T("检测不完整，请重试","Partial scan. Retry."):Status(r,keys,names);
                string clean=r.Length==8?r[3]:Pending(r)?T("未清理","Skipped"):"—";
                if(r.Length==8 && r[6]=="running" && r[4].Length==32 && r[4].All(Uri.IsHexDigit))
                {
                    try{using(EventWaitHandle.OpenExisting("LiteRemove."+r[4]))status=r[2];}
                    catch(WaitHandleCannotBeOpenedException){clean=T("结果未知","Unknown");}
                }
                result.Add(new[]{r[0],r[1],status,clean,r[2]+(r.Length==8?"\n"+r[7]:"")});
            }
            return result;
        }
    }
}
