using Blur.Helpers;
using Blur.Models;

namespace Blur.Tests.Tests;

/// <summary>验证空槽查找、插页、页数和空页压缩规则。</summary>
public static class PageHelperTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("空槽：在目标页查找最小空槽", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("甲", "a.exe", 1, 0),
                AppItem.CreateApp("乙", "b.exe", 0, 2),
                AppItem.CreateApp("丙", "c.exe", 0, 0)
            };
            Assert.Equal(1, PageHelper.FindFirstEmptySlot(apps, 0));
            Assert.Equal(1, PageHelper.FindFirstEmptySlot(apps, 1));
            Assert.Equal(0, PageHelper.FindFirstEmptySlot(apps, 2));
        });

        registry.Add("空槽：100 个槽位全部占用时返回 -1", () =>
        {
            List<AppItem> apps = Enumerable.Range(0, 100)
                .Select(slot => AppItem.CreateApp($"应用{slot}", "a.exe", 0, slot))
                .ToList();
            Assert.Equal(-1, PageHelper.FindFirstEmptySlot(apps, 0));
            Assert.True(PageHelper.IsPageFull(apps, 0));
            Assert.False(PageHelper.IsPageFull(apps, 1));
        });

        registry.Add("页数：始终保留至少一个空页", () =>
        {
            List<AppItem> apps = new();
            Assert.Equal(1, PageHelper.CountPages(apps));
            apps.Add(AppItem.CreateApp("应用", "a.exe", 3, 0));
            Assert.Equal(4, PageHelper.CountPages(apps));
        });

        registry.Add("插页：只在指定页之后后移项目", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("零页", "a.exe", 0, 0),
                AppItem.CreateApp("一页", "a.exe", 1, 0),
                AppItem.CreateApp("二页", "a.exe", 2, 0)
            };
            PageHelper.InsertPageAfter(apps, 0);
            Assert.SequenceEqual(new[] { 0, 2, 3 }, apps.Select(app => app.PageIndex));
        });

        registry.Add("插页：一次插入多页且 count 为零无操作", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("当前页", "a.exe", 1, 0),
                AppItem.CreateApp("后续页", "a.exe", 2, 0)
            };
            PageHelper.InsertPageAfter(apps, 1, 2);
            Assert.SequenceEqual(new[] { 1, 4 }, apps.Select(app => app.PageIndex));
            PageHelper.InsertPageAfter(apps, 0, 0);
            Assert.SequenceEqual(new[] { 1, 4 }, apps.Select(app => app.PageIndex));
        });

        registry.Add("页压缩：删除空页并同步前移后续项目", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("第零页", "a.exe", 0, 0),
                AppItem.CreateApp("第二页", "a.exe", 2, 0)
            };
            int currentPage = 2;
            int pages = PageHelper.CompactEmptyPages(apps, 3, ref currentPage);
            Assert.Equal(2, pages);
            Assert.Equal(1, currentPage);
            Assert.SequenceEqual(new[] { 0, 1 }, apps.Select(app => app.PageIndex));
        });

        registry.Add("页压缩：连续尾部空页全部移除并修正当前页", () =>
        {
            List<AppItem> apps = new() { AppItem.CreateApp("首页", "a.exe", 0, 0) };
            int currentPage = 3;
            int pages = PageHelper.CompactEmptyPages(apps, 4, ref currentPage);
            Assert.Equal(1, pages);
            Assert.Equal(0, currentPage);
            Assert.Equal(0, apps[0].PageIndex);
        });

        registry.Add("页压缩：全空时保留一个空页", () =>
        {
            List<AppItem> apps = new();
            int currentPage = 1;
            int pages = PageHelper.CompactEmptyPages(apps, 2, ref currentPage);
            Assert.Equal(1, pages);
            Assert.Equal(0, currentPage);
        });

        registry.Add("页压缩：删除中间页后连续多个后续页均正确前移", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("第零页", "a.exe", 0, 0),
                AppItem.CreateApp("第三页", "a.exe", 3, 0),
                AppItem.CreateApp("第五页", "a.exe", 5, 0)
            };
            int currentPage = 5;
            int pages = PageHelper.CompactEmptyPages(apps, 6, ref currentPage);
            Assert.Equal(3, pages);
            Assert.Equal(2, currentPage);
            Assert.SequenceEqual(new[] { 0, 1, 2 }, apps.Select(app => app.PageIndex));
        });

        registry.Add("页压缩：无修改调用方当前页的重载也可用", () =>
        {
            List<AppItem> apps = new() { AppItem.CreateApp("应用", "a.exe", 1, 0) };
            int pages = PageHelper.CompactEmptyPages(apps, 2);
            Assert.Equal(1, pages);
            Assert.Equal(0, apps[0].PageIndex);
        });
    }
}
