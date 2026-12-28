using System.Windows.Media;
using Blur.Models;
using Blur.Services;

namespace Blur.ViewModels;

/// <summary>网格中一个槽位的显示状态；空槽同样保留用于落点与右键新建。</summary>
public sealed class SlotViewModel : ViewModelBase
{
    private bool _isSelected;
    private bool _isEditing;
    private string _editName = string.Empty;

    public SlotViewModel(AppItem? item, IconService iconService, int slotIndex, int pageIndex = 0)
    {
        Item = item;
        SlotIndex = slotIndex;
        PageIndex = pageIndex;
        Icon = item is null ? null : iconService.GetIcon(item);
        Name = item?.Name ?? string.Empty;
        IsMissing = item is not null && item.IsApp &&
                    (string.IsNullOrWhiteSpace(item.Path) || !File.Exists(item.Path));
    }

    public AppItem? Item { get; }

    public int SlotIndex { get; }

    public int PageIndex { get; }

    public ImageSource? Icon { get; }

    public string Name { get; }

    public bool IsEmpty => Item is null;

    public bool IsFolder => Item?.IsFolder == true;

    public bool IsMissing { get; }

    public string ToolTipText
    {
        get
        {
            if (Item is null)
            {
                return string.Empty;
            }

            if (IsMissing)
            {
                return "路径不存在";
            }

            return IsFolder ? $"打开文件夹：{Name}" : $"{Name}\n{Item.Path}";
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public bool IsEditing
    {
        get => _isEditing;
        set => SetProperty(ref _isEditing, value);
    }

    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value);
    }

    public void BeginEdit()
    {
        EditName = Name;
        IsEditing = true;
    }

    public void CancelEdit()
    {
        EditName = Name;
        IsEditing = false;
    }
}
