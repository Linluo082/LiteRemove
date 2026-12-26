using System;
using System.IO;
using System.Reflection;

namespace RightClickUninstall
{
    public static class ShortcutReader
    {
        public static ShortcutInfo Read(string lnkPath)
        {
            if (string.IsNullOrEmpty(lnkPath)) throw new ArgumentException(Program.T("快捷方式路径为空。","Empty shortcut path."));
            if (!File.Exists(lnkPath)) throw new FileNotFoundException(Program.T("找不到快捷方式：","Missing shortcut: ") + lnkPath);
            string ext = Path.GetExtension(lnkPath).ToLowerInvariant();
            if (ext != ".lnk") throw new InvalidOperationException(Program.T("只支持 .lnk 快捷方式。","Only .lnk shortcuts are supported."));

            Type t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) throw new InvalidOperationException(Program.T("系统缺少 WScript.Shell 组件。","WScript.Shell unavailable."));
            object shell = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            if (sc == null) throw new InvalidOperationException(Program.T("无法读取快捷方式。","Cannot read shortcut."));
            Type sct = sc.GetType();
            ShortcutInfo si = new ShortcutInfo();
            si.ShortcutPath = lnkPath;
            si.TargetPath = GetProp(sct, sc, "TargetPath");
            si.Arguments = GetProp(sct, sc, "Arguments");
            si.WorkingDirectory = GetProp(sct, sc, "WorkingDirectory");
            return si;
        }

        static string GetProp(Type t, object o, string name)
        {
            try
            {
                object v = t.InvokeMember(name, BindingFlags.GetProperty, null, o, null);
                return v == null ? "" : v.ToString();
            }
            catch { return ""; }
        }
    }
}
