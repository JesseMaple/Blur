namespace Blur.ViewModels;

/// <summary>业务操作的成功状态与中文提示。</summary>
public sealed class OperationResult
{
    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;

    public static OperationResult Ok(string message = "") => new() { Success = true, Message = message };

    public static OperationResult Fail(string message) => new() { Success = false, Message = message };
}
