using System;
using System.Collections.Generic;
using System.Globalization;

internal sealed class UiStrings
{
    private static readonly UiStrings Chinese = new UiStrings("zh-CN", 0);
    private static readonly UiStrings English = new UiStrings("en-US", 1);
    private readonly int languageIndex;

    // Each entry is ordered as Simplified Chinese, English.
    private static readonly Dictionary<string, string[]> Translations = new Dictionary<string, string[]> {
        { "Recenter", new[] { "恢复顶部居中", "Recenter at top" } },
        { "QuitViewer", new[] { "退出 Codex Token Viewer", "Quit Codex Token Viewer" } },
        { "StartWithWindows", new[] { "登录 Windows 时启动", "Start at Windows sign-in" } },
        { "StartupUpdateFailed", new[] { "无法更新 Windows 启动项。请检查当前用户的启动文件夹。", "Could not update the Windows startup entry. Check your Startup folder." } },
        { "Move", new[] { "移动统计条", "Move HUD" } },
        { "MoveHint", new[] { "按住手柄拖动，或用方向键微调位置。", "Drag the handle or use the arrow keys to nudge." } },
        { "QuotaAndDetails", new[] { "额度及统计详情", "Quota and usage details" } },
        { "FiveHourLeft", new[] { "5h 剩余", "5h left" } },
        { "FiveHourQuotaLeft", new[] { "5 小时额度剩余", "5-hour quota left" } },
        { "FiveHourShortTitle", new[] { "5 小时额度", "5-hour quota" } },
        { "WeekLeft", new[] { "周剩余", "Week left" } },
        { "WeeklyQuotaLeft", new[] { "周额度剩余", "Weekly quota left" } },
        { "WeeklyShortTitle", new[] { "周额度", "Weekly quota" } },
        { "QuotaUsed", new[] { "已用额度", "Quota used" } },
        { "ResetCreditCount", new[] { "可用重置次数", "Available quota resets" } },
        { "ResetCreditCaption", new[] { "可重置", "Resets" } },
        { "ResetCreditExpiry", new[] { "最早到期", "Next expiry" } },
        { "ResetCreditExpiryUnknown", new[] { "到期时间未提供", "Expiry unavailable" } },
        { "ResetAt", new[] { "重置时间", "Reset time" } },
        { "ResetIn", new[] { "距重置", "Resets in" } },
        { "ResetInValue", new[] { "距重置 {0}", "Resets in {0}" } },
        { "Context", new[] { "上下文", "Context" } },
        { "ContextUsage", new[] { "上下文占用", "Context usage" } },
        { "ContextRemaining", new[] { "剩余 {0}", "{0} left" } },
        { "CompactionCount", new[] { "已压缩 {0} 次", "{0} compacted" } },
        { "UsedTokens", new[] { "已用 Token", "Tokens used" } },
        { "Capacity", new[] { "总容量", "Capacity" } },
        { "TokenDetails", new[] { "Token 明细", "Token details" } },
        { "LastCall", new[] { "最近调用", "Last call" } },
        { "SessionTotal", new[] { "会话累计", "Session total" } },
        { "TotalTokens", new[] { "累计 Token", "Total tokens" } },
        { "TotalShort", new[] { "累计", "Tokens" } },
        { "HitRateShort", new[] { "命中率 {0}", "Hit {0}" } },
        { "CompositionOutput", new[] { "输出/推理", "Output" } },
        { "CacheHitRate", new[] { "缓存命中率", "Cache hit rate" } },
        { "CacheHitRateShort", new[] { "命中率", "Hit rate" } },
        { "WeightedCacheHitRate", new[] { "加权缓存命中率", "Weighted cache hit" } },
        { "CacheHit", new[] { "缓存命中", "Cache hit" } },
        { "CacheFormula", new[] { "命中 Token / 输入 Token", "Cached tokens / input tokens" } },
        { "Speed", new[] { "输出速度", "Speed" } },
        { "OutputSpeed", new[] { "输出速度", "Output speed" } },
        { "SampleSource", new[] { "采样来源", "Source" } },
        { "SampleTime", new[] { "采样时间", "Sample time" } },
        { "Refresh", new[] { "刷新", "Refresh" } },
        { "RefreshData", new[] { "立即刷新数据", "Refresh usage now" } },
        { "UsageDetails", new[] { "用量详情", "Usage details" } },
        { "CurrentSession", new[] { "当前会话", "Current session" } },
        { "UsageHistory", new[] { "用量历史", "Usage history" } },
        { "TurnDetails", new[] { "逐轮明细", "Turns" } },
        { "OpenTurnDetails", new[] { "查看当前会话的逐轮明细", "View turn details for the current session" } },
        { "TurnTitle", new[] { "第 {0} 轮 · {1}", "Turn {0} · {1}" } },
        { "TurnShortTitle", new[] { "第 {0} 轮", "Turn {0}" } },
        { "TurnRunning", new[] { "进行中", "In progress" } },
        { "TurnInterrupted", new[] { "已中断", "Interrupted" } },
        { "TurnDuration", new[] { "耗时 {0:0.#} 秒", "{0:0.#} s elapsed" } },
        { "TurnSpeedEstimate", new[] { "速度估算", "Est. speed" } },
        { "TurnRequestCount", new[] { "{0} 次请求", "{0} requests" } },
        { "TurnRequestList", new[] { "单次请求（{0}）", "Individual requests ({0})" } },
        { "TurnRequestTitle", new[] { "请求 {0} · {1}", "Request {0} · {1}" } },
        { "TurnRequestTokens", new[] { "输入 {0} · 输出 {1} · 缓存 {2}（{3}）", "Input {0} · Output {1} · Cached {2} ({3})" } },
        { "TurnRequestIo", new[] { "入 {0} · 出 {1}", "In {0} · Out {1}" } },
        { "TurnRequestCache", new[] { "缓存 {0}", "Cache {0}" } },
        { "TurnQuotaObserved", new[] { "观察到的额度变化", "Observed quota change" } },
        { "TurnQuotaHint", new[] { "悬停查看读数来源", "Hover for sources" } },
        { "TurnQuotaPoints", new[] { "{0} pp", "{0} pp" } },
        { "Expand", new[] { "展开", "Show" } },
        { "Collapse", new[] { "收起", "Hide" } },
        { "TurnQuotaBefore", new[] { "前读数 · {0}\n{1}", "Before · {0}\n{1}" } },
        { "TurnQuotaAfter", new[] { "后读数 · {0}\n{1}", "After · {0}\n{1}" } },
        { "TurnQuotaSessionLog", new[] { "会话日志", "Session log" } },
        { "TurnQuotaBackup", new[] { "本地备用快照", "Local backup snapshot" } },
        { "TurnLoadMore", new[] { "加载更早轮次", "Load earlier turns" } },
        { "TurnNoLocal", new[] { "当前会话暂无可读的本地记录。", "No local log is available for this session." } },
        { "TurnEmpty", new[] { "本机日志还没有记录此会话的轮次。", "The local log has no turns for this session yet." } },
        { "TurnUnavailable", new[] { "本机会话记录暂时无法读取，稍后可刷新。", "The local log could not be read. Try refreshing in a moment." } },
        { "TurnUsagePending", new[] { "本机日志暂无本轮用量。", "The local log has no usage for this turn yet." } },
        { "TurnLegacy", new[] { "这轮只有累计计数，可查看轮次汇总。", "Only cumulative counts are available for this turn." } },
        { "Today", new[] { "今天", "Today" } },
        { "Last7Days", new[] { "近 7 天", "Last 7 days" } },
        { "Last30Days", new[] { "近 30 天", "Last 30 days" } },
        { "DailyUsage", new[] { "每日用量趋势", "Daily usage" } },
        { "HistoryDayValue", new[] { "{0} · {1} Token", "{0} · {1} tokens" } },
        { "HistoryModel", new[] { "按模型分布", "By model" } },
        { "HistoryRangeNote", new[] { "本机时区汇总", "Local timezone" } },
        { "HistoryLoading", new[] { "正在读取本机用量记录…", "Reading local usage…" } },
        { "HistoryEmpty", new[] { "这段时间没有本机用量记录。", "No local usage recorded for this period." } },
        { "HistoryUnavailable", new[] { "部分文件暂时无法读取。稍后可以刷新。", "Some files could not be read. Try refreshing in a moment." } },
        { "HistoryPartial", new[] { "部分文件暂时无法读取，当前用量可能不完整。", "Some files could not be read. The totals may be incomplete." } },
        { "HistoryScope", new[] { "按本机时区汇总。缓存命中率按有缓存计数的输入加权。", "Uses local dates. Cache hit rate is weighted by input with cache counts." } },
        { "CompactionHistory", new[] { "最近的上下文压缩", "Recent context compactions" } },
        { "CompactionLoading", new[] { "正在读取当前会话记录…", "Reading the current session…" } },
        { "CompactionEmpty", new[] { "本机日志未记录上下文压缩。", "No context compactions recorded in the local log." } },
        { "CompactionUnavailable", new[] { "暂时无法读取压缩记录。", "Compaction history is unavailable." } },
        { "ContextPercent", new[] { "上下文已用百分比", "Context used percentage" } },
        { "WaitingForSession", new[] { "等待会话", "Waiting for a session" } },
        { "ModelUnknown", new[] { "模型暂无记录", "Model unavailable" } },
        { "ReasoningEffort", new[] { "推理强度 · {0}", "Effort · {0}" } },
        { "Effort.none", new[] { "无", "None" } },
        { "Effort.minimal", new[] { "极低", "Minimal" } },
        { "Effort.low", new[] { "低", "Low" } },
        { "Effort.medium", new[] { "中", "Medium" } },
        { "Effort.high", new[] { "高", "High" } },
        { "Effort.xhigh", new[] { "极高", "Extra high" } },
        { "Effort.max", new[] { "最高", "Max" } },
        { "Effort.ultra", new[] { "超高", "Ultra" } },
        { "WaitingForContext", new[] { "等待上下文计数", "Waiting for context usage" } },
        { "Measuring", new[] { "计速中", "Measuring" } },
        { "SampleTooShort", new[] { "样本过短", "Too short" } },
        { "TextEstimate", new[] { "文本片段估算", "Text segment estimate" } },
        { "ResponseEstimate", new[] { "模型响应估算（含推理）", "Response incl. reasoning" } },
        { "ShortSampleNote", new[] { "生成时长不足 {0} 毫秒，跳过本次测速", "Skipped sample under {0} ms." } },
        { "WaitingForSample", new[] { "等待首个可测速的输出样本", "Waiting for a timing sample" } },
        { "SampleUnavailable", new[] { "当前会话暂无可用测速样本", "No timing sample for this session" } },
        { "ResetUnknown", new[] { "重置时间未提供", "Reset time unavailable" } },
        { "WaitingForReset", new[] { "等待新额度", "Waiting for reset" } },
        { "CountdownDays", new[] { "{0} 天 {1}", "{0}d {1}" } },
        { "UsageUpdatedAt", new[] { "会话计数 · {0}", "Usage · {0}" } },
        { "UsageTimeUnknown", new[] { "会话计数待更新", "Usage update pending" } },
        { "Connecting", new[] { "正在连接 Codex App Server…", "Connecting to Codex App Server…" } },
        { "WaitQuota", new[] { "等待官方额度读数", "Waiting for quota data" } },
        { "QuotaReadFailed", new[] { "读取失败 · 请确认 Codex 已登录", "Quota unavailable · check Codex sign-in" } },
        { "StaleQuota", new[] { "更新失败 · 显示上次额度", "Showing the last quota reading" } },
        { "NoQuota", new[] { "账号未返回额度数据", "No quota data returned" } },
        { "QuotaReadAt", new[] { "额度读取 · {0}", "Quota · {0}" } },
        { "NoOpenSession", new[] { "跟随 Codex · 等待打开会话", "Following Codex · waiting for a session" } },
        { "LoadingSession", new[] { "正在读取当前会话…", "Reading the current session…" } },
        { "SessionRetry", new[] { "当前会话暂不可读，等待重试", "Session temporarily unavailable · retrying" } },
        { "FollowUsage", new[] { "跟随 Codex · 本地会话计数", "Following Codex · local usage" } },
        { "FollowUsagePending", new[] { "跟随 Codex · 等待会话产生计数", "Following Codex · waiting for usage" } },
        { "PinnedUsage", new[] { "已锁定会话 · 本地会话计数", "Pinned session · local usage" } },
        { "PinnedUsagePending", new[] { "已锁定会话 · 等待会话产生计数", "Pinned session · waiting for usage" } },
        { "UsageRetry", new[] { "会话用量文件暂不可读，等待重试", "Usage file temporarily unavailable · retrying" } },
        { "Reconnecting", new[] { "Codex 暂不可用，正在重连", "Codex temporarily unavailable · reconnecting" } },
        { "MissingCli", new[] { "找不到 Codex CLI。请打开 Codex 桌面端，或用 --codex 指定 codex.exe", "Codex CLI not found. Open Codex or point --codex to codex.exe." } },
        { "SpecifiedCliMissing", new[] { "找不到指定的 Codex CLI", "The specified Codex CLI was not found." } },
        { "WaitLocalSession", new[] { "已识别会话 · 等待本机会话数据", "Session detected · waiting for local data" } },
        { "NoLocalUsage", new[] { "已识别会话 · 暂无本地 Token 记录", "Session detected · no local token record" } },
        { "Input", new[] { "输入", "Input" } },
        { "CachedInput", new[] { "缓存命中", "Cached input" } },
        { "UncachedInput", new[] { "未缓存输入", "Uncached input" } },
        { "CacheWrites", new[] { "缓存写入", "Cache writes" } },
        { "Output", new[] { "输出", "Output" } },
        { "Reasoning", new[] { "推理输出", "Reasoning" } },
        { "Total", new[] { "合计", "Total" } }
    };

    private UiStrings(string culture, int languageIndex)
    {
        Culture = CultureInfo.GetCultureInfo(culture);
        this.languageIndex = languageIndex;
    }

    public CultureInfo Culture { get; private set; }
    public string this[string key] { get { return Translations[key][languageIndex]; } }

    public static UiStrings FromLocale(string preference)
    {
        string locale = (preference ?? "").Trim().Replace('_', '-');
        if (locale.Length == 0 || locale.Equals("system", StringComparison.OrdinalIgnoreCase) ||
            locale.Equals("auto", StringComparison.OrdinalIgnoreCase))
            locale = CultureInfo.CurrentUICulture.Name;
        return locale.Equals("zh", StringComparison.OrdinalIgnoreCase) ||
            locale.StartsWith("zh-", StringComparison.OrdinalIgnoreCase) ? Chinese : English;
    }

    public string Format(string key, params object[] values)
    {
        return string.Format(Culture, this[key], values);
    }

    public string EffortLabel(string value)
    {
        string[] known;
        return Translations.TryGetValue("Effort." + value.ToLowerInvariant(), out known) ? known[languageIndex] : value;
    }
}
