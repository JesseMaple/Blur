using System.Windows;

namespace Blur;

/// <summary>文件夹名称弹窗，同时用于“新建文件夹”和“修改文件夹”。</summary>
public partial class EditFolderDialog : Window
{
    public EditFolderDialog(string initialName)
    {
        InitializeComponent();
        FolderNameBox.Text = initialName ?? string.Empty;
        Loaded += (_, _) =>
        {
            FolderNameBox.Focus();
            FolderNameBox.SelectAll();
        };
    }

    public string ResultName { get; private set; } = string.Empty;

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        ResultName = FolderNameBox.Text.Trim();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
