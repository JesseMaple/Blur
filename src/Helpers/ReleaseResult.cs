namespace Blur.Helpers;

/// <summary>“移除文件夹”或释放操作的结果。</summary>
public sealed class ReleaseResult
{
    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;

    public int ReleasedCount { get; init; }

    public int NeededPages { get; init; }

    /// <summary>基准页的零基索引。</summary>
    public int BasePage { get; init; }

    /// <summary>操作后的 current_page，调用方应写回配置。</summary>
    public int CurrentPage { get; init; }

    public bool IsEmptyFolder { get; init; }

    public static ReleaseResult Fail(string message, int currentPage = 0) => new()
    {
        Success = false,
        Message = message,
        CurrentPage = currentPage
    };
}
