<h1><img src="assets/readme-heading-icon.png" width="30" height="38" align="absmiddle" alt=""> Codex Token Viewer</h1>

[简体中文](README.zh-CN.md) · [Windows x64 downloads](https://github.com/hsia-tools/codex-token-viewer/releases)

Codex Token Viewer is a usage tracker for Codex. The bar at the top of the Codex window follows the active conversation and shows context usage, token breakdowns, cache hit rate, and output speed. When Codex provides quota data, the bar also shows remaining 5-hour and weekly allowances and their reset countdowns.

## Preview

**Usage bar with sample data**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/usage-bar-light-en.png"><img src="assets/previews/usage-bar-light-en.png" width="420" alt="Light usage bar showing quota, available resets, context usage, total tokens, cache hit rate, and output speed"></a> | <a href="assets/previews/usage-bar-en.png"><img src="assets/previews/usage-bar-en.png" width="420" alt="Dark usage bar showing the same sample metrics"></a> |

**Tray menu**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/tray-menu-light-en.png"><img src="assets/previews/tray-menu-light-en.png" width="300" alt="Light tray menu with Recenter at top, Start at Windows sign-in, and Quit Codex Token Viewer"></a> | <a href="assets/previews/tray-menu-en.png"><img src="assets/previews/tray-menu-en.png" width="300" alt="Dark tray menu with the same actions and startup checked"></a> |

**Expanded details in both themes (same sample data)**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/detail-panel-light-en.png"><img src="assets/previews/detail-panel-light-en.png" width="420" alt="Light details panel showing 5-hour and weekly reset countdowns and token breakdowns"></a> | <a href="assets/previews/detail-panel-en.png"><img src="assets/previews/detail-panel-en.png" width="420" alt="Dark details panel showing the same reset countdowns and token breakdowns"></a> |

## Install and run

Requires Windows x64, .NET Framework 4.8 or newer, and the Codex desktop app. Run the viewer as a regular Windows user. Sign in to Codex under the same Windows user to display account quotas. The viewer uses that sign-in automatically.

1. Download the Windows x64 portable ZIP from the release assets and extract all files into a folder you plan to keep.
2. Double-click `CodexTokenViewer.exe`. Look for the mint gauge icon in the Windows notification area or under **Show hidden icons**. The viewer waits for Codex to open and come to the foreground.
3. Hover over a metric for its breakdown. Click either quota metric to open the details panel. Click it again or press `Esc` to close the panel.

### Startup and Codex windows

On first run, the viewer adds its shortcut to the current user's Windows Startup folder. At future Windows sign-ins, the watcher starts automatically. Right-click the tray icon and toggle **Start at Windows sign-in**. The checkmark indicates an existing startup shortcut. The viewer remembers when you turn it off.

The bar appears when Codex comes to the foreground. It stays visible when you click an app on another monitor or open the Windows notification area, as long as the Codex window stays visible and unobstructed by other app windows. The bar hides when Codex is covered or minimized. Closing the last Codex window closes the bar and its quota connection. The tray icon stays available while the watcher waits for Codex to open again.

### Update, disable startup, or remove

- **Update or move.** Exit the current viewer before double-clicking the EXE in its new folder. To exit this version, select **Quit Codex Token Viewer** from the tray menu. An existing viewer startup shortcut will point to the new location.
- **Disable future startup.** Turn off **Start at Windows sign-in** in the tray menu. To stop the running watcher as well, select **Quit Codex Token Viewer**.
- **Remove.** Turn off startup, quit the viewer, then delete the extracted folder.

## What the bar shows

| Metric | What it measures |
| --- | --- |
| 5-hour and weekly quotas | Remaining allowance, usage, and reset timing for each window when Codex supplies them |
| Available quota resets | Remaining earned resets and the earliest expiry among the available records Codex returns |
| Context | Tokens currently in context and the model's context capacity |
| Total tokens | Session totals and the latest call's input, cache, output, and reasoning counts |
| Cache hit rate | Cached input tokens divided by total input tokens |
| Output speed | The most recent usable estimate in tokens per second |

The bar, tooltips, and details follow the Codex theme and interface language. The tray menu starts with the Windows theme and display language, then uses the Codex settings once available. While Codex is closed, it retains the last settings read during this run. With Windows high contrast enabled, the tray menu uses the system styling. Supported languages are English and Simplified Chinese. Other languages fall back to English.

## Position and controls

Drag the dotted handle to move the bar. Use the arrow keys while the handle has focus to fine-tune its position. Choose **Recenter at top** from the tray menu to reset its position, including when Codex is closed. Use the Refresh button in the details panel to request current data.

## Troubleshooting

- **The bar is missing.** Bring the Codex desktop app to the foreground and run `CodexTokenViewer.exe`. If the viewer fails to start after Windows sign-in, check **Start at Windows sign-in** in its tray menu and check that Windows has enabled the viewer under **Settings → Apps → Startup**.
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
