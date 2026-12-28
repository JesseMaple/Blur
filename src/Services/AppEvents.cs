namespace Blur.Services;

/// <summary>跨窗口事件总线。事件携带配置服务实例，避免不同数据目录之间互相干扰。</summary>
public static class AppEvents
{
    public static event Action<ConfigService?>? ConfigChanged;

    public static event Action<string>? ToastRequested;

    public static void RaiseConfigChanged(ConfigService service)
    {
        Action<ConfigService?>? handlers = ConfigChanged;
        if (handlers is null)
        {
            return;
        }

        foreach (Action<ConfigService?> handler in handlers.GetInvocationList().Cast<Action<ConfigService?>>())
        {
            try
            {
                handler(service);
            }
            catch
            {
                // 单个已关闭窗口的刷新异常不应阻断配置保存和其他窗口的更新。
            }
        }
    }

    public static void RaiseToast(string message)
    {
        Action<string>? handlers = ToastRequested;
        if (handlers is null)
        {
            return;
        }

        foreach (Action<string> handler in handlers.GetInvocationList().Cast<Action<string>>())
        {
            try
            {
                handler(message);
            }
            catch
            {
                // 提示层异常不应影响业务操作。
            }
        }
    }
}
