using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Blur.Models;
using Blur.Services;

namespace Blur.Tests.Tests;

/// <summary>验证 EXE 图标提取、缓存、占位图、自定义图片与文件夹缩略图。</summary>
public static class IconServiceTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("图标：从 Windows 可执行文件提取有效图标", () =>
        {
            IconService service = new();
            string notepad = Path.Combine(TestPaths.WindowsSystem32, "notepad.exe");
            ImageSource? icon = service.ExtractIcon(notepad);
            Assert.NotNull(icon);
            BitmapSource bitmap = (BitmapSource)icon!;
            Assert.True(bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0);
        });

        registry.Add("图标：相同路径的提取结果命中内存缓存", () =>
        {
            IconService service = new();
            string cmd = Path.Combine(TestPaths.WindowsSystem32, "cmd.exe");
            ImageSource? first = service.ExtractIcon(cmd);
            ImageSource? second = service.ExtractIcon(cmd);
            Assert.NotNull(first);
            Assert.True(ReferenceEquals(first, second));
        });

        registry.Add("图标：占位图为 64×64 且按首字母区分", () =>
        {
            IconService service = new();
            BitmapSource first = (BitmapSource)service.GetPlaceholder("阿尔法");
            BitmapSource second = (BitmapSource)service.GetPlaceholder("Beta");
            Assert.Equal(64, first.PixelWidth);
            Assert.Equal(64, first.PixelHeight);
            Assert.False(ReferenceEquals(first, second));
            Assert.True(ReferenceEquals(first, service.GetPlaceholder("阿尔法")));
        });

        registry.Add("图标：支持自定义 PNG 并优先于应用图标", () =>
        {
            using TempDirectory temp = new("icon-png");
            string png = CreatePng(Path.Combine(temp.Path, "自定义.png"));
            IconService service = new();
            ImageSource? first = service.LoadCustomIcon(png);
            ImageSource? second = service.LoadCustomIcon(png);
            Assert.NotNull(first);
            Assert.True(ReferenceEquals(first, second));
            AppItem app = AppItem.CreateApp("自定义图标应用", Path.Combine(TestPaths.WindowsSystem32, "cmd.exe"));
            app.IconPath = png;
            Assert.True(ReferenceEquals(first, service.GetIcon(app)));
        });

        registry.Add("图标：文件夹生成 3×3 预览并缓存", () =>
        {
            IconService service = new();
            AppItem folder = AppItem.CreateFolder("预览文件夹");
            folder.Children = new List<AppItem>
            {
                AppItem.CreateApp("记事本", Path.Combine(TestPaths.WindowsSystem32, "notepad.exe"), 0, 0),
                AppItem.CreateApp("缺失", @"Z:\不存在\app.exe", 0, 1),
                AppItem.CreateFolder("子文件夹", 0, 2)
            };
            ImageSource first = service.GetFolderPreview(folder);
            ImageSource second = service.GetFolderPreview(folder);
            BitmapSource bitmap = (BitmapSource)first;
            Assert.Equal(64, bitmap.PixelWidth);
            Assert.Equal(64, bitmap.PixelHeight);
            Assert.True(ReferenceEquals(first, second));
            Assert.NotNull(service.GetGenericFolderIcon());
        });

        registry.Add("图标：路径或格式无效时安全回退到占位图", () =>
        {
            using TempDirectory temp = new("icon-invalid");
            string invalid = Path.Combine(temp.Path, "坏图标.svg");
            File.WriteAllText(invalid, "<svg />");
            IconService service = new();
            Assert.Null(service.ExtractIcon(Path.Combine(temp.Path, "不存在.exe")));
            Assert.Null(service.LoadCustomIcon(invalid));
            AppItem app = AppItem.CreateApp("缺失应用", invalid);
            app.IconPath = invalid;
            Assert.NotNull(service.GetIcon(app));
        });
    }

    private static string CreatePng(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        DrawingVisual visual = new();
        using (DrawingContext dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Colors.OrangeRed, Colors.Gold, 45), null, new Rect(0, 0, 64, 64));
            dc.DrawEllipse(Brushes.White, null, new Point(32, 32), 18, 18);
        }

        RenderTargetBitmap bitmap = new(64, 64, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream stream = new(path, FileMode.Create, FileAccess.Write);
        encoder.Save(stream);
        return path;
    }
}
