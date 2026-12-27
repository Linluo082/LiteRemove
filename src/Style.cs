using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RightClickUninstall
{
    // 共用色板和圆角绘制，保留标准按钮的键盘与辅助功能
    static class Style
    {
        internal static readonly Color Ink=Color.FromArgb(26,34,57), Blue=Color.FromArgb(57,77,202),
            Muted=Color.FromArgb(83,96,122), Tint=Color.FromArgb(232,237,255),
            Side=Color.FromArgb(245,247,252), Line=Color.FromArgb(222,228,240);
        internal const TextFormatFlags Flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        internal static void Box(Graphics g,Rectangle r,Color fill,int radius)
        {
            if(r.Width<2 || r.Height<2)return;
            int d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new GraphicsPath())
            using(var b=new SolidBrush(fill))
            {
                p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
                p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
                p.CloseFigure();g.FillPath(b,p);
            }
        }
        internal static void Glyph(Graphics g,string glyph,Rectangle r,Color color)
        {
            using(var font=new Font("Segoe MDL2 Assets",12))
                TextRenderer.DrawText(g,glyph,font,r,color,Flags|TextFormatFlags.HorizontalCenter);
        }
        static readonly Color[] tones={Blue,Color.Teal,Color.FromArgb(141,67,167),Color.FromArgb(172,81,29)};
        internal static void Table(ListView table)
        {
            table.OwnerDraw=true;
            table.DrawColumnHeader+=delegate(object sender,DrawListViewColumnHeaderEventArgs e){
                using(var b=new SolidBrush(Side))e.Graphics.FillRectangle(b,e.Bounds);
                var r=e.Bounds;r.Inflate(-9,0);
                TextRenderer.DrawText(e.Graphics,e.Header.Text,table.Font,r,Muted,Flags);
            };
            table.DrawSubItem+=delegate(object sender,DrawListViewSubItemEventArgs e){
                var r=e.Bounds;
                if(e.ColumnIndex==0)r.Width=table.Columns[0].Width;
                using(var b=new SolidBrush(e.Item.Selected?Tint:Color.White))e.Graphics.FillRectangle(b,r);
                using(var pen=new Pen(Side))e.Graphics.DrawLine(pen,r.Left,r.Bottom-1,r.Right,r.Bottom-1);
                r.Inflate(-9,0);
                if(e.ColumnIndex==0 && e.Item.Text.Length>0)
                {
                    // 使用名称首字生成本地图标，不运行软件或加载第三方资源
                    int d=Math.Min(28,r.Height-4);
                    var badge=new Rectangle(r.X,r.Y+(r.Height-d)/2,d,d);
                    int key=e.Item.Text[0]%4;

                    var c=tones[key];
                    Box(e.Graphics,badge,Color.FromArgb(26,c),8);
                    TextRenderer.DrawText(e.Graphics,System.Globalization.StringInfo.GetNextTextElement(e.Item.Text).ToUpperInvariant(),table.Font,badge,c,Flags|TextFormatFlags.HorizontalCenter);
                    r.X+=d+10;r.Width-=d+10;
                }
                if(r.Width>0)TextRenderer.DrawText(e.Graphics,e.SubItem.Text,table.Font,r,e.ColumnIndex==0?Ink:Muted,Flags);
            };
        }
    }
    sealed class SoftButton:Button
    {
        internal string Symbol;
        bool hover;
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.Clear(Parent==null?Color.White:Parent.BackColor);
            var r=ClientRectangle;r.Inflate(0,-2);
            Color bg=Enabled?BackColor:Style.Side,fg=Enabled?ForeColor:Style.Muted;
            if(Enabled && hover)bg=ControlPaint.Dark(bg,0.05f);
            Style.Box(g,r,bg,9);
            if(Symbol!=null)
            {
                Style.Glyph(g,Symbol,new Rectangle(6,0,34,Height),fg);
                r.X+=45;r.Width-=48;
            }
            TextRenderer.DrawText(g,Text,Font,r,fg,Style.Flags|(Symbol==null?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-5));
        }
    }
    sealed class MenuSwitch:CheckBox
    {
        public MenuSwitch()
        {
            AutoCheck=false;Cursor=Cursors.Hand;Size=new Size(144,78);
            AccessibleName=Program.T("右键卸载","Right-click uninstall");
            DoubleBuffered=true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;g.Clear(BackColor);
            int d=Height-12;
            Style.Box(g,new Rectangle(0,0,Width,Height),Checked?Style.Blue:Style.Muted,Height/2);
            g.FillEllipse(Brushes.White,Checked?Width-6-d:6,6,d,d);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3));
        }
    }
    sealed class MenuBanner:Panel
    {
        internal bool Secondary;
        internal readonly MenuSwitch Toggle=new MenuSwitch();
        internal readonly MenuSwitch Fast=new MenuSwitch{AccessibleName=Program.T("优先静默卸载","Prefer quiet uninstall")};
        internal readonly MenuSwitch Clean=new MenuSwitch{AccessibleName=Program.T("卸载后自动清理","Automatic cleanup")};
        internal MenuBanner()
        {
            DoubleBuffered=true;BackColor=Color.White;Controls.Add(Toggle);
            Toggle.CheckedChanged+=delegate{Invalidate();};
            Controls.Add(Clean);Controls.Add(Fast);
            Toggle.Size=Clean.Size=Fast.Size=new Size(74,38);
            Clean.CheckedChanged+=delegate{Invalidate();};
            Fast.CheckedChanged+=delegate{Invalidate();};
            Resize+=delegate{
                int x=(Width-Toggle.Width)/2;
                Toggle.Location=new Point(x,Height/2-Step-17);
                Fast.Location=new Point(x,Height/2-17);
                Clean.Location=new Point(x,Height/2+Step-17);
                Invalidate();
            };
        }
        int Step{get{return Math.Min(170,Height/3);}}
        void Row(Graphics g,int y,string title,MenuSwitch toggle,string hint)
        {
            using(var font=new Font(Font.FontFamily,15,FontStyle.Bold))
                TextRenderer.DrawText(g,title,font,new Rectangle(0,y-56,Width,34),Style.Ink,Style.Flags|TextFormatFlags.HorizontalCenter);
            string state=toggle.Checked?Program.T("已开启","On"):Program.T("已关闭","Off");
            if(!toggle.Enabled)state=Program.T("状态未知","Unknown");
            TextRenderer.DrawText(g,state+" · "+hint,Font,new Rectangle(0,y+25,Width,36),Style.Muted,Style.Flags|TextFormatFlags.HorizontalCenter);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;int h=Height/2;
            if(Secondary)
            {
                TextRenderer.DrawText(g,Program.T("请打开已安装的 LiteRemove 管理设置。","Manage settings in your installed copy."),Font,ClientRectangle,Style.Ink,Style.Flags|TextFormatFlags.HorizontalCenter);
                return;
            }
            Row(g,h-Step,Program.T("右键卸载","Right-click uninstall"),Toggle,Program.T("支持快捷方式、EXE 和 Steam 游戏图标","Shortcuts, EXE files and Steam game links"));
            Row(g,h,Program.T("优先静默卸载","Prefer quiet uninstall"),Fast,Fast.Checked?
                Program.T("支持时减少弹窗，可能跳过保留数据的提示","Fewer prompts when supported. Data choices may be skipped."):
                Program.T("默认使用普通卸载","Standard uninstall by default"));
            Row(g,h+Step,Program.T("卸载后自动清理","Automatic cleanup"),Clean,Clean.Checked?
                Program.T("自动备份并清理已确认的残留","Back up and remove verified leftovers"):
                Program.T("仅卸载，不清理残留","Uninstall only"));
            foreach(int y in new[]{h-Step/2,h+Step/2})g.DrawLine(Pens.Gainsboro,Width/5,y,Width*4/5,y);
        }
    }
}
