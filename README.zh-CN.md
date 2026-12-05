# Codex Token Viewer

[English](README.md) · [下载 Windows x64 便携版](https://github.com/GavinHsia/codex-token-viewer/releases)

Codex Token Viewer 是一个独立的 Windows 桌面用量工具。它在 Codex 窗口顶部显示透明统计条，自动跟随当前对话。切换到其他应用或最小化 Codex 时，统计条会隐藏。

## 快速上手

1. 在 [Releases](https://github.com/GavinHsia/codex-token-viewer/releases) 下载 Windows x64 ZIP，完整解压到一个文件夹。
2. 双击 `CodexTokenViewer.exe`，再把 Codex 桌面窗口切到前台。
3. 悬停查看各项明细。点击周额度打开详情，再点一次或按 `Esc` 收起。

需要 Windows x64、.NET Framework 4.8 或更高版本，以及 Codex 桌面端。悬浮条使用当前 Windows 用户的 Codex 登录读取额度，可用普通用户权限运行。

## 统计条显示什么

| 指标 | 含义 |
| --- | --- |
| 周额度 | 服务端返回的每周剩余额度、重置时间和倒计时 |
| 上下文 | 已用 Token 和模型的上下文总容量 |
| 累计 Token | 会话累计和最近调用的输入、缓存、输出及推理用量 |
| 缓存命中率 | 缓存命中的输入 Token 除以总输入 Token |
| 输出速度 | 当前会话最近一次可用的 `tok/s` 估算值 |

悬浮条、悬停卡片、详情和右键菜单都跟随 Codex 的主题和界面语言，支持简体中文和英文。选择自动检测时采用 Windows 显示语言，其他语言暂用英文。

## 位置和启动

拖动左侧点阵手柄可调整位置，手柄获得焦点时可用方向键微调。右键菜单可恢复顶部居中或退出。在详情中可锁定某个会话，也可以点击「刷新」重新读取数据。

如需在登录 Windows 后启动悬浮条，在解压目录打开 PowerShell 并执行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

要移除启动项，从同一个安装目录运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1 -Disable
```

找不到 Codex CLI 时，可指定 `codex.exe` 路径。也可在启动时指定固定会话：

```powershell
.\CodexTokenViewer.exe --codex "C:\Path\To\codex.exe"
.\CodexTokenViewer.exe --thread "<会话 ID>"
```

## 数据来源和兼容性

悬浮条读取 Codex 桌面本地活动日志来识别当前对话，并从本地 JSONL 会话记录中提取 Token 和生成时长。会话元数据、桌面设置和账号额度通过 [Codex App Server](https://learn.chatgpt.com/docs/app-server) 读取。悬浮条不会显示或保存聊天正文，位置设置保存在当前用户的本机目录。

周额度约每 45 秒刷新，重置倒计时每秒更新。缺失的数据用横线表示。只有云端数据的会话可能没有本地 Token 明细，Codex 桌面端的日志格式变化也可能影响会话跟随。

输出速度按有计时记录的模型输出估算，有推理 Token 时会计入。低于 200 毫秒的样本会跳过，以免短回复把读数拉高。已有的最近一次有效读数会保留。

## 从源码构建

在 Windows x64 上，从仓库根目录运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本使用 .NET Framework 自带的 C# 编译器以及 WPF 程序集，生成同目录下的 `CodexTokenViewer.exe`。若正在运行的程序占用了该文件，退出后再重新构建。

## 许可证

[MIT](LICENSE)
