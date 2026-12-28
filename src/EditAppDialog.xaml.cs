using System.Windows;
using Blur.Models;
using Microsoft.Win32;

namespace Blur;

/// <summary>应用修改弹窗：程序（只读）/ 图标 / 删除三个标签。</summary>
public partial class EditAppDialog : Window
{
    public EditAppDialog(AppItem item)
    {
        InitializeComponent();
        ProgramPathBox.Text = item.Path ?? string.Empty;
        IconPathBox.Text = item.IconPath ?? string.Empty;
        UninstallerPathBox.Text = item.UninstallerPath ?? string.Empty;
    }

    public string ResultIconPath { get; private set; } = string.Empty;

    public string ResultUninstallerPath { get; private set; } = string.Empty;

    private void ChooseProgram_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "选择应用",
            Filter = "可执行文件|*.exe;*.bat;*.cmd;*.com;*.jar;*.msi;*.lnk|所有文件|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            MessageBox.Show(this, "程序路径创建后不可修改", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ChooseIcon_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "选择图标文件",
            Filter = "图标文件|*.ico;*.png;*.jpg;*.jpeg;*.bmp|所有文件|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            IconPathBox.Text = dialog.FileName;
        }
    }

    private void ChooseUninstaller_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new()
        {
            Title = "选择卸载程序",
            Filter = "可执行文件|*.exe;*.bat;*.cmd;*.com|所有文件|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            UninstallerPathBox.Text = dialog.FileName;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        ResultIconPath = IconPathBox.Text.Trim();
        ResultUninstallerPath = UninstallerPathBox.Text.Trim();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
