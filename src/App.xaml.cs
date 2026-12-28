using System.Windows;
using System.Windows.Threading;
using Blur.Services;
using Blur.ViewModels;

namespace Blur;

/// <summary>应用入口：正常启动主窗口，或执行离屏界面自检。</summary>
public partial class App : Application
{
    private ThemeService? _themeService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        int selfCheckIndex = Array.FindIndex(
            e.Args,
            argument => string.Equals(argument, "--self-check", StringComparison.OrdinalIgnoreCase));
        if (selfCheckIndex >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string output = e.Args.Length > selfCheckIndex + 1
                ? e.Args[selfCheckIndex + 1]
                : Path.Combine(AppContext.BaseDirectory, "result", "screenshots", "self-check.png");
            int exitCode = SelfCheckService.Run(output);
            Shutdown(exitCode);
            return;
        }

        ThemeService.ApplyTheme(ThemeService.IsDarkMode());
        _themeService = new ThemeService();
        string dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        MainViewModel viewModel = new(new ConfigService(dataDirectory));
        MainWindow window = new(viewModel, _themeService);
        MainWindow = window;
        window.Show();
        if (!string.IsNullOrWhiteSpace(viewModel.InitialMessage))
        {
            window.ShowToast(viewModel.InitialMessage);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _themeService?.Dispose();
        base.OnExit(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"应用遇到未处理的错误：{e.Exception.Message}",
            "Blur 应用管理器",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
