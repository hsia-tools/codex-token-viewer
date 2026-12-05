# Codex Token Viewer

[English](README.md) · [下载 Windows x64 便携版](https://github.com/hsia-tools/codex-token-viewer/releases)

Codex Token Viewer 是一个独立的 Windows 桌面用量工具。它在 Codex 窗口顶部显示透明统计条，自动跟随当前对话。切换到其他应用或最小化 Codex 时，统计条会隐藏。

## 安装与运行

需要 Windows x64、.NET Framework 4.8 或更高版本，以及 Codex 桌面端。使用普通 Windows 用户权限即可运行。额度数据来自同一 Windows 用户下的 Codex 登录，悬浮条会直接使用这份登录状态。

1. 从 Release 的附件中下载 Windows x64 便携 ZIP，完整解压到一个会长期保留的文件夹。
2. 双击 `CodexTokenViewer.exe`，打开 Codex 并切到前台。先启动悬浮条程序时，它会在后台等待 Codex 窗口出现。
3. 悬停查看各项明细。点击任一个额度图标打开详情，再点一次或按 `Esc` 收起。

### 随 Codex 自动启停

如果悬浮条正在运行，先在右键菜单中选择「退出悬浮条」。再用普通 Windows 用户权限在解压目录打开 PowerShell，执行一次以下命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

脚本会立即启动后台监听，并为当前用户添加 Windows 登录启动项。以后打开 Codex 并切到前台，悬浮条会自动出现。关闭最后一个 Codex 窗口时，悬浮条和额度连接都会关闭，后台监听会等待下次打开 Codex。

### 升级、停用和移除

- **升级或移动。** 将 Codex 切到前台，右键悬浮条并选择「退出悬浮条」。解压新版或移动安装目录后，如果此前启用了自动启动，请在新目录再次运行 `autostart.ps1` 更新启动项。
- **停用登录启动。** 在当前启动项指向的目录中执行下面的命令。要同时停止已经运行的监听，右键选择「退出悬浮条」。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1 -Disable
```

- **移除。** 如果已启用自动启动，请先停用，再退出悬浮条并删除解压目录。

## 统计条显示什么

| 指标 | 含义 |
| --- | --- |
| 5 小时额度和周额度 | 服务端返回的各窗口剩余额度、已用比例、重置时间和倒计时 |
| 可用重置次数 | Codex 提供的可用次数，以及返回的可用记录中最早的到期时间 |
| 上下文 | 已用 Token 和模型的上下文总容量 |
| 累计 Token | 会话累计和最近调用的输入、缓存、输出及推理用量 |
| 缓存命中率 | 缓存命中的输入 Token 除以总输入 Token |
| 输出速度 | 当前会话最近一次可用的 `tok/s` 估算值 |

悬浮条、悬停卡片、详情和右键菜单都跟随 Codex 的主题和界面语言，支持简体中文和英文。选择自动检测时采用 Windows 显示语言，其他语言暂用英文。

## 位置与操作

拖动左侧点阵手柄可调整位置，手柄获得焦点时可用方向键微调。右键菜单可恢复顶部居中或退出。点击详情中的「刷新」可重新读取数据。

## 常见问题

- **悬浮条没出现。** 把 Codex 桌面窗口切到前台，再运行 `CodexTokenViewer.exe`。如果刚移动目录或更新版本，请在当前目录重新执行自动启动命令。
- **部分指标显示横线。** 额度窗口和重置次数取决于 Codex 为当前登录账号返回的数据。上下文和 Token 指标需要当前对话有本地用量记录。
- **找不到 Codex CLI。** 启动时可传入 `codex.exe` 的完整路径。有需要时也可通过 `--thread` 固定会话。

```powershell
.\CodexTokenViewer.exe --codex "C:\Path\To\codex.exe"
.\CodexTokenViewer.exe --thread "<会话 ID>"
```

## 数据来源和兼容性

悬浮条读取 Codex 桌面本地活动日志来识别当前对话，并从本地 JSONL 会话记录中提取 Token 和生成时长。会话元数据、桌面设置和账号额度通过 [Codex App Server](https://learn.chatgpt.com/docs/app-server) 读取。悬浮条不会显示或保存聊天正文，位置设置保存在当前用户的本机目录。

额度约每 45 秒刷新，重置倒计时每秒更新。Codex 提供可用重置次数时，悬浮条和详情都会显示，悬停和详情可查看到期时间。缺失的额度用横线表示。只有云端数据的会话可能没有本地 Token 明细，Codex 桌面端的日志格式变化也可能影响会话跟随。

输出速度按有计时记录的模型输出估算，有推理 Token 时会计入。低于 200 毫秒的样本会跳过，以免短回复把读数拉高。已有的最近一次有效读数会保留。

## 从源码构建

在 Windows x64 上，从仓库根目录运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本使用 .NET Framework 自带的 C# 编译器以及 WPF 程序集，生成同目录下的 `CodexTokenViewer.exe`。若正在运行的程序占用了该文件，退出后再重新构建。

## 许可证

[MIT](LICENSE)
