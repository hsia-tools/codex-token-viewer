# Codex Token Viewer

[简体中文](README.zh-CN.md) · [Windows x64 downloads](https://github.com/hsia-tools/codex-token-viewer/releases)

An independent Windows desktop companion that puts a small, transparent usage bar at the top of the Codex window. It follows the active conversation and hides when you switch away or minimize Codex.

## Install and run

Requires Windows x64, .NET Framework 4.8 or newer, and the Codex desktop app. Run the viewer as a regular Windows user. Sign in to Codex under the same Windows user to display account quotas. The viewer uses that sign-in automatically.

1. Download the Windows x64 portable ZIP from the release assets and extract all files into a folder you plan to keep.
2. Double-click `CodexTokenViewer.exe`, then open Codex and bring it to the foreground. If the viewer starts first, it waits for the Codex window.
3. Hover over a metric for its breakdown. Click either quota metric to open the details panel. Click it again or press `Esc` to close the panel.

### Follow Codex automatically

For automatic startup, exit any running copy using **Quit HUD** in the bar's right-click menu. Open PowerShell in the extracted folder and run the following command once as your regular Windows user.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

The script starts the watcher immediately and adds a shortcut to your Windows Startup folder for future sign-ins. The bar appears when Codex opens and comes to the foreground. When the last Codex window closes, the bar closes and its quota connection ends. The watcher stays in the background so the bar can return the next time you open Codex.

### Update, disable startup, or remove

- **Update or move.** With Codex in the foreground, right-click the bar and select **Quit HUD**. Extract the new ZIP or move the installation. If you enabled automatic startup, run `autostart.ps1` again from the new folder to update the shortcut.
- **Disable future startup.** Run the following command in the folder the shortcut currently points to. To stop the running watcher as well, right-click the bar and select **Quit HUD**.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1 -Disable
```

- **Remove.** Disable startup if enabled, quit the viewer, then delete the extracted folder.

## What the bar shows

| Metric | What it measures |
| --- | --- |
| 5-hour and weekly quotas | Remaining allowance, usage, and reset timing for each window when Codex supplies them |
| Available quota resets | Remaining earned resets and the earliest expiry among the available records Codex returns |
| Context | Tokens currently in context and the model's context capacity |
| Total tokens | Session totals and the latest call's input, cache, output, and reasoning counts |
| Cache hit rate | Cached input tokens divided by total input tokens |
| Output speed | The most recent usable estimate in tokens per second |

The bar, tooltips, details, and context menu follow the Codex theme and interface language. The available languages are English and Simplified Chinese. Auto-detect uses the Windows display language. Other languages fall back to English.

## Position and controls

Drag the dotted handle to move the bar. Use the arrow keys while the handle has focus to fine-tune its position. The context menu can recenter the bar at the top or quit the viewer. Use the Refresh button in the details panel to request current data.

## Troubleshooting

- **The bar is missing.** Bring the Codex desktop app to the foreground and run `CodexTokenViewer.exe`. If you recently moved or updated the files, run the startup command again from the current folder.
- **Some metrics show a dash.** Quota windows and reset credits are shown as returned for the signed-in account. Context and Token metrics require local usage records for the selected conversation.
- **The viewer cannot find the Codex CLI.** Start the viewer with the full path to `codex.exe`. The optional `--thread` argument pins a single session when needed.

```powershell
.\CodexTokenViewer.exe --codex "C:\Path\To\codex.exe"
.\CodexTokenViewer.exe --thread "<session-id>"
```

## Data and compatibility

The viewer reads local Codex desktop activity logs to identify the selected conversation and local session JSONL usage events for token counts and timing. It uses the [Codex App Server](https://learn.chatgpt.com/docs/app-server) for session metadata, desktop settings, and account quota. It displays or stores no chat text. The viewer saves its position for the current user.

Quotas are refreshed about every 45 seconds, and their countdowns update each second. The bar and details show the available quota reset count when Codex provides it. Expiry appears in the reset tooltip and details when available. Missing quota data appears as a dash. Cloud-only sessions may lack local token details, and a change to the Codex desktop log format may affect session following.

Speed is estimated from measured model output, including reasoning when available. Samples shorter than 200 ms are skipped to avoid inflated estimates. The last valid reading is kept for that conversation.

## Build from source

From the repository root on Windows x64, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The script uses the .NET Framework C# compiler and WPF assemblies to produce `CodexTokenViewer.exe` in the repository root. Close the viewer before rebuilding over the running executable if Windows has locked the file.

## License

[MIT](LICENSE)
