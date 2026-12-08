<h1><img src="assets/readme-heading-icon.png" width="30" height="38" align="absmiddle" alt=""> Codex Token Viewer</h1>

[简体中文](README.zh-CN.md) · [Windows x64 downloads](https://github.com/hsia-tools/codex-token-viewer/releases)

Codex Token Viewer is a usage tracker for Codex. The bar at the top of the Codex window follows the active conversation and shows context usage, token breakdowns, cache hit rate, and output speed. When Codex provides quota data, the bar also shows remaining 5-hour and weekly allowances and their reset countdowns.

## Preview

**Usage bar with sample data**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/usage-bar-light-en.png"><img src="assets/previews/usage-bar-light-en.png" width="420" alt="Light usage bar showing quota, available resets, context usage, total tokens, cache hit rate, and output speed"></a> | <a href="assets/previews/usage-bar-en.png"><img src="assets/previews/usage-bar-en.png" width="420" alt="Dark usage bar showing the same sample metrics"></a> |

**Current session**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/detail-panel-light-en.png"><img src="assets/previews/detail-panel-light-en.png" width="420" alt="Light current session panel with context usage, quota countdowns, and token breakdown"></a> | <a href="assets/previews/detail-panel-en.png"><img src="assets/previews/detail-panel-en.png" width="420" alt="Dark current session panel with context usage, quota countdowns, and token breakdown"></a> |

**Turn details and individual requests**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/turn-details-light-en.png"><img src="assets/previews/turn-details-light-en.png" width="420" alt="Light turn details with three model requests and two observed quota changes"></a> | <a href="assets/previews/turn-details-en.png"><img src="assets/previews/turn-details-en.png" width="420" alt="Dark turn details with three model requests and two observed quota changes"></a> |

**Usage history**

| Light | Dark |
| :---: | :---: |
| <a href="assets/previews/usage-history-light-en.png"><img src="assets/previews/usage-history-light-en.png" width="420" alt="Light usage history with a seven-day token chart and breakdown by model"></a> | <a href="assets/previews/usage-history-en.png"><img src="assets/previews/usage-history-en.png" width="420" alt="Dark usage history with a seven-day token chart and breakdown by model"></a> |

<details>
<summary>Context compaction and quota reading tooltips</summary>

| Context compactions | Quota reading times and sources |
| :---: | :---: |
| <a href="assets/previews/context-compaction-light-en.png"><img src="assets/previews/context-compaction-light-en.png" width="300" alt="Light context usage tooltip with recent compaction times"></a> | <a href="assets/previews/quota-reading-light-en.png"><img src="assets/previews/quota-reading-light-en.png" width="300" alt="Light weekly quota tooltip with times for a session log and a local backup snapshot"></a> |
| <a href="assets/previews/context-compaction-en.png"><img src="assets/previews/context-compaction-en.png" width="300" alt="Dark context usage tooltip with recent compaction times"></a> | <a href="assets/previews/quota-reading-en.png"><img src="assets/previews/quota-reading-en.png" width="300" alt="Dark weekly quota tooltip with times for a session log and a local backup snapshot"></a> |

</details>

## Install and run

Requires Windows x64, .NET Framework 4.8 or newer, and the Codex desktop app. Run the viewer as a regular Windows user. Sign in to Codex under the same Windows user to display account quotas. The viewer uses that sign-in automatically.

1. Download the Windows x64 portable ZIP from the release assets and extract all files into a folder you plan to keep.
2. Double-click `CodexTokenViewer.exe`. Look for the mint gauge icon in the Windows notification area or under **Show hidden icons**. The viewer waits for Codex to open and come to the foreground.
3. Hover over a metric for its breakdown. Click either quota metric to open the details panel, or click **Total tokens** to go straight to turn details. Click the active metric again or press `Esc` to close the panel.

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

## Turn details, usage history, and context compactions

- **Turn details.** Click **Total tokens** to see the current session's turns. The latest turn opens by default and shows its model, elapsed time, and token breakdown. Expand **Individual requests** to inspect calls when the local log records them. Each quota window shows the observed change in remaining quota when its before and after readings share a reset cycle. The viewer saves successful 5-hour and weekly readings locally to fill gaps in session logs, including after a restart. Hover over a quota change to see the local time and source of each reading.
- **Usage history.** Click either quota metric and select **Usage history**. Choose today, the last 7 days, or the last 30 days to see total tokens, daily activity, and token totals and cache hit rates by model. Select a bar to read that day's exact total.
- **Context compactions.** Hover over the **Context** metric or move keyboard focus to it to see the time of up to five compactions saved in the local session log.

Usage history groups desktop, CLI, and archived sessions from the same local Codex data directory by Windows local date. Coverage depends on which usage records are available locally. The bar shows account quotas from Codex.

## Position and controls

Drag the dotted handle to move the bar. Use the arrow keys while the handle has focus to fine-tune its position. Choose **Recenter at top** from the tray menu to reset its position, including when Codex is closed.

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
