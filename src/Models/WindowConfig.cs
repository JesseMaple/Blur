using System.Text.Json.Serialization;

namespace Blur.Models;

/// <summary>主窗口的尺寸与最大化状态。</summary>
public sealed class WindowConfig
{
    [JsonPropertyName("width")]
    public double Width { get; set; } = 1200;

    [JsonPropertyName("height")]
    public double Height { get; set; } = 800;

    [JsonPropertyName("maximized")]
    public bool Maximized { get; set; }
}
