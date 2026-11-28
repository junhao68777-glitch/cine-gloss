using CineGloss.Core.Translation.Chat;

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

    public static string ConnectionResult(ConnectionTestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Success
            ? $"连接成功：{result.Model}，{(int)Math.Round(result.Elapsed.TotalMilliseconds)} ms"
            : $"连接失败：{Failure(result.Error ?? ChatErrorKind.InvalidStream, result.StatusCode)}";
    }
}
