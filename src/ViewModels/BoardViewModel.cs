using System.Collections.ObjectModel;
using Blur.Helpers;
using Blur.Models;
using Blur.Services;

namespace Blur.ViewModels;

/// <summary>主窗口与文件夹窗口共用的选择、图标刷新和打开/编辑请求逻辑。</summary>
public abstract class BoardViewModel : ViewModelBase, IDisposable
{
    protected readonly List<string> _selectedIds = new();
    private bool _disposed;

    protected BoardViewModel(ConfigService configService, IconService iconService, LaunchService launchService)
    {
        Service = configService;
        Icons = iconService;
        Launcher = launchService;
        AppEvents.ConfigChanged += OnConfigChangedFromBus;
    }

    public ObservableCollection<SlotViewModel> Slots { get; } = new();

    public IReadOnlyList<string> SelectedIds => _selectedIds;

    public bool HasSelection => _selectedIds.Count > 0;

    public bool HasSingleSelection => _selectedIds.Count == 1;

    public bool HasMultipleSelection => _selectedIds.Count > 1;

    public abstract BlurConfig Config { get; }

    public virtual string Title => "Blur 应用管理器";

    public ConfigService ConfigService => Service;

    public IconService IconService => Icons;

    public LaunchService LaunchService => Launcher;

    protected ConfigService Service { get; }

    protected IconService Icons { get; }

    protected LaunchService Launcher { get; }

    public event Action<string>? ToastRequested;

    public event Action<AppItem>? OpenFolderRequested;

    public event Action<AppItem>? EditAppRequested;

    public event Action<AppItem>? EditFolderRequested;

    public event Action? NewFolderRequested;

    public void SelectSlot(SlotViewModel? slot, bool additive = false, bool toggle = false)
    {
        if (slot?.Item is null)
        {
            if (!additive)
            {
                _selectedIds.Clear();
            }
        }
        else if (!additive)
        {
            _selectedIds.Clear();
            _selectedIds.Add(slot.Item.Id);
        }
        else if (_selectedIds.Contains(slot.Item.Id))
        {
            if (toggle)
            {
                _selectedIds.Remove(slot.Item.Id);
            }
        }
        else
        {
            _selectedIds.Add(slot.Item.Id);
        }

        ApplySelectionFlags();
        OnSelectionChanged();
    }

    public void ClearSelection()
    {
        _selectedIds.Clear();
        ApplySelectionFlags();
        OnSelectionChanged();
    }

    public virtual OperationResult RequestOpen(AppItem item)
    {
        if (item.IsFolder)
        {
            OpenFolderRequested?.Invoke(item);
            return OperationResult.Ok();
        }

        OperationResult result = Launcher.StartApplication(item.Path);
        if (!result.Success)
        {
            RaiseToast(result.Message);
        }

        return result;
    }

    public void RequestEdit(AppItem item)
    {
        if (item.IsFolder)
        {
            EditFolderRequested?.Invoke(item);
        }
        else
        {
            EditAppRequested?.Invoke(item);
        }
    }

    public void RequestNewFolder() => NewFolderRequested?.Invoke();

    public void Refresh()
    {
        if (!_disposed)
        {
            RebuildBoard();
        }
    }

    protected abstract void RebuildBoard();

    protected abstract void HandleExternalConfigChanged();

    protected void RaiseToast(string message)
    {
        ToastRequested?.Invoke(message);
        AppEvents.RaiseToast(message);
    }

    protected bool SaveOrToast()
    {
        try
        {
            Service.Save(Config);
            return true;
        }
        catch (Exception ex)
        {
            RaiseToast($"保存配置失败：{ex.Message}");
            return false;
        }
    }

    protected void RefreshSlots(IEnumerable<AppItem> scopeItems, int pageIndex)
    {
        Dictionary<int, AppItem> bySlot = new();
        foreach (AppItem item in scopeItems)
        {
            if (item.SlotIndex is >= 0 and < 100 && !bySlot.ContainsKey(item.SlotIndex))
            {
                bySlot[item.SlotIndex] = item;
            }
        }

        Slots.Clear();
        for (int slotIndex = 0; slotIndex < 100; slotIndex++)
        {
            bySlot.TryGetValue(slotIndex, out AppItem? item);
            SlotViewModel slot = new(item, Icons, slotIndex, pageIndex)
            {
                IsSelected = item is not null && _selectedIds.Contains(item.Id)
            };
            Slots.Add(slot);
        }
    }

    protected void RetainSelection(Func<AppItem, bool> predicate)
    {
        _selectedIds.RemoveAll(id =>
        {
            AppItem? item = FolderHelper.FindById(Config.Apps, id);
            return item is null || !predicate(item);
        });
    }

    protected virtual void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasSingleSelection));
        OnPropertyChanged(nameof(HasMultipleSelection));
        OnPropertyChanged(nameof(SelectedIds));
    }

    protected void ApplySelectionFlags()
    {
        foreach (SlotViewModel slot in Slots)
        {
            slot.IsSelected = slot.Item is not null && _selectedIds.Contains(slot.Item.Id);
        }
    }

    private void OnConfigChangedFromBus(ConfigService? sender)
    {
        if (_disposed || !ReferenceEquals(sender, Service))
        {
            return;
        }

        HandleExternalConfigChanged();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        AppEvents.ConfigChanged -= OnConfigChangedFromBus;
        GC.SuppressFinalize(this);
    }

    public abstract OperationResult AddApp(string path, string? name = null);

    public abstract OperationResult AddFolder(string name);

    public abstract bool TryRename(string id, string? newName);

    public abstract OperationResult RemoveItems(IEnumerable<string> ids);

    public abstract OperationResult DeleteItems(IEnumerable<string> ids);

    public abstract OperationResult DropItem(string sourceId, SlotViewModel? targetSlot);

    public abstract OperationResult MoveIntoFolder(string sourceId, string targetFolderId);

    public abstract ReleaseResult ReleaseFolder(string folderId);
}
