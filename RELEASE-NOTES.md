# Codex Token Viewer v0.3.0 for Windows x64

- Click **Total tokens** to inspect the current session's turns. The latest turn opens by default, with individual model requests available on demand.
- Open **Usage history** from the quota panel to see daily token usage and a per-model breakdown for today, the last 7 days, or the last 30 days.
- Hover over **Context** to see recent context compactions. In turn details, hover over a quota change to see the time and source of both readings. Local backup snapshots can fill gaps in the session log after a restart.
- Fixed Windows sign-in startup when an existing shortcut points to a renamed portable build. The viewer retries when Windows briefly holds the shortcut open.

To upgrade, quit the current viewer from its tray menu, extract `CodexTokenViewer-v0.3.0-windows-x64.zip` to a folder you plan to keep, and open `CodexTokenViewer.exe`. [Screenshots and installation](https://github.com/hsia-tools/codex-token-viewer/tree/v0.3.0#preview)

## 简体中文

- 点击「累计 Token」可查看当前会话的逐轮明细。默认展开最新一轮，按需查看单次模型请求。
- 从额度详情打开「用量历史」，查看今天、近 7 天或近 30 天的每日 Token 用量和分模型统计。
- 悬停在「上下文」上可查看最近的压缩记录。悬停在逐轮明细的额度变化卡片上，可查看前后读数的时间和来源。本地备用快照在重启后仍可补齐会话日志。
- 修复旧启动快捷方式指向带后缀的便携版时，无法切换「登录 Windows 时启动」的问题。Windows 短暂占用快捷方式时会自动重试。

升级时，从托盘菜单退出当前版本，把 `CodexTokenViewer-v0.3.0-windows-x64.zip` 解压到固定目录，再打开 `CodexTokenViewer.exe`。[截图和安装步骤](https://github.com/hsia-tools/codex-token-viewer/blob/v0.3.0/README.zh-CN.md#效果预览)
