# sing-box 本地代理（桌面 EXE）

一个简洁的 Windows 桌面代理工具：**导入节点 → 一键启动 → 本机获得 HTTP / SOCKS5 代理**。
原生 WinForms 程序（.NET Framework 4.8，Windows 自带），单文件 EXE（约 75 KB），无任何运行时依赖、无需 Node/浏览器。

## 使用

双击运行 `singbox-ui.exe`。

- 界面：深色简洁风格，窗口内直接显示 HTTP / SOCKS5 地址（可一键复制）和当前节点
- 有节点时启动即自动开代理；没有节点时点「导入节点」
- 导入节点：粘贴分享链接（可多行 / 整段 base64 订阅）、或填订阅链接点「抓取订阅」、或点「从 v2rayN 当前配置导入」
- 节点列表：点「使用」或直接点该行即可切换节点（selector + clash API，无需重启进程）；「测速」测延迟；「删除」
- 右上「启动 / 停止 / 重启」；「设置」可改端口、监听地址、日志等级、本地 DNS、测速 URL
- 关闭窗口即退出并停止代理

默认端口：

| 用途 | 地址 |
| --- | --- |
| HTTP 代理 | `127.0.0.1:28081` |
| SOCKS5 代理 | `127.0.0.1:28082` |
| Clash API（内部测速/切换用） | `127.0.0.1:28083` |

## 与 v2rayN 的隔离（不冲突）

| 项目 | v2rayN | 本程序 |
| --- | --- | --- |
| sing-box 可执行文件 | `v2rayN/bin/sing_box/sing-box.exe` | `bin/sing-box.exe`（独立副本） |
| 代理端口 | 6677 | 28081（HTTP） / 28082（SOCKS5） |
| clash api 端口 | 6682 | 28083 |
| 配置 / cache.db | v2rayN 目录 | `data/` 目录 |
| 进程管理 | — | 只按自己的 PID 启停（`Kill()` / `taskkill /PID`），**绝不按镜像名杀进程** |
| 多开 | — | 单实例互斥锁，重复启动会提示「已在运行」 |

若本程序被强制结束而留下 sing-box 子进程：`data/singbox.pid` 记录其 PID，下次启动会先用 WMI 校验该进程命令行确实指向本程序的 `data/config.json`，校验通过才按 PID 清理，否则放行，不会误杀 v2rayN。

两套可同时运行，互不影响。

## 支持的节点类型

- `vmess://`（tcp / ws / grpc / h2 / httpupgrade，tls）
- `vless://`（tcp / ws / grpc / h2 / httpupgrade，tls / reality，flow）
- `trojan://`（tcp / ws / grpc / h2，tls / reality）
- `ss://`（SIP002 与旧格式，obfs-local / v2ray-plugin）
- `hysteria2://` / `hy2://`（salamander obfs、mport 端口跳跃）
- `tuic://`（v5，congestion_control / udp_relay_mode / alpn）
- `anytls://`
- 整段 base64 订阅、订阅 URL 抓取、sing-box 出站 JSON、从 v2rayN 当前配置导入

不支持（会提示无效）：`ssr://`、`socks://`、`kcp/quic/xhttp` 传输。

## 目录结构

```
singbox-ui/
├─ singbox-ui.exe      # 主程序（约 75 KB，.NET Framework 4.8，系统自带）
├─ app/                # C# 源码
│  ├─ Program.cs       # 入口、DPI、单实例互斥
│  ├─ MainForm.cs      # 主窗口
│  ├─ NodeListPanel.cs # 自绘节点列表
│  ├─ ImportForm.cs    # 导入对话框
│  ├─ SettingsForm.cs  # 设置对话框
│  ├─ Core.cs          # 配置生成 / 进程管理 / clash API / 持久化
│  ├─ Parser.cs        # 分享链接解析
│  ├─ Models.cs        # JSON 帮助类与数据模型
│  ├─ Ui.cs            # 主题、圆角绘制、控件工厂
│  ├─ app.manifest / app.ico
│  ├─ make-icon.ps1    # 生成图标
│  └─ build.cmd        # 用系统自带 csc.exe 编译
├─ bin/sing-box.exe    # 独立副本
└─ data/               # nodes.json / settings.json / config.json / cache.db / singbox.log / singbox.pid
```

## 重新编译

```
cd app
build.cmd
```

需要系统自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（Windows 10/11/Server 均内置），无需安装 VS 或 SDK。

## 换 sing-box 版本

把新的 `sing-box.exe` 覆盖到 `bin/sing-box.exe`（需带 `with_clash_api` 标签，官方 release 默认包含）。
若 `bin/` 下没有，程序启动时会尝试从 v2rayN 目录复制一份，或可用环境变量 `SINGBOX_BIN` 指定。
