using Microsoft.Extensions.Logging;
using WowBot.Models;

namespace WowBot.Services;

/// <summary>定时按键的运行阶段。</summary>
public enum TimedKeyPhase
{
    Idle,
    Waiting,
    Cooldown
}

public interface ITimedKeyBot : IDisposable
{
    event Action? StateChanged;

    bool IsRunning { get; }

    TimedKeyPhase Phase { get; }

    int PressCount { get; }

    /// <summary>最近一次按键被跳过的原因；成功发送或尚未执行时为 null。</summary>
    string? LastSkipReason { get; }

    DateTime? LastPressAt { get; }

    TimeSpan Remaining { get; }

    void Start();

    void Stop();
}

/// <summary>
/// 定时按键：按一次设定按键，等待 12 秒，再等待 10 分 05 秒，循环直到手动停止。
/// 到点时先把《魔兽世界》切到前台再发送按键，切不过去则跳过本次并记录原因。
/// </summary>
public sealed class TimedKeyBot : ITimedKeyBot
{
    private const int HoldAfterPressMs = 12_000;
    private const int CooldownMs = 605_000;

    private readonly BotSettings _settings;
    private readonly ILogger<TimedKeyBot> _logger;
    private CancellationTokenSource? _cts;
    private Thread? _thread;
    private volatile TimedKeyPhase _phase = TimedKeyPhase.Idle;
    private volatile int _pressCount;
    private volatile string? _lastSkipReason;
    private long _lastPressTicks;
    private long _nextActionTicks;

    public TimedKeyBot(BotSettings settings, ILogger<TimedKeyBot> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public event Action? StateChanged;

    public TimedKeyPhase Phase => _phase;

    public int PressCount => _pressCount;

    public string? LastSkipReason => _lastSkipReason;

    public DateTime? LastPressAt
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastPressTicks);
            return ticks == 0 ? null : new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
        }
    }

    public bool IsRunning => _thread is { IsAlive: true };

    public TimeSpan Remaining
    {
        get
        {
            var ticks = Interlocked.Read(ref _nextActionTicks);
            if (ticks == 0 || !IsRunning) return TimeSpan.Zero;

            var left = new DateTime(ticks, DateTimeKind.Utc) - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public void Start()
    {
        if (IsRunning) return;

        if (!InputService.TryGetVirtualKey(_settings.TimedKey, out var virtualKey) || virtualKey is 0x77 or 0x78 or 0x79)
        {
            _logger.LogWarning("定时按键无法启动：按键 {Key} 无效或与全局热键冲突", _settings.TimedKey);
            return;
        }

        _pressCount = 0;
        _lastSkipReason = null;
        Interlocked.Exchange(ref _lastPressTicks, 0);
        Interlocked.Exchange(ref _nextActionTicks, 0);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _thread = new Thread(() => Run(token))
        {
            IsBackground = true,
            Name = "wowBot-TimedKeyLoop"
        };
        _thread.Start();
    }

    public void Stop()
    {
        _cts?.Cancel();
        _thread?.Join(4000);
        _thread = null;
        _cts?.Dispose();
        _cts = null;
        _phase = TimedKeyPhase.Idle;
        Interlocked.Exchange(ref _nextActionTicks, 0);
        StateChanged?.Invoke();
    }

    private void Run(CancellationToken token)
    {
        _logger.LogInformation("定时按键启动：按键 {Key}，按后等待 12 秒，再等待 10 分 05 秒", _settings.TimedKey);

        try
        {
            while (!token.IsCancellationRequested)
            {
                PressIfGameFocused();

                if (!Wait(HoldAfterPressMs, TimedKeyPhase.Waiting, token)) break;
                if (!Wait(CooldownMs, TimedKeyPhase.Cooldown, token)) break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "定时按键运行异常");
        }
        finally
        {
            _phase = TimedKeyPhase.Idle;
            Interlocked.Exchange(ref _nextActionTicks, 0);
            StateChanged?.Invoke();
            _logger.LogInformation("定时按键已停止，共按键 {Count} 次", _pressCount);
        }
    }

    private void PressIfGameFocused()
    {
        if (!WowWindowService.TryFind(out var window))
        {
            _lastSkipReason = "未找到《魔兽世界》窗口";
            _logger.LogWarning("没找到《魔兽世界》窗口，本次跳过按键");
            StateChanged?.Invoke();
            return;
        }

        if (!WowWindowService.IsForeground(window.Handle))
        {
            // 到点先尝试把游戏切到前台；仍切不过去才跳过本次。
            var foregroundBefore = WowWindowService.DescribeForeground();
            if (!WowWindowService.Focus(window.Handle))
            {
                _lastSkipReason = "无法切换到游戏窗口";
                _logger.LogWarning("无法把《魔兽世界》切到前台（切换前的前台：{Foreground}），本次跳过按键", foregroundBefore);
                StateChanged?.Invoke();
                return;
            }

            _logger.LogInformation("已自动把《魔兽世界》切到前台（切换前的前台：{Foreground}）", foregroundBefore);
        }

        _lastSkipReason = null;
        InputService.PressKey(InputService.ToVirtualKey(_settings.TimedKey));
        _pressCount++;
        Interlocked.Exchange(ref _lastPressTicks, DateTime.UtcNow.Ticks);
        _logger.LogInformation("定时按键：按 {Key}（第 {Count} 次）", _settings.TimedKey, _pressCount);
        StateChanged?.Invoke();
    }

    private bool Wait(int milliseconds, TimedKeyPhase phase, CancellationToken token)
    {
        if (token.IsCancellationRequested) return false;

        _phase = phase;
        Interlocked.Exchange(ref _nextActionTicks, DateTime.UtcNow.AddMilliseconds(milliseconds).Ticks);
        StateChanged?.Invoke();

        return !token.WaitHandle.WaitOne(milliseconds) && !token.IsCancellationRequested;
    }

    public void Dispose() => Stop();
}
