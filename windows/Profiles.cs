using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

partial class Mieru {
    static string ReadSecret(string path) {
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
    }
    static void SaveSecret(string path,string value) {
        string temp=path+".tmp";
        File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
        if(File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }
    Dictionary<string,Control> Fields() {
        return new Dictionary<string,Control> {
            {"node",nodes},{"mode",mode},{"access",access},{"port",port},{"lan",lan},{"ads",ads},
            {"apple",apple},{"sniff",sniff},{"ipv6",ipv6},{"fake",fake},{"stack",stack},{"level",level},
            {"source",source},{"apps",apps},{"appMode",appMode},{"rules",rules},{"url",url},{"theme",theme},
            {"direct",direct},{"remote",remote},{"minimize",minimize},{"auto",auto}
        };
    }
    void SaveSettings() {
        var data=new Dictionary<string,string>();
        foreach(var item in Fields()) {
            Control c=item.Value;
            data[item.Key]=c is ListControl ? ((ListControl)c).SelectedIndex.ToString() :
                c is CheckBox ? ((CheckBox)c).Checked.ToString() : c.Text;
        }
        SaveSecret(settings,json.Serialize(data));
    }
    void LoadSettings() {
        if(!File.Exists(settings))return;
        var data=json.Deserialize<Dictionary<string,string>>(ReadSecret(settings));
        foreach(var item in Fields()) {
            string value;
            if(!data.TryGetValue(item.Key,out value))continue;
            Control c=item.Value;
            if(c is ListControl) {
                int index=Int32.Parse(value);
                if(index>=0 && (c!=nodes || index<links.Count)) ((ListControl)c).SelectedIndex=index;
            } else if(c is CheckBox) ((CheckBox)c).Checked=Boolean.Parse(value);
            else if(c==port) port.Value=Decimal.Parse(value);
            else c.Text=value;
        }
    }
    string Selected() {
        if(nodes.SelectedIndex<0)throw new Exception("请先导入并选择节点。");
        return links[nodes.SelectedIndex];
    }
    void ImportFile() {
        using(var d=new OpenFileDialog {Filter="链接或配置|*.txt;*.json|所有文件|*.*"})
            if(d.ShowDialog()==DialogResult.OK)Import(File.ReadAllText(d.FileName));
    }
    void AddProgram() {
        using(var d=new OpenFileDialog {Filter="应用程序|*.exe",Multiselect=true})
            if(d.ShowDialog()==DialogResult.OK)
                apps.Lines=apps.Lines.Concat(d.FileNames).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    void Import(string text,bool persist=true) {
        if(testing)throw new Exception("请等待测速完成。");
        var added=new Dictionary<string,string>();
        using(var p=Launch("list",text,"")) {
            string line;
            while((line=p.StandardOutput.ReadLine())!=null) {
                if(line.StartsWith("ERROR "))throw new Exception(line.Substring(6));
                if(!line.StartsWith("NODE "))continue;
                var parts=line.Split(' ');
                added[Decode(parts[2])]=Decode(parts[1]);
            }
        }
        if(added.Count==0)throw new Exception("未找到有效节点。");
        var fresh=added.Keys.Except(links).ToList();
        if(persist) SaveSecret(profiles,String.Join("\n",links.Concat(fresh)));
        foreach(var link in fresh) {
            links.Add(link); names.Add(added[link]); nodes.Items.Add(added[link]);
        }
        if(nodes.SelectedIndex<0)nodes.SelectedIndex=0;
        RefreshNodes();
        if(persist) status.Text="新增 "+fresh.Count+" 个节点";
    }
    void ClearNodes() {
        if(testing || MessageBox.Show("删除全部本地节点？","Mieru",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        File.Delete(profiles);
        links.Clear(); names.Clear(); nodes.Items.Clear();RefreshNodes();
    }
    void RemoveNode() {
        if(testing)return;
        string link=Selected();
        if(MessageBox.Show("删除所选节点？","Mieru",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        int i=nodes.SelectedIndex;
        if(links.Count==1)File.Delete(profiles);
        else SaveSecret(profiles,String.Join("\n",links.Where(x=>x!=link)));
        links.RemoveAt(i); names.RemoveAt(i); nodes.Items.RemoveAt(i);
        nodes.SelectedIndex=Math.Min(i,links.Count-1);RefreshNodes();
    }
    string Options() {
        var custom=new List<object>();
        foreach(var line in rules.Lines.Where(x=>!String.IsNullOrWhiteSpace(x))) {
            var f=line.Split(',').Select(x=>x.Trim()).ToArray();
            if(f.Length!=3)throw new Exception("规则需要类型、匹配值和动作三列。");
            custom.Add(new {type=f[0],value=f[1],action=f[2],enabled=true});
        }
        var routing=new Dictionary<string,object>{
            {"mode",routes[mode.SelectedIndex]},{"bypassLan",lan.Checked},{"blockAds",ads.Checked},
            {"appleCnDirect",apple.Checked},{"fakeIp",fake.Checked},{"sniff",sniff.Checked},{"rules",custom}
        };
        if(direct.Text.Trim()!="")routing["directDns"]=direct.Text.Split(' ');
        if(remote.Text.Trim()!="")routing["remoteDns"]=remote.Text.Split(' ');
        string[] paths=apps.Lines.Select(x=>x.Trim()).Where(x=>x!="").ToArray();
        object desktop=null;
        if(access.SelectedIndex==2) {
            if(appMode.SelectedIndex!=0 && (paths.Length==0 || paths.Any(x=>!Path.IsPathRooted(x)||!x.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))))
                throw new Exception("请选择应用的完整 .exe 路径。");
            desktop=new {perAppMode=new[]{"off","proxy","bypass"}[appMode.SelectedIndex],apps=paths};
        }
        return json.Serialize(new {routing,desktop,mixedPort=(int)port.Value,ipv6=ipv6.Checked,
            stack=stack.Text.ToLowerInvariant(),logLevel=level.Text,geoxSource=source.Text.ToLowerInvariant()});
    }
}
