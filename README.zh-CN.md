<h1><img src="assets/readme-heading-icon.png" width="30" height="38" align="absmiddle" alt=""> Codex Token Viewer</h1>

[English](README.md) · [下载 Windows x64 便携版](https://github.com/hsia-tools/codex-token-viewer/releases)

Codex Token Viewer 是一款 Codex 用量统计工具。悬浮条在窗口顶部显示上下文占用、Token 明细、缓存命中率和输出速度，并随当前对话自动更新。Codex 返回额度数据时，你还能看到 5 小时和周额度的剩余比例及重置倒计时。

## 效果预览

**悬浮统计条（示例数据）**

| 浅色主题 | 深色主题 |
| :---: | :---: |
| <a href="assets/previews/usage-bar-light-zh-CN.png"><img src="assets/previews/usage-bar-light-zh-CN.png" width="420" alt="浅色悬浮条显示额度、可用重置次数、上下文占用、累计 Token、缓存命中率和输出速度"></a> | <a href="assets/previews/usage-bar-zh-CN.png"><img src="assets/previews/usage-bar-zh-CN.png" width="420" alt="深色悬浮条显示同一组示例指标"></a> |

**当前会话**

| 浅色主题 | 深色主题 |
| :---: | :---: |
| <a href="assets/previews/detail-panel-light-zh-CN.png"><img src="assets/previews/detail-panel-light-zh-CN.png" width="420" alt="浅色当前会话面板显示上下文占用、额度倒计时和 Token 明细"></a> | <a href="assets/previews/detail-panel-zh-CN.png"><img src="assets/previews/detail-panel-zh-CN.png" width="420" alt="深色当前会话面板显示上下文占用、额度倒计时和 Token 明细"></a> |

**逐轮明细与单次请求**

| 浅色主题 | 深色主题 |
| :---: | :---: |
| <a href="assets/previews/turn-details-light-zh-CN.png"><img src="assets/previews/turn-details-light-zh-CN.png" width="420" alt="浅色逐轮明细显示三次模型请求与两个额度窗口的观察变化"></a> | <a href="assets/previews/turn-details-zh-CN.png"><img src="assets/previews/turn-details-zh-CN.png" width="420" alt="深色逐轮明细显示三次模型请求与两个额度窗口的观察变化"></a> |

**用量历史**

| 浅色主题 | 深色主题 |
| :---: | :---: |
| <a href="assets/previews/usage-history-light-zh-CN.png"><img src="assets/previews/usage-history-light-zh-CN.png" width="420" alt="浅色用量历史显示七天 Token 趋势和分模型用量"></a> | <a href="assets/previews/usage-history-zh-CN.png"><img src="assets/previews/usage-history-zh-CN.png" width="420" alt="深色用量历史显示七天 Token 趋势和分模型用量"></a> |

<details>
<summary>上下文压缩与额度读数的悬停提示</summary>

| 上下文压缩 | 额度读数时间与来源 |
| :---: | :---: |
| <a href="assets/previews/context-compaction-light-zh-CN.png"><img src="assets/previews/context-compaction-light-zh-CN.png" width="300" alt="浅色上下文占用悬停卡片显示最近的压缩时间"></a> | <a href="assets/previews/quota-reading-light-zh-CN.png"><img src="assets/previews/quota-reading-light-zh-CN.png" width="300" alt="浅色周额度悬停卡片显示会话日志和本地备用快照各自的时间"></a> |
| <a href="assets/previews/context-compaction-zh-CN.png"><img src="assets/previews/context-compaction-zh-CN.png" width="300" alt="深色上下文占用悬停卡片显示最近的压缩时间"></a> | <a href="assets/previews/quota-reading-zh-CN.png"><img src="assets/previews/quota-reading-zh-CN.png" width="300" alt="深色周额度悬停卡片显示会话日志和本地备用快照各自的时间"></a> |

</details>

## 安装与运行

需要 Windows x64、.NET Framework 4.8 或更高版本，以及 Codex 桌面端。使用普通 Windows 用户权限即可运行。额度数据来自同一 Windows 用户下的 Codex 登录，悬浮条会直接使用这份登录状态。

1. 从 Release 的附件中下载 Windows x64 便携 ZIP，完整解压到一个会长期保留的文件夹。
2. 双击 `CodexTokenViewer.exe`。在 Windows 右下角通知区域或「显示隐藏图标」中可找到薄荷绿仪表图标。程序会等待 Codex 打开并切到前台。
3. 悬停查看各项明细。点击任一个额度图标打开详情，或点击「累计 Token」直接进入逐轮明细。再次点击已选指标或按 `Esc` 收起。

### 登录启动与 Codex 窗口

首次运行时，程序会给当前用户添加 Windows 启动快捷方式。以后每次登录 Windows，后台监听会自动启动。右键托盘图标可切换「登录 Windows 时启动」，有勾表示启动快捷方式已存在。关闭后会记住设置。

Codex 切到前台时，悬浮条会自动出现。之后点击另一块屏幕上的应用或打开 Windows 托盘时，只要 Codex 窗口仍可见且没有被其他应用窗口遮挡，悬浮条就会留在原位。Codex 被遮挡或最小化时，悬浮条会隐藏。关闭最后一个 Codex 窗口时，悬浮条和额度连接都会关闭，托盘图标仍可使用，后台监听会等待下次打开 Codex。

### 升级、停用和移除

- **升级或移动。** 先退出当前版本，再双击新目录里的 EXE。此版本可通过托盘菜单中的「退出 Codex Token Viewer」结束。已有的启动项会更新到新位置。
- **停用登录启动。** 在托盘菜单中取消勾选「登录 Windows 时启动」。要同时停止正在运行的监听，再选择「退出 Codex Token Viewer」。
- **移除。** 先停用登录启动，再退出程序并删除解压目录。

## 统计条显示什么

| 指标 | 含义 |
| --- | --- |
| 5 小时额度和周额度 | 服务端返回的各窗口剩余额度、已用比例、重置时间和倒计时 |
| 可用重置次数 | Codex 提供的可用次数，以及返回的可用记录中最早的到期时间 |
| 上下文 | 已用 Token 和模型的上下文总容量 |
| 累计 Token | 会话累计和最近调用的输入、缓存、输出及推理用量 |
| 缓存命中率 | 缓存命中的输入 Token 除以总输入 Token |
| 输出速度 | 当前会话最近一次可用的 `tok/s` 估算值 |

悬浮条、悬停卡片和详情跟随 Codex 的主题和界面语言。托盘菜单初始采用 Windows 的主题和显示语言，读取到 Codex 设置后自动跟随。关闭 Codex 后，托盘沿用本次运行中最近读取的设置。Windows 启用高对比度时，托盘菜单使用系统样式。支持简体中文和英文，其他语言暂用英文。

## 逐轮明细、用量历史和上下文压缩

- **逐轮明细。** 点击悬浮条的「累计 Token」，查看当前会话的轮次。默认展开最新一轮，显示模型、整轮耗时和 Token 明细。有逐请求记录时，可以展开「单次请求」查看每次模型调用。5 小时和周额度各自取得同一重置周期的前后读数时，会显示剩余额度的「观察变化」。会话日志缺少读数时，可用悬浮条在轮次开始前或结束后成功取得的同窗口读数补齐。这些备用快照保存在本机，重启后仍可使用。悬停在额度变化卡片上，可分别查看前后读数的本机时间和来源。
- **用量历史。** 点击悬浮条上的任一个额度图标，再选「用量历史」。可切换今天、近 7 天、近 30 天，查看累计 Token、按日趋势，以及各模型的 Token 和缓存命中率。选择图中的柱子可查看对应日期的精确用量。
- **上下文压缩。** 将鼠标悬停在悬浮条的「上下文」指标上，或用键盘将焦点移到该指标，即可查看本地日志记录的最近 5 次压缩时间。

用量历史按 Windows 本机时区，汇总同一 Codex 数据目录下的桌面端、CLI 及已归档会话。结果取决于本机留存的用量记录，账号额度仍以悬浮条显示的服务端数据为准。

## 位置与操作

拖动左侧点阵手柄可调整位置，手柄获得焦点时可用方向键微调。托盘菜单中的「恢复顶部居中」可随时重置位置，Codex 关闭时也可使用。

## 常见问题

- **悬浮条没出现。** 把 Codex 桌面窗口切到前台，再运行 `CodexTokenViewer.exe`。如果登录 Windows 后没有自动启动，检查托盘菜单中的「登录 Windows 时启动」，以及 Windows「设置 → 应用 → 启动」中是否已启用这项程序。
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
