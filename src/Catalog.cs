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
        internal static int Rank(App a,HashSet<string> names,HashSet<App> linked)
        {
            if(Runtime.IsMatch(a.Name))return 2;
            if(linked.Contains(a) || names.Contains(a.Name) || (a.Store && names.Contains(a.Name.Split('.').Last())))return 0;
            return 1;
        }
        internal static List<App> Order(List<App> apps,HashSet<string> names,IEnumerable<ShortcutInfo> targets)
        {
            // 同一启动器可指向不同软件，按每个快捷方式分别核实。
            var linked=new HashSet<App>();
            foreach(var item in targets)
            {
                var match=Links.Find(apps,item.TargetPath,Path.GetFileNameWithoutExtension(item.ShortcutPath),item.Arguments);
                if(match.Direct!=null)linked.Add(match.Direct);
            }
            return apps.OrderBy(a=>Rank(a,names,linked)).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        internal static List<App> Load(out bool partial)
        {
            var data=Engine.Desktop();
            partial=false;
            try{data.AddRange(Engine.StoreApps());}
            catch(Exception){partial=true;}
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var targets=new List<ShortcutInfo>();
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
                        if(ext==".exe")targets.Add(new ShortcutInfo{TargetPath=path,ShortcutPath=path});
                        if(ext!=".lnk")continue;
                        try
                        {
                            var target=ShortcutReader.Read(path);
                            if(Engine.Local(target.TargetPath))targets.Add(target);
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
