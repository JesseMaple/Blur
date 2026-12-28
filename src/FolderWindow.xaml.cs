using System.Windows;
using System.Windows.Threading;
using Blur.Helpers;
using Blur.Models;
using Blur.Services;
using Blur.ViewModels;

namespace Blur;

/// <summary>独立文件夹窗口：只有可滚动槽位看板，没有顶部输入区、底栏或翻页。</summary>
public partial class FolderWindow : Window
{
    private readonly FolderViewModel _viewModel;

    public FolderWindow(FolderViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        _viewModel.ToastRequested += OnToastRequested;
        _viewModel.ClosedRequested += OnClosedRequested;
        _viewModel.OpenFolderRequested += OpenChildFolder;
        _viewModel.EditAppRequested += OpenEditAppDialog;
        _viewModel.EditFolderRequested += OpenEditFolderDialog;
        _viewModel.NewFolderRequested += CreateFolder;

        Closed += (_, _) =>
        {
            _viewModel.ToastRequested -= OnToastRequested;
            _viewModel.ClosedRequested -= OnClosedRequested;
            _viewModel.OpenFolderRequested -= OpenChildFolder;
            _viewModel.EditAppRequested -= OpenEditAppDialog;
            _viewModel.EditFolderRequested -= OpenEditFolderDialog;
            _viewModel.NewFolderRequested -= CreateFolder;
            _viewModel.Dispose();
        };
    }

    private void OnToastRequested(string message)
    {
        if (Dispatcher.CheckAccess())
        {
            Toast.Show(message);
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() => Toast.Show(message)));
        }
    }

    private void OnClosedRequested()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (IsLoaded)
            {
                Close();
            }
        }));
    }

    private void OpenChildFolder(AppItem folder)
    {
        FolderViewModel childViewModel = new(_viewModel.MainWindowViewModel, folder);
        FolderWindow childWindow = new(childViewModel);
        childWindow.Show();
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
}
