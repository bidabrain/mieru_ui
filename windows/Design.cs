using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Mieru {
    static readonly Color teal=Color.FromArgb(0,121,111);
    static Color Hex(int c) {return Color.FromArgb(255,(c>>16)&255,(c>>8)&255,c&255);}
    static bool dark;
    static Color Paper {get{return Hex(dark?0x202d39:0xffffff);}}
    static Color Canvas {get{return Hex(dark?0x15202b:0xf5f8fc);}}
    static Color Ink {get{return Hex(dark?0xf1f7fb:0x13212f);}}
    static Color Muted {get{return Hex(dark?0xabc0cf:0x53687e);}}
    static Color Line {get{return Hex(dark?0x354759:0xdbe4ee);}}
    static Color Tint {get{return Hex(dark?0x174a4a:0xdef6f2);}}
    static Color Accent {get{return dark?Hex(0x66e0ca):teal;}}
    static readonly Font glyph=new Font("Segoe MDL2 Assets",13);
    static readonly Font strong=new Font("Microsoft YaHei UI",11,FontStyle.Bold);
    static readonly Font number=new Font("Segoe UI",15,FontStyle.Bold);
    static readonly Font small=new Font("Segoe UI",9,FontStyle.Bold);
    static readonly Font heading=new Font("Microsoft YaHei UI",18,FontStyle.Bold);
    static readonly Image mountain=LoadArt("mountains.png"), mark=LoadArt("mark.png");
    static Image LoadArt(string name) {
        using(var stream=typeof(Mieru).Assembly.GetManifestResourceStream(name))
        using(var bitmap=Image.FromStream(stream))return new Bitmap(bitmap);
    }
    static void Txt(Graphics g,string s,Font font,Color color,int x,int y,int width,int height,bool center=false) {
        TextRenderer.DrawText(g,s,font,new Rectangle(x,y,width,height),color,TextFormatFlags.VerticalCenter|
            TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|
            (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
    }
    static GraphicsPath Shape(int x,int y,int w,int h,int r) {
        var p=new GraphicsPath(); int d=2*r;
        p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    static void Box(Graphics g,int x,int y,int w,int h,int r,Color fill,Color edge) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Shape(x,y,w,h,r))
        using(var b=new SolidBrush(fill))
        using(var pen=new Pen(edge)) {g.FillPath(b,p); if(edge.A!=0)g.DrawPath(pen,p);}
    }
    sealed class Switch:CheckBox {
        public Switch(){Cursor=Cursors.Hand;DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            // ButtonBase can reuse a dirty buffer on hover, focus and page switches.
            g.Clear(BackColor);
            Box(g,0,5,37,20,10,!Enabled?Line:Checked?teal:Muted,Color.Transparent);
            g.FillEllipse(Brushes.White,Checked?20:3,8,14,14);
            Txt(g,Text,Font,Enabled?Ink:Muted,46,0,Width-46,Height);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    sealed class Selector:ComboBox {
        public Selector(){
            FlatStyle=FlatStyle.Flat;
            DrawMode=DrawMode.OwnerDrawFixed;
            ItemHeight=24;
        }
        protected override void OnDrawItem(DrawItemEventArgs e){
            if(e.Index<0)return;
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(selected?Tint:Paper))e.Graphics.FillRectangle(b,e.Bounds);
            Txt(e.Graphics,Items[e.Index].ToString(),Font,Enabled?Ink:Muted,e.Bounds.X+4,e.Bounds.Y,e.Bounds.Width-6,e.Bounds.Height);
        }
    }
    sealed class Sheet:Panel {
        public bool Card;
        public Sheet(){DoubleBuffered=true;ResizeRedraw=true;}
        protected override void OnPaint(PaintEventArgs e) {
            if(Card)Box(e.Graphics,0,0,Width-1,Height-1,13,Paper,Line);
            if(Card)foreach(Control child in Controls) {
                if(child is TextBox || child is NumericUpDown || child is ComboBox)
                    Box(e.Graphics,child.Left-6,child.Top-5,child.Width+12,child.Height+10,7,Paper,child.ContainsFocus?Accent:Line);
            }
            base.OnPaint(e);
        }
    }
    sealed class Pill:Button {
        public bool Primary,Nav,Active;
        public Action<Graphics,int> PaintBackdrop;
        public string Symbol="";
        bool over;
        public Pill(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;DoubleBuffered=true;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            Color fill=Primary?(over?Hex(0x00675f):teal):Nav && Active?Tint:over?Tint:Nav?Parent.BackColor:Paper;
            Color fg=!Enabled?Muted:Primary?Color.White:Active?Accent:Ink;
            g.Clear(Parent is Sheet && ((Sheet)Parent).Card?Paper:Parent.BackColor);
            if(PaintBackdrop!=null) {
                var state=g.Save();
                g.TranslateTransform(-Left,-Top);
                PaintBackdrop(g,Parent.Width);
                g.Restore(state);
            }
            Box(g,0,0,Width-1,Height-1,8,fill,Primary||Nav?Color.Transparent:Line);
            if(Nav && Active)Box(g,1,5,4,Height-10,2,teal,Color.Transparent);
            int off=Symbol==""?0:26;
            if(off>0)Txt(g,Symbol,glyph,fg,Nav?13:9,0,27,Height,true);
            if(Nav)Txt(g,Text,strong,fg,50,0,Width-55,Height);
            else Txt(g,Text,Primary?strong:Font,fg,off,0,Width-off,Height,true);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10));
        }
    }
    readonly List<Panel> pages=new List<Panel>();
    readonly List<Pill> nav=new List<Pill>();
    readonly Sheet side=new Sheet();
    readonly ToolTip hints=new ToolTip();
    static void Stretch(Control c,bool height=false) {
        c.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right|(height?AnchorStyles.Bottom:0);
    }
    static void RightAlign(Control c){c.Anchor=AnchorStyles.Top|AnchorStyles.Right;}
    static Label Title(Control parent,string text,int x,int y,int w,Font font) {
        var l=new Label{Text=text,Font=font,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        // An opaque label also covers siblings in the unused part of its bounds.
        w=Math.Min(w,TextRenderer.MeasureText(text,font).Width+6);
        Put(parent,l,x,y,w,font==heading?42:30);return l;
    }
    Panel Page(string name,string symbol) {
        int i=pages.Count;
        var b=new Pill{Text=name,Symbol=symbol,Nav=true};
        Put(side,b,9,72+i*51,143,43);nav.Add(b);
        b.Click+=delegate {SelectPage(i);};
        var p=new Sheet {Visible=false};
        Put(this,p,181,0,790,656); Stretch(p,true);
        Title(p,name,1,9,180,heading);pages.Add(p);
        return p;
    }
    void SelectPage(int index) {
        for(int i=0;i<pages.Count;i++) {
            pages[i].Visible=i==index;
            nav[i].Active=i==index;nav[i].Invalidate();
        }
    }
    static Sheet Card(Control parent,int y,int height,bool expand=false) {
        var s=new Sheet {Card=true};
        Put(parent,s,0,y,790,height); Stretch(s,expand);return s;
    }
    void BuildWindow() {
        SuspendLayout();
        DoubleBuffered=true;
        Font=new Font("Microsoft YaHei UI",10);
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(990,656);
        MinimumSize=Size;
        StartPosition=FormStartPosition.CenterScreen;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Put(this,side,0,0,161,656);
        side.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Bottom;
        Put(side,new PictureBox{Image=mark,SizeMode=PictureBoxSizeMode.Zoom},19,15,36,36);
        Title(side,"Mieru",61,11,98,new Font("Segoe UI",18,FontStyle.Bold)).Height=42;
        Dashboard(Page("连接","\uE71B"));
        Preferences();
        SelectPage(0);
        ApplyTheme();
        ResumeLayout(true);
    }
    void ApplyTheme() {
        dark=theme.SelectedIndex==2 || (theme.SelectedIndex==0 &&
            Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0));
        BackColor=Canvas;
        PaintPanel(this,Canvas);
        Invalidate(true);
    }
    static void PaintPanel(Control parent,Color surface) {
        foreach(Control c in parent.Controls) {
            Color bg=surface;
            if(c is Sheet && c.Parent is Mieru && c.Left==0)bg=Hex(dark?0x192735:0xe6eff8);
            if(c is TextBoxBase || c is ComboBox || c is NumericUpDown || c is ListBox)bg=Paper;
            if(c is Label && c.Font.Bold==false)c.ForeColor=Muted;
            else c.ForeColor=Ink;
            c.BackColor=bg;
            if(c is ComboBox || c is TextBox || c is NumericUpDown)c.Invalidate();
            if(c is Sheet)PaintPanel(c,((Sheet)c).Card?Paper:bg);
        }
    }
}
