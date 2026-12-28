using System.Diagnostics;
using Blur.ViewModels;

namespace Blur.Services;

/// <summary>负责启动应用与卸载程序，并将所有失败转换为中文结果。</summary>
public sealed class LaunchService
{
    public OperationResult StartApplication(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return OperationResult.Fail($"文件不存在：{path}");
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? string.Empty
            });
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Fail($"启动失败：{ex.Message}");
        }
    }

    /// <summary>执行卸载程序并最多等待 120 秒；超时不强制结束进程。</summary>
    public OperationResult RunUninstaller(string? path, int timeoutMilliseconds = 120000)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return OperationResult.Fail("未配置卸载程序");
        }

        if (!File.Exists(path))
        {
            return OperationResult.Fail($"卸载程序不存在：{path}");
        }

        try
        {
            using Process? process = Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(path) ?? string.Empty
            });
            if (process is null)
            {
                return OperationResult.Fail("卸载程序未能启动");
            }

            bool exited = process.WaitForExit(timeoutMilliseconds);
            return exited
                ? OperationResult.Ok("卸载程序已退出")
                : OperationResult.Ok("卸载程序仍在运行，已停止等待且未强制结束进程");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail($"卸载程序执行失败：{ex.Message}");
        }
    }
}
