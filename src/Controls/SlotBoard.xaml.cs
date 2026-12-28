using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Blur.Helpers;
using Blur.Models;
using Blur.ViewModels;
using Microsoft.Win32;

namespace Blur.Controls;

/// <summary>100 槽位看板：动态列数、选择、拖拽、右键菜单与内联重命名。</summary>
public partial class SlotBoard : UserControl
{
    public const string DragFormat = "BlurSlot";
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns),
        typeof(int),
        typeof(SlotBoard),
        new PropertyMetadata(3));

    private Point? _dragStart;
    private SlotViewModel? _dragSource;

    public SlotBoard()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateColumns(ActualWidth);
    }

    public int Columns
    {
        get => (int)GetValue(ColumnsProperty);
        private set => SetValue(ColumnsProperty, value);
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        UpdateColumns(sizeInfo.NewSize.Width);
        // 《TODO:极端窄窗口下的槽位可见性提示》
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DataContextProperty)
        {
            UpdateColumns(ActualWidth);
        }
    }

    private void UpdateColumns(double availableWidth)
    {
        if (DataContext is not BoardViewModel viewModel || availableWidth <= 0)
        {
            return;
        }

        int columns = SlotLayoutHelper.ComputeColumns(
            (int)Math.Floor(availableWidth),
            viewModel.Config.Layout.IconCellMinSize,
            viewModel.Config.Layout.ColumnsMin,
            viewModel.Config.Layout.ColumnsMax);
        if (Columns != columns)
        {
            Columns = columns;
        }
    }

    private static SlotViewModel? GetSlot(object sender) =>
        (sender as FrameworkElement)?.DataContext as SlotViewModel;

    private void Slot_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not BoardViewModel viewModel || GetSlot(sender) is not { } slot)
        {
            return;
        }

        _dragStart = e.GetPosition(this);
        _dragSource = slot.Item is null ? null : slot;
        if (e.ClickCount == 2)
        {
            _dragStart = null;
            _dragSource = null;
            viewModel.SelectSlot(slot);
            if (slot.Item is not null)
            {
                viewModel.RequestOpen(slot.Item);
            }

            e.Handled = true;
            return;
        }

        bool control = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        viewModel.SelectSlot(slot, additive: control, toggle: control);
    }

    private void Slot_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is null || _dragSource?.Item is null ||
            DataContext is not BoardViewModel viewModel)
        {
            return;
        }

        Point current = e.GetPosition(this);
        if (Math.Abs(current.X - _dragStart.Value.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _dragStart.Value.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        string itemId = _dragSource.Item.Id;
        _dragStart = null;
        DataObject data = new(DragFormat, itemId);
        // 《TODO:更精细的移出文件夹交互》
        // 《TODO:拖拽跨窗口移动》
        DragDrop.DoDragDrop(this, data, DragDropEffects.Move);
        _dragSource = null;
        viewModel.Refresh();
    }

    private void Slot_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    private void Slot_Drop(object sender, DragEventArgs e)
    {
        if (DataContext is not BoardViewModel viewModel || GetSlot(sender) is not { } target ||
            e.Data.GetData(DragFormat) is not string sourceId)
        {
            return;
        }

        viewModel.DropItem(sourceId, target);
        e.Handled = true;
    }

    private void Slot_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not BoardViewModel viewModel || sender is not FrameworkElement element ||
            element.DataContext is not SlotViewModel slot)
        {
            return;
        }

        viewModel.SelectSlot(slot);
        ContextMenu menu = new();
        if (slot.Item is null)
        {
            BuildNewMenu(menu, viewModel);
        }
        else
        {
            AppItem item = slot.Item;
            menu.Items.Add(CreateMenuItem("打开", () => viewModel.RequestOpen(item)));
            menu.Items.Add(CreateMenuItem("修改", () => viewModel.RequestEdit(item)));
            menu.Items.Add(CreateMenuItem("重命名", () => BeginRename(viewModel, slot)));
            menu.Items.Add(CreateMenuItem("移除", () => viewModel.RemoveItems(new[] { item.Id })));
            menu.Items.Add(CreateMenuItem("删除", () =>
            {
                if (ConfirmDelete(item))
                {
                    viewModel.DeleteItems(new[] { item.Id });
                }
            }));
            if (item.IsFolder)
            {
                menu.Items.Add(CreateMenuItem("移除文件夹", () =>
                {
                    if (ConfirmRelease(item))
                    {
                        viewModel.ReleaseFolder(item.Id);
                    }
                }));
            }
        }

        menu.PlacementTarget = element;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static MenuItem CreateMenuItem(string header, Action action)
    {
        MenuItem menuItem = new() { Header = header };
        menuItem.Click += (_, _) => action();
        return menuItem;
    }

    private static void BuildNewMenu(ContextMenu menu, BoardViewModel viewModel)
    {
        MenuItem newItem = new() { Header = "新建" };
        MenuItem addItem = CreateMenuItem("添加", () => ChooseAndAdd(viewModel));
        MenuItem folderItem = CreateMenuItem("文件夹", viewModel.RequestNewFolder);
        newItem.Items.Add(addItem);
        newItem.Items.Add(folderItem);
        menu.Items.Add(newItem);
    }

    private static void ChooseAndAdd(BoardViewModel viewModel)
    {
        OpenFileDialog dialog = new()
        {
            Title = "选择要添加的应用",
            Filter = "可执行文件|*.exe;*.bat;*.cmd;*.com;*.jar;*.msi;*.lnk|所有文件|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
        {
            viewModel.AddApp(dialog.FileName, Path.GetFileName(dialog.FileName));
        }
    }

    private static bool ConfirmDelete(AppItem item)
    {
        string text = item.IsFolder
            ? $"确定删除文件夹“{item.Name}”吗？\n将对其中的 {FolderHelper.Flatten(item).Count} 个应用执行删除并移除整个文件夹。"
            : $"确定删除应用“{item.Name}”吗？\n路径：{item.Path}\n若配置了卸载程序将先执行卸载。";
        Window? owner = Window.GetWindow(Application.Current?.MainWindow);
        return MessageBox.Show(owner!, text, "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning) ==
               MessageBoxResult.Yes;
    }

    private static bool ConfirmRelease(AppItem folder)
    {
        List<AppItem> apps = FolderHelper.Flatten(folder);
        if (apps.Count == 0)
        {
            return true;
        }

        int pages = (apps.Count + 99) / 100;
        string text = $"确定移除文件夹“{folder.Name}”的外壳并释放内容吗？\n" +
                      $"应用数：{apps.Count}，将释放到主界面新插入的 {pages} 页。";
        Window? owner = Application.Current?.MainWindow;
        return MessageBox.Show(owner!, text, "移除文件夹", MessageBoxButton.YesNo, MessageBoxImage.Question) ==
               MessageBoxResult.Yes;
    }

    private void BeginRename(BoardViewModel viewModel, SlotViewModel slot)
    {
        if (slot.Item is null)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            slot.BeginEdit();
            SlotItems.UpdateLayout();
            TextBox? editor = FindRenameBox(SlotItems, slot);
            editor?.Focus();
            editor?.SelectAll();
        }));
    }

    private static TextBox? FindRenameBox(DependencyObject root, SlotViewModel slot)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int index = 0; index < count; index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);
            if (child is TextBox box && ReferenceEquals(box.DataContext, slot))
            {
                return box;
            }

            TextBox? nested = FindRenameBox(child, slot);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private void RenameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox box && box.IsVisible)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                box.Focus();
                box.SelectAll();
            }));
        }
    }

    private void RenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (GetSlot(sender) is not { } slot)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            CommitRename(slot);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            slot.CancelEdit();
            e.Handled = true;
        }
    }

    private void RenameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (GetSlot(sender) is { } slot && slot.IsEditing)
        {
            CommitRename(slot);
        }
    }

    private void CommitRename(SlotViewModel slot)
    {
        if (!slot.IsEditing || DataContext is not BoardViewModel viewModel || slot.Item is null)
        {
            return;
        }

        slot.IsEditing = false;
        if (!viewModel.TryRename(slot.Item.Id, slot.EditName))
        {
            slot.EditName = slot.Name;
        }
    }
}
