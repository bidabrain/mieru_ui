using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

class Integration {
    [STAThread]
    static void Main() {
        Application.EnableVisualStyles();
        string temp=Path.Combine(Path.GetTempPath(),"MieruTest-"+Guid.NewGuid().ToString("N"));
        using(var app=new Mieru(temp))app.CheckClient();
        Console.WriteLine("Client integration tests passed");
    }
}
partial class Mieru {
    static void Assert(bool value,string name) {
        if(!value)throw new Exception(name);
    }
    void RenderPages(string sample) {
        Opacity=0;ShowInTaskbar=false;Show();Application.DoEvents();
        for(int i=0;i<4;i++) {
            if(i>0)Import(sample+"&profile=Test"+i,false);
            names[i]=new[]{"日本 · 东京 01","新加坡 01","中国香港 02","美国 · 洛杉矶 01"}[i];
            nodes.Items[i]=names[i]+"     "+(38+42*i)+" ms";
        }
        for(int i=0;i<48;i++){Sample(downloads,8000000+(long)(Math.Sin(i*.6)*1500000)+i*22000);Sample(uploads,320000+i*1251+(long)(Math.Cos(i*.4)*50000));}
        active=128;duration.Start();toggle.Text="断开连接";status.Text="";
        for(int i=0;i<=6;i++) {
            SelectPage(i%6);
            theme.SelectedIndex=i==6?2:1;ApplyTheme();
            Application.DoEvents();
            using(var bitmap=new System.Drawing.Bitmap(Width,Height)) {
                DrawToBitmap(bitmap,new System.Drawing.Rectangle(0,0,Width,Height));
                bitmap.Save(Path.Combine(Application.StartupPath,"preview"+i+".png"));
            }
        }
        Idle();
        foreach(var button in nav)button.PerformClick();
        Assert(pages[5].Visible,"navigate to settings");
        nav[0].PerformClick();
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        port.Value=((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        toggle.PerformClick();
        var watch=Stopwatch.StartNew();
        while(downloads.Count==0 && watch.ElapsedMilliseconds<10000) {
            Application.DoEvents();Thread.Sleep(20);
        }
        Assert(worker!=null && duration.IsRunning && downloads.Count>0,"start via button");
        toggle.PerformClick();
        Assert(worker==null && !duration.IsRunning && access.Enabled,"stop via button");
        Application.DoEvents();
    }
    internal void CheckClient() {
        tray.Visible=false;
        theme.SelectedIndex=2;
        ApplyTheme();
        var old=new SystemProxy.Snapshot {Server="proxy.example:3128",Enabled=0,Owned="127.0.0.1:7890"};
        var changes=new System.Collections.Generic.Dictionary<string,object>();
        SystemProxy.RestoreValues("other.example:8080",1,old,(key,val)=>changes[key]=val);
        Assert(changes.Count==0,"preserve external proxy change");
        SystemProxy.RestoreValues(old.Owned,1,old,(key,val)=>changes[key]=val);
        Assert((string)changes["ProxyServer"]==old.Server && (int)changes["ProxyEnable"]==0,"restore manual proxy");
        const string sample="mierus://test:dummy@example.com?port=443&protocol=TCP";
        SaveSecret(profiles,sample);
        Import(ReadSecret(profiles),false);
        Import(sample);
        using(var qr=QR(Selected()))Assert(ReadQR(qr)==Selected(),"QR round trip");
        Assert(nodes.Items.Count==1 && Selected().Contains("example.com"),"DPAPI and deduplication");
        if(Environment.GetEnvironmentVariable("MIERU_PREVIEW")=="1")RenderPages(sample);
        access.SelectedIndex=2;
        appMode.SelectedIndex=1;
        apps.Text=@"C:\Apps\Test.exe";
        SaveSettings();
        access.SelectedIndex=0;
        LoadSettings();
        Assert(access.SelectedIndex==2 && appMode.SelectedIndex==1,"settings");
        using(var p=Launch("preview",Selected(),Options())) {
            string line=p.StandardOutput.ReadLine();
            Assert(line.StartsWith("CONFIG ") && Decode(line.Substring(7)).Contains("PROCESS-PATH-REGEX"),"TUN preview");
        }
        access.SelectedIndex=0;
        var probe=new TcpListener(IPAddress.Loopback,0);
        probe.Start();
        port.Value=((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        using(var p=Launch("run",Selected(),Options())) {
            bool ready=false,stats=false;
            while(!stats) {
                var t=p.StandardOutput.ReadLineAsync();
                Assert(t.Wait(15000) && t.Result!=null,"core timeout");
                if(t.Result.StartsWith("ERROR "))throw new Exception(t.Result);
                if(t.Result=="READY")ready=true;
                if(t.Result.StartsWith("STATS ")) {Traffic(t.Result.Substring(6));stats=true;}
                if(t.Result.StartsWith("LOG "))AppendLogs(t.Result.Substring(4));
            }
            Assert(ready && rate.Text.Contains("/s"),"live traffic");
            p.StandardInput.Close();
            Assert(p.WaitForExit(5000),"stop");
        }
        Assert(ReleaseVersion(new Release{tag_name="windows-v1.2.3"})==new Version(1,2,3),"release tag");
        Assert(ReleaseVersion(new Release{tag_name="macos-v9.9.9"})==new Version(0,0,0),"other platform");
        string zip=Path.Combine(Application.StartupPath,package);
        bool rejected=false;
        try { ExtractVerified(zip,folder,"sha256:bad"); }
        catch(InvalidDataException) {rejected=true;}
        Assert(rejected,"reject invalid digest");
        using(var sha=SHA256.Create())
        using(var file=File.OpenRead(zip))
            ExtractVerified(zip,folder,"sha256:"+BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""));
        Assert(File.Exists(Path.Combine(folder,"Mieru.exe")),"verified install");
        tray.Dispose();
        foreach(string name in new[]{"profiles.bin","settings.bin","Mieru.exe","mieru-core.exe","LICENSE","README.txt","zxing.dll","Apache-2.0.txt"})
            File.Delete(Path.Combine(folder,name));
        Directory.Delete(folder);
    }
}
