using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blur.Models;

namespace Blur.Services;

/// <summary>提取应用图标、加载自定义图标并绘制文件夹缩略图与占位图标。</summary>
public sealed class IconService
{
    private const int IconSize = 64;
    private const uint DeleteObjectCommand = 0x00000001;
    private static readonly HashSet<string> SupportedCustomIconExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ico", ".png", ".jpg", ".jpeg", ".bmp"
    };

    private readonly Dictionary<string, ImageSource> _extractedCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImageSource> _customCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImageSource> _folderPreviewCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ImageSource> _placeholderCache = new(StringComparer.Ordinal);
    private ImageSource? _genericFolderIcon;

    /// <summary>从可执行文件或快捷方式提取最大可用图标；失败返回 null，由调用方使用占位图。</summary>
    public ImageSource? ExtractIcon(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        string key = Path.GetFullPath(path);
        lock (_extractedCache)
        {
            if (_extractedCache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        ImageSource? icon = ExtractWithShellItem(key) ?? ExtractWithWin32(key);
        if (icon is not null)
        {
            lock (_extractedCache)
            {
                _extractedCache[key] = icon;
            }
        }

        return icon;
    }

    /// <summary>取得项目显示图标；任何提取或解码失败都回退到灰度首字母占位图。</summary>
    public ImageSource GetIcon(AppItem item)
    {
        if (item.IsFolder)
        {
            return GetFolderPreview(item);
        }

        ImageSource? icon = null;
        if (!string.IsNullOrWhiteSpace(item.IconPath))
        {
            icon = LoadCustomIcon(item.IconPath);
        }
        else if (!string.IsNullOrWhiteSpace(item.Path))
        {
            icon = ExtractIcon(item.Path);
        }

        return icon ?? GetPlaceholder(item.Name);
    }

    /// <summary>加载 .ico/.png/.jpg/.jpeg/.bmp 自定义图标；格式不受支持或文件损坏时返回 null。</summary>
    public ImageSource? LoadCustomIcon(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath))
        {
            return null;
        }

        string extension = Path.GetExtension(iconPath);
        if (!SupportedCustomIconExtensions.Contains(extension) || !File.Exists(iconPath))
        {
            return null;
        }

        try
        {
            string fullPath = Path.GetFullPath(iconPath);
            lock (_customCache)
            {
                if (_customCache.TryGetValue(fullPath, out ImageSource? cached))
                {
                    return cached;
                }
            }

            BitmapImage image = new();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.UriSource = new Uri(fullPath, UriKind.Absolute);
            image.DecodePixelWidth = IconSize;
            image.DecodePixelHeight = IconSize;
            image.EndInit();
            image.Freeze();
            lock (_customCache)
            {
                _customCache[fullPath] = image;
            }

            return image;
        }
        catch
        {
            return null;
        }

        // 《TODO:SVG 图标支持》
    }

    /// <summary>生成 64×64 的灰度首字母占位图。</summary>
    public ImageSource GetPlaceholder(string? name)
    {
        string initial = (name ?? string.Empty).Trim().FirstOrDefault().ToString();
        if (initial.Length == 0)
        {
            initial = "?";
        }

        string key = initial.ToUpperInvariant();
        lock (_placeholderCache)
        {
            if (_placeholderCache.TryGetValue(key, out ImageSource? cached))
            {
                return cached;
            }
        }

        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(126, 126, 126)), null,
                new Rect(0, 0, IconSize, IconSize));
            FormattedText text = new(
                key,
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                30,
                Brushes.White,
                1.0);
            dc.DrawText(text, new Point((IconSize - text.Width) / 2, (IconSize - text.Height) / 2));
        }

        RenderTargetBitmap bitmap = Render(visual, IconSize, IconSize);
        lock (_placeholderCache)
        {
            _placeholderCache[key] = bitmap;
        }

        return bitmap;
    }

    /// <summary>生成 3×3 文件夹缩略图；仅展示前九个应用/子文件夹，子文件夹使用通用图标。</summary>
    public ImageSource GetFolderPreview(AppItem folder)
    {
        List<AppItem> previewItems = (folder.Children ?? new List<AppItem>())
            .OrderBy(item => item.SlotIndex)
            .Take(9)
            .ToList();
        string fingerprint = $"{folder.Id}|{folder.Name}|" + string.Join("|", previewItems.Select(item =>
            $"{item.Id}:{item.Type}:{item.SlotIndex}:{item.IconPath}:{item.Path}"));
        lock (_folderPreviewCache)
        {
            if (_folderPreviewCache.TryGetValue(fingerprint, out ImageSource? cached))
            {
                return cached;
            }
        }

        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(
                new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                new Pen(new SolidColorBrush(Color.FromRgb(219, 146, 36)), 2.5),
                new Rect(1.25, 1.25, IconSize - 2.5, IconSize - 2.5),
                5, 5);
            dc.PushClip(new RectangleGeometry(new Rect(3, 3, IconSize - 6, IconSize - 6)));
            const double gap = 2;
            const double start = 5;
            double cell = (IconSize - start * 2 - gap * 2) / 3d;
            for (int index = 0; index < previewItems.Count && index < 9; index++)
            {
                AppItem child = previewItems[index];
                ImageSource? icon = child.IsFolder ? GetGenericFolderIcon() : GetIcon(child);
                if (icon is null)
                {
                    continue;
                }

                int row = index / 3;
                int column = index % 3;
                Rect cellRect = new(
                    start + column * (cell + gap),
                    start + row * (cell + gap),
                    cell,
                    cell);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(16, 0, 0, 0)), null, cellRect);
                dc.DrawImage(icon, cellRect);
            }

            dc.Pop();
        }

        RenderTargetBitmap bitmap = Render(visual, IconSize, IconSize);
        lock (_folderPreviewCache)
        {
            _folderPreviewCache[fingerprint] = bitmap;
        }

        return bitmap;
    }

    /// <summary>子文件夹在缩略图及空槽中使用的通用文件夹图标。</summary>
    public ImageSource GetGenericFolderIcon()
    {
        if (_genericFolderIcon is not null)
        {
            return _genericFolderIcon;
        }

        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            SolidColorBrush fill = new(Color.FromRgb(247, 190, 74));
            Pen border = new(new SolidColorBrush(Color.FromRgb(183, 126, 25)), 2);
            dc.DrawRoundedRectangle(fill, border, new Rect(7, 13, 28, 15), 3, 3);
            dc.DrawRoundedRectangle(fill, border, new Rect(4, 21, 56, 34), 4, 4);
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(255, 216, 126)), null, new Rect(8, 25, 48, 4));
        }

        _genericFolderIcon = Render(visual, IconSize, IconSize);
        return _genericFolderIcon;
    }

    public void ClearCache()
    {
        lock (_extractedCache)
        {
            _extractedCache.Clear();
        }

        lock (_customCache)
        {
            _customCache.Clear();
        }

        lock (_folderPreviewCache)
        {
            _folderPreviewCache.Clear();
        }

        lock (_placeholderCache)
        {
            _placeholderCache.Clear();
        }

        _genericFolderIcon = null;
    }

    private static RenderTargetBitmap Render(DrawingVisual visual, int width, int height)
    {
        RenderTargetBitmap bitmap = new(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static ImageSource? ExtractWithShellItem(string path)
    {
        IShellItemImageFactory? factory = null;
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory);
            if (factory is null)
            {
                return null;
            }

            NativeSize size = new() { Width = 256, Height = 256 };
            int result = factory.GetImage(size, ShellItemImageFlags.IconOnly | ShellItemImageFlags.BiggerSize, out hBitmap);
            if (result != 0 || hBitmap == IntPtr.Zero)
            {
                return null;
            }

            BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }

            if (factory is not null && Marshal.IsComObject(factory))
            {
                Marshal.ReleaseComObject(factory);
            }
        }
    }

    private static ImageSource? ExtractWithWin32(string path)
    {
        IntPtr largeIcon = IntPtr.Zero;
        IntPtr smallIcon = IntPtr.Zero;
        try
        {
            uint count = ExtractIconEx(path, 0, out largeIcon, out smallIcon, 1);
            IntPtr handle = largeIcon != IntPtr.Zero ? largeIcon : smallIcon;
            if (count == 0 || handle == IntPtr.Zero)
            {
                return null;
            }

            BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(
                handle,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (largeIcon != IntPtr.Zero)
            {
                DestroyIcon(largeIcon);
            }

            if (smallIcon != IntPtr.Zero)
            {
                DestroyIcon(smallIcon);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Width;
        public int Height;
    }

    [Flags]
    private enum ShellItemImageFlags : uint
    {
        BiggerSize = 0x00000002,
        IconOnly = 0x00000004
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage([In] NativeSize size, [In] ShellItemImageFlags flags, [Out] out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string path,
        IntPtr bindContext,
        [In] ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? shellItem);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(
        string file,
        int iconIndex,
        out IntPtr largeIcon,
        out IntPtr smallIcon,
        uint icons);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("gdi32.dll", EntryPoint = "DeleteObject")]
    private static extern bool DeleteObject(IntPtr handle);
}
