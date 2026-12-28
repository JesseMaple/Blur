using Blur.Helpers;
using Blur.Models;
using Blur.Services;
using Blur.ViewModels;

namespace Blur.Tests.Tests;

/// <summary>验证文件夹窗口业务、子文件夹释放到主界面、窗口关闭请求及真实卸载程序调用。</summary>
public static class FolderAndLaunchTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("文件夹窗口：添加与新建只写入 children，不占用主界面槽位", () =>
        {
            using TempDirectory temp = new("folder-add");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel main = CreateMain(temp);
            Assert.True(main.AddFolder("工具").Success);
            AppItem folder = main.Config.Apps[0];
            using FolderViewModel folderViewModel = new(main, folder);
            Assert.True(folderViewModel.AddApp(demo, "文件夹内应用").Success);
            Assert.True(folderViewModel.AddFolder("子文件夹").Success);
            Assert.Equal(2, folder.Children!.Count);
            Assert.Equal(0, folder.Children[0].SlotIndex);
            Assert.Equal(1, folder.Children[1].SlotIndex);
            Assert.Equal(1, main.Config.Apps.Count);
            Assert.Equal(0, folder.PageIndex);
            main.Dispose();
        });

        registry.Add("文件夹窗口：改名同步窗口标题并保留子项", () =>
        {
            using TempDirectory temp = new("folder-title-rename");
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("旧标题", 0, 0);
                folder.Children.Add(AppItem.CreateApp("子应用", "child.exe", 0, 0));
                config.Apps.Add(folder);
            });
            AppItem folder = main.Config.Apps[0];
            using FolderViewModel folderViewModel = new(main, folder);
            Assert.True(folderViewModel.TryRename(folder.Children![0].Id, "子应用新名"));
            Assert.Equal("子应用新名", folder.Children[0].Name);
            Assert.True(main.TryRename(folder.Id, "新标题"));
            Assert.Equal("新标题", folderViewModel.Title);
            main.Dispose();
        });

        registry.Add("文件夹窗口：可创建子文件夹，子窗口继续添加三层内容并写盘", () =>
        {
            using TempDirectory temp = new("folder-nested-add");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            MainViewModel main = CreateMain(temp);
            main.AddFolder("第一层");
            AppItem first = main.Config.Apps[0];
            using FolderViewModel firstViewModel = new(main, first);
            firstViewModel.AddFolder("第二层");
            AppItem second = first.Children![0];
            using FolderViewModel secondViewModel = new(main, second);
            secondViewModel.AddApp(demo, "第三层应用");
            main.Dispose();

            BlurConfig reloaded = new ConfigService(temp.Path).Load();
            Assert.Equal("第一层", reloaded.Apps[0].Name);
            Assert.Equal("第二层", reloaded.Apps[0].Children![0].Name);
            Assert.Equal("第三层应用", reloaded.Apps[0].Children![0].Children![0].Name);
            Assert.Equal(1, reloaded.Apps[0].Children[0].Children.Count);
        });

        registry.Add("文件夹窗口：子文件夹释放到主界面当前页后的新页，不进入父文件夹", () =>
        {
            using TempDirectory temp = new("folder-release-nested");
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem top = AppItem.CreateFolder("顶层父文件夹", 0, 0);
                AppItem nested = AppItem.CreateFolder("子文件夹", 0, 0);
                nested.Children.Add(AppItem.CreateApp("子一", "a.exe", 0, 0));
                nested.Children.Add(AppItem.CreateApp("子二", "b.exe", 0, 1));
                top.Children.Add(nested);
                config.Apps.Add(top);
                config.Apps.Add(AppItem.CreateApp("主界面第一页", "one.exe", 1, 0));
                config.Apps.Add(AppItem.CreateApp("主界面第二页", "two.exe", 2, 0));
                config.CurrentPage = 1;
            });
            AppItem top = main.Config.Apps.Single(app => app.IsFolder);
            AppItem nested = top.Children![0];
            using FolderViewModel folderViewModel = new(main, top);
            ReleaseResult result = folderViewModel.ReleaseFolder(nested.Id);
            Assert.True(result.Success);
            Assert.Equal(1, result.BasePage);
            Assert.Equal(1, main.CurrentPage);
            Assert.Equal(0, top.Children.Count);
            Assert.Equal(4, main.TotalPages);
            Assert.Equal(0, top.PageIndex);
            Assert.Equal(3, main.Config.Apps.Single(app => app.Name == "主界面第二页").PageIndex);
            Assert.SequenceEqual(new[] { "子一", "子二" },
                main.Config.Apps.Where(app => app.PageIndex == 2).OrderBy(app => app.SlotIndex).Select(app => app.Name));
            Assert.False(top.Children.Any(child => child.IsApp));
            main.Dispose();
        });

        registry.Add("文件夹窗口：第 101 个子项被拒绝且添加/新建均提示指定文案", () =>
        {
            using TempDirectory temp = new("folder-full-add");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            List<string> messages = new();
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("满文件夹", 0, 0);
                folder.Children = Enumerable.Range(0, 100)
                    .Select(slot => AppItem.CreateApp($"已有{slot}", "child.exe", 0, slot))
                    .ToList();
                config.Apps.Add(folder);
            });
            AppItem folder = main.Config.Apps[0];
            using FolderViewModel folderViewModel = new(main, folder);
            folderViewModel.ToastRequested += messages.Add;
            OperationResult addResult = folderViewModel.AddApp(demo, "第 101 个");
            OperationResult folderResult = folderViewModel.AddFolder("第 101 个文件夹");
            Assert.False(addResult.Success);
            Assert.False(folderResult.Success);
            Assert.Equal("文件夹已有 100 个应用，无法放入更多", addResult.Message);
            Assert.Equal("文件夹已有 100 个应用，无法放入更多", folderResult.Message);
            Assert.Equal(100, folder.Children!.Count);
            Assert.Equal(2, messages.Count(message => message == "文件夹已有 100 个应用，无法放入更多"));
            Assert.Equal(1, main.Config.Apps.Count);
            main.Dispose();
        });

        registry.Add("文件夹窗口：拖拽支持移动、交换与移入子文件夹", () =>
        {
            using TempDirectory temp = new("folder-drag");
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("目录", 0, 0);
                folder.Children.Add(AppItem.CreateApp("甲", "a.exe", 0, 0));
                folder.Children.Add(AppItem.CreateApp("乙", "b.exe", 0, 1));
                folder.Children.Add(AppItem.CreateFolder("子夹", 0, 2));
                config.Apps.Add(folder);
            });
            AppItem top = main.Config.Apps[0];
            using FolderViewModel folderViewModel = new(main, top);
            string idA = top.Children!.Single(app => app.Name == "甲").Id;
            Assert.True(folderViewModel.DropItem(idA, folderViewModel.Slots[5]).Success);
            Assert.Equal(5, top.Children.Single(app => app.Id == idA).SlotIndex);
            Assert.True(folderViewModel.DropItem(idA, folderViewModel.Slots[1]).Success);
            Assert.Equal(1, top.Children.Single(app => app.Id == idA).SlotIndex);
            Assert.Equal(5, top.Children.Single(app => app.Name == "乙").SlotIndex);
            AppItem sub = top.Children.Single(app => app.IsFolder);
            Assert.True(folderViewModel.DropItem(idA, folderViewModel.Slots[2]).Success);
            Assert.Equal(2, top.Children.Count);
            Assert.Equal(idA, sub.Children!.Single().Id);
            Assert.True(folderViewModel.DropItem(sub.Id, folderViewModel.Slots[0]).Success);
            Assert.Equal("不能将文件夹移入自身或其子文件夹", folderViewModel.DropItem(sub.Id, folderViewModel.Slots.First(slot => slot.Item?.Id == sub.Id)).Message);
            main.Dispose();
        });

        registry.Add("文件夹窗口：所属文件夹被移除时请求关闭并提示", () =>
        {
            using TempDirectory temp = new("folder-closed");
            List<string> messages = new();
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("将被移除", 0, 0);
                folder.Children.Add(AppItem.CreateApp("内容", "child.exe", 0, 0));
                config.Apps.Add(folder);
            });
            AppItem folder = main.Config.Apps[0];
            using FolderViewModel folderViewModel = new(main, folder);
            bool closed = false;
            folderViewModel.ToastRequested += messages.Add;
            folderViewModel.ClosedRequested += () => closed = true;
            ReleaseResult result = main.ReleaseFolder(folder.Id);
            Assert.True(result.Success);
            Assert.True(closed);
            Assert.True(messages.Any(message => message == "所属文件夹已被移除"));
            main.Dispose();
        });

        registry.Add("文件夹窗口：释放空子文件夹不插页，父文件夹保留", () =>
        {
            using TempDirectory temp = new("folder-release-empty");
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem parent = AppItem.CreateFolder("父夹", 0, 0);
                parent.Children.Add(AppItem.CreateApp("外层应用", "outer.exe", 0, 0));
                parent.Children.Add(AppItem.CreateFolder("空子夹", 0, 1));
                config.Apps.Add(parent);
                config.Apps.Add(AppItem.CreateApp("下一页", "next.exe", 1, 0));
            });
            AppItem top = main.Config.Apps.Single(app => app.IsFolder);
            AppItem empty = top.Children!.Single(app => app.IsFolder);
            using FolderViewModel folderViewModel = new(main, top);
            ReleaseResult result = folderViewModel.ReleaseFolder(empty.Id);
            Assert.True(result.Success);
            Assert.True(result.IsEmptyFolder);
            Assert.Equal(0, result.NeededPages);
            Assert.Equal(1, top.Children.Count);
            Assert.Equal(0, top.Children[0].SlotIndex);
            Assert.Equal(2, main.TotalPages);
            Assert.Equal(1, main.Config.Apps.Single(app => app.Name == "下一页").PageIndex);
            main.Dispose();
        });

        registry.Add("启动服务：不存在的应用或未配置卸载程序时返回中文失败结果", () =>
        {
            using TempDirectory temp = new("launch-invalid");
            LaunchService service = new();
            OperationResult missing = service.StartApplication(Path.Combine(temp.Path, "不存在.exe"));
            OperationResult empty = service.RunUninstaller(null);
            Assert.False(missing.Success);
            Assert.Contains("文件不存在", missing.Message);
            Assert.False(empty.Success);
            Assert.Contains("未配置卸载程序", empty.Message);
        });

        registry.Add("启动服务：示例卸载程序真实执行并写出完成标记", () =>
        {
            using TempDirectory temp = new("launch-batch");
            string batch = Path.Combine(temp.Path, "dummy_uninstaller.bat");
            File.Copy(TestPaths.DummyUninstallerPath, batch);
            OperationResult result = new LaunchService().RunUninstaller(batch, 15000);
            string marker = Path.Combine(temp.Path, "uninstalled.marker");
            Assert.True(result.Success, result.Message);
            Assert.True(File.Exists(marker), "卸载脚本应已运行并写出 uninstalled.marker");
            Assert.Contains("uninstalled", File.ReadAllText(marker));
        });

        registry.Add("删除：执行配置的示例卸载程序后移除应用记录", () =>
        {
            using TempDirectory temp = new("delete-run-uninstaller");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            string batch = Path.Combine(temp.Path, "dummy_uninstaller.bat");
            File.Copy(TestPaths.DummyUninstallerPath, batch);
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem app = AppItem.CreateApp("待卸载", demo);
                app.UninstallerPath = batch;
                config.Apps.Add(app);
            });
            string id = main.Config.Apps[0].Id;
            OperationResult result = main.DeleteItems(new[] { id });
            Assert.True(result.Success);
            Assert.Equal(0, main.Config.Apps.Count);
            Assert.True(File.Exists(Path.Combine(temp.Path, "uninstalled.marker")));
            main.Dispose();
        });

        registry.Add("删除：删除文件夹会递归执行内部应用卸载程序并移除整棵树", () =>
        {
            using TempDirectory temp = new("delete-folder-recursive");
            string demo = TestPaths.CopyDemoApp(temp.Path);
            string batch = Path.Combine(temp.Path, "dummy_uninstaller.bat");
            File.Copy(TestPaths.DummyUninstallerPath, batch);
            MainViewModel main = CreateMain(temp, config =>
            {
                AppItem folder = AppItem.CreateFolder("带卸载项目的文件夹", 0, 0);
                AppItem nested = AppItem.CreateFolder("嵌套", 0, 0);
                AppItem app = AppItem.CreateApp("待卸载", demo);
                app.UninstallerPath = batch;
                nested.Children.Add(app);
                folder.Children.Add(nested);
                config.Apps.Add(folder);
            });
            Assert.True(main.DeleteItems(new[] { main.Config.Apps[0].Id }).Success);
            Assert.Equal(0, main.Config.Apps.Count);
            Assert.True(File.Exists(Path.Combine(temp.Path, "uninstalled.marker")));
            Assert.Equal(1, main.TotalPages);
            main.Dispose();
        });
    }

    private static MainViewModel CreateMain(TempDirectory temp, Action<BlurConfig>? setup = null)
    {
        ConfigService service = new(temp.Path);
        BlurConfig config = service.Load();
        setup?.Invoke(config);
        service.Save(config);
        return new MainViewModel(new ConfigService(temp.Path));
    }
}
