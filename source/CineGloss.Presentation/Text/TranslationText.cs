using System.Globalization;
using CineGloss.Core.Translation.Cache;
using CineGloss.Core.Translation.Chat;
using CineGloss.Core.Translation.Queue;
using CineGloss.Core.Translation.Running;
using CineGloss.Core.Translation.Tracing;

namespace CineGloss.Presentation.Text;

public static class TranslationText
{
    public static string Failure(ChatErrorKind kind, int? status) => kind switch
    {
        ChatErrorKind.Network => "请求失败：网络错误",
        ChatErrorKind.Timeout => "请求失败：超过 90 秒没有收到数据",
        ChatErrorKind.RateLimited => "请求失败：HTTP 429 请求过多",
        ChatErrorKind.ServerError => $"请求失败：HTTP {status ?? 500} 服务端错误",
        ChatErrorKind.Unauthorized => "配置错误：API Key 无效（HTTP 401）",
        ChatErrorKind.Forbidden => "配置错误：没有访问权限（HTTP 403）",
        ChatErrorKind.InsufficientBalance => "配置错误：账户余额不足（HTTP 402）",
        ChatErrorKind.ModelNotFound => "配置错误：模型不存在，请检查模型名",
        ChatErrorKind.UnsupportedParameter => "配置错误：服务不支持当前的思考强度或参数，请把思考强度改回“跟随服务默认”",
        ChatErrorKind.BadRequest => $"请求失败：HTTP {status ?? 400} 请求被拒绝",
        ChatErrorKind.InvalidStream => "请求失败：响应格式不正确",
        ChatErrorKind.ResponseTooLarge => "请求失败：响应超过 32 MB",
        ChatErrorKind.MissingKey => "配置错误：还没有填写 API Key",
        _ => "请求失败：响应格式不正确"
    };

    public static string StopReason(ChatErrorKind? error) => error switch
    {
        ChatErrorKind.Unauthorized => "API Key 无效",
        ChatErrorKind.InsufficientBalance => "余额不足",
        ChatErrorKind.Forbidden => "没有访问权限",
        ChatErrorKind.ModelNotFound => "模型不存在",
        ChatErrorKind.UnsupportedParameter => "服务不支持当前的思考强度或参数",
        ChatErrorKind.MissingKey => "还没有填写 API Key",
        _ => "AI 接口配置有误"
    };

    public static string ConnectionResult(ConnectionTestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Success
            ? $"连接成功：{result.Model}，{(int)Math.Round(result.Elapsed.TotalMilliseconds)} ms"
            : $"连接失败：{Failure(result.Error ?? ChatErrorKind.InvalidStream, result.StatusCode)}";
    }

    public static string VideoStatus(VideoTranslationStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (status.IsActive)
        {
            var pct = status.Total > 0 ? (int)Math.Floor(status.Done * 100.0 / status.Total) : 0;
            return $"翻译中 {pct}%";
        }
        return status.State switch
        {
            VideoTranslationState.Translated => "已翻译",
            VideoTranslationState.Partial => "部分翻译",
            _ => "未翻译"
        };
    }

    public static string BatchStateLabel(BatchState state, int attempt) => state switch
    {
        BatchState.Waiting => "等待",
        BatchState.Requesting => "请求中",
        BatchState.Retrying => $"重试中 {Math.Clamp(attempt, 1, 3)}/3",
        BatchState.Succeeded => "成功",
        BatchState.Cached => "缓存",
        BatchState.Failed => "失败",
        BatchState.Split => "已拆分",
        BatchState.Cancelled => "已取消",
        _ => "等待"
    };

    public static string BatchFailureLine(BatchAttemptFailure failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        if (failure.Transport is { } error)
            return $"第 {failure.Attempt} 次：{Failure(error, failure.StatusCode)}";
        return failure.Kind switch
        {
            BatchFailureKind.Truncated => $"第 {failure.Attempt} 次：输出被截断，已拆分重试",
            BatchFailureKind.TruncatedSingle => $"第 {failure.Attempt} 次：单条输出被截断",
            BatchFailureKind.Unparsable => $"第 {failure.Attempt} 次：响应不是有效 JSON",
            BatchFailureKind.Empty => $"第 {failure.Attempt} 次：响应内容为空",
            BatchFailureKind.ContentFilter => $"第 {failure.Attempt} 次：触发内容过滤",
            BatchFailureKind.ToolCalls => $"第 {failure.Attempt} 次：模型返回了工具调用而非译文",
            BatchFailureKind.RetryAfterTooLong => $"第 {failure.Attempt} 次：服务要求等待过久（{failure.WaitSeconds ?? 0} 秒）",
            BatchFailureKind.Validation => $"第 {failure.Attempt} 次：校验未通过（合格 {failure.Accepted}/{failure.Expected}，问题 {failure.Cues.Count} 处）",
            _ => $"第 {failure.Attempt} 次：请求失败"
        };
    }

    public static string TraceSize(long bytes)
    {
        if (bytes <= 0)
            return "暂无记录";
        const long oneMiB = 1_048_576;
        if (bytes < oneMiB)
        {
            var kb = Math.Max(1, (int)Math.Round(bytes / 1024.0, MidpointRounding.AwayFromZero));
            return string.Create(CultureInfo.InvariantCulture, $"共 {kb:0} KB");
        }
        return string.Create(CultureInfo.InvariantCulture, $"共 {bytes / (double)oneMiB:0.0} MB");
    }

    public static string Origin(BatchOrigin origin, string? splitFrom) => origin switch
    {
        BatchOrigin.FirstFromPosition => "从播放位置开始的第一批",
        BatchOrigin.Forward => "向后的批次",
        BatchOrigin.Backfill => "回头补的批次",
        BatchOrigin.SplitFrom => $"从 #{splitFrom} 拆出",
        BatchOrigin.UserRetry => "点“重试此批”重发",
        BatchOrigin.RetryFailed => "重试失败的批次",
        _ => ""
    };
}
