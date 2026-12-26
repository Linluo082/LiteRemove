using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace RightClickUninstall
{
    public class ShortcutInfo
    {
        public string ShortcutPath;
        public string TargetPath;
        public string Arguments;
        public string WorkingDirectory;
    }

    public class InstallEntry
    {
        public RegistryHive Hive;
        public RegistryView View;
        public string SubKeyPath;
        public string KeyName;
        public string DisplayName;
        public string Publisher;
        public string DisplayVersion;
        public string InstallLocation;
        public string DisplayIcon;
        public string UninstallString;
        public string QuietUninstallString;

        public string HiveLabel
        {
            get
            {
                string h;
                if (Hive == RegistryHive.LocalMachine) h = "HKLM";
                else if (Hive == RegistryHive.CurrentUser) h = "HKCU";
                else h = Hive.ToString();
                string v = View == RegistryView.Registry32 ? "32" : "64";
                return h + v;
            }
        }
    }

}
