using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Blur.Controls;

/// <summary>主窗口与文件夹窗口共用的底部中文提示层。</summary>
public partial class ToastOverlay : UserControl
{
    private readonly DispatcherTimer _hideTimer;

    public ToastOverlay()
    {
        InitializeComponent();
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2800) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            FadeOut();
        };
    }

    public void Show(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        MessageText.Text = message;
        ToastBorder.BeginAnimation(OpacityProperty, null);
        ToastBorder.Opacity = 1;
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void FadeOut()
    {
        DoubleAnimation animation = new(0, TimeSpan.FromMilliseconds(260))
        {
            FillBehavior = FillBehavior.HoldEnd
        };
        ToastBorder.BeginAnimation(OpacityProperty, animation);
    }
}
