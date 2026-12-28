using Blur.Helpers;
using Blur.Models;
using Blur.Services;
using Blur.ViewModels;

namespace Blur.Tests.Tests;

/// <summary>主窗口视图模型的添加、重启、页管理、拖拽、重命名和释放集成测试。</summary>
public static class MainViewModelTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("主窗口：顶部选择回填名称、编辑后添加并重启恢复", () =>
        {
            using TempDirectory temp = new("main-add-restart");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel first = Create(temp);
            first.SelectFileForTop(demo);
            Assert.Equal("demo_app.cmd", first.InputText);
            Assert.True(first.CanAdd);
            first.InputText = "我的自定义应用";
            Assert.True(first.ConfirmAddFromInput().Success);
            Assert.Equal(1, first.Config.Apps.Count);
            string id = first.Config.Apps[0].Id;
            AppItem saved = first.Config.Apps[0];
            Assert.Equal("我的自定义应用", saved.Name);
            Assert.Equal(demo, saved.Path);
            Assert.Equal(0, saved.PageIndex);
            Assert.Equal(0, saved.SlotIndex);
            Assert.False(first.CanAdd);
            first.Dispose();

            MainViewModel restarted = new(new ConfigService(temp.Path));
            Assert.Equal(1, restarted.Config.Apps.Count);
            Assert.Equal(id, restarted.Config.Apps[0].Id);
            Assert.Equal("我的自定义应用", restarted.Config.Apps[0].Name);
            Assert.Equal(demo, restarted.Config.Apps[0].Path);
            Assert.True(restarted.Slots.Any(slot => slot.Item?.Id == id));
            restarted.Dispose();
        });

        registry.Add("主窗口：添加到不存在的文件被拒绝且不写记录", () =>
        {
            using TempDirectory temp = new("main-add-missing");
            MainViewModel vm = Create(temp);
            List<string> messages = CaptureToasts(vm);
            OperationResult result = vm.AddApp(Path.Combine(temp.Path, "不存在.exe"), "缺失应用");
            Assert.False(result.Success);
            Assert.Equal(0, vm.Config.Apps.Count);
            Assert.Contains("文件不存在", result.Message);
            Assert.True(messages.Last().Contains("文件不存在"));
            vm.Dispose();
        });

        registry.Add("主窗口：当前页满时在当前页之后插页并跳转到新页", () =>
        {
            using TempDirectory temp = new("main-page-insert");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            List<string> messages = new();
            MainViewModel vm = Create(temp, config => FillPages(config), messages);
            int oldPageOneIdIndex = vm.Config.Apps.FindIndex(app => app.Name == "原第一页应用");
            string oldPageOneId = vm.Config.Apps[oldPageOneIdIndex].Id;
            Assert.Equal(0, vm.CurrentPage);
            Assert.Equal(2, vm.TotalPages);

            OperationResult result = vm.AddApp(demo, "新应用");
            Assert.True(result.Success);
            AppItem added = vm.Config.Apps.Single(app => app.Name == "新应用");
            AppItem oldPageOne = vm.Config.Apps.Single(app => app.Id == oldPageOneId);
            Assert.Equal(1, added.PageIndex);
            Assert.Equal(0, added.SlotIndex);
            Assert.Equal(2, oldPageOne.PageIndex);
            Assert.Equal(1, vm.CurrentPage);
            Assert.Equal(3, vm.TotalPages);
            Assert.Equal(100, vm.Config.Apps.Count(app => app.PageIndex == 0));
            Assert.True(messages.Any(message => message.Contains("已在第 1 页后新建页")));
            Assert.Contains("已添加：新应用", messages.Last());
            vm.Dispose();
        });

        registry.Add("主窗口：移除不重排同页项目，移空页后压缩并修正当前页", () =>
        {
            using TempDirectory temp = new("main-remove-compact");
            MainViewModel vm = Create(temp, config =>
            {
                config.CurrentPage = 2;
                config.Apps.Add(AppItem.CreateApp("A", "a.exe", 0, 1));
                config.Apps.Add(AppItem.CreateApp("B", "b.exe", 0, 5));
                config.Apps.Add(AppItem.CreateApp("C", "c.exe", 1, 0));
                config.Apps.Add(AppItem.CreateApp("D", "d.exe", 2, 0));
            });
            string idA = vm.Config.Apps.Single(app => app.Name == "A").Id;
            string idC = vm.Config.Apps.Single(app => app.Name == "C").Id;
            Assert.True(vm.RemoveItems(new[] { idA }).Success);
            Assert.Equal(2, vm.CurrentPage);
            Assert.Equal(3, vm.TotalPages);
            Assert.Equal(5, vm.Config.Apps.Single(app => app.Name == "B").SlotIndex);
            Assert.False(vm.Config.Apps.Any(app => app.Id == idA));

            Assert.True(vm.RemoveItems(new[] { idC }).Success);
            Assert.Equal(1, vm.CurrentPage);
            Assert.Equal(2, vm.TotalPages);
            Assert.Equal(1, vm.Config.Apps.Single(app => app.Name == "D").PageIndex);
            Assert.Equal(0, vm.Config.Apps.Single(app => app.Name == "D").SlotIndex);
            Assert.Equal(5, vm.Config.Apps.Single(app => app.Name == "B").SlotIndex);
            vm.Dispose();
        });

        registry.Add("主窗口：重命名只改名称、不改路径，空名被拒并提示", () =>
        {
            using TempDirectory temp = new("main-rename");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel vm = Create(temp);
            List<string> messages = CaptureToasts(vm);
            vm.AddApp(demo, "旧名称");
            AppItem item = vm.Config.Apps[0];
            string pathBefore = item.Path!;
            Assert.True(vm.TryRename(item.Id, "  新名称  "));
            Assert.Equal("新名称", item.Name);
            Assert.Equal(pathBefore, item.Path);
            Assert.True(File.Exists(item.Path));

            Assert.False(vm.TryRename(item.Id, "   "));
            Assert.Equal("新名称", item.Name);
            Assert.Equal(pathBefore, item.Path);
            Assert.Equal("名称不能为空", messages.Last());
            vm.Dispose();
        });

        registry.Add("主窗口：顶部输入框选中应用后可提交轻量重命名", () =>
        {
            using TempDirectory temp = new("main-top-rename");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel vm = Create(temp);
            vm.AddApp(demo, "原名称");
            SlotViewModel slot = vm.Slots.First(candidate => candidate.Item?.Name == "原名称");
            vm.SelectSlot(slot);
            Assert.Equal("原名称", vm.InputText);
            Assert.True(vm.CanEditTopInput);
            vm.InputText = "顶部新名称";
            vm.CommitTopInput();
            Assert.Equal("顶部新名称", vm.Config.Apps[0].Name);
            Assert.Equal(demo, vm.Config.Apps[0].Path);
            vm.Dispose();
        });

        registry.Add("主窗口：拖到空槽为移动，拖到应用为交换", () =>
        {
            using TempDirectory temp = new("main-drag-swap");
            MainViewModel vm = Create(temp, config =>
            {
                config.Apps.Add(AppItem.CreateApp("甲", "a.exe", 0, 0));
                config.Apps.Add(AppItem.CreateApp("乙", "b.exe", 0, 1));
            });
            string idA = vm.Config.Apps.Single(app => app.Name == "甲").Id;
            Assert.True(vm.MoveItemToSlot(idA, 0, 5).Success);
            Assert.Equal(5, vm.Config.Apps.Single(app => app.Id == idA).SlotIndex);
            SlotViewModel targetB = vm.Slots[1];
            Assert.True(vm.DropItem(idA, targetB).Success);
            Assert.Equal(1, vm.Config.Apps.Single(app => app.Id == idA).SlotIndex);
            Assert.Equal(5, vm.Config.Apps.Single(app => app.Name == "乙").SlotIndex);
            Assert.Equal("已交换位置", vm.DropItem(idA, vm.Slots[5]).Message);
            vm.Dispose();
        });

        registry.Add("主窗口：拖到文件夹移入其子项并保持目录容量", () =>
        {
            using TempDirectory temp = new("main-drag-folder");
            MainViewModel vm = Create(temp, config =>
            {
                config.Apps.Add(AppItem.CreateApp("待移入", "a.exe", 0, 0));
                AppItem folder = AppItem.CreateFolder("目标文件夹", 0, 1);
                folder.Children.Add(AppItem.CreateApp("已有应用", "old.exe", 0, 0));
                config.Apps.Add(folder);
            });
            string appId = vm.Config.Apps.Single(app => app.Name == "待移入").Id;
            AppItem folder = vm.Config.Apps.Single(app => app.IsFolder);
            SlotViewModel folderSlot = vm.Slots[1];
            Assert.True(vm.DropItem(appId, folderSlot).Success);
            Assert.False(vm.Config.Apps.Any(app => app.Id == appId));
            AppItem moved = folder.Children!.Single(child => child.Id == appId);
            Assert.Equal(1, moved.SlotIndex);
            Assert.Equal(0, moved.PageIndex);
            Assert.Equal(2, folder.Children.Count);
            vm.Dispose();
        });

        registry.Add("主窗口：满 100 的文件夹拒绝拖入并给出指定提示", () =>
        {
            using TempDirectory temp = new("main-folder-full");
            List<string> messages = new();
            MainViewModel vm = Create(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("满文件夹", 0, 0);
                folder.Children = Enumerable.Range(0, 100)
                    .Select(slot => AppItem.CreateApp($"子{slot}", "child.exe", 0, slot))
                    .ToList();
                config.Apps.Add(folder);
                config.Apps.Add(AppItem.CreateApp("外层应用", "outside.exe", 0, 1));
            }, messages);
            AppItem full = vm.Config.Apps.Single(app => app.Name == "满文件夹");
            string outsideId = vm.Config.Apps.Single(app => app.Name == "外层应用").Id;
            OperationResult result = vm.MoveIntoFolder(outsideId, full.Id);
            Assert.False(result.Success);
            Assert.Equal("文件夹已有 100 个应用，无法放入更多", result.Message);
            Assert.Equal(100, full.Children!.Count);
            Assert.Equal(2, vm.Config.Apps.Count);
            Assert.Equal(outsideId, vm.Config.Apps.Single(app => app.Name == "外层应用").Id);
            Assert.Equal("文件夹已有 100 个应用，无法放入更多", messages.Last());
            vm.Dispose();
        });

        registry.Add("主窗口：允许重名但每个项目 id 唯一", () =>
        {
            using TempDirectory temp = new("main-same-name");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel vm = Create(temp);
            Assert.True(vm.AddApp(demo, "同名应用").Success);
            Assert.True(vm.AddApp(demo, "同名应用").Success);
            Assert.True(vm.AddFolder("同名项目").Success);
            Assert.True(vm.AddFolder("同名项目").Success);
            Assert.Equal(4, vm.Config.Apps.Count);
            Assert.Equal(2, vm.Config.Apps.Count(app => app.Name == "同名应用"));
            Assert.Equal(4, vm.Config.Apps.Select(app => app.Id).Distinct().Count());
            Assert.Equal(2, vm.Config.Apps.Count(app => app.Name == "同名项目"));
            vm.Dispose();
        });

        registry.Add("主窗口：翻页后 current_page 持久化到新实例", () =>
        {
            using TempDirectory temp = new("main-page-persist");
            MainViewModel first = Create(temp, config =>
            {
                for (int slot = 0; slot < 100; slot++)
                {
                    config.Apps.Add(AppItem.CreateApp($"第零页{slot}", "a.exe", 0, slot));
                }

                config.Apps.Add(AppItem.CreateApp("第一页应用", "b.exe", 1, 0));
            });
            first.NextPage();
            Assert.Equal(1, first.CurrentPage);
            Assert.True(first.CanGoPrevious);
            Assert.False(first.CanGoNext);
            first.Dispose();
            MainViewModel restarted = new(new ConfigService(temp.Path));
            Assert.Equal(1, restarted.CurrentPage);
            Assert.Equal(2, restarted.TotalPages);
            restarted.Dispose();
        });

        registry.Add("主窗口：拖到翻页区移动到相邻页后空页被压缩", () =>
        {
            using TempDirectory temp = new("main-page-drag");
            MainViewModel vm = Create(temp, config =>
            {
                config.Apps.Add(AppItem.CreateApp("移动者", "a.exe", 0, 0));
                config.Apps.Add(AppItem.CreateApp("下一页已有", "b.exe", 1, 0));
            });
            string movingId = vm.Config.Apps.Single(app => app.Name == "移动者").Id;
            Assert.True(vm.MoveToAdjacentPage(movingId, 1).Success);
            AppItem moved = vm.Config.Apps.Single(app => app.Id == movingId);
            AppItem existed = vm.Config.Apps.Single(app => app.Name == "下一页已有");
            Assert.Equal(0, existed.PageIndex);
            Assert.Equal(0, existed.SlotIndex);
            Assert.Equal(0, moved.PageIndex);
            Assert.Equal(1, moved.SlotIndex);
            Assert.Equal(1, vm.TotalPages);
            Assert.Equal(0, vm.CurrentPage);
            vm.Dispose();
        });

        registry.Add("主窗口：移除顶层文件夹会递归移除内容并释放空页", () =>
        {
            using TempDirectory temp = new("main-remove-folder");
            MainViewModel vm = Create(temp, config =>
            {
                config.Apps.Add(AppItem.CreateApp("保留", "keep.exe", 0, 0));
                AppItem folder = AppItem.CreateFolder("要移除的文件夹", 1, 0);
                AppItem nested = AppItem.CreateFolder("子夹", 0, 0);
                nested.Children.Add(AppItem.CreateApp("深层", "deep.exe", 0, 0));
                folder.Children.Add(AppItem.CreateApp("直接子项", "child.exe", 0, 1));
                folder.Children.Add(nested);
                config.Apps.Add(folder);
                config.CurrentPage = 1;
            });
            AppItem folder = vm.Config.Apps.Single(app => app.IsFolder);
            Assert.True(vm.RemoveItems(new[] { folder.Id }).Success);
            Assert.Single(vm.Config.Apps);
            Assert.Equal("保留", vm.Config.Apps[0].Name);
            Assert.Equal(1, vm.TotalPages);
            Assert.Equal(0, vm.CurrentPage);
            vm.Dispose();
        });

        registry.Add("主窗口：删除未配置卸载程序的应用仅移除记录并提示", () =>
        {
            using TempDirectory temp = new("main-delete-no-uninstaller");
            List<string> messages = new();
            MainViewModel vm = Create(temp, config =>
                config.Apps.Add(AppItem.CreateApp("无卸载", "none.exe", 0, 0)), messages);
            string id = vm.Config.Apps[0].Id;
            Assert.True(vm.DeleteItems(new[] { id }).Success);
            Assert.Equal(0, vm.Config.Apps.Count);
            Assert.True(messages.Any(message => message.Contains("未配置卸载程序")));
            vm.Dispose();
        });

        registry.Add("主窗口：释放顶层文件夹在主界面新页按顺序展开", () =>
        {
            using TempDirectory temp = new("main-release-folder");
            List<string> messages = new();
            MainViewModel vm = Create(temp, config =>
            {
                config.Apps.Add(AppItem.CreateApp("同页", "same.exe", 0, 0));
                AppItem folder = AppItem.CreateFolder("开发工具", 0, 1);
                folder.Children.Add(AppItem.CreateApp("子二", "two.exe", 0, 5));
                folder.Children.Add(AppItem.CreateApp("子一", "one.exe", 0, 2));
                config.Apps.Add(folder);
            }, messages);
            AppItem folder = vm.Config.Apps.Single(app => app.IsFolder);
            ReleaseResult result = vm.ReleaseFolder(folder.Id);
            Assert.True(result.Success);
            Assert.Equal(0, vm.CurrentPage);
            Assert.Equal(2, vm.TotalPages);
            Assert.Equal("同页", vm.Config.Apps.Single(app => app.PageIndex == 0).Name);
            Assert.SequenceEqual(new[] { "子一", "子二" },
                vm.Config.Apps.Where(app => app.PageIndex == 1).OrderBy(app => app.SlotIndex).Select(app => app.Name));
            Assert.Equal("已释放 2 个应用至主界面第 1 ~ 1 页", messages.Last());
            vm.Dispose();
        });
    }

    private static MainViewModel Create(TempDirectory temp, Action<BlurConfig>? setup = null, List<string>? messages = null)
    {
        ConfigService service = new(temp.Path);
        BlurConfig config = service.Load();
        setup?.Invoke(config);
        service.Save(config);
        MainViewModel viewModel = new(new ConfigService(temp.Path));
        if (messages is not null)
        {
            viewModel.ToastRequested += messages.Add;
        }

        return viewModel;
    }

    private static List<string> CaptureToasts(MainViewModel viewModel)
    {
        List<string> messages = new();
        viewModel.ToastRequested += messages.Add;
        return messages;
    }

    private static void FillPages(BlurConfig config)
    {
        for (int slot = 0; slot < 100; slot++)
        {
            config.Apps.Add(AppItem.CreateApp($"第零页应用{slot:000}", "page0.exe", 0, slot));
        }

        config.Apps.Add(AppItem.CreateApp("原第一页应用", "page1.exe", 1, 0));
        config.CurrentPage = 0;
    }

}
