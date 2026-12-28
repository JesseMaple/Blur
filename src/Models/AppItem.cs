using System.Text.Json.Serialization;

namespace Blur.Models;

/// <summary>应用或文件夹的数据模型；文件夹通过 Children 递归包含子项。</summary>
public sealed class AppItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("type")]
    public string Type { get; set; } = ItemTypes.App;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path { get; set; }

    [JsonPropertyName("icon_path")]
    public string IconPath { get; set; } = string.Empty;

    [JsonPropertyName("uninstaller_path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UninstallerPath { get; set; }

    [JsonPropertyName("page_index")]
    public int PageIndex { get; set; }

    [JsonPropertyName("slot_index")]
    public int SlotIndex { get; set; }

    [JsonPropertyName("children")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<AppItem>? Children { get; set; }

    [JsonIgnore]
    public bool IsFolder => string.Equals(Type, ItemTypes.Folder, StringComparison.Ordinal);

    [JsonIgnore]
    public bool IsApp => string.Equals(Type, ItemTypes.App, StringComparison.Ordinal);

    public static AppItem CreateApp(string name, string path, int pageIndex = 0, int slotIndex = 0) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Type = ItemTypes.App,
        Name = name,
        Path = path,
        IconPath = string.Empty,
        UninstallerPath = string.Empty,
        PageIndex = pageIndex,
        SlotIndex = slotIndex,
        Children = null
    };

    public static AppItem CreateFolder(string name, int pageIndex = 0, int slotIndex = 0) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Type = ItemTypes.Folder,
        Name = name,
        Path = null,
        IconPath = string.Empty,
        UninstallerPath = null,
        PageIndex = pageIndex,
        SlotIndex = slotIndex,
        Children = new List<AppItem>()
    };

    /// <summary>复制整棵项目树，避免辅助函数操作调用方持有的旧对象引用。</summary>
    public AppItem DeepClone()
    {
        return new AppItem
        {
            Id = Id,
            Type = Type,
            Name = Name,
            Path = Path,
            IconPath = IconPath,
            UninstallerPath = UninstallerPath,
            PageIndex = PageIndex,
            SlotIndex = SlotIndex,
            Children = Children?.Select(child => child.DeepClone()).ToList()
        };
    }
}
