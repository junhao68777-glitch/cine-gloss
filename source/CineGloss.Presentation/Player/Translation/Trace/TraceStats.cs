using System.Globalization;
using CineGloss.Core.Translation;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Player.Translation.Trace;

public static class TraceStats
{
    public static IReadOnlyList<TraceStat> For(TraceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var serviceName = record.Config.Provider == ChatProvider.DeepSeek ? "DeepSeek" : "兼容 OpenAI 的接口";
        var modelStat = new TraceStat("模型", record.Config.Model, $"{serviceName} · {record.Config.Host}");

        var effortStat = !string.IsNullOrEmpty(record.Config.ReasoningEffort)
            ? new TraceStat("思考强度", record.Config.ReasoningEffort, $"reasoning_effort = \"{record.Config.ReasoningEffort}\"")
            : new TraceStat("思考强度", "跟随服务默认", "不发送");

        var totalSec = (record.Response?.TotalMs ?? 0) / 1000.0;
        var firstDataNote = record.Response?.FirstDataMs is { } firstMs
            ? string.Create(CultureInfo.InvariantCulture, $"第一段数据 {firstMs / 1000.0:0.00} 秒")
            : "没有收到数据";
        var timeStat = new TraceStat(
            "用时",
            string.Create(CultureInfo.InvariantCulture, $"{totalSec:0.0} 秒"),
            firstDataNote);

        var usage = record.Response?.Usage;
        TraceStat inputStat;
        TraceStat outputStat;
        TraceStat reasoningStat;

        var maxNote = record.Estimate is { } est
            ? string.Create(CultureInfo.InvariantCulture, $"上限 {est.MaxTokens:N0}")
            : "";

        if (usage is not null)
        {
            string cacheNote;
            if (usage.CacheHitTokens is { } hit)
            {
                var pct = usage.PromptTokens > 0
                    ? (int)Math.Round(hit * 100.0 / usage.PromptTokens, MidpointRounding.AwayFromZero)
                    : 0;
                cacheNote = string.Create(CultureInfo.InvariantCulture, $"缓存命中 {hit:N0}（{pct}%）");
            }
            else
            {
                cacheNote = "服务没有返回缓存命中数";
            }

            inputStat = new TraceStat(
                "输入",
                string.Create(CultureInfo.InvariantCulture, $"{usage.PromptTokens:N0} tokens"),
                cacheNote);
            outputStat = new TraceStat(
                "输出",
                string.Create(CultureInfo.InvariantCulture, $"{usage.CompletionTokens:N0} tokens"),
                maxNote);

            if (usage.ReasoningTokens is { } reasoning)
            {
                reasoningStat = new TraceStat(
                    "思考",
                    string.Create(CultureInfo.InvariantCulture, $"{reasoning:N0} tokens"),
                    record.Config.ReasoningEffort == "none" ? "思考强度为 none" : "");
            }
            else
            {
                reasoningStat = new TraceStat("思考", "未提供", "服务没有返回思考用量");
            }
        }
        else
        {
            inputStat = new TraceStat("输入", "未提供", "服务没有返回用量");
            outputStat = new TraceStat("输出", "未提供", string.IsNullOrEmpty(maxNote) ? "服务没有返回用量" : maxNote);
            reasoningStat = new TraceStat("思考", "未提供", "服务没有返回思考用量");
        }

        return [modelStat, effortStat, timeStat, inputStat, outputStat, reasoningStat];
    }
}
