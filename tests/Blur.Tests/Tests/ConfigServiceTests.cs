using System.Text;
using System.Text.Json;
using Blur.Helpers;
using Blur.Models;
using Blur.Services;

namespace Blur.Tests.Tests;

/// <summary>验证配置往返、UTF-8、备份保留、损坏恢复、参数修正和示例摘要。</summary>
public static class ConfigServiceTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("配置：缺失文件时生成默认配置和 data 目录", () =>
        {
            using TempDirectory temp = new("config-default");
            ConfigService service = new(temp.Path);
            BlurConfig config = service.Load();
            Assert.Equal(1, config.SchemaVersion);
            Assert.Equal(1200d, config.Window.Width);
            Assert.Equal(800d, config.Window.Height);
            Assert.Equal(100, config.Layout.SlotCountPerPage);
            Assert.Equal(100, config.Layout.SlotCountPerFolder);
            Assert.Equal(0, config.Apps.Count);
            Assert.True(File.Exists(service.ConfigPath));
            Assert.Equal(string.Empty, service.LastLoadMessage);
            Assert.False(File.Exists(Path.Combine(temp.Path, "config.json.tmp")));
        });

        registry.Add("配置：保存后重新加载保持中文、嵌套数据与字段一致", () =>
        {
            using TempDirectory temp = new("config-roundtrip");
            ConfigService service = new(temp.Path);
            BlurConfig config = service.Load();
            config.Window.Width = 1432.5;
            config.Window.Height = 912.25;
            config.Window.Maximized = true;
            config.CurrentPage = 0;
            AppItem app = AppItem.CreateApp("中文应用", @"C:\示例\工具\程序.exe", 0, 3);
            app.IconPath = @"C:\示例\图标.png";
            app.UninstallerPath = @"C:\示例\卸载.cmd";
            AppItem folder = AppItem.CreateFolder("开发工具", 0, 7);
            folder.Children!.Add(AppItem.CreateApp("子应用", @"C:\示例\子应用.exe", 0, 2));
            config.Apps.AddRange(new[] { app, folder });
            service.Save(config);

            byte[] bytes = File.ReadAllBytes(service.ConfigPath);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                "配置文件不应写入 UTF-8 BOM");
            string json = Encoding.UTF8.GetString(bytes);
            Assert.Contains("\"name\": \"中文应用\"", json);
            Assert.False(json.Contains("\\u4e2d", StringComparison.OrdinalIgnoreCase));
            Assert.Contains("\n  \"schema_version\": 1", json);

            BlurConfig loaded = new ConfigService(temp.Path).Load();
            Assert.Equal(1432.5, loaded.Window.Width);
            Assert.Equal(912.25, loaded.Window.Height);
            Assert.True(loaded.Window.Maximized);
            Assert.Equal(2, loaded.Apps.Count);
            Assert.Equal("中文应用", loaded.Apps[0].Name);
            Assert.Equal(app.Path, loaded.Apps[0].Path);
            Assert.Equal(app.IconPath, loaded.Apps[0].IconPath);
            Assert.Equal(app.UninstallerPath, loaded.Apps[0].UninstallerPath);
            Assert.Equal(7, loaded.Apps[1].SlotIndex);
            Assert.Equal("子应用", loaded.Apps[1].Children![0].Name);
            Assert.False(File.Exists(Path.Combine(temp.Path, "config.json.tmp")));
        });

        registry.Add("配置：每次保存前备份且只保留最近 20 份", () =>
        {
            using TempDirectory temp = new("config-backup");
            ConfigService service = new(temp.Path);
            BlurConfig config = service.Load();
            config.Apps.Add(AppItem.CreateApp("版本0", "a.exe"));
            service.Save(config);
            for (int version = 1; version <= 25; version++)
            {
                config.Apps[0].Name = $"版本{version}";
                service.Save(config);
            }

            string[] backups = Directory.GetFiles(service.BackupsDirectory, "config-*.json");
            Assert.Equal(20, backups.Length);
            Assert.False(File.Exists(Path.Combine(temp.Path, "config.json.tmp")));
            string[] final = File.ReadAllText(service.ConfigPath).Split("版本", StringSplitOptions.RemoveEmptyEntries);
            Assert.True(final.Length > 0);
            foreach (string backup in backups)
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(backup));
                Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
            }
        });

        registry.Add("配置：JSON 损坏时保存旧文件并重建空配置", () =>
        {
            using TempDirectory temp = new("config-corrupt");
            string configPath = Path.Combine(temp.Path, "config.json");
            const string broken = "{ 这不是合法 JSON";
            File.WriteAllText(configPath, broken, new UTF8Encoding(false));
            ConfigService service = new(temp.Path);
            BlurConfig config = service.Load();
            Assert.Equal(0, config.Apps.Count);
            Assert.NotNull(service.LastBrokenPath);
            Assert.True(File.Exists(service.LastBrokenPath));
            Assert.Equal(broken, File.ReadAllText(service.LastBrokenPath!));
            Assert.Contains("配置文件损坏，已重置。旧文件已备份为", service.LastLoadMessage);
            Assert.False(File.Exists(configPath) && File.ReadAllText(configPath) == broken);
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(configPath));
            Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
        });

        registry.Add("配置：非法字段被修正为安全且合法的数据", () =>
        {
            using TempDirectory temp = new("config-normalize");
            BlurConfig config = new()
            {
                SchemaVersion = 99,
                Window = new WindowConfig { Width = -1, Height = 0 },
                Layout = new LayoutConfig
                {
                    SlotCountPerPage = 7,
                    SlotCountPerFolder = 500,
                    IconCellMinSize = -9,
                    ColumnsMin = 0,
                    ColumnsMax = -2
                },
                CurrentPage = 99,
                Apps = new List<AppItem>
                {
                    new() { Id = "重复", Type = "app", Name = "  应用甲  ", Path = null, PageIndex = -2, SlotIndex = 150 },
                    new() { Id = "重复", Type = "folder", Name = " ", Children = null, PageIndex = 0, SlotIndex = 0 },
                    new() { Id = "应用丙", Type = "unknown", Name = "", Path = @"C:\工具\Tool.exe", PageIndex = -1, SlotIndex = 0 }
                }
            };
            ConfigService service = new(temp.Path);
            service.Save(config);
            Assert.Equal(1, config.SchemaVersion);
            Assert.Equal(1200d, config.Window.Width);
            Assert.Equal(800d, config.Window.Height);
            Assert.Equal(100, config.Layout.SlotCountPerPage);
            Assert.Equal(100, config.Layout.SlotCountPerFolder);
            Assert.Equal(96, config.Layout.IconCellMinSize);
            Assert.Equal(3, config.Layout.ColumnsMin);
            Assert.Equal(20, config.Layout.ColumnsMax);
            Assert.Equal("应用甲", config.Apps[0].Name);
            Assert.Equal("未命名文件夹", config.Apps[1].Name);
            Assert.Equal("Tool.exe", config.Apps[2].Name);
            Assert.Equal(3, config.Apps.Select(app => app.Id).Distinct().Count());
            Assert.True(config.Apps.All(app => app.SlotIndex is >= 0 and < 100));
            Assert.True(config.Apps.All(app => app.PageIndex >= 0));
            Assert.True(config.Apps.All(app => app.IsApp || app.IsFolder));
            Assert.True(config.Apps[1].IsFolder);
            Assert.NotNull(config.Apps[1].Children);
            Assert.True(config.CurrentPage >= 0 && config.CurrentPage < PageHelper.CountPages(config.Apps));
        });

        registry.Add("配置：列数边界上下限颠倒时修正为可用值", () =>
        {
            BlurConfig config = new() { Layout = new LayoutConfig { ColumnsMin = 30, ColumnsMax = 10 } };
            ConfigService.Normalize(config);
            Assert.Equal(30, config.Layout.ColumnsMin);
            Assert.Equal(30, config.Layout.ColumnsMax);
        });

        registry.Add("配置：示例配置与预期统计摘要逐项一致", () =>
        {
            string json = File.ReadAllText(TestPaths.SampleConfigPath, Encoding.UTF8);
            BlurConfig config = JsonSerializer.Deserialize<BlurConfig>(json)!;
            using JsonDocument expectedDocument = JsonDocument.Parse(File.ReadAllText(TestPaths.SampleSummaryPath, Encoding.UTF8));
            JsonElement expected = expectedDocument.RootElement;
            List<AppItem> nestedApps = config.Apps.Where(app => app.IsFolder)
                .SelectMany(app => FolderHelper.Flatten(app)).ToList();
            int topApps = config.Apps.Count(app => app.IsApp);
            int folders = config.Apps.Count(app => app.IsFolder);
            int nestedFolders = config.Apps.Where(app => app.IsFolder)
                .SelectMany(folder => folder.Children ?? new List<AppItem>())
                .Count(item => item.IsFolder);
            Assert.Equal(expected.GetProperty("schema_version").GetInt32(), config.SchemaVersion);
            Assert.Equal(expected.GetProperty("top_level_count").GetInt32(), config.Apps.Count);
            Assert.Equal(expected.GetProperty("top_level_app_count").GetInt32(), topApps);
            Assert.Equal(expected.GetProperty("top_level_folder_count").GetInt32(), folders);
            Assert.Equal(expected.GetProperty("nested_app_count").GetInt32(), nestedApps.Count);
            Assert.Equal(expected.GetProperty("total_app_count").GetInt32(), topApps + nestedApps.Count);
            Assert.Equal(expected.GetProperty("total_item_count").GetInt32(), topApps + folders + nestedApps.Count + nestedFolders);
            Assert.Equal(expected.GetProperty("total_pages").GetInt32(), PageHelper.CountPages(config.Apps));
            Assert.Equal(expected.GetProperty("current_page").GetInt32(), config.CurrentPage);
            Assert.Equal(config.Apps.Count, config.Apps.Select(app => app.Id).Distinct().Count());
            Assert.True(config.Apps.Any(app => !File.Exists(app.Path)));
        });
    }
}
