# Codex Token Viewer v0.2.0 for Windows x64

Codex Token Viewer follows the active Codex conversation. The overlay shows context, token usage, cache hit rate, output speed, and the account quotas Codex returns, including 5-hour and weekly countdowns and available quota resets when provided. It supports English and Simplified Chinese and follows the Codex theme.

## Install and run

1. Use Windows x64 with .NET Framework 4.8 or newer and the Codex desktop app. Sign in to Codex under the same Windows user to see account quotas.
2. Download `CodexTokenViewer-v0.2.0-windows-x64.zip` from the release assets and extract all files into a folder you plan to keep. Run `CodexTokenViewer.exe` as a regular Windows user and bring Codex to the foreground.
3. To enable automatic startup, quit any running viewer, open PowerShell in the extracted folder, and run the command below once.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

The script starts a watcher now and at each Windows sign-in. The bar appears when Codex comes to the foreground. Closing the last Codex window closes the bar and its quota connection. The watcher waits for Codex to open again.

To update or move the viewer, quit it first and rerun the startup command in the new folder if you enabled it previously. To remove the Startup shortcut, run the same command with `-Disable` from the folder it points to. Right-click the bar and choose **Quit HUD** to stop the running watcher. You can then delete the extracted folder. [Full instructions and troubleshooting](https://github.com/hsia-tools/codex-token-viewer#install-and-run)

## 简体中文

悬浮条自动跟随 Codex 当前对话，显示上下文、Token 用量、缓存命中率、输出速度，以及 Codex 为当前账号返回的额度。账号提供相应数据时，可查看 5 小时和周额度倒计时、可用重置次数和到期时间。界面支持简体中文和英文，并跟随 Codex 主题。

1. 使用 Windows x64、.NET Framework 4.8 或更高版本和 Codex 桌面端。请在同一个 Windows 用户下登录 Codex，以读取账号额度。
2. 从发布附件下载 `CodexTokenViewer-v0.2.0-windows-x64.zip`，完整解压到固定目录。以普通用户运行 `CodexTokenViewer.exe`，再把 Codex 切到前台。
3. 若要自动启动，请先退出正在运行的悬浮条，再在解压目录打开 PowerShell，执行一次以下命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

脚本会立即启动监听，并在以后登录 Windows 时自动启动。Codex 切到前台时悬浮条出现。关闭最后一个 Codex 窗口会收起悬浮条并断开额度连接，后台继续等待 Codex 再次打开。

升级或移动前请先退出悬浮条。若已启用自动启动，在新目录重新执行启动命令即可更新指向。停用时，在当前启动项指向的目录运行同一命令并加上 `-Disable`。右键选择「退出悬浮条」可停止正在运行的监听，随后即可删除解压目录。[完整步骤和常见问题](https://github.com/hsia-tools/codex-token-viewer/blob/main/README.zh-CN.md#安装与运行)
