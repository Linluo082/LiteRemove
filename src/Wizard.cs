using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace RightClickUninstall
{
    // 仅处理明确识别的标准向导页。未知控件、文案或重复页面均交还用户。
    internal static class Wizard
    {
        internal static bool Allowed(string app,string title,string body,string action)
        {
            if(String.IsNullOrWhiteSpace(app) || app.Trim().Length<2)return false;
            string a=Regex.Escape(app.Trim());
            if(!Matches(title,@"(?:Uninstall "+a+"|"+a+@" (?:Uninstall|Uninstaller|Uninstall Wizard)|卸载\s*"+a+"|"+a+@"\s*卸载(?:向导)?)"))return false;
            if(Matches(action,"完成|关闭|Finish|Close|OK|确定") &&
                Matches(body,a+@" (?:was|has been) successfully uninstalled[.!]?|"+a+@" (?:was|has been) uninstalled successfully[.!]?|"+a+@"\s*已成功卸载[。！]?|卸载完成[。！]?|Uninstall complete[.!]?"))return true;
            if(Matches(action,"下一步|Next"))
                return Matches(body,@"Welcome to the "+a+@" Uninstall Wizard[.!]?|欢迎使用\s*"+a+@"\s*卸载向导[。！]?");
            if(Matches(action,"跳过|Skip"))return Matches(body,"卸载调查|卸载反馈|Uninstall survey|Uninstall feedback");
            if(Matches(action,"稍后重启|Restart later|Reboot later"))return Matches(body,"是否立即重启计算机？|Restart your computer now\\?");
            if(Matches(action,"拒绝|Decline"))return Matches(body,"推荐安装其他软件|Install recommended software\\?");
            return Matches(action,"确定|确认|卸载|是|OK|Yes|Uninstall") &&
                Matches(body,@"(?:Are you sure you want to uninstall |Do you want to uninstall |Uninstall )"+a+@"\?|(?:确定要卸载|确认卸载|是否卸载|确定卸载)\s*"+a+@"\s*[?？]|Click Uninstall to remove "+a+@" from your computer\.");
        }
        static bool Matches(string value,string pattern)
        {
            return Regex.IsMatch(value.Trim(),@"\A(?:"+pattern+@")\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        internal static int Desired(string text)
        {
            if(Matches(text,"保留我的数据|保留个人数据|保留设置|Keep my data|Keep personal data|Keep settings"))return 1;
            if(Matches(text,"删除聊天记录|删除个人数据|删除我的数据|删除设置|参与卸载调查|打开反馈页面|立即重启|Delete chat history|Delete personal data|Delete my data|Remove settings|Open feedback page|Take the uninstall survey|Restart now"))return 0;
            return -1;
        }
        delegate bool Visitor(IntPtr h,IntPtr state);
        [DllImport("user32.dll")]static extern bool EnumWindows(Visitor visit,IntPtr arg);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        static IntPtr Window(int id)
        {
            IntPtr found=IntPtr.Zero;
            bool ok=EnumWindows(delegate(IntPtr h,IntPtr state){
                int owner;GetWindowThreadProcessId(h,out owner);
                if(owner!=id || !IsWindowVisible(h))return true;
                if(found!=IntPtr.Zero)return false;
                found=h;return true;
            },IntPtr.Zero);
            return ok?found:IntPtr.Zero;
        }
        sealed class Page
        {
            internal string Key;
            internal AutomationElement Node;
            internal bool Toggle;
        }
        static Page Inspect(IntPtr h,int id,string app)
        {
            var root=AutomationElement.FromHandle(h);
            var window=root.Current;
            if(window.ProcessId!=id || !window.IsEnabled || window.IsOffscreen)return null;
            string action=null,body=null;
            AutomationElement button=null,change=null;
            var labels=new List<string>();
            var walker=TreeWalker.ControlViewWalker;
            // 不遍历其他进程，不读取输入框或使用屏幕坐标。
            for(var el=walker.GetFirstChild(root);el!=null;el=walker.GetNextSibling(el))
            {
                var c=el.Current;
                if(c.ProcessId!=id || labels.Count>=16)return null;
                if(c.ControlType==ControlType.TitleBar)continue;
                if(c.IsOffscreen)return null;
                string name=c.Name.Trim();
                labels.Add(c.ControlType.ProgrammaticName+":"+name);
                if(c.ControlType==ControlType.Text && body==null){body=name;continue;}
                if(!c.IsEnabled)return null;
                if(c.ControlType==ControlType.CheckBox)
                {
                    int desired=Desired(name);
                    if(desired<0)return null;
                    var current=((TogglePattern)el.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState;
                    if(current==ToggleState.Indeterminate)return null;
                    labels.Add(current.ToString());
                    if((int)current!=desired && change==null)change=el;
                    continue;
                }
                if(c.ControlType!=ControlType.Button)return null;
                name=Regex.Replace(name.Replace("&",""),@"\s*(?:\([A-Za-z]\)|[>»])\s*$","");
                if(Matches(name,"取消|Cancel|否|No|返回|Back"))continue;
                if(button!=null)return null;
                action=name;button=el;
            }
            if(button==null || body==null || !Allowed(app,window.Name,body,action))return null;
            return new Page{Node=change??button,Toggle=change!=null,Key=h+"|"+window.Name+"|"+String.Join("|",labels)};
        }
        internal static int Drive(Process p,string path,string app,Func<bool> active)
        {
            int steps=0;
            try
            {
                var elapsed=Stopwatch.StartNew();
                if(p.HasExited || !String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))return 0;
                var seen=new HashSet<string>();
                while(active() && !p.WaitForExit(300) && elapsed.Elapsed.TotalSeconds<120 && steps<10)
                {
                    var h=Window(p.Id);
                    if(h==IntPtr.Zero){if(steps>0)break;continue;}
                    if(GetForegroundWindow()!=h){if(steps==0 && elapsed.ElapsedMilliseconds<2000)continue;break;}
                    var page=Inspect(h,p.Id,app);
                    if(page==null || !seen.Add(page.Key))break;
                    if(p.WaitForExit(400) || Window(p.Id)!=h)break;
                    var check=Inspect(h,p.Id,app);
                    if(check==null || check.Key!=page.Key || !Automation.Compare(page.Node,check.Node))break;
                    if(!active() || p.HasExited || GetForegroundWindow()!=h || Window(p.Id)!=h || elapsed.Elapsed.TotalSeconds>=120)break;
                    // 最后一步可能同步销毁窗口，因此统计已发出的操作请求。
                    steps++;
                    if(check.Toggle)((TogglePattern)check.Node.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
                    else ((InvokePattern)check.Node.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                }
            }
            catch(Exception){ /* 窗口销毁、提权或提供程序异常时停止代操作，原卸载器继续运行。 */ }
            return steps;
        }
        internal static void Watch(Process p,string path,string app)
        {
            // 单独的 MTA 工作线程，避免第三方控件阻塞原有卸载结果检查。
            var thread=new Thread(()=>Drive(p,path,app,()=>ShortcutFlow.PreferQuiet));
            thread.IsBackground=true;thread.SetApartmentState(ApartmentState.MTA);thread.Start();
        }
    }
}
