using System.Text.Json;
using Blur.Helpers;
using Blur.Models;

namespace Blur.Tests.Tests;

/// <summary>验证文件夹展平顺序、容量、嵌套释放和溢出分页。</summary>
public static class FolderHelperTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("展平：外层应用先于内层且同层按槽位升序", () =>
        {
            AppItem folder = MakeComplexFolder();
            Assert.SequenceEqual(
                new[] { "外层一", "外层二", "内层一", "内层后", "深处应用", "第二子文件夹应用" },
                FolderHelper.Flatten(folder).Select(app => app.Name));
        });

        registry.Add("展平：不把子文件夹本身计入应用列表", () =>
        {
            AppItem folder = MakeComplexFolder();
            List<AppItem> apps = FolderHelper.Flatten(folder);
            Assert.True(apps.All(app => app.IsApp));
            Assert.Equal(6, apps.Count);
        });

        registry.Add("容量：99 个可接收，100 个即满", () =>
        {
            AppItem folder = AppItem.CreateFolder("容量");
            folder.Children = Enumerable.Range(0, 99)
                .Select(slot => AppItem.CreateApp($"应用{slot}", "a.exe", 0, slot))
                .ToList();
            Assert.True(FolderHelper.CanAcceptChild(folder));
            folder.Children.Add(AppItem.CreateApp("第一百个", "a.exe", 0, 99));
            Assert.False(FolderHelper.CanAcceptChild(folder));
            Assert.Equal(-1, FolderHelper.FindFirstEmptySlot(folder));
            Assert.False(FolderHelper.CanAcceptChild(AppItem.CreateApp("不是文件夹", "a.exe")));
        });

        registry.Add("查找：递归查找项目并确定父容器", () =>
        {
            AppItem rootFolder = MakeComplexFolder();
            AppItem rootApp = AppItem.CreateApp("顶层应用", "top.exe");
            List<AppItem> roots = new() { rootApp, rootFolder };
            AppItem firstChild = rootFolder.Children!.Single(child => child.Name == "第一子文件夹");
            AppItem inner = firstChild.Children!.Single(child => child.Name == "内层一");
            AppItem nested = FolderHelper.FindById(roots, inner.Id)!;
            Assert.Equal("内层一", nested.Name);
            Assert.True(ReferenceEquals(firstChild, FolderHelper.FindParent(roots, nested.Id)));
            Assert.Null(FolderHelper.FindParent(roots, rootFolder.Id));
            Assert.Null(FolderHelper.FindById(roots, "不存在"));
        });

        registry.Add("嵌套保护：自身或后代不能作为目标文件夹", () =>
        {
            AppItem folder = MakeComplexFolder();
            AppItem childFolder = folder.Children!.First(child => child.IsFolder);
            Assert.True(FolderHelper.IsSelfOrDescendant(folder, folder.Id));
            Assert.True(FolderHelper.IsSelfOrDescendant(folder, childFolder.Id));
            Assert.False(FolderHelper.IsSelfOrDescendant(childFolder, folder.Id));
        });

        registry.Add("释放顶层文件夹：以自身页为基准插页并保留同页其他应用", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("同页应用", "other.exe", 0, 0),
                AppItem.CreateApp("后一页应用", "later.exe", 1, 0)
            };
            AppItem folder = AppItem.CreateFolder("待释放", 0, 1);
            folder.Children = new List<AppItem>
            {
                AppItem.CreateApp("外一", "a.exe", 0, 0),
                AppItem.CreateApp("外二", "b.exe", 0, 1)
            };
            apps.Add(folder);
            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, folder.Id, 1);
            Assert.True(result.Success);
            Assert.Equal(0, result.BasePage);
            Assert.Equal(1, result.NeededPages);
            Assert.Equal(2, result.ReleasedCount);
            Assert.Equal("已释放 2 个应用至主界面第 1 ~ 1 页", result.Message);
            Assert.Null(FolderHelper.FindById(apps, folder.Id));
            Assert.Equal(2, apps.First(app => app.Name == "后一页应用").PageIndex);
            Assert.SequenceEqual(new[] { "外一", "外二" },
                apps.Where(app => app.PageIndex == 1).OrderBy(app => app.SlotIndex).Select(app => app.Name));
            Assert.Equal(3, PageHelper.CountPages(apps));
        });

        registry.Add("释放顶层唯一文件夹：原页变空后压缩但内容不丢失", () =>
        {
            List<AppItem> apps = new();
            AppItem folder = AppItem.CreateFolder("唯一", 0, 0);
            folder.Children = new List<AppItem>
            {
                AppItem.CreateApp("甲", "a.exe", 0, 0),
                AppItem.CreateApp("乙", "b.exe", 0, 1)
            };
            apps.Add(folder);
            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, folder.Id, 0);
            Assert.True(result.Success);
            Assert.Equal(0, result.CurrentPage);
            Assert.Equal(1, PageHelper.CountPages(apps));
            Assert.True(apps.All(app => app.PageIndex == 0));
            Assert.SequenceEqual(new[] { 0, 1 }, apps.OrderBy(app => app.SlotIndex).Select(app => app.SlotIndex));
        });

        registry.Add("释放子文件夹：基准页是主界面当前页而非父文件夹", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateFolder("顶层父文件夹", 0, 0),
                AppItem.CreateApp("主界面第一页", "one.exe", 1, 0),
                AppItem.CreateApp("主界面第二页", "two.exe", 2, 0)
            };
            AppItem parent = apps[0];
            AppItem nested = AppItem.CreateFolder("子文件夹", 0, 0);
            nested.Children = new List<AppItem>
            {
                AppItem.CreateApp("子一", "a.exe", 0, 0),
                AppItem.CreateApp("子二", "b.exe", 0, 1)
            };
            parent.Children = new List<AppItem> { nested };

            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, nested.Id, 1);
            Assert.True(result.Success);
            Assert.Equal(1, result.BasePage);
            Assert.Equal("已释放 2 个应用至主界面第 2 ~ 2 页", result.Message);
            Assert.Equal(0, parent.Children.Count);
            Assert.Equal(0, apps.Single(app => app.Name == "顶层父文件夹").PageIndex);
            Assert.Equal(3, apps.Single(app => app.Name == "主界面第二页").PageIndex);
            Assert.SequenceEqual(new[] { "子一", "子二" },
                apps.Where(app => app.PageIndex == 2).OrderBy(app => app.SlotIndex).Select(app => app.Name));
            Assert.False(apps.Any(app => ReferenceEquals(app, nested)));
        });

        registry.Add("释放空文件夹：直接移除壳、不插页、不移动后续页", () =>
        {
            List<AppItem> apps = new()
            {
                AppItem.CreateApp("同页应用", "a.exe", 0, 0),
                AppItem.CreateFolder("空文件夹", 0, 1),
                AppItem.CreateApp("后一页", "b.exe", 1, 0)
            };
            string emptyId = apps[1].Id;
            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, emptyId, 0);
            Assert.True(result.Success);
            Assert.True(result.IsEmptyFolder);
            Assert.Equal(0, result.NeededPages);
            Assert.Equal("已移除空文件夹：空文件夹", result.Message);
            Assert.SequenceEqual(new[] { "同页应用", "后一页" }, apps.Select(app => app.Name));
            Assert.Equal(1, apps[1].PageIndex);
            Assert.Equal(2, PageHelper.CountPages(apps));
        });

        registry.Add("释放空文件夹：若它是唯一项目则保留一个空页", () =>
        {
            List<AppItem> apps = new() { AppItem.CreateFolder("只剩空壳", 0, 0) };
            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, apps[0].Id, 0);
            Assert.True(result.Success);
            Assert.Equal(0, apps.Count);
            Assert.Equal(1, PageHelper.CountPages(apps));
            Assert.Equal(0, result.CurrentPage);
        });

        registry.Add("溢出：120 个应用释放为两页，外层先、内层后", () =>
        {
            AppItem folder = AppItem.CreateFolder("大文件夹", 0, 0);
            folder.Children = Enumerable.Range(1, 99)
                .Select(slot => AppItem.CreateApp($"外层{slot:000}", "a.exe", 0, slot))
                .ToList();
            AppItem nested = AppItem.CreateFolder("子文件夹", 0, 0);
            nested.Children = Enumerable.Range(0, 21)
                .Select(slot => AppItem.CreateApp($"内层{slot:000}", "a.exe", 0, slot))
                .ToList();
            folder.Children.Add(nested);
            List<AppItem> apps = new() { folder };

            ReleaseResult result = FolderHelper.ReleaseToMainPages(apps, folder.Id, 0);
            Assert.True(result.Success);
            Assert.Equal(120, result.ReleasedCount);
            Assert.Equal(2, result.NeededPages);
            Assert.Equal(2, PageHelper.CountPages(apps));
            Assert.Equal(100, apps.Count(app => app.PageIndex == 0));
            Assert.Equal(20, apps.Count(app => app.PageIndex == 1));
            Assert.Equal("外层001", apps.Single(app => app.SlotIndex == 0 && app.PageIndex == 0).Name);
            Assert.Equal("内层000", apps.Single(app => app.PageIndex == 0 && app.SlotIndex == 99).Name);
            Assert.Equal("内层001", apps.Single(app => app.PageIndex == 1 && app.SlotIndex == 0).Name);
            Assert.Equal("内层020", apps.Single(app => app.PageIndex == 1 && app.SlotIndex == 19).Name);
        });

        registry.Add("释放：不存在或非文件夹的 id 返回失败且不修改数据", () =>
        {
            List<AppItem> apps = new() { AppItem.CreateApp("应用", "a.exe") };
            ReleaseResult missing = FolderHelper.ReleaseToMainPages(apps, "不存在", 0);
            ReleaseResult wrongType = FolderHelper.ReleaseToMainPages(apps, apps[0].Id, 0);
            Assert.False(missing.Success);
            Assert.False(wrongType.Success);
            Assert.Equal(1, apps.Count);
        });
    }

    private static AppItem MakeComplexFolder()
    {
        AppItem deep = AppItem.CreateFolder("更深层", 0, 0);
        deep.Children = new List<AppItem> { AppItem.CreateApp("深处应用", "deep.exe", 0, 0) };
        AppItem firstChild = AppItem.CreateFolder("第一子文件夹", 0, 1);
        firstChild.Children = new List<AppItem>
        {
            AppItem.CreateApp("内层后", "n2.exe", 0, 3),
            AppItem.CreateApp("内层一", "n1.exe", 0, 2),
            deep
        };
        AppItem secondChild = AppItem.CreateFolder("第二子文件夹", 0, 2);
        secondChild.Children = new List<AppItem>
        {
            AppItem.CreateApp("第二子文件夹应用", "x.exe", 0, 4)
        };
        AppItem folder = AppItem.CreateFolder("根文件夹", 0, 0);
        folder.Children = new List<AppItem>
        {
            AppItem.CreateApp("外层二", "o2.exe", 0, 4),
            firstChild,
            AppItem.CreateApp("外层一", "o1.exe", 0, 0),
            secondChild
        };
        return folder;
    }
}
