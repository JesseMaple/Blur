using System.Text;
using Blur.Tests.Tests;

namespace Blur.Tests;

/// <summary>测试入口：清理旧临时目录，按顺序执行所有分组。</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string tempRoot = Path.Combine(TestPaths.TestDataRoot, "tmp");
        try
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"清理旧临时目录失败：{ex.Message}");
        }

        Directory.CreateDirectory(tempRoot);
        TestRegistry registry = new();
        SlotLayoutTests.Register(registry);
        PageHelperTests.Register(registry);
        FolderHelperTests.Register(registry);
        ConfigServiceTests.Register(registry);
        IconServiceTests.Register(registry);
        MainViewModelTests.Register(registry);
        FolderAndLaunchTests.Register(registry);

        string? filter = args.Length >= 2 && args[0] == "--filter" ? args[1] : null;
        int exitCode = registry.Run(filter);
        try
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
        catch
        {
            // 临时目录清理失败不影响验收退出码。
        }

        return exitCode;
    }
}
