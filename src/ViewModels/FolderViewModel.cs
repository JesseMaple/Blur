using Blur.Helpers;
using Blur.Models;
using Blur.Services;

namespace Blur.ViewModels;

/// <summary>独立文件夹窗口的视图模型；所有内容操作都落在当前文件夹的 Children 上。</summary>
public sealed class FolderViewModel : BoardViewModel
{
    // 《TODO:嵌套深度限制与迁移工具》
    private readonly MainViewModel _main;
    private AppItem _folder;
    private bool _missingRaised;

    public FolderViewModel(MainViewModel main, AppItem folder)
        : base(main.ConfigService, main.IconService, main.LaunchService)
    {
        _main = main;
        _folder = folder;
        Refresh();
    }

    public override BlurConfig Config => _main.Config;

    public AppItem Folder => _folder;

    public MainViewModel MainWindowViewModel => _main;

    public override string Title => _folder.Name;

    public event Action? ClosedRequested;

    public override OperationResult AddApp(string path, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            string message = $"文件不存在：{path}";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        if (!FolderHelper.CanAcceptChild(_folder))
        {
            const string message = "文件夹已有 100 个应用，无法放入更多";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        int slot = FolderHelper.FindFirstEmptySlot(_folder);
        if (slot < 0)
        {
            const string message = "文件夹已有 100 个应用，无法放入更多";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        string normalizedName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(path) : name.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            normalizedName = "未命名应用";
        }

        AppItem item = AppItem.CreateApp(normalizedName, path, 0, slot);
        _folder.Children!.Add(item);
        _selectedIds.Clear();
        _selectedIds.Add(item.Id);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        RaiseToast($"已添加：{item.Name}");
        return OperationResult.Ok($"已添加：{item.Name}");
    }

    public override OperationResult AddFolder(string name)
    {
        if (!FolderHelper.CanAcceptChild(_folder))
        {
            const string message = "文件夹已有 100 个应用，无法放入更多";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        int slot = FolderHelper.FindFirstEmptySlot(_folder);
        if (slot < 0)
        {
            return OperationResult.Fail("文件夹已有 100 个应用，无法放入更多");
        }

        string normalizedName = string.IsNullOrWhiteSpace(name) ? "新建文件夹" : name.Trim();
        AppItem folder = AppItem.CreateFolder(normalizedName, 0, slot);
        _folder.Children!.Add(folder);
        _selectedIds.Clear();
        _selectedIds.Add(folder.Id);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        RaiseToast($"已新建文件夹：{normalizedName}");
        return OperationResult.Ok($"已新建文件夹：{normalizedName}");
    }

    public override bool TryRename(string id, string? newName)
    {
        string normalized = (newName ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            RaiseToast("名称不能为空");
            return false;
        }

        AppItem? item = _folder.Children?.FirstOrDefault(child => child.Id == id);
        if (item is null)
        {
            return false;
        }

        if (item.Name == normalized)
        {
            return true;
        }

        item.Name = normalized;
        if (!SaveOrToast())
        {
            return false;
        }

        RaiseToast($"已重命名：{normalized}");
        return true;
    }

    public OperationResult UpdateApp(string id, string? iconPath, string? uninstallerPath) =>
        _main.UpdateApp(id, iconPath, uninstallerPath);

    public OperationResult UpdateFolderName(string id, string? name) =>
        TryRename(id, name) ? OperationResult.Ok("已更新文件夹名称") : OperationResult.Fail("名称不能为空");

    public override OperationResult RemoveItems(IEnumerable<string> ids)
    {
        HashSet<string> wanted = ids.Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        List<AppItem> existing = (_folder.Children ?? new List<AppItem>())
            .Where(item => wanted.Contains(item.Id))
            .ToList();
        if (existing.Count == 0)
        {
            return OperationResult.Fail("未找到要移除的项目");
        }

        foreach (AppItem item in existing)
        {
            _folder.Children!.Remove(item);
        }

        _selectedIds.RemoveAll(wanted.Contains);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        RaiseToast($"已移除 {existing.Count} 个项目");
        return OperationResult.Ok($"已移除 {existing.Count} 个项目");
    }

    public override OperationResult DeleteItems(IEnumerable<string> ids)
    {
        HashSet<string> wanted = ids.Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        List<AppItem> targets = (_folder.Children ?? new List<AppItem>())
            .Where(item => wanted.Contains(item.Id))
            .ToList();
        foreach (AppItem target in targets)
        {
            IEnumerable<AppItem> apps = target.IsFolder ? FolderHelper.Flatten(target) : new[] { target };
            foreach (AppItem app in apps)
            {
                if (string.IsNullOrWhiteSpace(app.UninstallerPath))
                {
                    RaiseToast("未配置卸载程序，将仅从 Blur 中移除记录");
                    continue;
                }

                OperationResult uninstall = Launcher.RunUninstaller(app.UninstallerPath);
                if (!uninstall.Success)
                {
                    RaiseToast(uninstall.Message);
                }
            }
        }

        return RemoveItems(wanted);
    }

    public override ReleaseResult ReleaseFolder(string folderId)
    {
        ReleaseResult result = _main.ReleaseFolder(folderId);
        if (!result.Success)
        {
            RaiseToast(result.Message);
        }

        return result;
    }

    public override OperationResult DropItem(string sourceId, SlotViewModel? targetSlot)
    {
        if (targetSlot is null)
        {
            return OperationResult.Ok();
        }

        if (targetSlot.Item?.IsFolder == true)
        {
            return MoveIntoFolder(sourceId, targetSlot.Item.Id);
        }

        return MoveToSlot(sourceId, targetSlot.SlotIndex);
    }

    public OperationResult MoveToSlot(string sourceId, int targetSlot)
    {
        AppItem? source = _folder.Children?.FirstOrDefault(item => item.Id == sourceId);
        if (source is null)
        {
            return OperationResult.Fail("未找到要移动的项目");
        }

        if (targetSlot is < 0 or >= 100)
        {
            return OperationResult.Fail("目标槽位无效");
        }

        AppItem? target = _folder.Children?.FirstOrDefault(item => item.SlotIndex == targetSlot);
        if (target?.Id == source.Id)
        {
            return OperationResult.Ok();
        }

        if (target?.IsFolder == true)
        {
            return MoveIntoFolder(sourceId, target.Id);
        }

        int oldSlot = source.SlotIndex;
        if (target is not null)
        {
            target.SlotIndex = oldSlot;
        }

        source.SlotIndex = targetSlot;
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        return OperationResult.Ok(target is null ? "已移动" : "已交换位置");
    }

    public override OperationResult MoveIntoFolder(string sourceId, string targetFolderId)
    {
        AppItem? source = _folder.Children?.FirstOrDefault(item => item.Id == sourceId);
        AppItem? target = FolderHelper.FindById(_folder.Children ?? new List<AppItem>(), targetFolderId);
        if (source is null || target is null || !target.IsFolder)
        {
            return OperationResult.Fail("未找到目标文件夹");
        }

        if (FolderHelper.IsSelfOrDescendant(source, targetFolderId))
        {
            return OperationResult.Fail("不能将文件夹移入自身或其子文件夹");
        }

        if (!FolderHelper.CanAcceptChild(target))
        {
            const string message = "文件夹已有 100 个应用，无法放入更多";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        _folder.Children!.Remove(source);
        source.PageIndex = 0;
        source.SlotIndex = FolderHelper.FindFirstEmptySlot(target);
        target.Children ??= new List<AppItem>();
        target.Children.Add(source);
        _selectedIds.Remove(sourceId);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        return OperationResult.Ok($"已移入文件夹：{target.Name}");
    }

    protected override void HandleExternalConfigChanged() => Refresh();

    protected override void RebuildBoard()
    {
        AppItem? found = FolderHelper.FindById(_main.Config.Apps, _folder.Id);
        if (found is null || !found.IsFolder)
        {
            if (!_missingRaised)
            {
                _missingRaised = true;
                RaiseToast("所属文件夹已被移除");
                ClosedRequested?.Invoke();
            }

            return;
        }

        _folder = found;
        OnPropertyChanged(nameof(Folder));
        OnPropertyChanged(nameof(Title));
        RetainSelection(item => _folder.Children?.Any(child => ReferenceEquals(child, item)) == true);
        RefreshSlots(_folder.Children ?? new List<AppItem>(), 0);
        OnSelectionChanged();
    }

}
