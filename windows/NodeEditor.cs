using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web;
using System.Windows.Forms;
using ZXing;

partial class Mieru {
    static Bitmap QR(string link) {
        return new BarcodeWriter {
            Format=BarcodeFormat.QR_CODE,
            Options=new ZXing.Common.EncodingOptions {Width=360,Height=360,Margin=3}
        }.Write(link);
    }
    static string ReadQR(Bitmap image) {
        var result=new BarcodeReader {AutoRotate=true}.Decode(image);
        if(result==null || result.BarcodeFormat!=BarcodeFormat.QR_CODE || !result.Text.StartsWith("mierus://",StringComparison.OrdinalIgnoreCase))
            throw new Exception("未找到有效的 mierus:// 二维码。");
        return result.Text;
    }
    void ImportQR() {
        using(var d=new OpenFileDialog {Filter="二维码图片|*.png;*.jpg;*.jpeg;*.bmp"})
            if(d.ShowDialog()==DialogResult.OK)
                using(var image=new Bitmap(d.FileName))Import(ReadQR(image));
    }
    void ShareQR() {
        using(var image=QR(Selected()))
        using(var f=new Form {Text="节点二维码（含密码，请妥善保管）",ClientSize=new Size(360,360),StartPosition=FormStartPosition.CenterParent}) {
            f.Controls.Add(new PictureBox {Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,Image=image});
            f.Icon=Icon; f.BackColor=Canvas; PaintPanel(f,Canvas);
            f.ShowDialog(this);
        }
    }
    void EditNode(bool edit) {
        if(testing || worker!=null)return;
        int index=nodes.SelectedIndex;
        var uri=new Uri(edit?Selected():"mierus://user:pass@example.com?port=443&protocol=TCP");
        var q=HttpUtility.ParseQueryString(uri.Query);
        using(var f=new Form {Text=edit?"编辑节点":"添加节点",Font=Font,ClientSize=new Size(470,510),
            MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent}) {
            var fields=new TextBox[6];
            string[] labels={"名称","服务器","用户名","密码","MTU","端口与协议"};
            for(int i=0;i<fields.Length;i++) {
                int y=16+i*44;
                Caption(f,labels[i],15,y+3,112);
                fields[i]=i==5?Multi():new TextBox();
                Put(f,fields[i],130,y,320,i==5?82:28);
            }
            fields[3].UseSystemPasswordChar=true;
            if(edit) {
                var auth=uri.UserInfo.Split(new[]{':'},2);
                fields[0].Text=q["profile"]; fields[1].Text=uri.Host.Trim('[',']');
                fields[2].Text=Uri.UnescapeDataString(auth[0]); fields[3].Text=Uri.UnescapeDataString(auth[1]);
                fields[4].Text=q["mtu"];
            }
            string[] protocols=q.GetValues("protocol");
            fields[5].Lines=q.GetValues("port").Select((p,i)=>p+" "+protocols[i]).ToArray();
            Caption(f,"每行一组，例如 443 TCP 或 5000-5010 UDP",130,320,325);
            var mux=Choice("默认","MULTIPLEXING_DEFAULT","MULTIPLEXING_OFF","MULTIPLEXING_LOW","MULTIPLEXING_MIDDLE","MULTIPLEXING_HIGH");
            var hs=Choice("默认","HANDSHAKE_DEFAULT","HANDSHAKE_STANDARD","HANDSHAKE_NO_WAIT");
            if(q["multiplexing"]!=null)mux.SelectedItem=q["multiplexing"];
            if(q["handshake-mode"]!=null)hs.SelectedItem=q["handshake-mode"];
            Caption(f,"多路复用",15,353,108); Put(f,mux,130,350,320);
            Caption(f,"握手模式",15,398,108); Put(f,hs,130,395,320);
            ActionButton(f,"保存",330,454,120,()=>{
                string host=fields[1].Text.Trim().Trim('[',']');
                if(Uri.CheckHostName(host)==UriHostNameType.Unknown)throw new Exception("请填写服务器域名或 IP。");
                if(host.Contains(":"))host="["+host+"]";
                string link="mierus://"+Uri.EscapeDataString(fields[2].Text)+":"+Uri.EscapeDataString(fields[3].Text)+"@"+host+
                    "?profile="+Uri.EscapeDataString(fields[0].Text);
                if(fields[4].Text!="")link+="&mtu="+Int32.Parse(fields[4].Text);
                if(mux.SelectedIndex>0)link+="&multiplexing="+mux.Text;
                if(hs.SelectedIndex>0)link+="&handshake-mode="+hs.Text;
                foreach(string row in fields[5].Lines.Where(x=>x.Trim()!="")) {
                    var pair=row.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                    if(pair.Length!=2)throw new Exception("每行填写端口和协议。");
                    link+="&port="+Uri.EscapeDataString(pair[0])+"&protocol="+Uri.EscapeDataString(pair[1]);
                }
                if(edit) {
                    using(var p=Launch("list",link,"")) {
                        string line=p.StandardOutput.ReadLine();
                        if(line==null || !line.StartsWith("NODE "))throw new Exception("请检查账号、密码、端口和 MTU。");
                        string[] parts=line.Split(' ');
                        string normalized=Decode(parts[2]);
                        if(links[index]!=normalized && links.Contains(normalized))throw new Exception("节点已存在。");
                        var next=links.ToArray();
                        next[index]=normalized;
                        SaveSecret(profiles,String.Join("\n",next));
                        links[index]=normalized; names[index]=Decode(parts[1]); nodes.Items[index]=names[index];
                    }
                    RefreshNodes();
                } else Import(link);
                f.Close();
            });
            f.ShowDialog(this);
        }
    }
}
