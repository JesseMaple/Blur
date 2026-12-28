namespace Blur.Tests;

/// <summary>由测试输出目录向上定位仓库、测试数据与独立临时目录。</summary>
public static class TestPaths
{
    public static string RepoRoot { get; } = LocateRepositoryRoot();

    public static string TestDataRoot => Path.Combine(RepoRoot, "test_data");

    public static string SampleConfigPath => Path.Combine(TestDataRoot, "sample_config.json");

    public static string SampleSummaryPath => Path.Combine(TestDataRoot, "expected", "sample_summary.json");

    public static string DemoAppPath => Path.Combine(TestDataRoot, "sample_apps", "demo_app.cmd");

    public static string DummyUninstallerPath => Path.Combine(TestDataRoot, "sample_apps", "dummy_uninstaller.bat");

    public static string WindowsSystem32 => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        "System32");

    public static string NewTempDirectory(string prefix)
    {
        string root = Path.Combine(TestDataRoot, "tmp");
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    public static string CopyDemoApp(string directory, string fileName = "demo_app.cmd")
    {
        Directory.CreateDirectory(directory);
        string destination = Path.Combine(directory, fileName);
        File.Copy(DemoAppPath, destination, overwrite: true);
        return destination;
    }

    private static string LocateRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "PRD.md")) &&
                File.Exists(Path.Combine(current.FullName, "src", "Blur.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("无法从测试输出目录定位 Blur 仓库根目录");
    }
}

/// <summary>测试结束时删除单个临时目录。</summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory(string prefix)
    {
        Path = TestPaths.NewTempDirectory(prefix);
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch
        {
            // 清理临时目录失败不覆盖真正的测试结果。
        }
    }
}
