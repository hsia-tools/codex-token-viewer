# Codex Token Viewer v0.2.1 for Windows x64

The viewer now has a Windows tray icon. Right-click it to recenter the bar, toggle **Start at Windows sign-in**, or quit, even while Codex is closed. On first run the viewer adds a startup shortcut for the current user. Turning startup off is remembered.

The tray menu follows the Codex light or dark theme and supports English and Simplified Chinese. It retains the last settings it read while the viewer continues running after Codex closes. When the Windows notification area takes focus, the bar stays visible while its Codex window remains the frontmost application in that area.

## Install and run

1. On Windows x64 with .NET Framework 4.8 or newer, download `CodexTokenViewer-v0.2.1-windows-x64.zip` from the release assets and extract it to a folder you plan to keep.
2. Double-click `CodexTokenViewer.exe` as a regular Windows user. Open the Codex desktop app, sign in under the same Windows user for account quotas, and bring Codex to the foreground.
3. Look for the mint gauge in the Windows notification area or under **Show hidden icons**. If upgrading from v0.2.0, select **Quit HUD** from the old bar before launching the new EXE. The viewer updates an existing startup shortcut automatically.

The bar closes and releases its quota connection when the last Codex window closes. The tray icon remains available. To remove the viewer, turn off **Start at Windows sign-in** from the tray menu, select **Quit Codex Token Viewer**, then delete the extracted folder. [Full instructions and troubleshooting](https://github.com/hsia-tools/codex-token-viewer#install-and-run)

## 简体中文

新增 Windows 托盘图标。即使 Codex 没有打开，也可以右键托盘图标恢复顶部居中、切换「登录 Windows 时启动」或退出。首次运行会为当前用户添加启动快捷方式，之后会记住手动关闭的设置。

托盘菜单跟随 Codex 的浅色或深色主题，支持简体中文和英文。关闭 Codex 后，只要 Viewer 仍在运行，托盘菜单就会沿用最近读取的设置。Windows 托盘接管焦点时，只要原来的 Codex 窗口仍在其屏幕区域最前方，悬浮条就会保持可见。

1. 在装有 .NET Framework 4.8 或更高版本的 Windows x64 上，从发布附件下载 `CodexTokenViewer-v0.2.1-windows-x64.zip`，并完整解压到固定目录。
2. 以普通用户双击 `CodexTokenViewer.exe`。在同一 Windows 用户下打开并登录 Codex 桌面端，再把 Codex 切到前台。
3. 在 Windows 右下角通知区域或「显示隐藏图标」中找到薄荷绿仪表图标。从 v0.2.0 升级时，先在旧版悬浮条的右键菜单中选择「退出悬浮条」，再启动新版 EXE。已有的启动项会自动更新到新位置。

关闭最后一个 Codex 窗口时，悬浮条会收起并断开额度连接，托盘图标仍可使用。要移除程序，先在托盘菜单中取消勾选「登录 Windows 时启动」，再选择「退出 Codex Token Viewer」并删除解压目录。[完整步骤和常见问题](https://github.com/hsia-tools/codex-token-viewer/blob/main/README.zh-CN.md#安装与运行)
