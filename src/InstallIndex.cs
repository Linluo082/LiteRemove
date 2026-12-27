using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RightClickUninstall
{
    public static class InstallIndex
    {
        public static List<InstallEntry> LoadAll()
        {
            return LoadAll(false);
        }

        // loose = true 时也包含没有卸载命令但有 DisplayIcon/InstallLocation 的记录（共享目录检查用）
        public static List<InstallEntry> LoadAll(bool loose)
        {
            List<InstallEntry> list = new List<InstallEntry>();
            Collect(RegistryHive.LocalMachine, RegistryView.Registry64, list, loose);
            Collect(RegistryHive.LocalMachine, RegistryView.Registry32, list, loose);
            Collect(RegistryHive.CurrentUser, RegistryView.Registry64, list, loose);
            Collect(RegistryHive.CurrentUser, RegistryView.Registry32, list, loose);
            return list;
        }

        static void Collect(RegistryHive hive, RegistryView view, List<InstallEntry> list, bool loose)
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey root = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (root == null) return;
                    foreach (string name in root.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey k = root.OpenSubKey(name))
                            {
                                if (k == null) continue;
                                InstallEntry e = Read(k, hive, view, name, loose);
                                if (e != null) list.Add(e);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        static InstallEntry Read(RegistryKey k, RegistryHive hive, RegistryView view, string name, bool loose)
        {
            string display = GetString(k, "DisplayName");
            if (string.IsNullOrEmpty(display)) return null;
            if (GetDword(k, "SystemComponent") == 1) return null;
            string parent = GetString(k, "ParentKeyName");
            if (!string.IsNullOrEmpty(parent)) return null;
            string rel = GetString(k, "ReleaseType").ToLowerInvariant();
            if (rel.Contains("update") || rel.Contains("hotfix") || rel.Contains("servicepack")) return null;

            InstallEntry e = new InstallEntry();
            e.Hive = hive;
            e.View = view;
            e.KeyName = name;
            e.SubKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + name;
            e.DisplayName = display;
            e.Publisher = GetString(k, "Publisher");
            e.DisplayVersion = GetString(k, "DisplayVersion");
            e.InstallLocation = GetString(k, "InstallLocation");
            e.DisplayIcon = GetString(k, "DisplayIcon");
            e.UninstallString = GetString(k, "UninstallString");
            e.QuietUninstallString = GetString(k, "QuietUninstallString");
            if (string.IsNullOrEmpty(e.UninstallString) && GetDword(k, "WindowsInstaller")==1 && IsGuidString(name))
                e.UninstallString = "msiexec.exe /x " + name;
            if (!loose)
            {
                if (string.IsNullOrEmpty(e.UninstallString) && string.IsNullOrEmpty(e.QuietUninstallString) && string.IsNullOrEmpty(e.InstallLocation)) return null;
            }
            else
            {
                if (string.IsNullOrEmpty(e.UninstallString) && string.IsNullOrEmpty(e.QuietUninstallString) &&
                    string.IsNullOrEmpty(e.InstallLocation) && string.IsNullOrEmpty(e.DisplayIcon)) return null;
            }
            return e;
        }

        static bool IsGuidString(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            Guid g;
            string t = s.Trim();
            if (t.StartsWith("{") && t.EndsWith("}")) return Guid.TryParse(t, out g);
            return false;
        }

        internal static string GetString(RegistryKey k, string name)
        {
            try
            {
                object v = k.GetValue(name);
                string s = v as string;
                if (string.IsNullOrEmpty(s)) return "";
                try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
                return s.Trim();
            }
            catch { return ""; }
        }

        static int GetDword(RegistryKey k, string name)
        {
            try
            {
                object v = k.GetValue(name);
                if (v is int) return (int)v;
                return 0;
            }
            catch { return 0; }
        }
    }
}
