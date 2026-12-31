using Microsoft.Extensions.Logging;
using WowBot.Models;

namespace WowBot.Services;

public interface IBattlegroundAcceptBot : IDisposable
{
    event Action? StateChanged;

    bool IsRunning { get; }

    int AcceptCount { get; }

    /// <summary>最近一次跳过或启动失败的原因；成功发送或尚未执行时为 null。</summary>
    string? LastSkipReason { get; }

    DateTime? LastAcceptAt { get; }

    void Start();

    void Stop();
}

/// <summary>
/// 战场确认：每隔固定秒数把游戏窗口切到前台按一次进入键（游戏内宏 /click PVPReadyDialogEnterBattleButton）。
/// 队长模式下每轮先按选目标宏按键（玩家自己写的 /target 宏）再按交互键打开 NPC 对话，最后按进入键。
/// 弹窗/对话没出现时按了也不会执行任何操作。多开时对每个可见的游戏窗口各按一次。
/// </summary>
public sealed class BattlegroundAcceptBot : IBattlegroundAcceptBot
{
    private readonly BotSettings _settings;
    private readonly ILogger<BattlegroundAcceptBot> _logger;
    private CancellationTokenSource? _cts;
    private Thread? _thread;
    private volatile int _acceptCount;
    private volatile string? _lastSkipReason;
    private long _lastAcceptTicks;

    public BattlegroundAcceptBot(BotSettings settings, ILogger<BattlegroundAcceptBot> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public event Action? StateChanged;

    public bool IsRunning => _thread is { IsAlive: true };

    public int AcceptCount => _acceptCount;

    public string? LastSkipReason => _lastSkipReason;

    public DateTime? LastAcceptAt
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastAcceptTicks);
            return ticks == 0 ? null : new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
        }
    }

    public void Start()
    {
        if (IsRunning) return;

        if (!InputService.TryGetVirtualKey(_settings.BattlegroundKey, out var virtualKey)
            || virtualKey is 0x77 or 0x78 or 0x79)
        {
            _lastSkipReason = "按键无效或与全局热键冲突";
            _logger.LogWarning("战场确认无法启动：按键 {Key} 无效或与全局热键冲突", _settings.BattlegroundKey);
            StateChanged?.Invoke();
            return;
        }

        var leaderMode = _settings.BattlegroundLeaderMode;
        ushort targetKey = 0;
        ushort interactKey = 0;
        if (leaderMode)
        {
            if (!InputService.TryGetVirtualKey(_settings.BattlegroundTargetKey, out targetKey)
                || targetKey is 0x77 or 0x78 or 0x79)
            {
                _lastSkipReason = "选目标按键无效或与全局热键冲突";
                _logger.LogWarning("战场确认无法启动：选目标按键 {Key} 无效或与全局热键冲突", _settings.BattlegroundTargetKey);
                StateChanged?.Invoke();
                return;
            }

            if (!InputService.TryGetVirtualKey(_settings.BattlegroundInteractKey, out interactKey)
                || interactKey is 0x77 or 0x78 or 0x79)
            {
                _lastSkipReason = "交互按键无效或与全局热键冲突";
                _logger.LogWarning("战场确认无法启动：交互按键 {Key} 无效或与全局热键冲突", _settings.BattlegroundInteractKey);
                StateChanged?.Invoke();
                return;
            }

            if (targetKey == virtualKey || interactKey == virtualKey || targetKey == interactKey)
            {
                _lastSkipReason = "选目标按键、交互按键和进入按键不能相同";
                _logger.LogWarning("战场确认无法启动：选目标 {Target} / 交互 {Interact} / 进入 {Key} 存在重复按键",
                    _settings.BattlegroundTargetKey, _settings.BattlegroundInteractKey, _settings.BattlegroundKey);
                StateChanged?.Invoke();
                return;
            }
        }

        _acceptCount = 0;
        _lastSkipReason = null;
        Interlocked.Exchange(ref _lastAcceptTicks, 0);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _thread = new Thread(() => Run(virtualKey, targetKey, interactKey, leaderMode, token))
        {
            IsBackground = true,
            Name = "wowBot-BattlegroundAcceptLoop"
        };
        _thread.Start();
        StateChanged?.Invoke();
    }

    public void Stop()
    {
        _cts?.Cancel();
        _thread?.Join(4000);
        _thread = null;
        _cts?.Dispose();
        _cts = null;
        StateChanged?.Invoke();
    }

    private void Run(ushort virtualKey, ushort targetKey, ushort interactKey, bool leaderMode, CancellationToken token)
    {
        _logger.LogInformation("战场确认启动：每 {Seconds} 秒按一次 {Key}（{Mode}）",
            _settings.BattlegroundIntervalSeconds,
            _settings.BattlegroundKey,
            leaderMode
                ? $"队长模式，每轮依次按 {_settings.BattlegroundTargetKey}（选目标宏）、{_settings.BattlegroundInteractKey}（交互 NPC）、{_settings.BattlegroundKey}（进入）"
                : "队员模式");

        try
        {
            while (!token.IsCancellationRequested)
            {
                Accept(virtualKey, targetKey, interactKey, leaderMode);

                var intervalMs = Math.Max(1, _settings.BattlegroundIntervalSeconds) * 1000;
                if (token.WaitHandle.WaitOne(intervalMs)) break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "战场确认运行异常");
        }
        finally
        {
            StateChanged?.Invoke();
            _logger.LogInformation("战场确认已停止，共发送进入键 {Count} 次", _acceptCount);
        }
    }

    private void Accept(ushort virtualKey, ushort targetKey, ushort interactKey, bool leaderMode)
    {
        var windows = WowWindowService.FindAll();
        if (windows.Count == 0)
        {
            _lastSkipReason = "未找到《魔兽世界》窗口";
            _logger.LogWarning("没找到《魔兽世界》窗口，本次跳过按键");
            StateChanged?.Invoke();
            return;
        }

        var pressed = 0;

        foreach (var window in windows)
        {
            if (!WowWindowService.IsForeground(window.Handle) && !WowWindowService.Focus(window.Handle))
            {
                _logger.LogWarning("无法把《魔兽世界》窗口切到前台（{WindowTitle}），已跳过", window.Title);
                continue;
            }

            Thread.Sleep(80);

            if (leaderMode)
            {
                // 玩家自己在游戏里把选目标宏放在这个键上（默认 9）；未满员时插件会临时屏蔽交互键，按了也不会打开对话/排队。
                InputService.PressKey(targetKey);
                Thread.Sleep(220);
                InputService.PressKey(interactKey);
                Thread.Sleep(260);
            }

            InputService.PressKey(virtualKey);
            pressed++;
            Thread.Sleep(150);
        }

        if (pressed == 0)
        {
            _lastSkipReason = "无法切换到游戏窗口";
            _logger.LogWarning("无法把《魔兽世界》切到前台，本次跳过按键");
            StateChanged?.Invoke();
            return;
        }

        _acceptCount++;
        _lastSkipReason = null;
        Interlocked.Exchange(ref _lastAcceptTicks, DateTime.UtcNow.Ticks);
        if (leaderMode)
        {
            _logger.LogInformation("战场确认：已按 {Target} 选目标、{Interact} 交互、{Key} 点进入（{Count} 个游戏窗口，第 {Accept} 次）",
                _settings.BattlegroundTargetKey, _settings.BattlegroundInteractKey, _settings.BattlegroundKey, pressed, _acceptCount);
        }
        else
        {
            _logger.LogInformation("战场确认：已按 {Key}（{Count} 个游戏窗口，第 {Accept} 次）", _settings.BattlegroundKey, pressed, _acceptCount);
        }
        StateChanged?.Invoke();
    }

    public void Dispose() => Stop();
}
