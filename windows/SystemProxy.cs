using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Only change the current user's manual proxy. Leave PAC and bypass lists alone.
sealed class SystemProxy {
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    readonly string file;
    internal class Snapshot {
        public string Server, Owned;
        public int? Enabled;
    }
    public SystemProxy(string folder) { file = Path.Combine(folder, "proxy-restore.json"); }

    [DllImport("wininet.dll", SetLastError=true)]
    static extern bool InternetSetOption(IntPtr handle, int option, IntPtr buffer, int length);

    static void Notify() {
        InternetSetOption(IntPtr.Zero, 39, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, 37, IntPtr.Zero, 0);
    }

    public void Enable(int port) {
        Restore();
        using (var key = Registry.CurrentUser.OpenSubKey(Key,true)) {
            if (key == null) throw new IOException("无法访问 Windows 代理设置");
            if (!String.IsNullOrEmpty(key.GetValue("AutoConfigURL") as string))
                throw new InvalidOperationException("检测到 PAC 脚本，请先关闭自动配置脚本或选择本地代理。");
            var old = new Snapshot {
                Server = key.GetValue("ProxyServer") as string,
                Enabled = key.GetValue("ProxyEnable") as int?,
                Owned = "127.0.0.1:" + port
            };
            File.WriteAllText(file, new JavaScriptSerializer().Serialize(old));
            key.SetValue("ProxyServer",old.Owned);
            key.SetValue("ProxyEnable",1,RegistryValueKind.DWord);
            Notify();
        }
    }

    internal static void RestoreValues(string server, int? enabled, Snapshot old, Action<string,object> write) {
        if (server != old.Owned) return;
        if (enabled == 1) write("ProxyEnable",old.Enabled);
        write("ProxyServer",old.Server);
    }

    public void Restore() {
        if (!File.Exists(file)) return;
        var old = new JavaScriptSerializer().Deserialize<Snapshot>(File.ReadAllText(file));
        using (var key = Registry.CurrentUser.OpenSubKey(Key,true)) {
            if (key == null || old == null || String.IsNullOrEmpty(old.Owned))
                throw new IOException("无法恢复系统代理，请检查 Windows 代理设置。");
            RestoreValues(key.GetValue("ProxyServer") as string,key.GetValue("ProxyEnable") as int?,old,
                (name,value)=>{ if(value==null)key.DeleteValue(name,false); else key.SetValue(name,value); });
            Notify();
        }
        File.Delete(file);
    }
}
