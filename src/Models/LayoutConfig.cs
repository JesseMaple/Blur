using System.Text.Json.Serialization;

namespace Blur.Models;

/// <summary>槽位数量、图标最小尺寸与列数边界。</summary>
public sealed class LayoutConfig
{
    [JsonPropertyName("slot_count_per_page")]
    public int SlotCountPerPage { get; set; } = 100;

    [JsonPropertyName("slot_count_per_folder")]
    public int SlotCountPerFolder { get; set; } = 100;

    [JsonPropertyName("icon_cell_min_size")]
    public int IconCellMinSize { get; set; } = 96;

    [JsonPropertyName("columns_min")]
    public int ColumnsMin { get; set; } = 3;

    [JsonPropertyName("columns_max")]
    public int ColumnsMax { get; set; } = 20;
}
