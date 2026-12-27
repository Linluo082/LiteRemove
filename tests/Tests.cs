using System;
using System.IO;
using Microsoft.Win32;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
namespace RightClickUninstall
{
    static class Tests
    {
        static int count;
        static void Check(bool ok){count++;if(!ok)throw new Exception("Failed: "+count);}
        static void Reject(Action a){try{a();}catch(IOException){Check(true);return;}Check(false);}
        // 消息循环必须排空，才能捕获原生窗口销毁时抛出的异常
        static void Pump(Button button)
        {
            var host=button.FindForm().Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Left);
            button.PerformClick();
            var watch=System.Diagnostics.Stopwatch.StartNew();
            do
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(10);
                if(watch.Elapsed.TotalSeconds>40)throw new TimeoutException();
            }while(!host.Enabled);
            Application.DoEvents();
        }
        // 根键重定向到测试沙箱；绝不写入实际登录启动列表。
        static void CleanupChecks(string root)
        {
            Check(Integration.Preferences.StartsWith(@"Software\RCU-Test-"));
            using(var sandbox=Registry.CurrentUser.CreateSubKey(Integration.Preferences))
            {
                Check(AutoClean.Enabled);
                AutoClean.Enabled=false;Check(!AutoClean.Enabled);
                var dir=Path.Combine(root,"Fixture");
                Directory.CreateDirectory(Path.Combine(dir,"Cache"));
                var exe=Path.Combine(dir,"Fixture.exe");
                var log=Path.Combine(dir,"install.log");
                var cache=Path.Combine(dir,"Cache","sample.tmp");
                var changed=Path.Combine(dir,"Cache","changed.tmp");
                var notes=Path.Combine(dir,"Cache","notes.txt");
                foreach(var path in new[]{exe,log,cache,changed,notes})File.WriteAllText(path,"sample");
                var app=new App{Name="Fixture",Entry=new InstallEntry{InstallLocation=dir,DisplayIcon=exe,SubKeyPath=@"Software\fake"}};
                Directory.CreateDirectory(Vault.Desktop);
                string shortcut=Path.Combine(Vault.Desktop,"Fixture.lnk");
                var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                var sc=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{shortcut});
                sc.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.SetProperty,null,sc,new object[]{exe});
                sc.GetType().InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,sc,null);
                var entries=new[]{app.Entry};
                Check(AutoClean.Prepare(app)==null);
                AutoClean.Enabled=true;
                Check(!AutoClean.Exclusive(app,new[]{new InstallEntry{InstallLocation=dir,SubKeyPath="another"}}));
                const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
                const string paths=@"Software\Microsoft\Windows\CurrentVersion\App Paths\Fixture.exe";
                using(var k=sandbox.CreateSubKey(run))
                using(var other=sandbox.CreateSubKey(paths))
                {
                    k.SetValue("Fixture","\""+exe+"\"");
                    k.SetValue("Arguments",exe+" --other");
                    k.SetValue("Changed",exe);
                    other.SetValue("",exe);
                    Check(Program.IsExe(exe) && !Program.IsExe(shortcut) && !Program.IsExe(Path.Combine(Environment.SystemDirectory,"cmd.exe")));
                    Check(AutoClean.Assess(false,true,true,true)==AutoClean.Confidence.Keep);
                    Check(AutoClean.Assess(true,false,false,true)==AutoClean.Confidence.Review);
                    Check(AutoClean.Assess(true,false,true,true)==AutoClean.Confidence.Verified);
                    var gone=Path.Combine(dir,"setup.log");File.WriteAllText(gone,"gone");
                    var replaced=Path.Combine(dir,"Cache","replaced.bin");File.WriteAllText(replaced,"original");
                    var plan=AutoClean.Snapshot(app,entries,sandbox);
                    File.SetLastWriteTimeUtc(replaced,DateTime.UtcNow.AddHours(-1));
                    File.Delete(gone);
                    var fresh=Path.Combine(dir,"uninstall.log");File.WriteAllText(fresh,"new");
                    k.SetValue("New",exe);
                    var missingFolder=new App{Name="Another Tool",Entry=new InstallEntry{DisplayIcon=exe,SubKeyPath="second"}};
                    Check(AutoClean.Snapshot(missingFolder,new InstallEntry[0],sandbox)!=null);
                    Check(AutoClean.Snapshot(missingFolder,entries,sandbox)==null);
                    Check(plan!=null && plan.Apply(app,sandbox,()=>true)==0);
                    File.Delete(exe);File.AppendAllText(changed,"changed");
                    k.SetValue("Changed","changed");
                    AutoClean.Enabled=false;Check(plan.Apply(app,sandbox,()=>true)==0);
                    AutoClean.Enabled=true;Check(plan.Apply(app,sandbox,()=>false)==0);
                    var originalHome=Program.Home;
                    try
                    {
                        Program.Home=notes;
                        Reject(()=>plan.Apply(app,sandbox,()=>true));
                        Check(File.Exists(cache) && File.Exists(log) && File.Exists(shortcut) && k.GetValue("Fixture")!=null);
                    }
                    finally{Program.Home=originalHome;}
                    Check(plan.Apply(app,sandbox,()=>true)==5 && !File.Exists(shortcut));
                    Check(plan.Removed==1 && plan.Changed==3 && File.Exists(replaced) && plan.Added==2 && plan.Uncertain==0);
                    Check(File.Exists(fresh) && (string)k.GetValue("New")==exe);
                    var linkBackup=Directory.GetDirectories(Vault.Root).Where(d=>File.Exists(Path.Combine(d,"item.txt")) &&
                        File.ReadAllLines(Path.Combine(d,"item.txt")).Contains(shortcut)).Select(Vault.Load).Single();
                    Vault.Restore(linkBackup);Check(File.Exists(shortcut));
                    Check(!File.Exists(cache) && !File.Exists(log) && File.Exists(notes) && File.Exists(changed));
                    Check(k.GetValue("Fixture")==null && other.GetValue("")==null && k.GetValue("Arguments")!=null && (string)k.GetValue("Changed")=="changed");
                    var saved=Directory.GetDirectories(Vault.Root).Where(d=>File.Exists(Path.Combine(d,"item.txt")) &&
                        File.ReadAllLines(Path.Combine(d,"item.txt"))[0]=="registry-1").Select(Vault.Load).ToArray();
                    Check(saved.Length==2);
                    var archived=Directory.GetDirectories(Vault.Root).Where(d=>File.Exists(Path.Combine(d,"item.txt")) &&
                        File.ReadAllLines(Path.Combine(d,"item.txt"))[0]=="cleanup-1").Select(Vault.Load).Single();
                    Check(archived.Automatic && File.ReadAllText(Path.Combine(ManualBackup.Restore(archived,root),"install.log"))=="sample");
                    foreach(var item in saved)StaleValue.Restore(sandbox,item);
                    Check((string)k.GetValue("Fixture")=="\""+exe+"\"" && (string)other.GetValue("")==exe);
                    Reject(()=>StaleValue.Restore(sandbox,saved[0]));
                    Check(plan.Apply(app,sandbox,()=>false)==0);
                    Check(StaleValue.Parse("Other","sample",exe)==null);
                }
            }
        }
        static void MenuChecks()
        {
            // 用独立测试键模拟多次启动，不修改资源管理器的真实菜单
            string sandbox=@"Software\RCU-Test-"+Guid.NewGuid().ToString("N");
            Check(Path.GetFileName(Integration.Menu)==Path.GetFileName(Integration.ExeMenu));
            Integration.Preferences=sandbox;
            Integration.SteamMenu=sandbox+@"\steam";
            Integration.ExeMenu=sandbox+@"\exeMenu";
            Integration.Menu=sandbox+@"\menu";
            try
            {
                Integration.EnsureDefault();
                Check(Integration.Owner()==Integration.Command);
                Integration.EnsureDefault();
                Check(Integration.Owner()==Integration.Command);
                Check(Integration.Owner(Integration.SteamMenu)==Integration.Command);
                Check(ShortcutFlow.PreferQuiet);ShortcutFlow.PreferQuiet=false;Check(!ShortcutFlow.PreferQuiet);ShortcutFlow.PreferQuiet=true;
                Check(Integration.Owner(Integration.ExeMenu)==Integration.Command);
                Registry.CurrentUser.DeleteSubKeyTree(Integration.ExeMenu);
                Integration.EnsureDefault();
                Check(Integration.Owner(Integration.SteamMenu)==Integration.Command);
                Check(ShortcutFlow.PreferQuiet);ShortcutFlow.PreferQuiet=false;Check(!ShortcutFlow.PreferQuiet);ShortcutFlow.PreferQuiet=true;
                Check(Integration.Owner(Integration.ExeMenu)==Integration.Command);
                Integration.Change(false);
                Check(Integration.Owner(Integration.ExeMenu)==null && Integration.Owner(Integration.SteamMenu)==null);
                Integration.EnsureDefault();
                Check(Integration.Owner()==null);
                Integration.Change(true);
                Check(Integration.Owner()==Integration.Command);
                using(var k=Registry.CurrentUser.OpenSubKey(Integration.Menu,true))
                {
                    k.SetValue("Icon","\"C:\\Apps\\LiteRemove.exe\",0");
                    using(var c=k.OpenSubKey("command",true))c.SetValue("","\"C:\\Apps\\LiteRemove.exe\" \"%1\"");
                }
                Integration.EnsureDefault();
                Check(Integration.Owner()==Integration.Command);
                using(var k=Registry.CurrentUser.OpenSubKey(Integration.Menu+@"\command",true))k.SetValue("","other");
                Integration.EnsureDefault();
                Check(Integration.Owner()=="other");
                using(var c=Registry.CurrentUser.OpenSubKey(Integration.ExeMenu+@"\command",true))c.SetValue("","foreign");
                Integration.Change(true);
                Check(Integration.Owner(Integration.ExeMenu)=="foreign");
                Integration.Change(false);
                Check(Integration.Owner(Integration.ExeMenu)=="foreign");
            }
            finally{Registry.CurrentUser.DeleteSubKeyTree(sandbox,false);}
        }
        [STAThread]
        static void Main()
        {
            if(Environment.GetCommandLineArgs().Length==2 && Environment.GetCommandLineArgs()[1].StartsWith("--fixture-wizard"))
            {
                using(var win=new Form{Text="Uninstall SampleTool",Width=440,Height=240,StartPosition=FormStartPosition.CenterScreen})
                {
                    var label=new Label{Text="Uninstall SampleTool?",Width=390,Left=15,Top=20};
                    var box=new CheckBox{Text="Keep my data",Width=300,Left=15,Top=60};
                    var go=new Button{Text="Uninstall",Left=15,Top=115,Width=130};
                    var cancel=new Button{Text="Cancel",Left=170,Top=115};
                    bool unknown=Environment.GetCommandLineArgs()[1]=="--fixture-wizard-unknown";
                    if(unknown)box.Text="Delete user projects";
                    win.Controls.AddRange(new Control[]{label,box,go,cancel});
                    cancel.Click+=delegate{Environment.Exit(3);};
                    go.Click+=delegate{
                        if(!box.Checked)Environment.Exit(2);
                        if(go.Text=="Finish")Environment.Exit(0);
                        box.Visible=false;label.Text="Uninstall complete";go.Text="Finish";
                    };
                    var timer=new Timer{Interval=unknown?2300:8000};timer.Tick+=delegate{Environment.Exit(unknown && !box.Checked?7:4);};timer.Start();
                    win.Shown+=delegate{win.Activate();};Application.Run(win);Environment.Exit(5);
                }
                return;
            }
            if(Environment.GetCommandLineArgs().Length==2 && Environment.GetCommandLineArgs()[1].StartsWith("--fixture-window"))
            {
                using(var win=new Form{StartPosition=FormStartPosition.Manual,Location=new Point(-10000,-10000),Text="LiteRemove test"})
                {
                    if(Environment.GetCommandLineArgs()[1]=="--fixture-window-block")win.FormClosing+=(s,e)=>e.Cancel=true;
                    var timer=new Timer{Interval=12000};timer.Tick+=delegate{Environment.Exit(1);};timer.Start();
                    Application.Run(win);
                }
                return;
            }
            if(Environment.GetCommandLineArgs().Length==2 && Environment.GetCommandLineArgs()[1]=="--test-launcher")
            {
                using(var child=System.Diagnostics.Process.Start(Application.ExecutablePath,"--test-wait")){}
                return;
            }
            if(Environment.GetCommandLineArgs().Length==2 && Environment.GetCommandLineArgs()[1]=="--test-wait")
            { System.Threading.Thread.Sleep(950);return; }
            var root=Path.Combine(Path.GetTempPath(),"RCUTest-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Program.Home=Path.Combine(root,"data");Vault.Local=root;Vault.Desktop=Path.Combine(root,"desk");
                foreach(var code in new[]{1602,1603,3010,1641,-1,-5,-6}) Check(!Engine.CanClean(code,true));
                if(Environment.GetEnvironmentVariable("RCU_SMOKE")=="1")
                {
                    var name="Fixture"+Guid.NewGuid().ToString("N").Substring(0,8);
                    var homeDir=Directory.CreateDirectory(Path.Combine(root,name)).FullName;
                    var bin=Path.Combine(homeDir,name+".exe");File.Copy(Application.ExecutablePath,bin);
                    // Simulate delayed deregistration outside Windows' real uninstall keys.
                    string fixtureKey=@"Software\LiteRemoveTests-"+Guid.NewGuid().ToString("N");
                    var entry=new InstallEntry{Hive=RegistryHive.CurrentUser,View=RegistryView.Default,
                        SubKeyPath=fixtureKey,KeyName=name,DisplayName=name,UninstallString="\""+bin+"\" --test-wait"};
                    var delayedApp=new App{Name=name,Entry=entry};
                    using(var k=Registry.CurrentUser.CreateSubKey(fixtureKey))
                    {
                        k.SetValue("DisplayName",name);
                        k.SetValue("UninstallString",entry.UninstallString);
                    }
                    try
                    {
                        var delayed=System.Threading.Tasks.Task.Run(delegate{
                            System.Threading.Thread.Sleep(13000);
                            Registry.CurrentUser.DeleteSubKey(fixtureKey,false);
                        });
                        var outcome=Removal.Run(delayedApp,Engine.Command(entry.UninstallString));
                        delayed.Wait();
                        Check(outcome.Code==0 && outcome.Saved);
                        var events=Journal.Read().Where(x=>x[1]==name).ToArray();
                        Check(events.Length==1 && events[0][6]=="done" && events[0][2]==Program.T("已卸载","Uninstalled"));
                        Check(File.Exists(bin));
                        Console.WriteLine("Delayed removal verified");
                    }
                    finally{Registry.CurrentUser.DeleteSubKey(fixtureKey,false);}
                    var closeApp=new App{Name=name,Entry=new InstallEntry{InstallLocation=homeDir,DisplayIcon=bin}};
                    foreach(bool block in new[]{false,true})
                    using(var win=System.Diagnostics.Process.Start(bin,block?"--fixture-window-block":"--fixture-window"))
                    {
                        try
                        {
                            for(int tries=0;tries<100 && win.MainWindowHandle==IntPtr.Zero;tries++){System.Threading.Thread.Sleep(30);win.Refresh();}
                            Check(win.MainWindowHandle!=IntPtr.Zero);
                            bool asked=false;
                            bool proceed=ExitApp.Close(closeApp,new System.Diagnostics.ProcessStartInfo("dummy.exe"),path=>{asked=true;return false;},1000);
                            Check(proceed!=block && asked==block && win.HasExited!=block);
                        }
                        finally{if(!win.HasExited){win.Kill();win.WaitForExit();}}
                    }
                    var elapsed=System.Diagnostics.Stopwatch.StartNew();
                    using(var launcher=System.Diagnostics.Process.Start(Application.ExecutablePath,"--test-launcher"))
                    {
                        Check(launcher.WaitForExit(5000) && launcher.ExitCode==0);
                        int result=Engine.Follow(launcher,elapsed,0);Console.WriteLine("Follow "+result+" "+elapsed.ElapsedMilliseconds);Check(result==0 && elapsed.ElapsedMilliseconds>=900);
                    }
                }
                int ticks=0;
                Check(Engine.VerifyExit(0,()=>ticks>=4,ms=>ticks++)==0 && ticks==5);
                Check(Engine.VerifyExit(0,()=>false,ms=>{})==Engine.Pending);
                Check(Engine.VerifyExit(1602,()=>true,ms=>{})==1602);
                Check(Engine.VerifyExit(1603,()=>true,ms=>{})==1603);
                ticks=0;
                Check(Engine.VerifyExit(0,()=>ticks==1,ms=>ticks++)==Engine.Pending);
                int waited=0;
                Check(Engine.WaitForRemoval(()=>waited>=20000,()=>waited>=25000,ms=>waited+=ms,300000)==0 && waited>=25000);
                waited=0;
                Check(Engine.WaitForRemoval(()=>true,()=>false,ms=>waited+=ms,300000)==Engine.Pending && waited==300000);
                waited=0;
                Check(Engine.WaitForRemoval(()=>waited>=300000,()=>true,ms=>waited+=ms,300000)==Engine.Pending);
                Check(Engine.CanClean(0,true));Check(!Engine.CanClean(0,false));
                Check(Engine.Command("msiexec /I{00000000-0000-0000-0000-000000000000}").Arguments.StartsWith("/x "));
                Check(Engine.Command("msiexec /x bad")==null);
                Check(Engine.Command("cmd.exe /c echo test")==null);
                Check(!Engine.ValidPackage("bad'") && Engine.ValidPackage("Name_1.2_x64__abc"));
                Check(!Program.IsLink("--auto") && !Program.IsLink("--invalid"));
                Check(!Engine.Under(@"C:\App2\a.exe",@"C:\App"));
                Check(Engine.Under(@"C:\App\a.exe",@"C:\App"));
                var app=new App{Name="Sample",Entry=new InstallEntry()};
                string dir=Path.Combine(root,"Sample","Cache");
                Directory.CreateDirectory(dir);
                string one=Path.Combine(dir,"one.tmp"),two=Path.Combine(dir,"two.cache");
                File.WriteAllText(one,"first");File.WriteAllText(two,"second");File.WriteAllText(Path.Combine(dir,"notes.txt"),"keep");
                Check(Vault.Scan(app).Count==2 && !Vault.Allowed("..",one));
                var selected=Vault.Inspect("Sample",one);
                Check(MainWindow.CleanSelected(new[]{selected}).Count==1);
                Check(!File.Exists(one) && File.Exists(two));
                Vault.Restore(selected);Check(File.ReadAllText(one)=="first");
                File.WriteAllText(one,"existing");Reject(()=>Vault.Restore(selected));Check(File.ReadAllText(one)=="existing");
                File.Delete(one);File.WriteAllText(selected.Backup,"broken");Reject(()=>Vault.Restore(selected));Check(!File.Exists(one));
                Vault.Discard(selected);Check(!File.Exists(selected.Backup) && File.Exists(two));
                var changed=Vault.Inspect("Sample",two);File.WriteAllText(two,"changed");Reject(()=>Vault.Save(changed));
                File.WriteAllText(one,"blocked");
                Program.Home=one;Check(MainWindow.CleanSelected(new[]{Vault.Inspect("Sample",two)}).Count==0 && File.Exists(two));
                // 不启动应用消息循环，也不调用卸载程序或写入系统设置
                Program.Home=Path.Combine(root,"data");
                // 手动备份不能删原件，恢复必须隔离同名文件
                var files=Path.Combine(root,"照片");
                Directory.CreateDirectory(Path.Combine(files,"empty"));
                string pic=Path.Combine(files,"one.txt");
                File.WriteAllText(pic,"before");
                var manual=ManualBackup.Save(files);
                Check(manual.Manual && File.ReadAllText(pic)=="before");
                File.WriteAllText(pic,"after");
                string dest=ManualBackup.Restore(manual,root);
                Check(File.ReadAllText(Path.Combine(dest,"照片","one.txt"))=="before");
                Check(Directory.Exists(Path.Combine(dest,"照片","empty")) && File.ReadAllText(pic)=="after");
                var single=ManualBackup.Save(pic);
                Check(File.ReadAllText(Path.Combine(ManualBackup.Restore(single,root),"one.txt"))=="after");
                Reject(()=>ManualBackup.Save(Program.Home));
                Reject(()=>ManualBackup.Save(root));
                Reject(()=>Vault.Restore(single));
                Check(!ManualBackup.ValidEntry("../x") && !ManualBackup.ValidEntry(@"a\b") && !ManualBackup.ValidEntry("a:b"));
                File.AppendAllText(single.Backup,"broken");
                Reject(()=>ManualBackup.Restore(single,root));
                Vault.Discard(single);Vault.Discard(manual);
                Check(File.Exists(pic));
                string drive=Path.Combine(root,"自选路径");Directory.CreateDirectory(drive);
                Locations.Select(drive);var location=Locations.Active;
                var external=ManualBackup.Save(pic);
                Check(external.Backup.StartsWith(location) && Locations.Known(location));
                Reject(()=>ManualBackup.Save(drive));
                Locations.Select(null);Check(Locations.Active==Vault.Root && Locations.All().Contains(location));
                Check(File.ReadAllText(Path.Combine(ManualBackup.Restore(external,root),"one.txt"))=="after");
                Locations.Select(drive);
                Directory.Move(location,location+"-offline");
                Reject(()=>ManualBackup.Save(pic));Check(File.Exists(pic));
                Directory.Move(location+"-offline",location);
                Vault.Discard(external);Locations.Select(null);
                Check(!Integration.MayRegister(two,pic,two));
                Check(Integration.MayRegister(two,Path.Combine(root,"missing"),null));
                Check(Integration.MayRegister(pic,pic,two));
                Check(!Integration.MayRegister(two,Path.Combine(root,"missing"),pic));
                Check(Journal.Pair(new[]{"t","A","无法确认残留归属，已保留。"},new[]{"t","A","已卸载"}));
                Check(!Journal.Pair(new[]{"t","A","无法确认残留归属，已保留。"},new[]{"t","B","已卸载"}));
                Check(!Journal.Pair(new[]{"t","A","无法确认残留归属，已保留。"},new[]{"s","A","已卸载"}));
                var oldRow=new[]{"2026","KOOK加速器","未完成 -6"};
                var known=new System.Collections.Generic.HashSet<string>{"KOOK"};
                var ids=new System.Collections.Generic.HashSet<string>();
                Check(Journal.Status(oldRow,ids,known)==Program.T("未找到同名软件","No name match"));
                known.Add(oldRow[1]);
                Check(Journal.Status(oldRow,ids,known)==Program.T("有同名软件，需核对","Same name found"));
                Check(Journal.Save(oldRow));
                var tracked=new[]{"2026",oldRow[1],"test","skip","task","key","running",""};
                Check(Journal.Save(tracked));
                tracked[6]="pending";
                Check(Journal.Save(tracked) && Journal.Read().Count(x=>x.Length==8 && x[4]=="task")==1);
                ids.Add("key");
                Check(Journal.Status(tracked,ids,known)==Program.T("仍有原卸载项","Entry still present"));
                ids.Clear();
                Check(Journal.Status(tracked,ids,known)==Program.T("有同名软件，需核对","Same name found"));
                known.Clear();
                Check(Journal.Status(tracked,ids,known)==Program.T("未找到原卸载项","Entry not found"));
                var original=File.ReadAllBytes(Journal.FileName);
                Check(Journal.Review().Count>=2 && original.SequenceEqual(File.ReadAllBytes(Journal.FileName)));
                Check(Journal.Write("Sample","OK"));Check(Journal.Read()[0][1]=="Sample");
                Check(Engine.Command("\""+Application.ExecutablePath+"\" /uninstall").Arguments=="/uninstall");
                Check(Engine.Command(Application.ExecutablePath+" /uninstall")!=null);
                Check(!Vault.Allowed("Sample",Path.Combine(dir,"personal.docx")));
                Check(MainWindow.CleanSelected(new Item[0]).Count==0);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException+=(sender,e)=>{Console.WriteLine(e.Exception.GetType()+" "+e.Exception.Message+" "+e.Exception.StackTrace);Environment.ExitCode=1;};
                Application.EnableVisualStyles();
                var names=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){"Zeta","Microsoft Visual C++ 2015-2022 Redistributable"};
                var targets=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){@"C:\Demo\Run.exe"};
                var demo=new App{Name="Demo",Entry=new InstallEntry{InstallLocation=@"C:\Demo"}};
                var store=new App{Name="Example.Zeta",Package="Example.Zeta"};
                var normal=new App{Name="Alpha",Entry=new InstallEntry()};
                var runtime=new App{Name="Microsoft Visual C++ 2015-2022 Redistributable",Entry=new InstallEntry()};
                const string exePath=@"C:\Demo\Run.exe";
                Check(Links.Find(new[]{demo},exePath,"renamed").Direct==demo);
                Check(Links.Find(new[]{demo},@"C:\Demo2\Run.exe","Demo").Direct==null);
                Check(Links.Find(new[]{demo},"","Demo - launcher").Related.Single()==demo);
                var shared=new App{Name="Other",Entry=new InstallEntry{InstallLocation=@"C:\Demo"}};
                Check(Links.Find(new[]{demo,shared},exePath,"Demo").Direct==null);
                Check(Links.Find(new[]{demo},@"C:\Demo\..\Demo\Run.exe","Demo").Direct==null);
                var folder=Path.GetDirectoryName(typeof(Tests).Assembly.Location);
                var tool=typeof(Tests).Assembly.Location;
                var launch=Path.Combine(folder,"Start.exe");
                var vendor=new App{Name="Example",Entry=new InstallEntry{DisplayIcon=tool,KeyName="Widget",UninstallString="\""+tool+"\" --remove"}};
                Check(Links.Resolve(new[]{vendor},launch,"","Widget","").Direct==vendor);
                Check(Links.Resolve(new[]{vendor},launch,"","Unknown","").Direct==null);
                Check(Engine.Match(new System.Collections.Generic.List<App>{vendor},launch).Count==0);
                if(Environment.GetEnvironmentVariable("RCU_SMOKE")=="1")
                using(var picker=new LinkPicker(new System.Collections.Generic.List<App>{demo,normal,shared},new System.Collections.Generic.List<App>{demo,shared},"Demo"))
                {
                    picker.StartPosition=FormStartPosition.Manual;picker.Location=new Point(-10000,-10000);
                    picker.ShowInTaskbar=false;picker.Show();Application.DoEvents();
                    Check(picker.Rows.Items.Count==2 && !picker.Next.Enabled);
                    picker.Rows.Items[0].Selected=true;Application.DoEvents();
                    Check(picker.Choice==demo && picker.Next.Enabled);
                    picker.Search.Text="Alpha";
                    Check(picker.Rows.Items.Count==1 && picker.Choice==null && !picker.Next.Enabled);
                    picker.Search.Text="NotFound";Check(picker.Rows.Items.Count==0);
                    picker.Close();
                }
                var addon=new App{Name="Reader",Entry=new InstallEntry{DisplayIcon=@"C:\Icons\org.demo.reader.ico",UninstallString="\""+tool+"\" --remove org.demo.reader"}};
                var bundle=new[]{vendor,addon};
                Check(Links.Resolve(bundle,launch,"Reader","Widget","","--id org.demo.reader").Direct==addon);
                Check(Links.Resolve(bundle,launch,"Reader","Widget","","--id org.demo.reader2").Direct==null);
                Check(Links.Resolve(bundle,launch,"Example","Widget","").Direct==vendor);
                Check(Links.Resolve(bundle,launch,"Unknown","Widget","").Direct==null);
                Check(Links.Find(new[]{demo,normal},exePath,"Alpha").Direct==null);
                // 使用独立样例目录，不触碰真实安装项。
                Check(!Portable.SafeFolder(Path.GetPathRoot(folder)));
                Check(!Portable.SafeFolder(Environment.SystemDirectory));
                Check(!Portable.SafeFolder(Vault.Desktop));
                Check(new Recycle.Guard().PreDeleteItem(0,IntPtr.Zero)<0);
                Check(new Recycle.Guard().PreDeleteItem(128,IntPtr.Zero)==0);
                string fixture="Sample"+Guid.NewGuid().ToString("N");
                string portableDir=Path.Combine(folder,fixture);
                Directory.CreateDirectory(portableDir);
                string binary=Path.Combine(portableDir,fixture+".exe");
                string prefs=Path.ChangeExtension(binary,".ini");
                string unrelated=Path.Combine(portableDir,"notes.txt");
                string uninstaller=Path.Combine(portableDir,"unins000.exe");
                string other=Path.Combine(portableDir,"Other.exe");
                var none=new System.Collections.Generic.List<App>();
                try
                {
                    foreach(var path in new[]{binary,prefs,unrelated})File.WriteAllText(path,"demo");
                    var found=Portable.Scan(null,binary,none,null);
                    Check(found.Files.Count==2 && found.Files[1].Manual && !found.Files[0].Manual);
                    File.AppendAllText(binary,"changed");
                    Reject(()=>Portable.Verify(found.Files[0]));
                    File.WriteAllText(uninstaller,"dummy");
                    Check(Portable.Scan(null,binary,none,null).Uninstaller==uninstaller);
                    File.Delete(uninstaller);
                    File.WriteAllText(other,"dummy");
                    Check(Portable.Scan(null,binary,none,null).Files.Count==0);
                    File.Delete(other);
                    var damaged=new App{Name=fixture,Entry=new InstallEntry{InstallLocation=portableDir,UninstallString="\""+uninstaller+"\""}};
                    none.Add(damaged);
                    Check(Portable.Scan(null,binary,none,null).Files.Count==0);
                    Check(Portable.Scan(null,binary,none,damaged).Files.Count==2);
                    none.Add(damaged);
                    Check(Portable.Scan(null,binary,none,damaged).Files.Count==0);
                }
                finally
                {
                    foreach(var path in new[]{binary,prefs,unrelated,other,uninstaller})File.Delete(path);
                    Directory.Delete(portableDir);
                }
                using(var emptyPicker=new LinkPicker(none,new System.Collections.Generic.List<App>(),"Missing"))
                {
                    var actions=emptyPicker.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<FlowLayoutPanel>().Single();
                    Check(actions.Controls.OfType<Button>().Any(b=>b.DialogResult==DialogResult.Retry));
                    Check(!emptyPicker.Next.Enabled);
                }
                var weak=new App{Name="Tool",Entry=new InstallEntry()};
                var strong=new App{Name="Tool Studio",Entry=new InstallEntry{DisplayIcon=exePath}};
                var ranked=Links.Resolve(new[]{weak,strong,demo},exePath,"Tool Studio","","");
                Check(ranked.Related.First()==strong && ranked.Direct==null);
                Check(Links.Resolve(new[]{weak,strong},null,"Tool Studio","","").Direct==null);
                var merged=Catalog.Order(new System.Collections.Generic.List<App>{runtime,store,normal,demo},names,targets.Select(t=>new ShortcutInfo{TargetPath=t,ShortcutPath=t}));
                Check(merged.SequenceEqual(new[]{demo,store,normal,runtime}));
                Check(Engine.Match(merged,@"C:\Demo\Run.exe").Single()==demo);
                Check(Catalog.Rank(new App{Name="Microsoft Windows Desktop Runtime - 8.0",Entry=new InstallEntry()},names,new System.Collections.Generic.HashSet<App>())==2);
                string key="{00000000-0000-0000-0000-000000000001}";
                var msi=Engine.Command("msiexec /i"+key);
                Check(ShortcutFlow.Quiet(msi,key,null).Arguments=="/x "+key+" /qn /norestart");
                Check(ShortcutFlow.Quiet(msi,"mismatch",null)==null);
                string exe="\""+Application.ExecutablePath+"\"";
                Check(Wizard.Allowed("示例软件","卸载示例软件","确定要卸载示例软件？","确定"));
                Check(Wizard.Allowed("Sample","Sample Uninstaller","Uninstall complete","Finish"));
                Check(Wizard.Allowed("Sample","Uninstall Sample","Uninstall survey","Skip"));
                Check(Wizard.Allowed("Sample","Uninstall Sample","Restart your computer now?","Restart later"));
                Check(!Wizard.Allowed("Sample","Uninstall Sample","Delete all documents?","Yes"));
                Check(!Wizard.Allowed("Sample","Uninstall Other","Uninstall Sample?","Yes"));
                Check(!Wizard.Allowed("Sample","Uninstall Sample","Uninstall Sample?","Restart now"));
                Check(Wizard.Desired("保留我的数据")==1 && Wizard.Desired("删除聊天记录")==0);
                Check(Wizard.Desired("Keep my data and install more")==-1);
                if(Environment.GetEnvironmentVariable("LR_WIZARD_TEST")=="1")
                using(var wizardProcess=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--fixture-wizard"){UseShellExecute=false,CreateNoWindow=true}))
                {
                    var task=System.Threading.Tasks.Task.Run(()=>Wizard.Drive(wizardProcess,Application.ExecutablePath,"SampleTool",()=>true));
                    Check(wizardProcess.WaitForExit(12000));
                    Console.WriteLine("Wizard steps="+task.Result+" exit="+wizardProcess.ExitCode);
                    Check(task.Result==3 && wizardProcess.ExitCode==0);
                }
                if(Environment.GetEnvironmentVariable("LR_WIZARD_TEST")=="1")
                using(var unknown=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--fixture-wizard-unknown"){UseShellExecute=false,CreateNoWindow=true}))
                {
                    var task=System.Threading.Tasks.Task.Run(()=>Wizard.Drive(unknown,Application.ExecutablePath,"SampleTool",()=>true));
                    Check(unknown.WaitForExit(6000) && unknown.ExitCode==7 && task.Result==0);
                }
                var standard=Engine.Command(exe);
                Check(ShortcutFlow.Quiet(standard,"",exe+" /S")!=null);
                Check(ShortcutFlow.Quiet(standard,"",exe+" /S /purge")==null);
                Check(ShortcutFlow.Quiet(standard,"",exe+" /invalid")==null);
                Check(ShortcutFlow.Quiet(standard,"",exe+" /S --no-feedback").Arguments=="/S --no-feedback");
                Check(ShortcutFlow.Quiet(standard,"",exe+" /S --no-feedback /purge")==null);
                Check(ShortcutFlow.Quiet(standard,"",exe+" /S").Arguments=="/S");
                Check(!ShortcutFlow.NativePrompt(standard));
                var burn=Engine.Command(exe+" /uninstall");
                var silent=ShortcutFlow.Quiet(burn,"",exe+" /uninstall /quiet");
                Check(silent!=null && ShortcutFlow.Quiet(burn,"",exe+" /quiet")==null);
                Check(ShortcutFlow.Quiet(burn,"",exe+" /uninstall /quiet /purge")==null);
                foreach(bool prefer in new[]{true,false})
                foreach(var answer in new[]{DialogResult.OK,DialogResult.Yes,DialogResult.Cancel})
                {
                    var cmd=Engine.Command(exe+" /uninstall");
                    Check(MainWindow.Choose(cmd,silent,prefer,answer)==(answer!=DialogResult.Cancel));
                    Check(cmd.Arguments==((prefer?answer==DialogResult.OK:answer==DialogResult.Yes)?silent.Arguments:"/uninstall"));
                }
                const string game="[InternetShortcut]\r\nURL=steam://rungameid/123";
                Check(SteamGames.Id(game)=="123");
                foreach(string invalid in new[]{game+"?arg",game+"/more",game+"\nURL=https://example.org",game.Replace("123","0"),game.Replace("123","999999999999"),game.Replace("steam","http")})
                    Check(SteamGames.Id(invalid)==null);
                var steam=new App{Name="Game",Entry=new InstallEntry{KeyName="Steam App 123"}};
                var request=new System.Diagnostics.ProcessStartInfo(@"C:\Games\Steam.exe","steam://uninstall/123");
                Check(SteamGames.Valid(steam,"123",request,request.FileName));
                Check(!SteamGames.Valid(steam,"123",request,@"C:\Other\Steam.exe"));
                Check(!SteamGames.Valid(steam,"124",request,request.FileName));
                request.Arguments+=" extra";Check(!SteamGames.Valid(steam,"123",request,request.FileName));
                Check(!ExitApp.Eligible(steam,Application.ExecutablePath,"test"));
                Check(!MainWindow.Choose(standard,null,true,DialogResult.Yes));
                MenuChecks();
                CleanupChecks(root);
                SelfRemoval.Key=Integration.Preferences+@"\uninstall";
                var testExe=Path.Combine(root,"模拟 test.exe");
                File.WriteAllText(testExe,"test only");
                SelfRemoval.Register(testExe);
                using(var k=Registry.CurrentUser.OpenSubKey(SelfRemoval.Key))
                    Check((string)k.GetValue("UninstallString")==SelfRemoval.Command(testExe) && (string)k.GetValue("DisplayVersion")=="0.9.0");
                Check(SelfRemoval.IsSelf(Application.ExecutablePath) && !SelfRemoval.IsSelf(testExe));
                using(var child=SelfRemoval.Finish(testExe,0))Check(child.WaitForExit(8000) && child.ExitCode==0);
                Check(!File.Exists(testExe) && Registry.CurrentUser.OpenSubKey(SelfRemoval.Key)==null);
                File.Copy(Application.ExecutablePath,testExe);
                var neighbor=Path.Combine(root,"keep.txt");File.WriteAllText(neighbor,"keep");
                using(var menu=Registry.CurrentUser.CreateSubKey(Integration.Menu+@"\command"))
                    menu.SetValue("","\""+testExe+"\" \"%1\"");
                using(var menu=Registry.CurrentUser.CreateSubKey(Integration.ExeMenu+@"\command"))
                    menu.SetValue("","\""+testExe+"\" \"%1\"");
                SelfRemoval.Register(testExe);
                using(var running=System.Diagnostics.Process.Start(testExe,"--test-wait"))
                using(var child=SelfRemoval.Finish(testExe,running.Id))
                {
                    Check(child.WaitForExit(10000) && child.ExitCode==0);
                    Check(running.HasExited && !File.Exists(testExe) && File.Exists(neighbor));
                    Check(Integration.Owner()==null && Integration.Owner(Integration.ExeMenu)==null);
                }
                Integration.EnsureDefault();
                using(var ui=new MainWindow(false,true))
                {
                    ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-10000,-10000);ui.ShowInTaskbar=false;ui.Show();
                    Check(ui.Icon!=null && ui.Icon.Width>=16);
                    using(var exeIcon=Icon.ExtractAssociatedIcon(Path.Combine("bin",Program.English?"EN":"ZH","LiteRemove.exe")))
                    using(var bmp=exeIcon.ToBitmap())
                    {
                        // 检查蓝紫色底和右上角回收站桶身，防止退回系统默认图标
                        var marker=bmp.GetPixel(bmp.Width*66/100,bmp.Height*31/100);
                        Check(marker.G>180 && marker.R<170 && bmp.GetPixel(bmp.Width/2,bmp.Height/4).B>160);
                    }
                    ui.apps.Add(new App{Name="Sample Studio",Publisher="Example",Version="3.2.0",Entry=new InstallEntry()});
                    ui.apps.Add(new App{Name="Second",Publisher="Other",Version="2",Entry=new InstallEntry()});Check(!MainWindow.ReviewPlan(ui.apps[0],new System.Diagnostics.ProcessStartInfo("example.exe"),true));
                    ui.LayoutPage(0);
                    var home=ui.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Fill);
                    var toggle=home.Controls.OfType<MenuBanner>().Single().Toggle;
                    Check(!home.Controls.OfType<ListView>().Any() && !home.Controls.OfType<TextBox>().Any());
                    var clean=home.Controls.OfType<MenuBanner>().Single().Clean;
                    var fast=home.Controls.OfType<MenuBanner>().Single().Fast;
                    Check(fast.Checked && !fast.Bounds.IntersectsWith(toggle.Bounds) && !fast.Bounds.IntersectsWith(clean.Bounds));
                    fast.AccessibilityObject.DoDefaultAction();Check(!ShortcutFlow.PreferQuiet && clean.Checked && toggle.Checked);
                    fast.AccessibilityObject.DoDefaultAction();Check(ShortcutFlow.PreferQuiet);
                    Check(clean.Checked && !clean.Bounds.IntersectsWith(toggle.Bounds));
                    clean.AccessibilityObject.DoDefaultAction();Check(!AutoClean.Enabled && toggle.Checked);
                    clean.AccessibilityObject.DoDefaultAction();Check(AutoClean.Enabled);
                    Check(toggle.Checked);
                    toggle.AccessibilityObject.DoDefaultAction();Application.DoEvents();
                    Check(!toggle.Checked && Integration.Owner()==null);

                    Integration.EnsureDefault();Check(Integration.Owner()==null);
                    toggle.AccessibilityObject.DoDefaultAction();Application.DoEvents();
                    Check(toggle.Checked && Integration.Owner()==Integration.Command);
                    for(int i=0;i<5;i++)
                    {
                        ui.LayoutPage(i);if(i==1){for(int j=0;j<60;j++)ui.apps.Add(new App{Name=j<6 ? new[]{"Atlas Notes","Breeze Player","Cloud Desk","Focus Timer","Maple Reader","Nova Edit"}[j] : "Example "+j,Publisher="Example",Version="1",Entry=new InstallEntry()});ui.Filter();}ui.Refresh();Application.DoEvents();
                        using(var bmp=new Bitmap(ui.Width,ui.Height))
                        {
                            ui.DrawToBitmap(bmp,new Rectangle(0,0,ui.Width,ui.Height));
                            if(i==0 || i==1 || i==3)bmp.Save(Path.Combine("bin",(Program.English?"en":"zh")+i+".png"));
                        }
                        Check(ui.Controls.Count==2);
                        Check(home.Controls.OfType<MenuBanner>().Count()==(i==0?1:0));
                        if(i==0)
                        {
                            ui.Size=ui.MinimumSize;Application.DoEvents();
                            Check(home.Controls.OfType<MenuBanner>().Single().Toggle.Right<=home.ClientSize.Width);
                            ui.Size=new Size(1076,755);
                        }
                    }
                }
                if(Environment.GetEnvironmentVariable("RCU_SMOKE")=="1")
                using(var window=new MainWindow(false,true))
                {
                    System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    window.StartPosition=FormStartPosition.Manual;
                    window.Location=new Point(-10000,-10000);window.ShowInTaskbar=false;window.Show();
                    var nav=window.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Left);
                    var body=window.Controls.OfType<Panel>().Single(p=>p.Dock==DockStyle.Fill);
                    foreach(int index in new[]{0,1,2,3,4,0,3,1,0})
                    {
                        Pump(nav.Controls.OfType<Button>().Single(b=>Equals(b.Tag,index)));
                        Check(nav.Enabled && body.Enabled);
                        if(index==0)Check(body.Controls.OfType<MenuBanner>().Any());
                        window.Width=840;Application.DoEvents();window.Width=1000;
                        if(index==4)
                        {
                            var history=body.Controls.OfType<ListView>().Single();
                            Check(history.Columns.Count==4);
                            Pump(body.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().First());
                            Check(history.Items.Count>=2);
                        }
                        if(index==1 || index==2)
                        {
                            var list=body.Controls.OfType<ListView>().Single();
                            Check(list.Columns.Count==3);
                            if(index==1){
                                Check(list.Items.Cast<ListViewItem>().Any(r=>((App)r.Tag).Store));
                                Check(list.Items.Cast<ListViewItem>().Any(r=>!((App)r.Tag).Store));
                            }
                            if(list.Items.Count>0) list.Items[0].Selected=true;
                            var bar=body.Controls.OfType<Panel>().Single(p=>p.Controls.OfType<TextBox>().Any());
                            var search=bar.Controls.OfType<TextBox>().Single();
                            search.Text="not-present-547386";Check(list.Items.Count==0);search.Clear();
                            Pump(bar.Controls.OfType<Button>().Single());
                        }
                        if(index==3)
                        {
                            Pump(body.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<Button>()).Single(b=>b.Text==Program.T("前往备份与恢复","Open Backups")));
                            Check(body.Controls.OfType<ListView>().Any());
                        }
                    }
                    var language=nav.Controls.OfType<Button>().Single(b=>b.Tag==null);
                    bool start=Program.English;Pump(language);Check(Program.English!=start);
                    Pump(language);Check(Program.English==start);
                    window.Close();Application.DoEvents();
                }
                Check(Environment.ExitCode==0);
                Console.WriteLine(Program.T("ZH","EN")+" PASS "+count);
            }
            catch(Exception ex){Console.WriteLine(ex.GetType()+" "+ex.Message+" "+ex.StackTrace);Environment.ExitCode=1;}
            finally{
                if(Integration.Preferences.StartsWith(@"Software\RCU-Test-",StringComparison.Ordinal))
                    Registry.CurrentUser.DeleteSubKeyTree(Integration.Preferences,false);
                Directory.Delete(root,true);
            }
        }
    }
}
