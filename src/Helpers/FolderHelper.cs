using Blur.Models;

namespace Blur.Helpers;

/// <summary>文件夹递归查找、容量判断、展平与释放到主界面新页的纯函数逻辑。</summary>
public static class FolderHelper
{
    /// <summary>
    /// 递归展平文件夹内的所有应用。同一层先收集直接应用，再进入子文件夹；
    /// 同层项目按 slot_index 升序排列，因此外层应用始终先于内层应用。
    /// </summary>
    public static List<AppItem> Flatten(AppItem folder)
    {
        List<AppItem> result = new();
        if (folder is null || !folder.IsFolder)
        {
            return result;
        }

        List<AppItem> ordered = (folder.Children ?? new List<AppItem>())
            .OrderBy(item => item.SlotIndex)
            .ToList();

        foreach (AppItem child in ordered.Where(item => item.IsApp))
        {
            result.Add(child);
        }

        foreach (AppItem child in ordered.Where(item => item.IsFolder))
        {
            result.AddRange(Flatten(child));
        }

        return result;
    }

    /// <summary>在整棵项目树中按 id 查找项目。</summary>
    public static AppItem? FindById(IEnumerable<AppItem> roots, string id)
    {
        foreach (AppItem item in roots)
        {
            if (item.Id == id)
            {
                return item;
            }

            AppItem? nested = FindById(item.Children ?? Enumerable.Empty<AppItem>(), id);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>判断某个文件夹是否还能接收子项（最多 100 个，含子文件夹）。</summary>
    public static bool CanAcceptChild(AppItem folder) =>
        folder is not null && folder.IsFolder && (folder.Children?.Count ?? 0) < 100;

    /// <summary>查找第一个可用的文件夹槽位。</summary>
    public static int FindFirstEmptySlot(AppItem folder)
    {
        if (folder?.Children is null)
        {
            return 0;
        }

        HashSet<int> used = folder.Children
            .Where(item => item.SlotIndex is >= 0 and < 100)
            .Select(item => item.SlotIndex)
            .ToHashSet();
        for (int slot = 0; slot < 100; slot++)
        {
            if (!used.Contains(slot))
            {
                return slot;
            }
        }

        return -1;
    }

    /// <summary>从任意父级中按 id 移除项目；返回是否找到并移除。</summary>
    public static bool RemoveById(List<AppItem> roots, string id)
    {
        AppItem? direct = roots.FirstOrDefault(item => item.Id == id);
        if (direct is not null)
        {
            roots.Remove(direct);
            return true;
        }

        foreach (AppItem item in roots)
        {
            if (item.Children is not null && RemoveById(item.Children, id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>查找项目所在容器；父容器为 null 表示顶层项目。</summary>
    public static AppItem? FindParent(IEnumerable<AppItem> roots, string id)
    {
        List<AppItem> list = roots.ToList();
        if (list.Any(item => item.Id == id))
        {
            return null;
        }

        foreach (AppItem item in list)
        {
            if (item.Children is null)
            {
                continue;
            }

            if (item.Children.Any(child => child.Id == id))
            {
                return item;
            }

            AppItem? nested = FindParent(item.Children, id);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    /// <summary>判断 candidate 是否位于 ancestor 的子树中（含自身）。</summary>
    public static bool IsSelfOrDescendant(AppItem ancestor, string candidateId)
    {
        if (ancestor.Id == candidateId)
        {
            return true;
        }

        return (ancestor.Children ?? new List<AppItem>())
            .Any(child => child.IsFolder && IsSelfOrDescendant(child, candidateId));
    }

    /// <summary>
    /// 在基准页后插入足够的新页，并把文件夹内所有应用释放到主界面。
    /// 顶层文件夹以自身 page_index 为基准；子文件夹以主界面 current_page 为基准。
    /// </summary>
    public static ReleaseResult ReleaseToMainPages(List<AppItem> mainApps, string folderId, int currentPage)
    {
        int safeCurrentPage = Math.Max(0, currentPage);
        AppItem? folder = FindById(mainApps, folderId);
        if (folder is null || !folder.IsFolder)
        {
            return ReleaseResult.Fail("未找到要移除的文件夹", safeCurrentPage);
        }

        AppItem? parent = FindParent(mainApps, folderId);
        bool isTopLevel = parent is null;
        int basePage = isTopLevel ? Math.Max(0, folder.PageIndex) : safeCurrentPage;
        List<AppItem> appsToRelease = Flatten(folder);
        int releasedCount = appsToRelease.Count;

        if (releasedCount == 0)
        {
            string emptyName = folder.Name;
            int totalBefore = PageHelper.CountPages(mainApps);
            RemoveById(mainApps, folderId);
            int afterPage = safeCurrentPage;
            if (isTopLevel)
            {
                PageHelper.CompactEmptyPages(mainApps, totalBefore, ref afterPage);
            }
            else
            {
                afterPage = Math.Clamp(afterPage, 0, PageHelper.CountPages(mainApps) - 1);
            }

            return new ReleaseResult
            {
                Success = true,
                Message = $"已移除空文件夹：{emptyName}",
                ReleasedCount = 0,
                NeededPages = 0,
                BasePage = basePage,
                CurrentPage = afterPage,
                IsEmptyFolder = true
            };
        }

        int neededPages = (releasedCount + 99) / 100;
        int totalPagesBefore = PageHelper.CountPages(mainApps);
        PageHelper.InsertPageAfter(mainApps, basePage, neededPages);
        RemoveById(mainApps, folderId);

        List<AppItem> releasedCopies = appsToRelease.Select(app => app.DeepClone()).ToList();
        for (int index = 0; index < releasedCopies.Count; index++)
        {
            AppItem app = releasedCopies[index];
            app.Type = ItemTypes.App;
            app.Children = null;
            app.PageIndex = basePage + 1 + index / 100;
            app.SlotIndex = index % 100;
            mainApps.Add(app);
        }

        int updatedCurrentPage = safeCurrentPage;
        if (isTopLevel)
        {
            int totalAfterInsert = totalPagesBefore + neededPages;
            PageHelper.CompactEmptyPages(mainApps, totalAfterInsert, ref updatedCurrentPage);
        }
        else
        {
            updatedCurrentPage = Math.Clamp(updatedCurrentPage, 0, PageHelper.CountPages(mainApps) - 1);
        }

        return new ReleaseResult
        {
            Success = true,
            Message = $"已释放 {releasedCount} 个应用至主界面第 {basePage + 1} ~ {basePage + neededPages} 页",
            ReleasedCount = releasedCount,
            NeededPages = neededPages,
            BasePage = basePage,
            CurrentPage = updatedCurrentPage,
            IsEmptyFolder = false
        };
    }
}
