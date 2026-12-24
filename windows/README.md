# Mieru for Windows

需要 Windows x64 和 .NET Framework 4.8。完整解压，保持 Mieru.exe、mieru-core.exe 和 zxing.dll 同目录。
点击「导入节点」可手动添加、粘贴链接或导入文件和二维码图片。双击节点可编辑，点击行尾「•••」可测速、复制链接、分享二维码或删除。端口支持 TCP、UDP 和端口范围。
从面板复制 mierus:// 链接，或导入客户端 JSON 文件。导入会追加节点并按完整链接去重。节点与设置使用当前用户 DPAPI 加密，位于 %LOCALAPPDATA%\Mieru。

## 接入方式

- 本地代理只监听 127.0.0.1。应用可使用 HTTP 或 SOCKS5，默认端口 7890。
- Windows 系统代理在内核就绪后设置当前用户的手动代理，停止时恢复。不会接管 PAC、WinHTTP 服务或不使用系统代理的应用。异常结束后请重新打开客户端恢复，必要时检查 Windows 设置中的代理开关。
- TUN 要求退出托盘后右键以管理员身份运行。内核会创建 Wintun 虚拟网卡、设置路由和 DNS。使用前请关闭其他 VPN。按应用分流只用于 TUN，每行填写一个完整的 .exe 路径。管理员运行时不能安装更新。

## 操作

启动前选节点、端口和分流模式。连接时需要先停止才能修改配置。绕过中国大陆、GFW 列表和广告过滤可能需要下载规则库。自定义规则按顺序匹配，动作支持 PROXY、DIRECT、REJECT。
延迟测试会通过节点请求网络页中的网址，默认使用 Google generate_204。运行中显示连接时长、每秒速率、最近 48 个采样点和连接数，悬停在流量卡片可查看会话累计流量。部分地区图标按节点名称匹配，不代表实际出口位置。预览和分享链接含凭据，日志可能包含访问记录，请勿公开。
托盘菜单可以启停和退出。可选登录时启动客户端，不会自动连接。退出时保存设置。
可选启动时检查 GitHub 正式版本。确认下载后使用 GitHub 发布资产的 SHA-256 摘要校验，在用户数据目录的 versions 下独立安装。切换后请更新自己的快捷方式。旧版仍可手动启动。

## 构建

在仓库根目录使用 Go 1.26 和 Windows PowerShell 5.1 执行：

    powershell -NoProfile -ExecutionPolicy RemoteSigned -File windows/build.ps1
    powershell -NoProfile -ExecutionPolicy RemoteSigned -File windows/smoke.ps1

产物位于 windows/build。推送 windows-v1.2.3 格式的标签可触发 GitHub 发布。许可证 GPL-3.0。

二维码组件 ZXing.Net 0.16.10 来自 https://github.com/micjahn/ZXing.Net ，使用 Apache License 2.0，见 Apache-2.0.txt。首次构建需要访问 NuGet。
