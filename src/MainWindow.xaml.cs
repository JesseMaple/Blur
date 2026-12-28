using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Blur.Controls;
using Blur.Helpers;
using Blur.Models;
using Blur.Services;
using Blur.ViewModels;
using Microsoft.Win32;

namespace Blur;

/// <summary>Blur 主窗口：顶部添加区、中部看板与翻页、底部操作区。</summary>
public partial class MainWindow : Window
{
    private const string ApplicationFilter =
        "可执行文件|*.exe;*.bat;*.cmd;*.com;*.jar;*.msi;*.lnk|所有文件|*.*";

    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _pageHoverTimer;
    private string? _pendingPageDragId;
    private int _pendingPageDelta;

    public MainWindow(MainViewModel viewModel, ThemeService? themeService = null)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        MinWidth = Math.Max(480, SystemParameters.PrimaryScreenWidth / 2);
        MinHeight = Math.Max(360, SystemParameters.PrimaryScreenHeight / 2);
        Width = Math.Max(MinWidth, viewModel.Config.Window.Width);
        Height = Math.Max(MinHeight, viewModel.Config.Window.Height);
        if (viewModel.Config.Window.Maximized)
        {
            WindowState = WindowState.Maximized;
        }

        _pageHoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _pageHoverTimer.Tick += PageHoverTimer_Tick;

        _viewModel.ToastRequested += OnToastRequested;
        _viewModel.OpenFolderRequested += OpenFolderWindow;
        _viewModel.EditAppRequested += OpenEditAppDialog;
        _viewModel.EditFolderRequested += OpenEditFolderDialog;
        _viewModel.NewFolderRequested += CreateFolder;

        Loaded += (_, _) =>
        {
            _viewModel.Refresh();
            if (!string.IsNullOrWhiteSpace(_viewModel.InitialMessage))
            {
                ShowToast(_viewModel.InitialMessage);
            }
        };
        Closed += (_, _) =>
        {
            _pageHoverTimer.Stop();
            _viewModel.ToastRequested -= OnToastRequested;
            _viewModel.OpenFolderRequested -= OpenFolderWindow;
            _viewModel.EditAppRequested -= OpenEditAppDialog;
            _viewModel.EditFolderRequested -= OpenEditFolderDialog;
            _viewModel.NewFolderRequested -= CreateFolder;
            _viewModel.Dispose();
        };
    }

    public void ShowToast(string? message) => Toast.Show(message);

    private void OnToastRequested(string message)
    {
        if (Dispatcher.CheckAccess())
        {
            ShowToast(message);
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() => ShowToast(message)));
        }
    }

    private void ChooseButton_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "选择应用",
            Filter = ApplicationFilter,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.SelectFileForTop(dialog.FileName);
            NameTextBox.Focus();
            NameTextBox.CaretIndex = NameTextBox.Text.Length;
        }
    }

    private void AddButton_Click(object sender, RoutedEventArgs e) => _viewModel.ConfirmAddFromInput();

    private void NameTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.CommitTopInput();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _viewModel.CanAdd)
        {
            _viewModel.InputText = string.Empty;
            e.Handled = true;
        }
    }

    private void NameTextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        _viewModel.CommitTopInput();

    private void PreviousPageButton_Click(object sender, RoutedEventArgs e) => _viewModel.PreviousPage();

    private void NextPageButton_Click(object sender, RoutedEventArgs e) => _viewModel.NextPage();

    private void ModifyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedIds.Count == 1)
        {
            AppItem? item = FolderHelper.FindById(_viewModel.Config.Apps, _viewModel.SelectedIds[0]);
            if (item is not null)
            {
                _viewModel.RequestEdit(item);
            }
        }
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.RemoveItems(_viewModel.SelectedIds.ToList());

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        List<AppItem> targets = _viewModel.Config.Apps
            .Where(item => _viewModel.SelectedIds.Contains(item.Id))
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }

        List<string> lines = targets.Select(item => item.IsFolder
            ? $"文件夹“{item.Name}”（含 {FolderHelper.Flatten(item).Count} 个应用）"
            : $"“{item.Name}”\n路径：{item.Path}").ToList();
        string text = "确定删除以下项目吗？\n\n" + string.Join("\n\n", lines) +
                      "\n\n若配置了卸载程序将先执行卸载，然后仅从 Blur 移除记录。";
        if (MessageBox.Show(this, text, "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning) ==
            MessageBoxResult.Yes)
        {
            _viewModel.DeleteItems(targets.Select(item => item.Id).ToList());
        }
    }

    private void OpenFolderWindow(AppItem folder)
    {
        FolderViewModel folderViewModel = new(_viewModel, folder);
        FolderWindow window = new(folderViewModel);
        window.Show();
    }

    private void OpenEditAppDialog(AppItem item)
    {
        EditAppDialog dialog = new(item) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.UpdateApp(item.Id, dialog.ResultIconPath, dialog.ResultUninstallerPath);
        }
    }

    private void OpenEditFolderDialog(AppItem item)
    {
        EditFolderDialog dialog = new(item.Name) { Owner = this, Title = "修改文件夹" };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.UpdateFolderName(item.Id, dialog.ResultName);
        }
    }

    private void CreateFolder()
    {
        EditFolderDialog dialog = new("新建文件夹") { Owner = this, Title = "新建文件夹" };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.AddFolder(dialog.ResultName);
        }
    }

    private void PageButton_DragEnter(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(SlotBoard.DragFormat) || sender is not Button button ||
            !int.TryParse(button.Tag?.ToString(), out int delta) ||
            e.Data.GetData(SlotBoard.DragFormat) is not string itemId)
        {
            return;
        }

        _pendingPageDragId = itemId;
        _pendingPageDelta = delta;
        _pageHoverTimer.Stop();
        _pageHoverTimer.Start();
        e.Effects = DragDropEffects.Move;
        e.Handled = true;
    }

    private void PageButton_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(SlotBoard.DragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    private void PageButton_DragLeave(object sender, DragEventArgs e)
    {
        _pageHoverTimer.Stop();
        _pendingPageDragId = null;
    }

    private void PageButton_Drop(object sender, DragEventArgs e)
    {
        _pageHoverTimer.Stop();
        _pendingPageDragId = null;
        e.Handled = true;
    }

    private void PageHoverTimer_Tick(object? sender, EventArgs e)
    {
        _pageHoverTimer.Stop();
        string? itemId = _pendingPageDragId;
        _pendingPageDragId = null;
        if (itemId is null)
        {
            return;
        }

        OperationResult result = _viewModel.MoveToAdjacentPage(itemId, _pendingPageDelta);
        if (!result.Success && !string.IsNullOrWhiteSpace(result.Message))
        {
            ShowToast(result.Message);
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            _viewModel.Config.Window.Width = ActualWidth;
            _viewModel.Config.Window.Height = ActualHeight;
        }

        _viewModel.Config.Window.Maximized = WindowState == WindowState.Maximized;
        try
        {
            _viewModel.ConfigService.Save(_viewModel.Config);
        }
        catch (Exception ex)
        {
            ShowToast($"保存窗口设置失败：{ex.Message}");
        }
    }
}
