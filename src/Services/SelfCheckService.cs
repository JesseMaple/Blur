using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Blur.Models;
using Blur.ViewModels;

namespace Blur.Services;

/// <summary>无人值守界面自检：离屏渲染主窗口浅色/深色、文件夹窗口及两个修改弹窗。</summary>
public static class SelfCheckService
{
    public static int Run(string outputPath)
    {
        string output = Path.GetFullPath(outputPath);
        string logPath = output + ".log.txt";
        List<string> log = new();
        string tempDirectory = Path.Combine(Path.GetTempPath(), $"Blur-SelfCheck-{Guid.NewGuid():N}");
        int exitCode = 0;
        try
        {
            string? directory = Path.GetDirectoryName(output);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Directory.CreateDirectory(tempDirectory);
            ThemeService.ApplyTheme(false);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string notepad = Path.Combine(windows, "System32", "notepad.exe");
            string commandPrompt = Path.Combine(windows, "System32", "cmd.exe");
            string paint = Path.Combine(windows, "System32", "mspaint.exe");
            string demo = FindRepositoryFile("test_data", "sample_apps", "demo_app.cmd") ?? notepad;

            ConfigService service = new(tempDirectory);
            BlurConfig config = service.Load();
            config.Window.Width = 1200;
            config.Window.Height = 800;
            AppItem note = AppItem.CreateApp("记事本", notepad, 0, 0);
            AppItem cmd = AppItem.CreateApp("命令提示符", commandPrompt, 0, 1);
            AppItem devFolder = AppItem.CreateFolder("开发工具", 0, 2);
            devFolder.Children = new List<AppItem>
            {
                AppItem.CreateApp("示例程序", demo, 0, 0),
                AppItem.CreateApp("命令提示符", commandPrompt, 0, 1),
                AppItem.CreateFolder("子文件夹", 0, 2),
                AppItem.CreateApp("已丢失的示例", Path.Combine(demo, "不存在的程序.exe"), 0, 3)
            };
            devFolder.Children[2].Children = new List<AppItem>
            {
                AppItem.CreateApp("记事本", notepad, 0, 0)
            };
            AppItem emptyFolder = AppItem.CreateFolder("空文件夹", 0, 3);
            AppItem paintApp = AppItem.CreateApp("画图", paint, 0, 4);
            config.Apps.AddRange(new[] { note, cmd, devFolder, emptyFolder, paintApp });
            service.Save(config);

            using MainViewModel mainViewModel = new(service, new IconService(), new LaunchService());
            MainWindow? mainWindow = null;
            try
            {
                mainWindow = CreateOffscreenWindow(new MainWindow(mainViewModel));
                mainWindow.Show();
                Pump();
                Capture(mainWindow, output, log);

                ThemeService.ApplyTheme(true);
                Pump();
                mainWindow.UpdateLayout();
                Capture(mainWindow, SuffixPath(output, "-dark"), log);
                ThemeService.ApplyTheme(false);
                Pump();

                FolderViewModel folderViewModel = new(mainViewModel, devFolder);
                FolderWindow folderWindow = CreateOffscreenWindow(new FolderWindow(folderViewModel));
                folderWindow.Show();
                Pump();
                Capture(folderWindow, SuffixPath(output, "-folder"), log);
                folderWindow.Close();

                EditAppDialog editAppDialog = CreateOffscreenWindow(new EditAppDialog(note));
                editAppDialog.Show();
                Pump();
                Capture(editAppDialog, SuffixPath(output, "-edit-app"), log);
                editAppDialog.Close();

                EditFolderDialog editFolderDialog = CreateOffscreenWindow(new EditFolderDialog("开发工具"));
                editFolderDialog.Show();
                Pump();
                Capture(editFolderDialog, SuffixPath(output, "-edit-folder"), log);
                editFolderDialog.Close();
                log.Add("自检完成：5 个界面均已渲染。");
            }
            finally
            {
                mainWindow?.Close();
            }
        }
        catch (Exception ex)
        {
            exitCode = 1;
            log.Add($"自检失败：{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            try
            {
                File.WriteAllLines(logPath, log, new UTF8Encoding(false));
            }
            catch
            {
                exitCode = 1;
            }

            try
            {
                if (Directory.Exists(tempDirectory))
                {
                    Directory.Delete(tempDirectory, recursive: true);
                }
            }
            catch
            {
                // 临时自检数据清理失败不影响截图和退出码。
            }
        }

        return exitCode;
    }

    private static T CreateOffscreenWindow<T>(T window)
        where T : Window
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -30000;
        window.Top = -30000;
        window.ShowInTaskbar = false;
        window.ShowActivated = false;
        return window;
    }

    private static void Pump()
    {
        Application.Current?.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
        Thread.Sleep(80);
        Application.Current?.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
    }

    private static void Capture(Window window, string path, List<string> log)
    {
        window.UpdateLayout();
        if (window.Content is not FrameworkElement root)
        {
            throw new InvalidOperationException($"窗口“{window.Title}”没有可渲染内容");
        }

        root.UpdateLayout();
        int width = (int)Math.Ceiling(root.ActualWidth);
        int height = (int)Math.Ceiling(root.ActualHeight);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException($"窗口“{window.Title}”的实际尺寸无效：{width}×{height}");
        }

        RenderTargetBitmap bitmap = new(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        encoder.Save(stream);
        log.Add($"已生成：{path}（{width}×{height}）");
    }

    private static string SuffixPath(string path, string suffix)
    {
        string? directory = Path.GetDirectoryName(path);
        string stem = Path.GetFileNameWithoutExtension(path);
        string extension = Path.GetExtension(path);
        return Path.Combine(directory ?? string.Empty, stem + suffix + extension);
    }

    private static string? FindRepositoryFile(params string[] relativeParts)
    {
        string[] starts =
        {
            AppContext.BaseDirectory,
            Directory.GetCurrentDirectory()
        };
        foreach (string start in starts)
        {
            DirectoryInfo? current = new(start);
            for (int depth = 0; current is not null && depth < 9; depth++, current = current.Parent)
            {
                string candidate = Path.Combine(new[] { current.FullName }.Concat(relativeParts).ToArray());
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
