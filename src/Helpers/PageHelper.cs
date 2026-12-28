using Blur.Models;

namespace Blur.Helpers;

/// <summary>主界面页、槽位与空页压缩相关的纯函数逻辑。</summary>
public static class PageHelper
{
    /// <summary>查找目标页的第一个空槽；页已满时返回 -1。</summary>
    public static int FindFirstEmptySlot(IEnumerable<AppItem> apps, int pageIndex)
    {
        HashSet<int> used = apps
            .Where(item => item.PageIndex == pageIndex && item.SlotIndex is >= 0 and < 100)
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

    /// <summary>判断某页是否已经占满 100 个槽位。</summary>
    public static bool IsPageFull(IEnumerable<AppItem> apps, int pageIndex) =>
        FindFirstEmptySlot(apps, pageIndex) < 0;

    /// <summary>统计某一页的顶层项目数。</summary>
    public static int CountItemsOnPage(IEnumerable<AppItem> apps, int pageIndex) =>
        apps.Count(item => item.PageIndex == pageIndex);

    /// <summary>页数等于最大页码加一，至少保留一个空页。</summary>
    public static int CountPages(IEnumerable<AppItem> apps)
    {
        int maxPage = -1;
        foreach (AppItem item in apps)
        {
            if (item.PageIndex > maxPage)
            {
                maxPage = item.PageIndex;
            }
        }

        return Math.Max(1, maxPage + 1);
    }

    /// <summary>在指定页之后插入 count 个空页，并同步后移后续顶层项目。</summary>
    public static void InsertPageAfter(List<AppItem> apps, int pageIndex, int count = 1)
    {
        if (count <= 0)
        {
            return;
        }

        int safePage = Math.Max(0, pageIndex);
        foreach (AppItem item in apps)
        {
            if (item.PageIndex > safePage)
            {
                item.PageIndex += count;
            }
        }
    }

    /// <summary>删除所有空页并修正 currentPage；返回压缩后的页数。</summary>
    public static int CompactEmptyPages(List<AppItem> apps, int totalPages, ref int currentPage)
    {
        int pages = Math.Max(1, Math.Max(totalPages, CountPages(apps)));
        for (int page = pages - 1; page >= 0; page--)
        {
            if (pages <= 1 || CountItemsOnPage(apps, page) != 0)
            {
                continue;
            }

            foreach (AppItem item in apps)
            {
                if (item.PageIndex > page)
                {
                    item.PageIndex--;
                }
            }

            pages--;
            if (currentPage > page)
            {
                currentPage--;
            }
        }

        pages = Math.Max(1, pages);
        currentPage = Math.Clamp(currentPage, 0, pages - 1);
        return pages;
    }

    /// <summary>不修改调用方当前页的页压缩入口。</summary>
    public static int CompactEmptyPages(List<AppItem> apps, int totalPages)
    {
        int ignoredCurrentPage = 0;
        return CompactEmptyPages(apps, totalPages, ref ignoredCurrentPage);
    }
}
