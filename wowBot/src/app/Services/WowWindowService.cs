using System.Diagnostics;
using System.Text;

namespace WowBot.Services;

public sealed record WowWindow(IntPtr Handle, string Title, int ClientX, int ClientY, int ClientWidth, int ClientHeight)
{
    public int CenterX => ClientX + ClientWidth / 2;

    public int CenterY => ClientY + ClientHeight / 2;
}

/// <summary>定位《魔兽世界》游戏窗口（正式服 / 怀旧服 / 经典旧世）。</summary>
public static class WowWindowService
{
    private static readonly string[] ProcessNames =
    [
        "Wow",
        "WowClassic",
        "WowClassicT",
        "WowT",
        "WowB"
    ];

    public static bool TryFind(out WowWindow window)
    {
        var all = FindAll();
        if (all.Count > 0)
        {
            window = all[0];
            return true;
        }

        window = default!;
        return false;
    }

    /// <summary>返回所有可见的《魔兽世界》窗口（多开时每个客户端各一个）。</summary>
    public static IReadOnlyList<WowWindow> FindAll()
    {
        var result = new List<WowWindow>();
        var seen = new HashSet<IntPtr>();

        foreach (var name in ProcessNames)
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(name);
            }
            catch
            {
                continue;
            }

            foreach (var process in processes)
            {
                using (process)
                {
                    var handle = process.MainWindowHandle;
                    if (handle == IntPtr.Zero || seen.Contains(handle) || !NativeMethods.IsWindow(handle) || !NativeMethods.IsWindowVisible(handle))
                    {
                        continue;
                    }

                    if (TryDescribe(handle, out var window))
                    {
                        seen.Add(handle);
                        result.Add(window);
                    }
                }
            }
        }

        return result;
    }

    public static bool TryDescribe(IntPtr handle, out WowWindow window)
    {
        window = default!;

        if (!NativeMethods.GetClientRect(handle, out var client) || client.Right <= 0 || client.Bottom <= 0)
        {
            return false;
        }

        var origin = new NativeMethods.POINT { X = 0, Y = 0 };
        if (!NativeMethods.ClientToScreen(handle, ref origin))
        {
            return false;
        }

        var title = new StringBuilder(256);
        NativeMethods.GetWindowText(handle, title, title.Capacity);

        window = new WowWindow(
            handle,
            title.ToString(),
            origin.X,
            origin.Y,
            client.Right - client.Left,
            client.Bottom - client.Top);

        return true;
    }

    /// <summary>前台窗口是否属于游戏（兼容游戏内子窗口获得焦点的情况）。</summary>
    public static bool IsForeground(IntPtr handle)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return false;
        }

        if (foreground == handle)
        {
            return true;
        }

        // GA_ROOT = 2：全屏/无边框窗口里焦点可能落在子窗口上，向上取根窗口再比较。
        if (NativeMethods.GetAncestor(foreground, 2) == handle)
        {
            return true;
        }

        // 个别情况下进程主窗口句柄与实际前台句柄不同，再按进程号兜底比较一次。
        NativeMethods.GetWindowThreadProcessId(handle, out var gamePid);
        NativeMethods.GetWindowThreadProcessId(foreground, out var foregroundPid);
        return gamePid != 0 && gamePid == foregroundPid;
    }

    /// <summary>返回当前前台窗口的标题，用于日志与界面提示。</summary>
    public static string DescribeForeground()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == IntPtr.Zero)
        {
            return "(无)";
        }

        var title = new StringBuilder(256);
        NativeMethods.GetWindowText(foreground, title, title.Capacity);
        return title.Length > 0 ? title.ToString() : $"(窗口 {foreground.ToInt64():X})";
    }

    /// <summary>把游戏窗口切到前台（定时按键到点时会先调用它）。</summary>
    public static bool Focus(IntPtr handle)
    {
        if (IsForeground(handle))
        {
            return true;
        }

        if (NativeMethods.IsIconic(handle))
        {
            NativeMethods.ShowWindow(handle, NativeMethods.SW_RESTORE);
        }

        // 后台线程直接 SetForegroundWindow 常被系统前台锁拦截，临时挂到当前前台线程再切换。
        var foreground = NativeMethods.GetForegroundWindow();
        var currentThread = NativeMethods.GetCurrentThreadId();
        var foregroundThread = foreground == IntPtr.Zero
            ? 0
            : NativeMethods.GetWindowThreadProcessId(foreground, out _);
        var attached = foregroundThread != 0
                       && foregroundThread != currentThread
                       && NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);

        try
        {
            NativeMethods.SetForegroundWindow(handle);
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }

        for (var i = 0; i < 10; i++)
        {
            if (IsForeground(handle))
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return IsForeground(handle);
    }
}