using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace RightClickUninstall
{
    // 只保留最近 200 条结果，不记录卸载命令、用户路径或参数
    static class Journal
    {
        static string FileName {get{return Path.Combine(Program.Home,"history.tsv");}}
        internal static List<string[]> Read()
        {
            if(!File.Exists(FileName))return new List<string[]>();
            Vault.Guard(FileName);
            return File.ReadLines(FileName).Select(x=>x.Split('\t')).Where(x=>x.Length==3).Take(200).ToList();
        }
        internal static bool Write(string name,string result)
        {
            try
            {
                Directory.CreateDirectory(Program.Home);
                Vault.Guard(Program.Home);
                var lines=Read().Take(199).Select(x=>String.Join("\t",x)).ToList();
                lines.Insert(0,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+name.Replace('\t',' ').Replace('\n',' ').Replace('\r',' ')+"\t"+result);
                File.WriteAllLines(FileName,lines);
                return true;
            }
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
        }
    }
}
