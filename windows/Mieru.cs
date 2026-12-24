using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Mieru : Form {
    readonly string folder, profiles, settings;
    static readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly SystemProxy proxy;
    readonly List<string> links = new List<string>();
    readonly List<string> names = new List<string>();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ListBox nodes = new ListBox {IntegralHeight=false,HorizontalScrollbar=false,BorderStyle=BorderStyle.None,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=46};

    readonly Label status = new Label(), rate = new Label(), total = new Label(), updateState = new Label();
    readonly NumericUpDown port = new NumericUpDown {BorderStyle=BorderStyle.None,Minimum=1,Maximum=65535,Value=7890};
    readonly TextBox logs = Multi(), rules = Multi(), apps = Multi(), url = new TextBox(), direct = new TextBox(), remote = new TextBox();
    readonly ComboBox theme = Choice("跟随系统","浅色","深色"),
        mode = Choice("全局代理","绕过中国大陆","GFW 列表","全部直连"),
        access = Choice("本地代理","Windows 系统代理","TUN 虚拟网卡"),
        stack = Choice("gVisor","Mixed","System"), level = Choice("info","debug","warning","error","silent"),
        source = Choice("jsDelivr","GitHub"), appMode = Choice("所有应用","仅所选应用使用规则","所选应用直连");
    readonly CheckBox lan = Check("绕过局域网",true), ads = Check("拦截广告"), sniff = Check("流量嗅探",true),
        ipv6 = Check("IPv6"), fake = Check("Fake IP（TUN）",true), login = Check("登录 Windows 时启动"),
        auto = Check("启动时检查更新"), minimize = Check("关闭窗口时最小化到托盘"), apple = Check("Apple 国内服务直连",true);
    readonly Pill toggle = new Pill {Primary=true};
    readonly List<Control> locked = new List<Control>();
    readonly string[] routes = {"global","bypass_cn","gfw","direct"};
    readonly HashSet<Process> jobs = new HashSet<Process>();
    Process worker;
    bool exiting, loading=true, testing, closing;
    static bool Admin { get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } }
    const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    [STAThread]
    static void Main(string[] args) {
        int id;
        if(args.Length==2 && args[0]=="--wait" && Int32.TryParse(args[1],out id)) {
            try { using(var old=Process.GetProcessById(id))old.WaitForExit(15000); }
            catch(ArgumentException) {}
        }
        bool first;
        using(var mutex = new Mutex(true,@"Local\Mieru.Windows."+WindowsIdentity.GetCurrent().User.Value,out first)) {
            if(!first) { MessageBox.Show("Mieru 已在运行，请从系统托盘打开。"); return; }
            Application.EnableVisualStyles();
            Application.Run(new Mieru(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Mieru")));
        }
    }

    static TextBox Multi() { return new TextBox {Multiline=true,ScrollBars=ScrollBars.Vertical,AcceptsReturn=true}; }
    static ComboBox Choice(params string[] values) {
        var c = new Selector {DropDownStyle=ComboBoxStyle.DropDownList};
        c.Items.AddRange(values); c.SelectedIndex=0; return c;
    }
    static CheckBox Check(string s,bool value=false) { return new Switch {Text=s,Checked=value}; }
    static void Put(Control parent,Control c,int x,int y,int w,int h=30) {
        c.SetBounds(x,y,w,h); parent.Controls.Add(c);
    }
    static void Caption(Control parent,string s,int x,int y,int w=540,int h=27) {
        Put(parent,new Label {Text=s,ForeColor=Color.FromArgb(68,88,110)},x,y,w,h);
    }
    Button ActionButton(Control page,string title,int x,int y,int width,Action action,bool idle=false) {
        var b = new Pill {Text=title};
        Put(page,b,x,y,width,34);
        b.Click += delegate { Guard(action); };
        if(idle) locked.Add(b);
        return b;
    }
    static void Guard(Action a) { try { a(); } catch(Exception ex) { MessageBox.Show(ex.Message,"Mieru"); } }
    void RestoreWindow() { Show(); WindowState=FormWindowState.Normal; Activate(); }
    void ExitApp() { exiting=true; Close(); }

    public Mieru(string directory) {
        folder=directory;
        Directory.CreateDirectory(folder);
        profiles=Path.Combine(folder,"profiles.bin");
        settings=Path.Combine(folder,"settings.bin");
        proxy=new SystemProxy(folder);
        Text="Mieru for Windows  "+Application.ProductVersion;
        BuildWindow();
        var menu=new ContextMenuStrip();
        menu.Items.Add("打开 Mieru",null,delegate {RestoreWindow();});
        menu.Items.Add("启动 / 停止代理",null,delegate {Toggle();});
        menu.Items.Add("退出",null,delegate {ExitApp();});
        tray.ContextMenuStrip=menu; tray.Icon=Icon;
        tray.DoubleClick+=delegate {RestoreWindow();}; tray.Visible=true;
        login.CheckedChanged+=delegate {
            if(loading)return;
            try { SetLogin(Application.ExecutablePath,login.Checked); }
            catch(Exception ex) { loading=true; login.Checked=!login.Checked; loading=false; MessageBox.Show(ex.Message); }
        };
        FormClosing+=OnClosing;
        Shown+=delegate {
            Guard(proxy.Restore);
            Guard(()=>{if(File.Exists(profiles)) Import(ReadSecret(profiles),false);});
            Guard(LoadSettings);
            login.Checked=Registry.GetValue(@"HKEY_CURRENT_USER\"+StartupKey,"Mieru",null)!=null;
            loading=false;
            Guard(ApplyTheme);
            Idle();
            if(auto.Checked) CheckUpdates(true);
        };
        Idle();
    }

    static void SetLogin(string path,bool enabled) {
        using(var key=Registry.CurrentUser.CreateSubKey(StartupKey)) {
            if(enabled) key.SetValue("Mieru","\""+path+"\"");
            else key.DeleteValue("Mieru",false);
        }
    }
    void OnClosing(object sender,FormClosingEventArgs e) {
        if(!exiting && minimize.Checked && e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; Hide(); return; }
        closing=true;
        StopProxy();
        foreach(var job in jobs.ToArray()) Guard(()=>{if(!job.HasExited)job.Kill();});
        if(!loading) Guard(SaveSettings);
        tray.Visible=false; tray.Dispose();
    }
}
