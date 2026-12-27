using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
namespace RightClickUninstall
{
    // 独立对话框，不创建主窗体，也不默认选中任何卸载项。
    internal sealed class LinkPicker : Form
    {
        static string T(string zh,string en){return Program.T(zh,en);}
        internal readonly ListView Rows=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable,ShowItemToolTips=true};
        internal readonly TextBox Search=new TextBox{Dock=DockStyle.Fill};
        internal readonly Button Next=new Button{Width=110,Height=34,Enabled=false,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(57,74,206),ForeColor=Color.White};
        internal App Choice;
        internal LinkPicker(List<App> apps,List<App> related,string label)
        {
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="LiteRemove";StartPosition=FormStartPosition.CenterScreen;BackColor=Color.White;
            Font=SystemFonts.MessageBoxFont;AutoScaleMode=AutoScaleMode.Font;
            ClientSize=new Size(510,320);Padding=new Padding(16);FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5};
            foreach(int size in new[]{34,34,0,34,40})grid.RowStyles.Add(size==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,size));
            Controls.Add(grid);
            grid.Controls.Add(new Label{Dock=DockStyle.Fill,Text=T("要卸载哪个软件？请核对名称和发布者","Which app? Check the name and publisher."),TextAlign=ContentAlignment.MiddleLeft});
            Search.AccessibleName=T("搜索软件名称或发布者","Search by app or publisher");
            grid.Controls.Add(Search);
            Rows.Columns.Add(T("软件","App"),201);Rows.Columns.Add(T("发布者","Publisher"),154);Rows.Columns.Add(T("版本","Version"),90);
            grid.Controls.Add(Rows);
            var hint=new Label{Dock=DockStyle.Fill,AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
            grid.Controls.Add(hint);
            var footer=new FlowLayoutPanel{FlowDirection=FlowDirection.RightToLeft,Dock=DockStyle.Fill,Margin=Padding.Empty};
            var cancel=new Button{Text=T("取消","Cancel"),DialogResult=DialogResult.Cancel,Height=34,Width=92};
            Next.Text=T("下一步","Next");CancelButton=cancel;
            footer.Controls.Add(Next);footer.Controls.Add(cancel);
            if(related.Count==0)
                footer.Controls.Add(new Button{Text=T("检查绿色软件","Check portable app"),DialogResult=DialogResult.Retry,Width=186,Height=34});
            grid.Controls.Add(footer);
            Rows.SelectedIndexChanged+=delegate{
                Choice=Rows.SelectedItems.Count==1?(App)Rows.SelectedItems[0].Tag:null;
                Next.Enabled=Choice!=null;
                if(Choice!=null)hint.Text=Rows.SelectedItems[0].ToolTipText;
            };
            Next.Click+=delegate{if(Choice!=null)DialogResult=DialogResult.OK;};
            Search.Text=related.Count>0?"":label;
            Action refresh=delegate{
                var q=Search.Text.Trim();
                bool limited=q.Length==0 && related.Count>0;
                Rows.BeginUpdate();Rows.Items.Clear();Choice=null;Next.Enabled=false;
                foreach(var a in limited?related:apps)
                {
                    if(a.Store || (!limited && (a.Name+" "+a.Publisher).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0))continue;
                    var row=new ListViewItem(new[]{a.Name,a.Publisher??"",a.Version??""}){Tag=a,ToolTipText=a.Folder.Length>0?a.Folder:(a.Entry.DisplayIcon??a.Name)};
                    Rows.Items.Add(row);
                }
                Rows.EndUpdate();
                hint.Text=Rows.Items.Count==0?T("未找到。试试缩短关键词，或检查绿色软件。","No results. Shorten or clear the search."):
                    limited?T("只显示相关软件。找不到？在上方输入软件名。","Related apps only. Type above to search all desktop apps."):
                    T("请选择软件，下一步再确认。","Select an app to review before uninstalling.");
            };
            Search.TextChanged+=delegate{refresh();};refresh();
        }
    }
}
