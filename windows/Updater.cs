using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Mieru {
    const string repo="bidabrain/mieru_ui";
    const string package="Mieru-Windows-x64.zip";
    public class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public Asset[] assets {get;set;}
    }
    public class Asset {
        public string name {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
    }
    static Version ReleaseVersion(Release r) {
        Version v;
        if(r.draft || r.prerelease || r.tag_name==null || !r.tag_name.StartsWith("windows-v",StringComparison.Ordinal)
           || !Version.TryParse(r.tag_name.Substring(9),out v) || v.Build<0 || v.Revision>=0)return new Version(0,0,0);
        return v;
    }
    static void ExtractVerified(string zip,string target,string digest) {
        using(var stream=File.OpenRead(zip))
        using(var sha=SHA256.Create()) {
            string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            if(!String.Equals("sha256:"+hash,digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("安装包校验失败。");
            stream.Position=0;
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)) {
                foreach(var file in new[]{"Mieru.exe","mieru-core.exe","LICENSE","README.txt","zxing.dll","Apache-2.0.txt"}) {
                    var item=archive.GetEntry(file);
                    if(item==null || item.Length>150*1024*1024)throw new InvalidDataException("安装包格式错误。");
                    item.ExtractToFile(Path.Combine(target,file));
                }
            }
        }
    }
    bool checking;
    async void CheckUpdates(bool silent) {
        if(checking)return;
        checking=true;
        try {
            updateState.Text="正在检查 GitHub Releases…";
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            using(var web=new WebClient {Encoding=Encoding.UTF8}) {
                web.Headers[HttpRequestHeader.UserAgent]="Mieru-Windows";
                var body=await web.DownloadStringTaskAsync("https://api.github.com/repos/"+repo+"/releases?per_page=100");
                if(closing)return;
                var release=json.Deserialize<Release[]>(body).OrderByDescending(ReleaseVersion).FirstOrDefault();
                if(release==null || ReleaseVersion(release)<=new Version(Application.ProductVersion)) {
                    updateState.Text="目前没有更高版本的 Windows 正式版。"; return;
                }
                string tag=release.tag_name;
                updateState.Text="发现新版本 "+tag;
                var asset=release.assets.FirstOrDefault(a=>a.name==package);
                if(asset==null || asset.browser_download_url!="https://github.com/"+repo+"/releases/download/"+tag+"/"+package ||
                    String.IsNullOrEmpty(asset.digest))throw new Exception("缺少可验证的 Windows 安装包。");
                if(Admin) { updateState.Text+="。请用普通权限启动客户端后更新。"; return; }
                if(MessageBox.Show("下载并校验 "+tag+"？当前版本将保留。","Mieru",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                string target=Path.Combine(folder,"versions",tag+"-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(target);
                string zip=Path.Combine(target,package);
                try {
                    updateState.Text="正在下载 "+tag;
                    await web.DownloadFileTaskAsync(asset.browser_download_url,zip);
                    await Task.Run(()=>ExtractVerified(zip,target,asset.digest));
                } finally {File.Delete(zip);}
                if(closing)return;
                updateState.Text="校验通过，已安装 "+tag;
                if(MessageBox.Show("现在停止代理并切换到新版？选择否将打开新版目录。","Mieru",MessageBoxButtons.YesNo)==DialogResult.Yes) {
                    string path=Path.Combine(target,"Mieru.exe");
                    if(login.Checked)SetLogin(path,true);
                    Process.Start(path,"--wait "+Process.GetCurrentProcess().Id);
                    ExitApp();
                } else Process.Start("explorer.exe","\""+target+"\"");
            }
        } catch(Exception ex) {
            if(!closing) {
                updateState.Text="更新失败："+ex.Message;
                if(!silent)MessageBox.Show(updateState.Text);
            }
        } finally {checking=false;}
    }
}
