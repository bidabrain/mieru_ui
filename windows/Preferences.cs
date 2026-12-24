using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class Mieru {
    static Sheet Section(Control page,int y,int height,string title,bool expand=false) {
        var box=Card(page,y,height,expand);
        Title(box,title,21,13,690,strong);
        return box;
    }
    static void Field(Control box,TextBox text,int x,int y,int w,int h,bool expand=false) {
        text.BorderStyle=BorderStyle.None;
        Put(box,text,x+6,y+4,w-12,h-8);Stretch(text,expand);
    }
    void Preferences() {
        var routing=Page("分流","\uE8AB");
        var general=Section(routing,60,103,"基础规则");
        Put(general,lan,22,52,210);Put(general,ads,270,52,190);Put(general,apple,492,52,261);
        var custom=Section(routing,177,241,"自定义规则");
        Caption(custom,"按顺序匹配，每行一条。例如  DOMAIN-SUFFIX,example.org,DIRECT",21,51,738);
        Field(custom,rules,23,82,744,134);
        var dns=Section(routing,432,206,"DNS 服务器");
        Caption(dns,"多个地址用空格分隔，留空使用默认值。",21,49,700);
        Caption(dns,"直连 DNS",21,90,110);Field(dns,direct,145,85,618,30);
        Caption(dns,"代理 DNS",21,144,110);Field(dns,remote,145,139,618,30);
        var programs=Page("应用","\uE71D");
        var policy=Section(programs,60,146,"应用分流");
        Caption(policy,"仅在 TUN 模式下生效，按完整的 .exe 路径匹配进程。",21,51,720);
        Put(policy,appMode,23,91,329);
        var list=Section(programs,220,418,"应用列表",true);
        var add=(Pill)ActionButton(list,"添加应用",622,16,144,AddProgram);
        add.Primary=true;add.Symbol="\uE710";RightAlign(add);
        Caption(list,"每行一个可执行文件路径，删除对应行即可移除。",21,57,717);
        Field(list,apps,23,95,744,299,true);
        var advanced=Page("网络","\uE774");
        var options=Section(advanced,60,193,"连接选项");
        Put(options,ipv6,23,52,140); Put(options,sniff,279,52,160); Put(options,fake,537,52,230);
        Caption(options,"TUN 网络栈",21,99,200); Caption(options,"日志级别",277,99,200); Caption(options,"规则数据源",535,99,200);
        Put(options,stack,23,132,224); Put(options,level,279,132,224); Put(options,source,537,132,226);
        var probe=Section(advanced,267,117,"测速网址");
        url.Text="https://www.gstatic.com/generate_204";Field(probe,url,23,59,740,30);
        var data=Section(advanced,398,111,"规则与配置");
        ((Pill)ActionButton(data,"更新规则库",22,55,143,()=>Inspect(true),true)).Primary=true;
        ActionButton(data,"预览配置",180,55,133,()=>Inspect(false));
        var note=Section(advanced,523,115,"接入方式");
        Caption(note,"系统代理仅影响使用 Windows 代理设置的应用。TUN 需要管理员权限，会创建虚拟网卡并修改路由。两种模式都保留本地 HTTP / SOCKS5 端口。",21,48,733,64);
        locked.AddRange(new Control[]{routing,programs,advanced});
        var log=Page("日志","\uE8A5");
        var stream=Section(log,60,578,"运行日志",true);
        logs.ReadOnly=true;logs.Font=new Font("Consolas",10);
        Field(stream,logs,23,67,744,486,true);
        RightAlign(ActionButton(stream,"清空日志",510,15,117,logs.Clear));
        RightAlign(ActionButton(stream,"复制日志",639,15,126,()=>{if(logs.TextLength>0)Clipboard.SetText(logs.Text);}));
        var prefs=Page("设置","\uE713");
        var startup=Section(prefs,60,198,"启动与托盘");
        Put(startup,login,22,53,530);Put(startup,minimize,22,99,530);
        Caption(startup,"双击托盘图标可恢复窗口。设置在启动代理或退出时保存。",21,150,726);
        var appearance=Section(prefs,272,107,"外观");
        Caption(appearance,"主窗口主题",21,58,168);Put(appearance,theme,202,52,228);
        theme.SelectedIndexChanged+=delegate {if(!loading)ApplyTheme();};
        var about=Section(prefs,393,245,"Mieru for Windows    "+Application.ProductVersion);
        Put(about,auto,22,53,500);
        ((Pill)ActionButton(about,"检查更新",22,100,135,()=>CheckUpdates(false))).Primary=true;
        ActionButton(about,"数据目录",172,100,132,()=>Process.Start("explorer.exe","\""+folder+"\""));
        ActionButton(about,"项目主页",319,100,132,()=>Process.Start("https://github.com/bidabrain/mieru_ui"));
        Put(about,updateState,23,158,735,72); Stretch(updateState);
    }
}
