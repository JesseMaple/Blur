using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Blur.Services;

/// <summary>只读注册表判断深浅色，并把颜色写入应用资源字典。</summary>
public sealed class ThemeService : IDisposable
{
    public event Action<bool>? ThemeChanged;

    public ThemeService()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public bool IsDark => IsDarkMode();

    public static bool IsDarkMode()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                writable: false);
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int integer && integer == 0;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyTheme(bool dark)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        Dictionary<string, string> palette = dark
            ? new Dictionary<string, string>
            {
                ["WindowBackgroundBrush"] = "#202020",
                ["SurfaceBrush"] = "#252525",
                ["TextBrush"] = "#F2F2F2",
                ["BorderBrushKey"] = "#444444",
                ["PrimaryBrush"] = "#2D2D2D",
                ["HoverBrush"] = "#363636",
                ["SelectionBrush"] = "#1E3A53",
                ["SelectedBorderBrush"] = "#4DA3FF",
                ["InputBackgroundBrush"] = "#2B2B2B",
                ["MutedBrush"] = "#A9A9A9",
                ["DangerBrush"] = "#FF6B6B",
                ["InsetDarkBrush"] = "#151515",
                ["InsetLightBrush"] = "#505050",
                ["AccentBrush"] = "#4DA3FF",
                ["SlotBackgroundBrush"] = "#292929",
                ["PagerBackgroundBrush"] = "#252525",
                ["DialogTabBrush"] = "#303030"
            }
            : new Dictionary<string, string>
            {
                ["WindowBackgroundBrush"] = "#F5F5F5",
                ["SurfaceBrush"] = "#FCFCFC",
                ["TextBrush"] = "#1F1F1F",
                ["BorderBrushKey"] = "#CCCCCC",
                ["PrimaryBrush"] = "#FFFFFF",
                ["HoverBrush"] = "#E8F0FE",
                ["SelectionBrush"] = "#DCEBFC",
                ["SelectedBorderBrush"] = "#1976D2",
                ["InputBackgroundBrush"] = "#FFFFFF",
                ["MutedBrush"] = "#6B6B6B",
                ["DangerBrush"] = "#C62828",
                ["InsetDarkBrush"] = "#A6A6A6",
                ["InsetLightBrush"] = "#FFFFFF",
                ["AccentBrush"] = "#0078D4",
                ["SlotBackgroundBrush"] = "#F5F5F5",
                ["PagerBackgroundBrush"] = "#FCFCFC",
                ["DialogTabBrush"] = "#F0F0F0"
            };

        foreach ((string key, string hex) in palette)
        {
            Color color = (Color)ColorConverter.ConvertFromString(hex);
            SolidColorBrush brush = new(color);
            brush.Freeze();
            app.Resources[key] = brush;
        }

        // 《TODO:高对比度主题适配》
    }

    public void Refresh()
    {
        bool dark = IsDarkMode();
        ApplyTheme(dark);
        ThemeChanged?.Invoke(dark);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
        {
            Application.Current?.Dispatcher.BeginInvoke(new Action(Refresh));
        }
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
