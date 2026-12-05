# Codex Token Viewer

[简体中文](README.zh-CN.md) · [Windows x64 downloads](https://github.com/GavinHsia/codex-token-viewer/releases)

An independent Windows desktop companion that puts a small, transparent usage bar at the top of the Codex window. It follows the active conversation and hides when you switch away or minimize Codex.

## Quick start

1. Download the Windows x64 ZIP from [Releases](https://github.com/GavinHsia/codex-token-viewer/releases) and extract it to a folder.
2. Run `CodexTokenViewer.exe` and bring the Codex desktop window to the foreground.
3. Hover over a metric for its breakdown. Click the weekly quota metric to open the details panel. Click it again or press `Esc` to close the panel.

Requires Windows x64, .NET Framework 4.8 or newer, and the Codex desktop app. The viewer uses the current Windows user's Codex sign-in for quota data. Run it as a regular Windows user.

## What the bar shows

| Metric | What it measures |
| --- | --- |
| Weekly quota | Remaining weekly allowance, reset time, and countdown when Codex supplies them |
| Context | Tokens currently in context and the model's context capacity |
| Total tokens | Session totals and the latest call's input, cache, output, and reasoning counts |
| Cache hit rate | Cached input tokens divided by total input tokens |
| Output speed | The most recent usable estimate in tokens per second |

The bar, tooltips, details, and context menu follow the Codex theme and interface language. The available languages are English and Simplified Chinese. Auto-detect uses the Windows display language. Other languages fall back to English.

## Position and startup

Drag the dotted handle to move the bar. Use the arrow keys while the handle has focus to fine-tune its position. The context menu can recenter the bar at the top or quit the viewer. Use the session selector in the details panel to pin a conversation, or the Refresh button to request current data.

To opt in to starting the viewer at Windows sign-in, open PowerShell in the extracted folder and run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1
```

To remove that startup shortcut, run the script from the same installation with `-Disable`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\autostart.ps1 -Disable
```

If automatic CLI discovery fails, pass the path to `codex.exe`. To pin a session on launch, pass its ID:

```powershell
.\CodexTokenViewer.exe --codex "C:\Path\To\codex.exe"
.\CodexTokenViewer.exe --thread "<session-id>"
```

## Data and compatibility

The viewer reads local Codex desktop activity logs to identify the selected conversation and local session JSONL usage events for token counts and timing. It uses the [Codex App Server](https://learn.chatgpt.com/docs/app-server) for session metadata, desktop settings, and account quota. It displays or stores no chat text. The viewer saves its position for the current user.

The weekly quota is refreshed about every 45 seconds, and the countdown updates each second. Missing data appears as a dash. Cloud-only sessions may lack local token details, and a change to the Codex desktop log format may affect session following.

Speed is estimated from measured model output, including reasoning when available. Samples shorter than 200 ms are skipped to avoid inflated estimates. The last valid reading is kept for that conversation.

## Build from source

From the repository root on Windows x64, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The script uses the .NET Framework C# compiler and WPF assemblies to produce `CodexTokenViewer.exe` in the repository root. Close the viewer before rebuilding over the running executable if Windows has locked the file.

## License

[MIT](LICENSE)
