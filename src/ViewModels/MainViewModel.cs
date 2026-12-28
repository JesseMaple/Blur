using Blur.Helpers;
using Blur.Models;
using Blur.Services;

namespace Blur.ViewModels;

/// <summary>主窗口的页管理、顶层增删改、拖拽与文件夹释放业务。</summary>
public sealed class MainViewModel : BoardViewModel
{
    private readonly BlurConfig _config;
    private string _inputText = string.Empty;
    private string? _pendingPath;

    public MainViewModel(
        ConfigService configService,
        IconService? iconService = null,
        LaunchService? launchService = null)
        : base(configService, iconService ?? new IconService(), launchService ?? new LaunchService())
    {
        _config = configService.Load();
        Refresh();
    }

    public override BlurConfig Config => _config;

    public string? InitialMessage => Service.LastLoadMessage;

    public LayoutConfig Layout => _config.Layout;

    public int CurrentPage => _config.CurrentPage;

    public int TotalPages => PageHelper.CountPages(_config.Apps);

    public int CurrentPageNumber => CurrentPage + 1;

    public bool CanGoPrevious => CurrentPage > 0;

    public bool CanGoNext => CurrentPage < TotalPages - 1;

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(ShowNamePlaceholder));
            }
        }
    }

    public string? PendingPath => _pendingPath;

    public bool ShowNamePlaceholder => string.IsNullOrEmpty(_inputText);

    public bool CanAdd => !string.IsNullOrWhiteSpace(_pendingPath);

    public bool CanEditTopInput => CanAdd ||
                                   (SelectedIds.Count == 1 && SelectedItem?.IsApp == true);

    public bool CanModify => SelectedIds.Count == 1;

    public bool CanRemove => SelectedIds.Count > 0;

    public bool CanDelete => SelectedIds.Count > 0;

    private AppItem? SelectedItem =>
        SelectedIds.Count == 1
            ? _config.Apps.FirstOrDefault(item => item.Id == SelectedIds[0])
            : null;

    public void SelectFileForTop(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _pendingPath = path;
        InputText = Path.GetFileName(path);
        if (SelectedIds.Count > 0)
        {
            SelectSlot(null);
        }
        else
        {
            OnSelectionChanged();
        }
    }

    public OperationResult ConfirmAddFromInput()
    {
        if (string.IsNullOrWhiteSpace(_pendingPath))
        {
            const string message = "请先选择要添加的应用";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        string path = _pendingPath;
        string name = InputText;
        return AddApp(path, name);
    }

    /// <summary>顶部输入框回车或失焦时调用；选中已有应用会进行轻量重命名。</summary>
    public void CommitTopInput()
    {
        if (CanAdd || SelectedIds.Count != 1)
        {
            return;
        }

        AppItem? selected = SelectedItem;
        if (selected is null || !selected.IsApp)
        {
            return;
        }

        string requested = InputText.Trim();
        if (requested == selected.Name)
        {
            InputText = selected.Name;
            return;
        }

        if (!TryRename(selected.Id, requested))
        {
            InputText = selected.Name;
        }
    }

    public override OperationResult AddApp(string path, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            string message = $"文件不存在：{path}";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        string normalizedName = string.IsNullOrWhiteSpace(name)
            ? Path.GetFileName(path)
            : name.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            normalizedName = "未命名应用";
        }

        int page = CurrentPage;
        int slot = PageHelper.FindFirstEmptySlot(_config.Apps, page);
        bool inserted = false;
        if (slot < 0)
        {
            PageHelper.InsertPageAfter(_config.Apps, page);
            page++;
            slot = 0;
            inserted = true;
            _config.CurrentPage = page;
        }

        AppItem item = AppItem.CreateApp(normalizedName, path, page, slot);
        _config.Apps.Add(item);
        _pendingPath = null;
        _selectedIds.Clear();
        _selectedIds.Add(item.Id);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        if (inserted)
        {
            RaiseToast($"已在第 {page} 页后新建页");
        }

        RaiseToast($"已添加：{item.Name}");
        return OperationResult.Ok($"已添加：{item.Name}");
    }

    public override OperationResult AddFolder(string name)
    {
        string normalizedName = string.IsNullOrWhiteSpace(name) ? "新建文件夹" : name.Trim();
        int page = CurrentPage;
        int slot = PageHelper.FindFirstEmptySlot(_config.Apps, page);
        bool inserted = false;
        if (slot < 0)
        {
            PageHelper.InsertPageAfter(_config.Apps, page);
            page++;
            slot = 0;
            inserted = true;
            _config.CurrentPage = page;
        }

        AppItem folder = AppItem.CreateFolder(normalizedName, page, slot);
        _config.Apps.Add(folder);
        _pendingPath = null;
        _selectedIds.Clear();
        _selectedIds.Add(folder.Id);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        if (inserted)
        {
            RaiseToast($"已在第 {page} 页后新建页");
        }

        RaiseToast($"已新建文件夹：{folder.Name}");
        return OperationResult.Ok($"已新建文件夹：{folder.Name}");
    }

    public void GoToPage(int page)
    {
        int safePage = Math.Clamp(page, 0, TotalPages - 1);
        if (safePage == _config.CurrentPage)
        {
            return;
        }

        _config.CurrentPage = safePage;
        _pendingPath = null;
        _selectedIds.Clear();
        SaveOrToast();
    }

    public void PreviousPage() => GoToPage(CurrentPage - 1);

    public void NextPage() => GoToPage(CurrentPage + 1);

    public override bool TryRename(string id, string? newName)
    {
        string normalized = (newName ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            RaiseToast("名称不能为空");
            return false;
        }

        AppItem? item = FolderHelper.FindById(_config.Apps, id);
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

    public OperationResult UpdateApp(string id, string? iconPath, string? uninstallerPath)
    {
        AppItem? item = FolderHelper.FindById(_config.Apps, id);
        if (item is null || !item.IsApp)
        {
            return OperationResult.Fail("未找到要修改的应用");
        }

        item.IconPath = iconPath?.Trim() ?? string.Empty;
        item.UninstallerPath = uninstallerPath?.Trim() ?? string.Empty;
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        RaiseToast($"已更新：{item.Name}");
        return OperationResult.Ok($"已更新：{item.Name}");
    }

    public OperationResult UpdateFolderName(string id, string? name)
    {
        AppItem? item = FolderHelper.FindById(_config.Apps, id);
        if (item is null || !item.IsFolder)
        {
            return OperationResult.Fail("未找到要修改的文件夹");
        }

        return TryRename(id, name) ? OperationResult.Ok("已更新文件夹名称") : OperationResult.Fail("名称不能为空");
    }

    public override OperationResult RemoveItems(IEnumerable<string> ids)
    {
        // 《TODO:删除应用后自动重排（待提供用户配置项开关）》
        HashSet<string> wanted = ids.Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        if (wanted.Count == 0)
        {
            return OperationResult.Ok();
        }

        int totalBefore = PageHelper.CountPages(_config.Apps);
        List<string> existing = _config.Apps.Where(item => wanted.Contains(item.Id)).Select(item => item.Id).ToList();
        foreach (string id in wanted)
        {
            FolderHelper.RemoveById(_config.Apps, id);
        }

        int currentPage = _config.CurrentPage;
        PageHelper.CompactEmptyPages(_config.Apps, totalBefore, ref currentPage);
        _config.CurrentPage = currentPage;
        _selectedIds.RemoveAll(wanted.Contains);
        _pendingPath = null;
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        if (existing.Count == 0)
        {
            return OperationResult.Fail("未找到要移除的项目");
        }

        RaiseToast($"已移除 {existing.Count} 个项目");
        return OperationResult.Ok($"已移除 {existing.Count} 个项目");
    }

    public override OperationResult DeleteItems(IEnumerable<string> ids)
    {
        HashSet<string> wanted = ids.Where(id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        List<AppItem> targets = _config.Apps.Where(item => wanted.Contains(item.Id)).ToList();
        foreach (AppItem target in targets)
        {
            IEnumerable<AppItem> apps = target.IsFolder
                ? FolderHelper.Flatten(target)
                : new[] { target };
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
        ReleaseResult result = FolderHelper.ReleaseToMainPages(_config.Apps, folderId, _config.CurrentPage);
        if (!result.Success)
        {
            RaiseToast(result.Message);
            return result;
        }

        _config.CurrentPage = result.CurrentPage;
        _selectedIds.Remove(folderId);
        _pendingPath = null;
        if (!SaveOrToast())
        {
            return ReleaseResult.Fail("保存配置失败", _config.CurrentPage);
        }

        RaiseToast(result.Message);
        return result;
    }

    public override OperationResult DropItem(string sourceId, SlotViewModel? targetSlot)
    {
        if (targetSlot is null)
        {
            return OperationResult.Ok();
        }

        if (targetSlot.Item is null)
        {
            return MoveItemToSlot(sourceId, targetSlot.PageIndex, targetSlot.SlotIndex);
        }

        if (targetSlot.Item.IsFolder)
        {
            return MoveIntoFolder(sourceId, targetSlot.Item.Id);
        }

        return MoveItemToSlot(sourceId, targetSlot.PageIndex, targetSlot.SlotIndex);
    }

    public OperationResult MoveItemToSlot(string sourceId, int targetPage, int targetSlot)
    {
        AppItem? source = _config.Apps.FirstOrDefault(item => item.Id == sourceId);
        if (source is null)
        {
            return OperationResult.Fail("未找到要移动的项目");
        }

        if (targetPage < 0 || targetSlot is < 0 or >= 100)
        {
            return OperationResult.Fail("目标槽位无效");
        }

        AppItem? target = _config.Apps.FirstOrDefault(item =>
            item.PageIndex == targetPage && item.SlotIndex == targetSlot);
        if (target?.Id == source.Id)
        {
            return OperationResult.Ok();
        }

        if (target?.IsFolder == true)
        {
            return MoveIntoFolder(sourceId, target.Id);
        }

        int oldPage = source.PageIndex;
        int oldSlot = source.SlotIndex;
        if (target is not null)
        {
            target.PageIndex = oldPage;
            target.SlotIndex = oldSlot;
        }

        source.PageIndex = targetPage;
        source.SlotIndex = targetSlot;
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        return OperationResult.Ok(target is null ? "已移动" : "已交换位置");
    }

    public override OperationResult MoveIntoFolder(string sourceId, string targetFolderId)
    {
        AppItem? source = FolderHelper.FindById(_config.Apps, sourceId);
        AppItem? targetFolder = FolderHelper.FindById(_config.Apps, targetFolderId);
        if (source is null || targetFolder is null || !targetFolder.IsFolder)
        {
            return OperationResult.Fail("未找到目标文件夹");
        }

        if (FolderHelper.IsSelfOrDescendant(source, targetFolderId))
        {
            return OperationResult.Fail("不能将文件夹移入自身或其子文件夹");
        }

        if (!FolderHelper.CanAcceptChild(targetFolder))
        {
            const string message = "文件夹已有 100 个应用，无法放入更多";
            RaiseToast(message);
            return OperationResult.Fail(message);
        }

        int totalBefore = PageHelper.CountPages(_config.Apps);
        AppItem? parent = FolderHelper.FindParent(_config.Apps, sourceId);
        bool wasTopLevel = parent is null;
        if (!FolderHelper.RemoveById(_config.Apps, sourceId))
        {
            return OperationResult.Fail("未找到要移动的项目");
        }

        source.PageIndex = 0;
        source.SlotIndex = FolderHelper.FindFirstEmptySlot(targetFolder);
        targetFolder.Children ??= new List<AppItem>();
        targetFolder.Children.Add(source);

        if (wasTopLevel)
        {
            int currentPage = _config.CurrentPage;
            PageHelper.CompactEmptyPages(_config.Apps, totalBefore, ref currentPage);
            _config.CurrentPage = currentPage;
        }

        _selectedIds.Remove(sourceId);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        return OperationResult.Ok($"已移入文件夹：{targetFolder.Name}");
    }

    public OperationResult MoveToAdjacentPage(string sourceId, int pageDelta)
    {
        AppItem? source = _config.Apps.FirstOrDefault(item => item.Id == sourceId);
        if (source is null)
        {
            return OperationResult.Fail("未找到要移动的项目");
        }

        int targetPage = source.PageIndex + pageDelta;
        if (targetPage < 0 || targetPage >= TotalPages)
        {
            return OperationResult.Fail("目标页不存在");
        }

        int targetSlot = PageHelper.FindFirstEmptySlot(_config.Apps, targetPage);
        if (targetSlot < 0)
        {
            return OperationResult.Fail("目标页已满");
        }

        source.PageIndex = targetPage;
        source.SlotIndex = targetSlot;
        int totalBefore = PageHelper.CountPages(_config.Apps);
        int currentPage = _config.CurrentPage;
        PageHelper.CompactEmptyPages(_config.Apps, totalBefore, ref currentPage);
        _config.CurrentPage = currentPage;
        _selectedIds.Remove(sourceId);
        if (!SaveOrToast())
        {
            return OperationResult.Fail("保存配置失败");
        }

        return OperationResult.Ok("已移动到相邻页");
    }

    protected override void HandleExternalConfigChanged() => Refresh();

    protected override void RebuildBoard()
    {
        int pages = PageHelper.CountPages(_config.Apps);
        if (_config.CurrentPage < 0)
        {
            _config.CurrentPage = 0;
        }
        else if (_config.CurrentPage >= pages)
        {
            _config.CurrentPage = pages - 1;
        }

        RetainSelection(item => _config.Apps.Any(top => ReferenceEquals(top, item)));
        RefreshSlots(_config.Apps.Where(item => item.PageIndex == CurrentPage), CurrentPage);
        OnSelectionChanged();
        OnPropertyChanged(nameof(CurrentPage));
        OnPropertyChanged(nameof(CurrentPageNumber));
        OnPropertyChanged(nameof(TotalPages));
        OnPropertyChanged(nameof(CanGoPrevious));
        OnPropertyChanged(nameof(CanGoNext));
    }

    protected override void OnSelectionChanged()
    {
        base.OnSelectionChanged();
        if (_pendingPath is null)
        {
            AppItem? selected = SelectedItem;
            _inputText = selected?.IsApp == true ? selected.Name : string.Empty;
            OnPropertyChanged(nameof(InputText));
        }

        OnPropertyChanged(nameof(ShowNamePlaceholder));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanEditTopInput));
        OnPropertyChanged(nameof(CanModify));
        OnPropertyChanged(nameof(CanRemove));
        OnPropertyChanged(nameof(CanDelete));
    }
}
