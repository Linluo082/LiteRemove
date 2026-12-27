using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace RightClickUninstall
{
    sealed class MainWindow : Form
    {
        static string T(string a,string b){return Program.T(a,b);}
        // 主窗和独立对话框共用程序图标，避免重复创建图标句柄
        static readonly Icon AppIcon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        static Color Ink=Style.Ink,Accent=Style.Blue,Pale=Style.Tint;
        Panel nav=new Panel(),body=new Panel();
        Label status,detail,heading;
        TextBox search;
        ListView rows;
        ImageList spaces;
        Button action,refresh;
        internal List<App> apps=new List<App>();
        bool busy;
        bool secondary;
        int page,sort=-1;
        bool descending;

        public MainWindow(bool showApps,bool preview=false)
        {

            Text="LiteRemove"+"  0.9.0";
            Icon=AppIcon;
            Font=new Font(T("Microsoft YaHei UI","Segoe UI"),10);
            ForeColor=Ink; BackColor=Color.White;
            StartPosition=FormStartPosition.CenterScreen;
            AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);ClientSize=new Size(1060,716); MinimumSize=new Size(850,565);
            nav.AutoScroll=true;nav.Dock=DockStyle.Left; nav.Width=205; nav.BackColor=Style.Side;
            nav.Padding=new Padding(14,20,14,16);
            body.AutoScroll=true;body.Dock=DockStyle.Fill; body.Padding=new Padding(28,16,28,8);
            Controls.Add(body); Controls.Add(nav);
            var brand=LabelOf("LiteRemove",16,FontStyle.Bold);
            brand.Image=AppIcon.ToBitmap();brand.ImageAlign=ContentAlignment.MiddleLeft;brand.TextAlign=ContentAlignment.MiddleRight;brand.Padding=new Padding(5,0,4,0);brand.ForeColor=Accent;AddTop(nav,brand,48);
            var sub=LabelOf(T("轻量级软件卸载工具","Lightweight uninstaller"),9);
            sub.Padding=new Padding(12,0,0,14);sub.ForeColor=Style.Muted;AddTop(nav,sub,42);
            var titles=new[]{T("首页","Home"),T("软件列表","Apps"),T("备份与恢复","Backups"),T("使用帮助","Help"),T("操作历史","History")};
            for(int i=0;i<5;i++)
            {
                int index=i;
                var b=Btn(titles[i],delegate{Open(index);});
                b.TextAlign=ContentAlignment.MiddleLeft; b.Padding=new Padding(10,0,0,0);b.Tag=index;
                ((SoftButton)b).Symbol=new[]{"\uE80F","\uECA5","\uE777","\uE713","\uE81C"}[index];
                AddTop(nav,b,47);
            }
            var lang=Btn(T("English","简体中文"),delegate{Program.English=!Program.English; Rebuild();});
            ((SoftButton)lang).Symbol="\uE774";lang.ForeColor=Ink;lang.BackColor=Color.White;lang.Dock=DockStyle.Bottom;nav.Controls.Add(lang);
            if(!preview) Shown+=delegate{
                startupCheck=Task.Run(()=>{try{return Journal.Review();}catch{return null;}});
                try{secondary=!Integration.Primary();}catch(Exception){secondary=true;}
                if(secondary){Open(showApps?1:0);return;}
                try{SelfRemoval.Register(Application.ExecutablePath);}
                catch(Exception){MessageBox.Show(this,T("无法添加系统卸载入口，仍可在使用帮助中卸载。","Windows registration failed. Use Help to remove LiteRemove."),Text);}
                try{Integration.EnsureDefault();}
                catch(Exception){
                    MessageBox.Show(this,T("未能开启右键卸载。仍可从软件列表卸载，稍后可在首页重试。","The shortcut menu could not be enabled. Use the app list or retry on the home page."),Text);
                }
                Open(showApps?1:0);
            };
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        }
        void Rebuild()
        {
            Text="LiteRemove"+"  0.9.0";
            string[] names={T("首页","Home"),T("软件列表","Apps"),T("备份与恢复","Backups"),T("使用帮助","Help"),T("操作历史","History")};
            foreach(var b in nav.Controls.OfType<Button>())
                b.Text=b.Tag==null?T("English","简体中文"):names[(int)b.Tag];
            foreach(var label in nav.Controls.OfType<Label>())
                label.Text=label.Font.Bold?"LiteRemove":T("轻量级软件卸载工具","Lightweight uninstaller");
            Open(page);
        }
        static Label LabelOf(string s,int size=10,FontStyle style=FontStyle.Regular)
        {
            return new Label{Text=s,Font=new Font(T("Microsoft YaHei UI","Segoe UI"),size,style),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
        }
        static Button Btn(string title,Action click)
        {
            var b=new SoftButton{Text=title,BackColor=Accent,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Height=38,Width=155,UseMnemonic=false};
            b.FlatAppearance.BorderSize=0;
            b.Click+=delegate{try{click();}catch(Exception ex){MessageBox.Show(ex.Message,title);}};
            return b;
        }
        static void AddTop(Control parent,Control c,int height)
        {
            c.Height=height;c.Dock=DockStyle.Top;parent.Controls.Add(c);c.BringToFront();
        }
        static void DisposeAll(Control c)
        {
            while(c.Controls.Count>0)c.Controls[0].Dispose();
        }
        void State(string s){status.Text=s;status.AccessibleName=s;}
        void Lock(bool value)
        {
            busy=value;body.Enabled=!value;nav.Enabled=!value;UseWaitCursor=value;
        }
        async void Work<TValue>(string title,Func<TValue> run,Action<TValue> finish)
        {
            Lock(true);State(title);
            try
            {
                var result=await Task.Run(run);
                Lock(false);finish(result);
            }
            catch(Exception ex)
            {
                Lock(false);State(T("操作未完成。请检查状态后重试。","Operation incomplete. Check the current state before retrying."));
                string hint=ex is UnauthorizedAccessException ? T("没有访问权限，未继续操作。","Permission denied. Operation stopped.") :
                    ex is System.ComponentModel.Win32Exception && ((System.ComponentModel.Win32Exception)ex).NativeErrorCode==1223 ?
                    T("已取消系统授权，未继续清理。","Permission request cancelled. No cleanup performed.") :
                    T("操作未完成，请先检查软件和文件状态。","Operation incomplete. Check the app and files.");
                MessageBox.Show(this,hint+"\n\n"+ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr Cue(IntPtr target,int message,IntPtr showWhenFocused,string text);
        static void FitColumns(object sender,EventArgs args)
        {
            var list=(ListView)sender;
            if(list.Disposing || list.IsDisposed || list.Columns.Count!=3)return;
            int width=Math.Max(300,list.ClientSize.Width-24);
            list.Columns[0].Width=width*45/100;
            list.Columns[1].Width=width*33/100;
            list.Columns[2].Width=width*22/100;
        }
        internal void LayoutPage(int n,bool live=false)
        {
            page=n;sort=-1;descending=false;
            // 先解绑旧列表，避免销毁列时触发布局事件。
            if(rows!=null && !rows.IsDisposed)rows.Resize-=FitColumns;
            DisposeAll(body);if(spaces!=null){spaces.Dispose();spaces=null;}
            foreach(Button b in nav.Controls.OfType<Button>().Where(x=>x.Tag!=null))
            {
                b.BackColor=(int)b.Tag==page ? Pale : Style.Side;
                b.ForeColor=(int)b.Tag==page ? Accent : Style.Muted;
                if((int)b.Tag==page) heading=LabelOf(b.Text,19,FontStyle.Bold);
            }
            if(n!=0)AddTop(body,heading,54);else heading.Dispose();
            status=LabelOf("",9);status.Dock=DockStyle.Bottom;status.Height=28;status.ForeColor=Style.Muted;body.Controls.Add(status);
            if(n==3){HelpPage();return;}
            if(n==4)
            {
                HistoryPage(live);return;
            }
            if(n==0){AddMenuSwitch();return;}
            AddTop(body,LabelOf(n==2 ? T("手动备份位置（只影响新备份，原文件不会删除）","Location for new manual backups. Originals stay in place."):
                T("电脑软件和商店应用都在这里。默认优先显示桌面上的软件，运行库排在最后。","Includes Store apps. Desktop shortcuts appear first, runtime libraries last."),9),40);
            if(n==2)
            {
                var locations=new Panel();AddTop(body,locations,45);
                var reset=Btn(T("恢复默认","Reset"),delegate{Locations.Select(null);Open(2);});
                reset.Dock=DockStyle.Right;reset.Width=105;reset.BackColor=Pale;reset.ForeColor=Accent;locations.Controls.Add(reset);
                var change=Btn(T("更改位置…","Change…"),delegate{
                    using(var pick=new FolderBrowserDialog{Description=T("选择保存位置。将创建 LiteRemove Backups 文件夹，已有备份不会移动。","Select a location for LiteRemove Backups. Existing backups stay in place.")})
                    {
                        if(pick.ShowDialog(this)!=DialogResult.OK)return;
                        Locations.Select(pick.SelectedPath);Open(2);
                    }
                });
                change.Dock=DockStyle.Right;change.Width=128;change.BackColor=Color.White;change.ForeColor=Accent;
                locations.Controls.Add(change);change.BringToFront();
                string selectedPath;
                try{selectedPath=Locations.Active;}
                catch(Exception){selectedPath=T("无法读取备份位置","Cannot read backup location");}
                var current=new TextBox{Text=selectedPath,ReadOnly=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Style.Muted,AccessibleName=T("手动备份位置","Manual backup location"),Dock=DockStyle.Fill};
                var wrap=new Panel{Dock=DockStyle.Fill,Padding=new Padding(0,12,0,0)};
                wrap.Controls.Add(current);current.Select(current.TextLength,0);current.ScrollToCaret();locations.Controls.Add(wrap);wrap.BringToFront();
                var tools=new Panel();AddTop(body,tools,52);
                var file=Btn(T("备份文件…","Back up file…"),()=>Backup(false));
                var folder=Btn(T("备份文件夹…","Back up folder…"),()=>Backup(true));
                folder.Left=file.Width+10;tools.Controls.Add(file);tools.Controls.Add(folder);
            }
            var bar=new Panel();AddTop(body,bar,54);
            refresh=Btn(T("刷新","Refresh"),delegate{Open(page);});
            refresh.Dock=DockStyle.Right;refresh.Width=110;refresh.BackColor=Style.Side;refresh.ForeColor=Accent;((SoftButton)refresh).Symbol="\uE72C";
            bar.Controls.Add(refresh);bar.Padding=new Padding(0,0,0,10);
            bar.Paint+=delegate(object sender,PaintEventArgs e){
                var r=new Rectangle(0,0,bar.Width-refresh.Width-12,bar.Height-11);
                Style.Box(e.Graphics,r,search.Focused?Accent:Style.Line,10);
                Style.Box(e.Graphics,Rectangle.Inflate(r,-1,-1),Color.White,9);
                Style.Glyph(e.Graphics,"\uE721",new Rectangle(5,0,36,r.Height),Style.Muted);
            };
            search=new TextBox{BorderStyle=BorderStyle.None,Font=new Font(Font.FontFamily,11),AccessibleName=T("搜索","Search")};
            search.TextChanged+=delegate{if(!busy && rows!=null && !rows.IsDisposed)Filter();};
            bar.Controls.Add(search);
            Action positionSearch=delegate{search.SetBounds(44,(bar.Height-10-search.PreferredHeight)/2,Math.Max(40,bar.Width-refresh.Width-76),search.PreferredHeight);};
            bar.Resize+=delegate{positionSearch();};positionSearch();
            search.GotFocus+=delegate{bar.Invalidate();};search.LostFocus+=delegate{bar.Invalidate();};
            Action setCue=()=>Cue(search.Handle,0x1501,new IntPtr(1),n==2?T("搜索备份","Search backups"):T("搜索软件名称或发布者","Search apps or publishers"));
            search.HandleCreated+=delegate{setCue();};
            if(search.IsHandleCreated)setCue();
            var footer=new Panel{Dock=DockStyle.Bottom,Height=62,Padding=new Padding(0,10,0,6)};
            body.Controls.Add(footer);footer.BringToFront();
            action=Btn(n==2?T("恢复所选项…","Restore selected…"):T("下一步","Next"),Review);
            action.Dock=DockStyle.Right;action.Enabled=false;footer.Controls.Add(action);
            if(n==2)
            {
                var discard=Btn(T("删除备份…","Delete backup…"),delegate{
                    if(rows.SelectedItems.Count==0){State(T("请先选择一份要删除的备份。","Select a backup first."));return;}
                    var item=(Item)rows.SelectedItems[0].Tag;
                    if(!Ask(item.Path+"\n"+T("永久删除这一份备份？删除后不能再用它恢复。","Permanently delete this backup? You cannot restore it afterwards."),Text))return;
                    Vault.Discard(item);Open(2);
                });
                discard.Dock=DockStyle.Right;discard.BackColor=Color.White;discard.ForeColor=Color.Maroon;
                footer.Controls.Add(discard);discard.BringToFront();
            }
            detail=LabelOf("");detail.ForeColor=Style.Muted;detail.Dock=DockStyle.Fill;footer.Controls.Add(detail);detail.BringToFront();
            rows=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.None,Dock=DockStyle.Fill,ShowItemToolTips=true,HeaderStyle=ColumnHeaderStyle.Clickable};
            spaces=new ImageList{ImageSize=new Size(1,46)};
            rows.SmallImageList=spaces;Style.Table(rows);
            rows.Columns.Add(T("名称","Name"));rows.Columns.Add(n==2?T("备份时间","Saved"):T("发布者","Publisher"));rows.Columns.Add(n==2?T("大小","Size"):T("版本","Version"));
            rows.ColumnClick+=delegate(object sender,ColumnClickEventArgs e){
                descending=sort==e.Column && !descending;sort=e.Column;Filter();
            };
            rows.Resize+=FitColumns;
            rows.SelectedIndexChanged+=delegate{
                if(rows.Disposing || rows.IsDisposed || !rows.IsHandleCreated)return;
                action.Enabled=rows.SelectedItems.Count==1;
                if(!action.Enabled){detail.Text="";return;}
                object obj=rows.SelectedItems[0].Tag;
                detail.Text=obj is App ? T("已选择  ","Selected   ")+((App)obj).Name : ((Item)obj).Path;
            };
            rows.DoubleClick+=delegate{Review();};
            body.Controls.Add(rows);rows.BringToFront();
        }
        List<Item> saved=new List<Item>();
        int bad;
        void Open(int n)
        {
            if(busy)return;
            LayoutPage(n,true);
            if(n==0 || n==3 || n==4)return;
            if(n==2)
            {
                Work(T("读取备份…","Reading backups…"),delegate{
                    bad=0;var data=new List<Item>();
                    foreach(var root in Locations.All())
                    {
                        try
                        {
                            if(!Directory.Exists(root)){if(root!=Vault.Root)bad++;continue;}
                            if(!Locations.Known(root)){bad++;continue;}
                            Vault.Guard(root);
                            foreach(var dir in Directory.GetDirectories(root))
                            {
                                if(Path.GetFileName(dir).StartsWith("stage-"))continue;
                                try{data.Add(Vault.Load(dir));}catch{bad++;}
                            }
                        }
                        catch(Exception){bad++;}
                    }
                    return data.OrderByDescending(x=>Path.GetFileName(Path.GetDirectoryName(x.Backup))).ToList();
                },list=>{saved=list;Filter();});
                return;
            }
            bool partial=false;
            Work(T("正在读取应用列表…","Reading installed apps…"),()=>Catalog.Load(out partial),list=>{
                apps=list;Filter();
                if(partial)State(T("未能读取商店应用，已显示其他软件。请稍后刷新。","Store apps unavailable. Other apps are listed. Refresh to retry."));
            });
        }
        internal void Filter()
        {
            rows.BeginUpdate();rows.Items.Clear();action.Enabled=false;detail.Text="";
            string q=search.Text.Trim();
            if(page==2)
            {
                foreach(var i in saved.Where(x=>(x.Name+" "+x.Path).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0))
                    rows.Items.Add(new ListViewItem(new[]{(i.Reg!=null?T("注册表 · ","Registry · "):i.Manual && !i.Automatic?T("手动 · ","Manual · "):T("清理 · ","Cleanup · "))+i.Name,File.GetCreationTime(i.Backup).ToString("yyyy-MM-dd HH:mm"),Vault.Size(i.Size)}){Tag=i,ToolTipText=i.Path});
            }
            else foreach(var a in apps.Where(x=>(x.Name+" "+x.Publisher).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0))
                rows.Items.Add(new ListViewItem(new[]{a.Name,a.Publisher,a.Version}){Tag=a,ToolTipText=a.Detail});
            rows.EndUpdate();
            if(sort>=0)
            {
                var sorted=rows.Items.Cast<ListViewItem>().OrderBy(r=>page==2 && sort==2 ? ((Item)r.Tag).Size.ToString("D20") : r.SubItems[sort].Text).ToArray();
                if(descending)Array.Reverse(sorted);
                rows.BeginUpdate();rows.Items.Clear();rows.Items.AddRange(sorted);rows.EndUpdate();
            }

            if(rows.Items.Count==0 && (page!=2 || bad==0))
            {
                State(q.Length>0?T("没找到匹配项，试试缩短关键词或清空搜索框。","No matches. Try a shorter name or clear the search."):
                    page==2?T("还没有备份。点击上方按钮选择文件或文件夹。","Choose a file or folder above to create your first backup."):
                    T("没有找到可卸载的应用，请重新刷新。","No apps found. Try refreshing."));
                return;
            }
            State(rows.Items.Count+T(" 项"," items")+(page==2?"   /   "+Vault.Size(saved.Sum(x=>x.Size))+T(" 全部备份"," total backups"):"")+(page==2 && bad>0?T("，不可读备份或离线位置：","   Unreadable or offline: ")+bad:""));
        }
        bool Ask(string text,string title)
        {
            return MessageBox.Show(this,text,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }
        void AddMenuSwitch()
        {
            var banner=new MenuBanner();
            banner.Dock=DockStyle.Fill;body.Controls.Add(banner);banner.BringToFront();
            var toggle=banner.Toggle;
            var fast=banner.Fast;
            fast.Checked=ShortcutFlow.PreferQuiet;
            fast.Click+=delegate{
                try{ShortcutFlow.PreferQuiet=!fast.Checked;fast.Checked=ShortcutFlow.PreferQuiet;}
                catch{MessageBox.Show(this,T("设置未保存，请重试。","Setting not saved. Please retry."),Text);}
            };
            var clean=banner.Clean;
            clean.Checked=AutoClean.Enabled;
            clean.Click+=delegate{
                try{AutoClean.Enabled=!clean.Checked;clean.Checked=AutoClean.Enabled;}
                catch{MessageBox.Show(this,T("设置未保存，请重试。","Setting not saved. Please retry."),Text);}
            };
            if(secondary)
            {
                banner.Secondary=true;fast.Visible=false;clean.Visible=false;toggle.Visible=false;banner.Invalidate();
                State(T("这是副本。请打开已安装的 LiteRemove 管理右键菜单。","Secondary copy. Manage the menu from the installed app."));
                return;
            }
            try{toggle.Checked=Integration.Owner()==Integration.Command;}
            catch(Exception){toggle.Enabled=false;State(T("无法读取右键菜单状态。","Cannot read shortcut menu status."));}
            toggle.Click+=delegate{
                try
                {
                    bool enable=!toggle.Checked;
                    if(enable && Integration.Owner()!=null && !Ask(T("右键菜单已有同名选项。让它打开当前程序吗？","Use this app for the existing shortcut menu item?"),Text))return;
                    Integration.Change(enable);
                    toggle.Checked=Integration.Owner()==Integration.Command;
                    State(toggle.Checked?T("已开启。重启电脑后仍可使用，请保留程序文件。","Enabled. Keep this app in place after restarting Windows."):T("右键卸载已关闭，仍可从左侧软件列表卸载。","Shortcut menu off. You can still use the list below."));
                }
                catch(Exception){MessageBox.Show(this,T("未能更新右键菜单，请刷新后重试。","Could not update the menu. Refresh and try again."),Text);}
            };
        }
        void HelpPage()
        {
            AddTop(body,LabelOf(T("桌面右键菜单","Desktop shortcut menu"),13,FontStyle.Bold),49);
            AddTop(body,LabelOf(T("首页开关同时控制快捷方式和 .exe。右击程序文件，选择「用 LiteRemove 卸载」。","The Home switch covers shortcuts and .exe files. Right-click an .exe and choose Uninstall with LiteRemove.")),55);
            AddTop(body,LabelOf(T("Windows 11 上找不到「卸载并清理」时，先点「显示更多选项」。","On Windows 11, choose Show more options to find the uninstall command.")),45);
            AddTop(body,LabelOf(T("恢复已清理的项目","Restore removed items"),13,FontStyle.Bold),48);
            AddTop(body,LabelOf(T("首页可关闭自动清理。在「备份与恢复」可找回文件和注册表项。备份不会自动删除。","Turn off cleanup on Home. Restore files or registry entries from Backups. Backups do not expire.")),53);
            var recover=Btn(T("前往备份与恢复","Open Backups"),()=>Open(2));
            recover.BackColor=Pale;recover.ForeColor=Accent;recover.Width=230;
            var box=new Panel();AddTop(body,box,43);box.Controls.Add(recover);
            if(secondary)return;
            var remove=Btn(T("卸载 LiteRemove…","Uninstall LiteRemove…"),()=>SelfRemoval.Ask(this));
            remove.Width=230;remove.BackColor=Color.White;remove.ForeColor=Color.Maroon;
            var section=new Panel();AddTop(body,section,46);section.Controls.Add(remove);
        }
        void Backup(bool folder)
        {
            string path;
            if(folder)
            {
                using(var d=new FolderBrowserDialog{Description=T("选择要备份的文件夹","Choose a folder to back up")})
                {if(d.ShowDialog(this)!=DialogResult.OK)return;path=d.SelectedPath;}
            }
            else
            {
                using(var d=new OpenFileDialog{Title=T("选择要备份的文件","Choose a file to back up"),DereferenceLinks=false})
                {if(d.ShowDialog(this)!=DialogResult.OK)return;path=d.FileName;}
            }
            if(!Ask(path+"\n\n"+T("复制到下方位置？请先保存并关闭正在编辑的文件。原件保留。","Copy to this folder? Save and close files first. Originals stay in place.")+"\n"+Locations.Active,Text))return;
            Work(T("正在复制并校验，请稍候…","Copying and verifying…"),()=>ManualBackup.Save(path),item=>{
                saved.Insert(0,item);search.Clear();Filter();
                State(T("备份完成，原文件已保留。","Backup verified. Originals kept."));
            });
        }
        void Review()
        {
            if(busy || rows.SelectedItems.Count!=1)return;
            if(page!=2){Confirm((App)rows.SelectedItems[0].Tag);return;}
            var item=(Item)rows.SelectedItems[0].Tag;
            if(item.Reg!=null)
            {
                string question=item.Reg.Name==""?T("恢复程序路径登记？","Restore this application path?"):
                    T("恢复开机启动项？登录时 Windows 将尝试运行下方程序。","Restore this startup entry? Windows will try to run this program at sign-in.");
                if(Ask(question+"\n\n"+item.Path+"\n"+item.Reg.Value,Text))
                    Work(T("正在恢复…","Restoring…"),()=>{StaleValue.Restore(Microsoft.Win32.Registry.CurrentUser,item);return true;},
                        ok=>{Record(item.Name,T("已恢复注册表项","Registry entry restored"));State(T("已恢复登记，不会重新安装软件。","Entry restored. App not reinstalled."));});
                return;
            }
            if(item.Manual)
            {
                using(var d=new FolderBrowserDialog{Description=T("选择恢复位置，将在其中新建文件夹，不会覆盖已有文件。","Choose a destination. A new folder will be created.")})
                {
                    if(d.ShowDialog(this)!=DialogResult.OK)return;
                    string parent=d.SelectedPath;
                    Work(T("正在恢复…","Restoring…"),()=>ManualBackup.Restore(item,parent),dir=>{
                        State(T("恢复完成。","Restored."));
                        if(Ask(T("已恢复到下方位置，打开文件夹吗？\n","Open restored folder?\n")+dir,Text))
                            Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});
                    });
                }
                return;
            }
            if(File.Exists(item.Path)){MessageBox.Show(this,T("原位置已有文件，未覆盖。","An existing file blocks recovery. Nothing was replaced."));return;}
            if(Ask(item.Name+"\n"+item.Path+"\n\n"+T("校验并恢复这个文件？","Verify and restore this file?"),Text))
                Work(T("正在校验备份…","Verifying backup…"),()=>{Vault.Restore(item);return true;},ok=>{Record(item.Name,T("已恢复文件","File restored"));State(T("已恢复并校验文件。","File restored and verified."));});
        }
        void Record(string name,string result)
        {
            if(!Journal.Write(name,result))MessageBox.Show(this,T("无法写入本地操作历史。","Could not save local history."),Text);
        }
        internal static bool ReviewPlan(App app,ProcessStartInfo plan,bool preview=false)
        {
            using(var d=new Form{Icon=AppIcon,Text=T("确认卸载","Review uninstall"),StartPosition=FormStartPosition.CenterParent,Font=SystemFonts.MessageBoxFont,BackColor=Color.White,ForeColor=Ink,Padding=new Padding(24),ClientSize=new Size(630,410),MinimumSize=new Size(555,440)})
            {
                AddTop(d,LabelOf(T("确定卸载这个应用？","Uninstall this app?"),17,FontStyle.Bold),44);
                AddTop(d,LabelOf(app.Name,14,FontStyle.Bold),40);
                AddTop(d,LabelOf(app.Publisher+"   "+app.Version),30);
                var note=LabelOf(T("请先保存工作，卸载时会尝试关闭软件。原卸载程序可能删除个人数据，本工具无法恢复这些数据。","Save your work. We may close the app. The uninstaller may remove personal data that this tool cannot restore."));
                note.BackColor=Color.FromArgb(255,244,223);note.Padding=new Padding(12,0,12,0);
                AddTop(d,note,70);
                AddTop(d,LabelOf(app.Store?T("仅卸载当前用户的微软商店应用。","Remove this Store app for this user only."):AutoClean.Enabled?T("卸载成功后将自动备份并清理已核实的残留，可在首页关闭。","Verified leftovers will be backed up and removed. Turn this off on Home."):T("自动清理已关闭。","Automatic cleanup is off.")),51);
                var bar=new Panel{Dock=DockStyle.Bottom,Height=58,Padding=new Padding(0,15,0,0)};d.Controls.Add(bar);
                var cancel=Btn(T("取消","Cancel"),()=>d.DialogResult=DialogResult.Cancel);
                cancel.BackColor=Pale;cancel.ForeColor=Accent;cancel.Dock=DockStyle.Left;bar.Controls.Add(cancel);d.CancelButton=cancel;d.ActiveControl=cancel;
                var yes=Btn(T("确认卸载","Uninstall"),()=>d.DialogResult=DialogResult.OK);
                yes.BackColor=Color.FromArgb(166,51,40);yes.Dock=DockStyle.Right;bar.Controls.Add(yes);
                string info=app.Detail+(plan==null?"":Environment.NewLine+plan.FileName+" "+plan.Arguments);
                var more=Btn(T("查看技术详情","Technical details"),()=>MessageBox.Show(d,info,d.Text));
                more.BackColor=Pale;more.ForeColor=Accent;
                var tools=new Panel{Dock=DockStyle.Fill};tools.Controls.Add(more);d.Controls.Add(tools);tools.BringToFront();
                var quiet=app.Store || app.Entry==null ? null : ShortcutFlow.Quiet(plan,app.Entry.KeyName,app.Entry.QuietUninstallString);
                app.Assist=false;
                bool automatic=!app.Store && plan!=null && ShortcutFlow.PreferQuiet;
                bool prefer=quiet!=null && automatic;
                if(quiet!=null)
                {
                    var fast=Btn(prefer?T("普通卸载","Standard"):T("静默卸载","Quiet uninstall"),()=>d.DialogResult=DialogResult.Yes);
                    fast.Dock=DockStyle.Fill;bar.Controls.Add(fast);fast.BringToFront();
                    yes.Text=prefer?T("确认卸载","Uninstall"):T("普通卸载","Standard");
                    note.Text=prefer?T("请先保存工作。确认后将尝试关闭软件并静默卸载，可能跳过保留数据的提示。需要选择时请用普通卸载。","Save your work. Uninstall tries to close the app and may skip data prompts. Choose Standard to review options."):T("静默卸载会跳过厂商提示，可能删除个人数据。需要保留数据时请选普通卸载。","Quiet mode may skip prompts and erase personal data. Choose Standard to review vendor options.");
                    info+=Environment.NewLine+quiet.FileName+" "+quiet.Arguments;
                }
                else if(automatic)
                {
                    var manual=Btn(T("手动操作","Manual"),()=>d.DialogResult=DialogResult.No);
                    manual.Dock=DockStyle.Fill;bar.Controls.Add(manual);manual.BringToFront();
                    note.Text=T("请先保存工作。确认后将尝试关闭软件并自动操作已识别的卸载步骤。遇到未知选项请手动处理。","Save your work. We may close the app and handle recognized steps. Review other prompts yourself.");
                }
                if(preview)return false;
                d.StartPosition=FormStartPosition.CenterScreen;
                var result=d.ShowDialog();
                if(automatic && quiet==null && result==DialogResult.No)return true;
                app.Assist=automatic && quiet==null && result==DialogResult.OK;
                return Choose(plan,quiet,prefer,result);
            }
        }
        internal static bool Choose(ProcessStartInfo plan,ProcessStartInfo quiet,bool prefer,DialogResult result)
        {
            if(result!=DialogResult.OK && (result!=DialogResult.Yes || quiet==null))return false;
            if(quiet!=null && (result==DialogResult.OK)==prefer)plan.Arguments=quiet.Arguments;
            return true;
        }
        void Confirm(App app)
        {
            if(SteamGames.Game(app)){SteamGames.Open(app);State(T("请在 Steam 游戏库确认状态。","Check your Steam library."));return;}
            if(!app.Store && app.Entry.UninstallString==SelfRemoval.Command(Application.ExecutablePath)){SelfRemoval.Ask(this);return;}
            var plan=app.Store?null:Engine.Command(app.Entry.UninstallString);
            if(!app.Store && plan==null)
            {
                var target=(app.Entry.DisplayIcon??"").Split(',')[0].Trim('"');
                if(Engine.Local(target) && File.Exists(target) && Portable.Broken(app,target))
                {
                    Portable.Show(null,target,app);return;
                }
                if(Ask(T("找不到可核实的卸载命令。不会强制删除。打开 Windows 应用设置？","No supported uninstaller found. Open Windows Apps settings instead?"),app.Name))
                    Process.Start("ms-settings:appsfeatures");
                return;
            }
            if(!ReviewPlan(app,plan))return;
            Work(T("正在卸载并核实，最多等待 5 分钟。请完成软件自己的提示。","Checking removal for up to 5 minutes. Follow any vendor prompts."),()=>Removal.Run(app,plan),result=>{
                if(result.Code==0){apps.Remove(app);Filter();}
                State(result.Status+" · "+result.Cleanup+(result.Saved?"":T("（未能保存历史）"," (history not saved)")));
            });
        }
        Task<List<string[]>> startupCheck;
        void HistoryPage(bool live)
        {
            var bar=new FlowLayoutPanel{WrapContents=false};
            AddTop(body,bar,48);
            var log=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,MultiSelect=false,
                HideSelection=false,BorderStyle=BorderStyle.None,ShowItemToolTips=true};
            log.Columns.Add(T("时间","Time"),170);log.Columns.Add(T("软件","App"),166);
            log.Columns.Add(T("状态","Status"),180);log.Columns.Add(T("清理结果","Cleanup"),220);
            body.Controls.Add(log);log.BringToFront();
            log.Resize+=delegate{if(!log.Disposing && log.Columns.Count==4)log.Columns[3].Width=Math.Max(170,log.ClientSize.Width-540);};
            Action show=delegate{
                if(log.SelectedItems.Count==0){State(T("请先选择一条记录。","Select an entry first."));return;}
                MessageBox.Show(this,log.SelectedItems[0].ToolTipText,T("操作详情","Details"));
            };
            Action<List<string[]>> render=data=>{
                if(log.IsDisposed || data==null)return;
                log.BeginUpdate();log.Items.Clear();
                foreach(var row in data)
                    log.Items.Add(new ListViewItem(row.Take(4).ToArray()){ToolTipText=row[1]+" · "+row[0]+"\n"+row[2]+"\n"+row[3]+
                        (row[4]==row[2]?"":"\n\n"+T("当时的记录","Original record")+"\n"+row[4])});
                log.EndUpdate();
                State(data.Count==0?T("还没有记录。","No history yet."):T("旧记录仅按名称核对。重新检测不会删除文件。","Legacy entries use names only. Rechecking never deletes files."));
            };
            Action update=()=>Work(T("正在核对安装列表…","Checking installed apps…"),Journal.Review,render);
            bar.Controls.Add(Btn(T("重新检测","Recheck"),update));
            bar.Controls.Add(Btn(T("查看详情","Details"),show));
            log.DoubleClick+=delegate{show();};
            if(!live)return;
            if(startupCheck!=null && startupCheck.Status==TaskStatus.RanToCompletion)render(startupCheck.Result);
            startupCheck=null;
            update();
            var timer=new System.Windows.Forms.Timer{Interval=2500};
            DateTime last=File.GetLastWriteTimeUtc(Journal.FileName);
            timer.Tick+=delegate{
                if(busy || log.IsDisposed)return;
                try{
                    var stamp=File.GetLastWriteTimeUtc(Journal.FileName);
                    if(stamp!=last){last=stamp;update();}
                }catch(IOException){}catch(UnauthorizedAccessException){}
            };
            log.Disposed+=delegate{timer.Dispose();};timer.Start();
        }
        internal static List<Item> CleanSelected(Item[] selected,Action<string> report=null)
        {
            var done=new List<Item>();
            foreach(var i in selected)
            {
                try{Vault.Save(i);done.Add(i);}
                catch(Exception ex){if(report!=null)report(i.Path+"\n"+ex.Message);break;} // 任意失败即停止，不扩大已授权范围
            }
            return done;
        }
    }
}
