using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Blur.Helpers;
using Blur.Models;

namespace Blur.Services;

/// <summary>负责配置加载、校验修正、备份、原子写盘和损坏恢复。</summary>
public sealed class ConfigService
{
    private const int MaxBackups = 20;
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly object _sync = new();

    public ConfigService(string dataDirectory)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        ConfigPath = Path.Combine(DataDirectory, "config.json");
        BackupsDirectory = Path.Combine(DataDirectory, "backups");
    }

    public string DataDirectory { get; }

    public string ConfigPath { get; }

    public string BackupsDirectory { get; }

    public string LastLoadMessage { get; private set; } = string.Empty;

    public string? LastBrokenPath { get; private set; }

    public static BlurConfig CreateDefault() => new();

    /// <summary>加载配置；缺失时创建默认配置，损坏时备份旧文件并重置。</summary>
    public BlurConfig Load()
    {
        lock (_sync)
        {
            LastLoadMessage = string.Empty;
            LastBrokenPath = null;
            Directory.CreateDirectory(DataDirectory);
            if (!File.Exists(ConfigPath))
            {
                BlurConfig fresh = CreateDefault();
                WriteConfigFile(fresh, createBackup: false);
                return fresh;
            }

            try
            {
                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                BlurConfig? config = JsonSerializer.Deserialize<BlurConfig>(json, SerializerOptions);
                if (config is null)
                {
                    throw new JsonException("配置根对象为空");
                }

                bool changed = NormalizeInternal(config);
                if (changed)
                {
                    WriteConfigFile(config, createBackup: true);
                }

                return config;
            }
            catch (JsonException)
            {
                string brokenPath = NextBrokenPath();
                File.Move(ConfigPath, brokenPath, overwrite: true);
                LastBrokenPath = brokenPath;
                LastLoadMessage = $"配置文件损坏，已重置。旧文件已备份为 {brokenPath}";
                BlurConfig fresh = CreateDefault();
                WriteConfigFile(fresh, createBackup: false);
                return fresh;
            }
        }
    }

    /// <summary>校验并写盘，旧配置先进入 backups，随后用临时文件原子替换。</summary>
    public void Save(BlurConfig config)
    {
        lock (_sync)
        {
            NormalizeInternal(config);
            WriteConfigFile(config, createBackup: true);
        }

        AppEvents.RaiseConfigChanged(this);
    }

    /// <summary>把任意输入配置修正为当前 schema 可接受的状态。</summary>
    public static void Normalize(BlurConfig config)
    {
        NormalizeInternal(config);
    }

    private static bool NormalizeInternal(BlurConfig config)
    {
        bool changed = false;
        if (config.SchemaVersion != 1)
        {
            config.SchemaVersion = 1;
            changed = true;
        }

        if (config.Window is null)
        {
            config.Window = new WindowConfig();
            changed = true;
        }

        double originalWidth = config.Window.Width;
        double originalHeight = config.Window.Height;
        config.Window.Width = double.IsFinite(originalWidth) && originalWidth > 0
            ? Math.Clamp(originalWidth, 320, 10000)
            : 1200;
        config.Window.Height = double.IsFinite(originalHeight) && originalHeight > 0
            ? Math.Clamp(originalHeight, 240, 10000)
            : 800;
        changed |= config.Window.Width != originalWidth || config.Window.Height != originalHeight;

        if (config.Layout is null)
        {
            config.Layout = new LayoutConfig();
            changed = true;
        }

        LayoutConfig layout = config.Layout;
        if (layout.SlotCountPerPage != 100)
        {
            layout.SlotCountPerPage = 100;
            changed = true;
        }

        if (layout.SlotCountPerFolder != 100)
        {
            layout.SlotCountPerFolder = 100;
            changed = true;
        }

        int originalCell = layout.IconCellMinSize;
        layout.IconCellMinSize = originalCell <= 0 ? 96 : Math.Clamp(originalCell, 48, 512);
        changed |= layout.IconCellMinSize != originalCell;

        int originalMin = layout.ColumnsMin;
        int originalMax = layout.ColumnsMax;
        layout.ColumnsMin = originalMin <= 0 ? 3 : Math.Clamp(originalMin, 1, 50);
        layout.ColumnsMax = originalMax <= 0 ? 20 : Math.Clamp(originalMax, 1, 50);
        if (layout.ColumnsMax < layout.ColumnsMin)
        {
            layout.ColumnsMax = layout.ColumnsMin;
        }

        changed |= layout.ColumnsMin != originalMin || layout.ColumnsMax != originalMax;

        if (config.Apps is null)
        {
            config.Apps = new List<AppItem>();
            changed = true;
        }

        HashSet<string> ids = new(StringComparer.Ordinal);
        List<AppItem> cleaned = NormalizeLevel(config.Apps, isTopLevel: true, ids, ref changed);
        config.Apps = cleaned;

        int originalCurrentPage = config.CurrentPage;
        if (config.CurrentPage < 0)
        {
            config.CurrentPage = 0;
        }

        int pages = PageHelper.CountPages(config.Apps);
        if (config.CurrentPage >= pages)
        {
            config.CurrentPage = pages - 1;
        }

        changed |= config.CurrentPage != originalCurrentPage;
        return changed;
    }

    private static List<AppItem> NormalizeLevel(
        IEnumerable<AppItem>? source,
        bool isTopLevel,
        HashSet<string> ids,
        ref bool changed)
    {
        List<AppItem> result = new();
        if (source is null)
        {
            changed = true;
            return result;
        }

        Dictionary<int, HashSet<int>> occupied = new();
        foreach (AppItem? item in source)
        {
            if (item is null)
            {
                changed = true;
                continue;
            }

            if (!isTopLevel && result.Count >= 100)
            {
                changed = true;
                break;
            }

            string normalizedType = item.IsFolder ? ItemTypes.Folder : ItemTypes.App;
            if (!string.Equals(item.Type, normalizedType, StringComparison.Ordinal))
            {
                item.Type = normalizedType;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
            {
                item.Id = Guid.NewGuid().ToString();
                ids.Add(item.Id);
                changed = true;
            }

            item.IconPath ??= string.Empty;
            if (item.IsApp)
            {
                string originalPath = item.Path ?? string.Empty;
                item.Path = originalPath;
                string originalUninstaller = item.UninstallerPath ?? string.Empty;
                item.UninstallerPath = originalUninstaller;
                if (item.Children is not null)
                {
                    item.Children = null;
                    changed = true;
                }
            }
            else
            {
                if (item.Path is not null)
                {
                    item.Path = null;
                    changed = true;
                }

                if (item.UninstallerPath is not null)
                {
                    item.UninstallerPath = null;
                    changed = true;
                }

                item.Children ??= new List<AppItem>();
            }

            string originalName = item.Name ?? string.Empty;
            string trimmedName = originalName.Trim();
            if (trimmedName.Length == 0)
            {
                if (item.IsApp && !string.IsNullOrWhiteSpace(item.Path))
                {
                    trimmedName = Path.GetFileName(item.Path).Trim();
                }

                if (trimmedName.Length == 0)
                {
                    trimmedName = item.IsFolder ? "未命名文件夹" : "未命名应用";
                }
            }

            if (!string.Equals(item.Name, trimmedName, StringComparison.Ordinal))
            {
                item.Name = trimmedName;
                changed = true;
            }

            int page = item.PageIndex;
            if (!isTopLevel)
            {
                if (page != 0)
                {
                    page = 0;
                    changed = true;
                }
            }
            else if (page < 0)
            {
                page = 0;
                changed = true;
            }

            item.PageIndex = page;
            if (!occupied.TryGetValue(page, out HashSet<int>? usedSlots))
            {
                usedSlots = new HashSet<int>();
                occupied[page] = usedSlots;
            }

            int originalSlot = item.SlotIndex;
            if (originalSlot is < 0 or >= 100 || !usedSlots.Add(originalSlot))
            {
                int available = -1;
                for (int candidate = 0; candidate < 100; candidate++)
                {
                    if (usedSlots.Add(candidate))
                    {
                        available = candidate;
                        break;
                    }
                }

                if (available < 0)
                {
                    // 同一页超过 100 个项目的异常数据顺延到后续有空槽的页，保证槽位不越界。
                    while (available < 0)
                    {
                        page++;
                        if (!occupied.TryGetValue(page, out usedSlots))
                        {
                            usedSlots = new HashSet<int>();
                            occupied[page] = usedSlots;
                        }

                        for (int candidate = 0; candidate < 100; candidate++)
                        {
                            if (usedSlots.Add(candidate))
                            {
                                available = candidate;
                                break;
                            }
                        }
                    }

                    item.PageIndex = page;
                }

                item.SlotIndex = available;
                changed = true;
            }

            if (item.IsFolder)
            {
                item.Children = NormalizeLevel(item.Children, isTopLevel: false, ids, ref changed);
            }

            result.Add(item);
        }

        return result;
    }

    private void WriteConfigFile(BlurConfig config, bool createBackup)
    {
        Directory.CreateDirectory(DataDirectory);
        string json = JsonSerializer.Serialize(config, SerializerOptions);
        string tempPath = Path.Combine(DataDirectory, "config.json.tmp");
        try
        {
            File.WriteAllText(tempPath, json, Utf8NoBom);
            if (createBackup && File.Exists(ConfigPath))
            {
                BackupExistingConfig();
            }

            File.Move(tempPath, ConfigPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }

        // 《TODO:备份保留份数可配置化》
    }

    private void BackupExistingConfig()
    {
        Directory.CreateDirectory(BackupsDirectory);
        string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        string backupPath = Path.Combine(BackupsDirectory, $"config-{timestamp}.json");
        int suffix = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(BackupsDirectory, $"config-{timestamp}-{suffix:00}.json");
            suffix++;
        }

        File.Copy(ConfigPath, backupPath, overwrite: false);
        List<string> expired = Directory.EnumerateFiles(BackupsDirectory, "config-*.json")
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .Skip(MaxBackups)
            .ToList();
        foreach (string path in expired)
        {
            File.Delete(path);
        }
    }

    private string NextBrokenPath()
    {
        string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        string path = Path.Combine(DataDirectory, $"config.broken-{timestamp}.json");
        int suffix = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(DataDirectory, $"config.broken-{timestamp}-{suffix:00}.json");
            suffix++;
        }

        return path;
    }
}
