using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Mieru {
    static string Decode(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
    static Process Launch(string action,string data,string extra) {
        var info=new ProcessStartInfo(Path.Combine(Application.StartupPath,"mieru-core.exe"),action+" - 0") {
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,
            RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8
        };
        var p=Process.Start(info);
        try {
            foreach(string s in action=="list"?new[]{data}:new[]{data,extra}) {
                byte[] bytes=Encoding.ASCII.GetBytes(Convert.ToBase64String(Encoding.UTF8.GetBytes(s))+"\n");
                p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            }
            p.StandardInput.BaseStream.Flush();
            return p;
        } catch { p.Dispose(); throw; }
    }

    async Task<string> Query(string action,string data,string extra,string prefix) {
        using(var p=Launch(action,data,extra)) {
            jobs.Add(p);
            try {
                string line;
                while((line=await p.StandardOutput.ReadLineAsync())!=null) {
                    if(line.StartsWith("ERROR "))throw new Exception(line.Substring(6));
                    if(line.StartsWith(prefix))return line.Substring(prefix.Length);
                }
                throw new Exception("内核没有返回结果。");
            } finally { jobs.Remove(p); }
        }
    }
    async void Test(bool all) {
        if(testing)return;
        Uri target;
        if(!Uri.TryCreate(url.Text,UriKind.Absolute,out target) || (target.Scheme!="http" && target.Scheme!="https")) {
            MessageBox.Show("请填写有效的 HTTP 或 HTTPS 测速地址。"); return;
        }
        int first=all?0:nodes.SelectedIndex;
        testing=true;
        try {
            for(int i=first;i>=0 && i<links.Count && !closing;i++) {
                nodes.Items[i]=names[i]+"     测试中…";
                string result;
                try { result=await Query("delay",links[i],target.AbsoluteUri,"DELAY ")+" ms"; }
                catch { result="测速失败"; }
                if(!closing)nodes.Items[i]=names[i]+"     "+result;
                if(!all)break;
            }
        } finally {testing=false;}
    }

    bool updatingGeo;
    async void Inspect(bool geo) {
        if(updatingGeo)return;
        try {
            if(geo) {
                updatingGeo=true;
                status.Text="正在更新规则库…";
                await Query("geo",Selected(),Options(),"UPDATED");
                if(!closing) MessageBox.Show("规则库已更新。");
            } else {
                string data=Decode(await Query("preview",Selected(),Options(),"CONFIG "));
                if(closing)return;
                using(var form=new Form {Text="配置预览（包含节点凭据，请勿公开）",Size=new Size(740,600)}) {
                    form.Controls.Add(new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,
                        WordWrap=false,Dock=DockStyle.Fill,Text=data.Replace("\n","\r\n")});
                    form.ShowDialog(this);
                }
            }
        } catch(Exception ex) { if(!closing)MessageBox.Show(ex.Message); }
        finally { if(geo) {updatingGeo=false;if(!closing)Idle();} }
    }

    void Idle() {
        foreach(var c in locked)c.Enabled=true;
        status.Text="";
        runningIndex=-1;nodes.Invalidate();duration.Reset();uploads.Clear();downloads.Clear();active=0;stats.Invalidate();banner.Invalidate();
        toggle.Text="启动连接";
        toggle.BackColor=Color.FromArgb(0,112,112);
        rate.Text="↑  0 B/s                           ↓  0 B/s";
        total.Text="HTTP / SOCKS5    ·    127.0.0.1    ·    仅本机";
        hints.SetToolTip(stats,total.Text);
        tray.Text="Mieru · 未启动";
    }
    void Toggle() {
        if(loading || updatingGeo)return;
        if(worker!=null) { StopProxy(); return; }
        if(access.SelectedIndex==2 && !Admin) {
            MessageBox.Show("TUN 需要管理员权限。请退出托盘中的 Mieru，再右键 Mieru.exe，选择「以管理员身份运行」。");
            return;
        }
        StartProxy();
    }
    static string SizeText(long bytes) {
        double n=bytes;
        string[] units={"B","KB","MB","GB","TB"};
        int i=0;
        while(n>=1024 && i<4) {n/=1024;i++;}
        return n.ToString("0.#")+" "+units[i];
    }
    void Traffic(string data) {
        var t=json.Deserialize<Dictionary<string,long>>(data);
        Sample(uploads,t["up"]);Sample(downloads,t["down"]);active=t["conns"];stats.Invalidate();banner.Invalidate();
        rate.Text="↑  "+SizeText(t["up"])+"/s                 ↓  "+SizeText(t["down"])+"/s                 连接  "+t["conns"];
        total.Text="累计上传  "+SizeText(t["upTotal"])+"             累计下载  "+SizeText(t["downTotal"]);
        hints.SetToolTip(stats,total.Text);
        tray.Text="Mieru · ↑ "+SizeText(t["up"])+"/s  ↓ "+SizeText(t["down"])+"/s";
    }
    public class Batch { public Entry[] lines {get;set;} }
    public class Entry { public string level {get;set;} public string msg {get;set;} }
    void AppendLogs(string data) {
        var batch=json.Deserialize<Batch>(data);
        if(logs.TextLength>100000)logs.Text=logs.Text.Substring(logs.TextLength-50000);
        foreach(var item in batch.lines)logs.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+item.level+"  "+item.msg+Environment.NewLine);
    }

    async void StartProxy() {
        Process p=null;
        try {
            string link=Selected(), opts=Options();
            SaveSettings();
            proxy.Restore();
            p=worker=Launch("run",link,opts);
            runningIndex=nodes.SelectedIndex;nodes.Invalidate();
            foreach(var c in locked)c.Enabled=false;
            toggle.Text="断开连接";banner.Invalidate();
            toggle.BackColor=Color.FromArgb(160,61,55);
            status.Text="正在启动…";
            string line;
            while((line=await p.StandardOutput.ReadLineAsync())!=null) {
                if(worker!=p)return;
                if(line=="READY") {
                    if(access.SelectedIndex==1)proxy.Enable((int)port.Value);
                    status.Text=access.Text+"   ·   127.0.0.1:"+port.Value;
                    duration.Restart();banner.Invalidate();tray.Text="Mieru · 已启动";
                } else if(line.StartsWith("ERROR "))throw new Exception(line.Substring(6));
                else if(line.StartsWith("STATS ")) Traffic(line.Substring(6));
                else if(line.StartsWith("LOG ")) AppendLogs(line.Substring(4));
            }
            if(worker==p)throw new Exception("代理内核意外退出。");
        } catch(Exception ex) {
            if(worker==p && !closing) { StopProxy(); MessageBox.Show(ex.Message,"Mieru"); }
        } finally { if(p!=null)p.Dispose(); }
    }

    void StopProxy() {
        var p=worker;
        worker=null;
        Guard(proxy.Restore);
        if(p!=null && !p.HasExited) {
            try {
                p.StandardInput.Close();
                if(!p.WaitForExit(3500))p.Kill();
            } catch(InvalidOperationException) {} catch(IOException) {}
        }
        Idle();
    }
}
