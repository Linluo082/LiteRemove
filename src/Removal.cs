using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
namespace RightClickUninstall
{
    // One transaction for both entry points. Only a successful live run can call Finish.
    sealed class Removal
    {
        static string T(string a,string b){return Program.T(a,b);}
        internal int Code;
        internal string Status,Cleanup;
        internal bool Saved;
        string target,icon,tool,link;
        static string Existing(string path)
        {
            return Engine.Local(path) && path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) &&
                !Engine.Under(path,Environment.GetFolderPath(Environment.SpecialFolder.Windows)) && File.Exists(path)?path:null;
        }
        void Capture(App app,ProcessStartInfo plan)
        {
            if(app.Store)return;
            try
            {
                tool=Existing(plan.FileName);
                icon=Existing((app.Entry.DisplayIcon??"").Split(',')[0].Trim('"'));
                link=app.Link;
                target=Existing(link==null?app.SourceExe:ShortcutReader.Read(link).TargetPath);
            }
            catch(Exception){ /* Auxiliary evidence only. */ }
        }
        static string Describe(string label,string path)
        {
            if(path==null)return "";
            return "\n"+label+" · "+(File.Exists(path)?T("仍存在","Present"):T("未找到或不可访问","Missing or inaccessible"));
        }
        internal bool Ready()
        {
            try
            {
                // A shared updater may remain installed after one product is removed.
                return (target==null || AutoClean.Missing(target)) &&
                    (icon==null || String.Equals(icon,tool,StringComparison.OrdinalIgnoreCase) || AutoClean.Missing(icon));
            }
            catch(Exception){return false;}
        }
        internal static Removal Run(App app,ProcessStartInfo plan)
        {
            var op=new Removal{Code=Engine.Pending,Status=T("正在卸载","Uninstalling"),Cleanup=T("等待卸载结果","Waiting")};
            op.Capture(app,plan);
            var row=new[]{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),app.Name,op.Status,op.Cleanup,Guid.NewGuid().ToString("N"),
                app.Store?"":Journal.Key(app.Entry),"running",""};
            using(new EventWaitHandle(false,EventResetMode.ManualReset,"LiteRemove."+row[4]))
            {
                Journal.Save(row);
                try
                {
                    op.Code=Engine.Run(app,plan,op.Ready,delegate{
                        row[2]=T("正在核实","Verifying");
                        Journal.Save(row);
                    });
                    return op;
                }
                finally
                {
                    int code=op.Code;
                    bool restart=code==3010 || code==1641;
                    op.Status=code==0?T("已卸载","Uninstalled"):code==1602?T("已取消","Cancelled"):
                        restart?T("重启后再核对","Restart to verify"):T("待核实","Unverified");
                    op.Cleanup=code==0 && !app.Store?AutoClean.Finish(app,code):T("未清理","Skipped");
                    row[2]=op.Status;row[3]=op.Cleanup;
                    row[6]=code==0 || code==1602 || app.Store?"done":"pending";
                    row[7]=T("返回值 ","Result ")+code+Describe(T("快捷方式","Shortcut"),op.link)+
                        Describe(T("启动目标","Launch target"),op.target)+Describe(T("登记图标程序","Icon executable"),op.icon)+
                        Describe(T("卸载程序","Uninstaller"),op.tool);
                    op.Saved=Journal.Save(row);
                }
            }
        }
    }
}
