using System.Text.Json.Serialization;

namespace Blur.Models;

/// <summary>data/config.json 的根对象。</summary>
public sealed class BlurConfig
{
    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("window")]
    public WindowConfig Window { get; set; } = new();

    [JsonPropertyName("layout")]
    public LayoutConfig Layout { get; set; } = new();

    [JsonPropertyName("current_page")]
    public int CurrentPage { get; set; }

    [JsonPropertyName("apps")]
    public List<AppItem> Apps { get; set; } = new();
}
