using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;

partial class Mieru {
    readonly Stopwatch duration=new Stopwatch();
    readonly Sheet banner=new Sheet();
    Sheet stats;
    readonly Queue<long> uploads=new Queue<long>(),downloads=new Queue<long>();
    long active;
    int runningIndex=-1;
    readonly ContextMenuStrip rowMenu=new ContextMenuStrip();
    readonly Label count=new Label();
    static void MenuAction(ContextMenuStrip menu,string text,Action action) {
        menu.Items.Add(text,null,delegate {Guard(action);});
    }
    void Dashboard(Panel p) {
        Put(p,status,215,17,570,27);
        status.TextAlign=ContentAlignment.MiddleRight;RightAlign(status);
        Put(p,banner,0,60,790,106);Stretch(banner);
        banner.Paint+=DrawBanner;
        toggle.PaintBackdrop=DrawLandscape;
        banner.Resize+=delegate {toggle.Invalidate();};
        Put(banner,toggle,617,29,150,48);RightAlign(toggle);
        toggle.Symbol="\uE7E8";
        toggle.Click+=delegate {Toggle();};
        var options=Card(p,178,62);
        Title(options,"接入方式",16,16,79,strong);
        Put(options,access,106,17,164);
        Title(options,"分流模式",298,16,79,strong);
        Put(options,mode,388,17,150);
        Title(options,"本地端口",567,16,79,strong); Put(options,port,656,21,112);
        Stretch(port);
        stats=Card(p,252,87);
        stats.Paint+=DrawStats;
        Title(p,"节点",2,355,65,new Font("Microsoft YaHei UI",15,FontStyle.Bold));
        Put(p,count,72,358,38,26);count.TextAlign=ContentAlignment.MiddleCenter;
        var test=(Pill)ActionButton(p,"全部测速",508,354,124,()=>Test(true));
        test.Symbol="\uEC4A";RightAlign(test);
        var import=new ContextMenuStrip();
        MenuAction(import,"从剪贴板导入",()=>Import(Clipboard.GetText()));
        MenuAction(import,"导入配置文件",ImportFile);
        MenuAction(import,"导入二维码图片",ImportQR);
        MenuAction(import,"手动添加",()=>EditNode(false));
        var add=new Pill{Text="导入节点",Symbol="\uE710",Primary=true};
        Put(p,add,644,351,146,40);RightAlign(add);locked.Add(add);
        add.Click+=delegate {import.Show(add,0,add.Height);};
        var table=Card(p,404,234,true);
        Put(table,nodes,7,7,776,220);Stretch(nodes,true);
        table.Paint+=delegate(object s,PaintEventArgs e) {
            if(nodes.Items.Count==0)Txt(e.Graphics,"还没有节点，点击「导入节点」添加链接、文件或二维码",Font,Muted,0,0,table.Width,table.Height,true);
        };
        nodes.DrawItem+=DrawNode;
        nodes.SelectedIndexChanged+=delegate {
            if(worker!=null && runningIndex>=0 && nodes.SelectedIndex!=runningIndex)nodes.SelectedIndex=runningIndex;
            RefreshNodes();
        };
        nodes.DoubleClick+=delegate {Guard(()=>EditNode(true));};
        MenuAction(rowMenu,"测试延迟",()=>Test(false));
        MenuAction(rowMenu,"编辑节点",()=>EditNode(true));
        MenuAction(rowMenu,"复制链接",()=>Clipboard.SetText(Selected()));
        MenuAction(rowMenu,"分享二维码",ShareQR);
        rowMenu.Items.Add(new ToolStripSeparator());
        MenuAction(rowMenu,"删除节点",RemoveNode);
        MenuAction(rowMenu,"清空节点",ClearNodes);
        rowMenu.Opening+=delegate {
            foreach(int i in new[]{1,5,6})rowMenu.Items[i].Enabled=worker==null && !testing;
        };
        nodes.MouseDown+=delegate(object s,MouseEventArgs e) {
            int i=nodes.IndexFromPoint(e.Location);
            if(i<0 || (worker!=null && i!=runningIndex))return;
            if(worker==null)nodes.SelectedIndex=i;
            if(e.Button==MouseButtons.Right || e.X>nodes.ClientSize.Width-56)
                rowMenu.Show(nodes,e.Location);
        };
        nodes.KeyDown+=delegate(object s,KeyEventArgs e){
            if(e.KeyCode==Keys.Apps && nodes.SelectedIndex>=0)rowMenu.Show(nodes,10,nodes.GetItemRectangle(nodes.SelectedIndex).Bottom);
        };
        locked.AddRange(new Control[]{access,mode,port});
        RefreshNodes();
    }

    void RefreshNodes() {
        count.Text=links.Count.ToString();
        nodes.Visible=links.Count>0;
        hints.SetToolTip(nodes,nodes.SelectedIndex>=0 && nodes.SelectedIndex<names.Count?names[nodes.SelectedIndex]:"");
        nodes.Parent.Invalidate();nodes.Invalidate();banner.Invalidate();
    }
    static void DrawLandscape(Graphics g,int w) {
        var state=g.Save();
        using(var path=Shape(0,0,w,106,14)) {
            g.SetClip(path,CombineMode.Intersect);
            g.DrawImage(mountain,new Rectangle(0,-41,w,193));
            using(var wash=new LinearGradientBrush(new Rectangle(0,0,w,106),
                dark?Hex(0x16353d):Hex(0xdaf3f1),Color.Transparent,0f)) {
                wash.InterpolationColors=new ColorBlend {
                    Positions=new[]{0f,.24f,.62f,1f},
                    Colors=dark?new[]{Hex(0x16353d),Hex(0x16353d),HexAlpha(0x123947,145),Hex(0x183646)}:
                        new[]{Hex(0xdaf3f1),HexAlpha(0xe4f8f6,234),HexAlpha(0xb8ecec,32),HexAlpha(0xd2f3f1,160)}
                };
                g.FillRectangle(wash,0,0,w,106);
            }
        }
        g.Restore(state);
    }
    void DrawBanner(object sender,PaintEventArgs e) {
        var g=e.Graphics; int w=banner.Width;
        DrawLandscape(g,w);
        bool ready=duration.IsRunning;
        Box(g,22,32,17,17,8,ready?Hex(0x0abd66):worker==null?Muted:Color.Orange,Color.Transparent);
        Txt(g,ready?"已连接":worker==null?"未连接":"正在启动",heading,Ink,49,17,218,43);
        int i=nodes.SelectedIndex;
        string title=i>=0 && i<names.Count?names[i].Split(new[]{"  ·  "},StringSplitOptions.None)[0]:"请选择节点";
        var span=duration.Elapsed;
        string clock=String.Format("{0:00}:{1:00}:{2:00}",(long)span.TotalHours,span.Minutes,span.Seconds);
        int nameWidth=Math.Min(w-380,TextRenderer.MeasureText(title,Font).Width+5);
        Txt(g,title,Font,Ink,51,59,nameWidth,29);
        if(ready)Txt(g," /    "+clock,Font,Ink,54+nameWidth,59,150,29);
    }
    static Color HexAlpha(int rgb,int alpha){return Color.FromArgb(alpha,Hex(rgb));}

    static void Sample(Queue<long> q,long n){q.Enqueue(n);if(q.Count>48)q.Dequeue();}
    void DrawStats(object sender,PaintEventArgs e) {
        var g=e.Graphics; int w=(stats.Width-165)/2;
        DrawMetric(g,downloads,0,w,"下载","\uE896",Accent);
        DrawMetric(g,uploads,w,w,"上传","\uE898",Hex(dark?0x74bafe:0x1676e9));
        Txt(g,"\uE968",glyph,Accent,2*w+19,12,32,26);
        Txt(g,"活跃连接",Font,Ink,2*w+53,12,106,26);
        Txt(g,active.ToString(),number,Ink,2*w+51,37,104,37);
    }
    void DrawMetric(Graphics g,Queue<long> values,int x,int w,string caption,string icon,Color tone) {
        using(var pen=new Pen(Line))g.DrawLine(pen,x+w,16,x+w,71);
        Txt(g,icon,glyph,tone,x+16,12,32,26);
        Txt(g,caption,Font,Ink,x+51,12,100,26);
        Txt(g,SizeText(values.LastOrDefault())+"/s",number,Ink,x+19,37,158,37);
        int left=x+178,width=w-196;
        var samples=values.ToArray();
        double max=Math.Max(1,values.DefaultIfEmpty().Max());
        var pts=new PointF[48];
        for(int i=0;i<48;i++) {
            int pos=i-48+samples.Length;
            pts[i]=new PointF(left+i*width/47f,65-(float)((pos<0?0:samples[pos])/max*42));
        }
        using(var path=new GraphicsPath())
        using(var fill=new LinearGradientBrush(new Rectangle(left,17,width,56),Color.FromArgb(93,tone),Color.FromArgb(0,tone),90f))
        using(var pen=new Pen(tone,2f)) {
            path.AddLines(pts);path.AddLine(left+width,73,left,73);path.CloseFigure();
            if(max>1)g.FillPath(fill,path);g.DrawLines(pen,pts);
        }
    }

    void DrawNode(object sender,DrawItemEventArgs e) {
        int i=e.Index;
        if(i<0 || i>=links.Count || i>=names.Count)return;
        var g=e.Graphics; int w=e.Bounds.Width,y=e.Bounds.Top;
        bool chosen=nodes.SelectedIndex==i;
        using(var b=new SolidBrush(Paper))g.FillRectangle(b,e.Bounds);
        if(chosen)Box(g,0,y+1,w-1,44,8,Tint,Color.Transparent);
        else using(var pen=new Pen(Line))g.DrawLine(pen,15,y+45,w-15,y+45);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(chosen?Accent:Muted,1.6f))g.DrawEllipse(pen,16,y+15,16,16);
        if(chosen)using(var b=new SolidBrush(Accent))g.FillEllipse(b,20,y+19,8,8);
        var parts=names[i].Split(new[]{"  ·  "},StringSplitOptions.None);
        int query=links[i].IndexOf('?');
        var protocols=System.Web.HttpUtility.ParseQueryString(links[i].Substring(query+1)).GetValues("protocol");
        string protocol=protocols==null?"":String.Join("/",protocols.Distinct());
        RegionMark(g,parts[0],50,y+13);
        Txt(g,parts[0],strong,Ink,91,y,w-376,46);
        Txt(g,protocol,Font,Muted,w-278,y,104,46);
        var value=nodes.Items[i].ToString();
        string latency=value.Length>names[i].Length?value.Substring(names[i].Length).Trim():"—";
        int ms;
        bool measured=Int32.TryParse(latency.Split(' ')[0],out ms);
        int bars=measured?(ms<80?4:ms<160?3:ms<300?2:1):0;
        for(int j=0;j<4;j++)Box(g,w-171+j*6,y+26-4*j,4,6+4*j,2,j>=bars?Line:bars>2?Hex(0x10b569):Color.DarkOrange,Color.Transparent);
        Txt(g,latency,Font,Muted,w-138,y,91,46);
        if(worker==null || chosen)Txt(g,"•••",small,Ink,w-50,y,46,46,true);
    }
}
