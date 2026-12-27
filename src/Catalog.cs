using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace RightClickUninstall
{
    // 分组仅影响列表展示。快捷方式名称不能用来决定卸载目标。
    static class Catalog
    {
        static readonly Regex Runtime=new Regex(
            @"^(?:(?:Microsoft\s+)?(?:Visual C\+\+.*(?:Redistributable|Runtime|可再发行)|\.NET(?: Core)?(?: Framework| Runtime| Desktop Runtime| Host| Windows Desktop Runtime)|ASP\.NET Core.*(?:Runtime|Shared Framework)|Windows Desktop Runtime|Edge WebView2 Runtime|Windows App Runtime|XNA Framework|DirectX.*Runtime)|Microsoft\.(?:VCLibs|NET\.Native|WindowsAppRuntime|UI\.Xaml))",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static int Rank(App a,HashSet<string> names,HashSet<string> targets)
        {
            if(Runtime.IsMatch(a.Name))return 2;
            if(names.Contains(a.Name) || (a.Store && names.Contains(a.Name.Split('.').Last())))return 0;
            if(!a.Store)
            {
                var icon=(a.Entry.DisplayIcon??"").Split(',')[0].Trim('"');
                if(targets.Contains(icon) || (a.Entry.KeyName=="Androws" && targets.Any(t=>Engine.Androws(a,t))))return 0;
                try{if(Engine.Local(a.Folder) && targets.Any(t=>Engine.Under(t,a.Folder)))return 0;}
                catch(ArgumentException){}catch(IOException){}catch(NotSupportedException){}
            }
            return 1;
        }
        internal static List<App> Order(List<App> apps,HashSet<string> names,HashSet<string> targets)
        {
            return apps.OrderBy(a=>Rank(a,names,targets)).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static List<App> Load(out bool partial)
        {
            var data=Engine.Desktop();
            partial=false;
            try{data.AddRange(Engine.StoreApps());}
            catch(Exception){partial=true;}
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var special in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory})
            {
                string folder=Environment.GetFolderPath(special);
                if(String.IsNullOrEmpty(folder))continue;
                try
                {
                    foreach(var path in Directory.EnumerateFiles(folder))
                    {
                        string ext=Path.GetExtension(path).ToLowerInvariant();
                        if(ext!=".lnk" && ext!=".exe" && ext!=".url")continue;
                        names.Add(Path.GetFileNameWithoutExtension(path));
                        if(ext==".exe")targets.Add(path);
                        if(ext!=".lnk")continue;
                        try
                        {
                            var target=ShortcutReader.Read(path).TargetPath;
                            if(Engine.Local(target))targets.Add(target);
                        }
                        catch(Exception){continue;} // 无法解析的快捷方式不影响其余软件
                    }
                }
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return Order(data,names,targets);
        }
    }
}
