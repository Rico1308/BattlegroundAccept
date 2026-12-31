using System.Windows.Threading;
using Prism.Commands;
using Prism.Mvvm;
using WowBot.Models;
using WowBot.Presentation;
using WowBot.Services;

namespace WowBot.ViewModels;

public sealed class TimedKeyViewModel : BindableBase, IDisposable
{
    private readonly BotSettings _settings;
    private readonly ITimedKeyBot _bot;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private bool _isRunning;
    private string _phaseText = UiText.Get("未运行");
    private string _remainingText = "--:--";
    private string _noticeText = "";
    private int _pressCount;

    public TimedKeyViewModel(BotSettings settings, ITimedKeyBot bot, Dispatcher dispatcher)
    {
        _settings = settings;
        _bot = bot;
        _dispatcher = dispatcher;

        StartCommand = new DelegateCommand(Start, () => KeyValid && !IsRunning)
            .ObservesProperty(() => KeyValid)
            .ObservesProperty(() => IsRunning);
        StopCommand = new DelegateCommand(Stop, () => IsRunning)
            .ObservesProperty(() => IsRunning);

        _bot.StateChanged += OnBotStateChanged;
        _settings.PropertyChanged += OnSettingsChanged;

        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        IsRunning = _bot.IsRunning;
        Refresh();
    }

    public DelegateCommand StartCommand { get; }

    public DelegateCommand StopCommand { get; }

    public string TimedKey
    {
        // 键盘图里的按键统一用规范写法显示（例如设置里存的是 "k"，显示为 "K"）。
        get => KeypadLayout.NormalizeKey(_settings.TimedKey) ?? _settings.TimedKey;
        set
        {
            if (_settings.TimedKey == value) return;
            _settings.TimedKey = value;
        }
    }

    public bool KeyValid =>
        InputService.TryGetVirtualKey(_settings.TimedKey, out var virtualKey) &&
        virtualKey is not (0x77 or 0x78 or 0x79);

    public string KeyHint => KeyValid
        ? UiText.Get("与游戏内按键保持一致，支持 0-9 / A-Z / F1-F24 / 小键盘 / 空格 / 常用符号")
        : UiText.Get("按键无效或与全局热键冲突，避开 F8 / F9 / F10");

    public bool IsRunning
    {
        get => _isRunning;
        private set => SetProperty(ref _isRunning, value);
    }

    public string PhaseText
    {
        get => _phaseText;
        private set => SetProperty(ref _phaseText, value);
    }

    public string RemainingText
    {
        get => _remainingText;
        private set => SetProperty(ref _remainingText, value);
    }

    public string NoticeText
    {
        get => _noticeText;
        private set => SetProperty(ref _noticeText, value);
    }

    public int PressCount
    {
        get => _pressCount;
        private set => SetProperty(ref _pressCount, value);
    }

    private void Start()
    {
        if (!KeyValid) return;
        _bot.Start();
        Refresh();
    }

    private void Stop()
    {
        _bot.Stop();
        Refresh();
    }

    private void OnBotStateChanged()
    {
        if (_dispatcher.CheckAccess())
        {
            Refresh();
            return;
        }

        _dispatcher.BeginInvoke(new Action(Refresh));
    }

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(BotSettings.TimedKey)) return;

        RaisePropertyChanged(nameof(TimedKey));
        RaisePropertyChanged(nameof(KeyValid));
        RaisePropertyChanged(nameof(KeyHint));
    }

    private void Refresh()
    {
        IsRunning = _bot.IsRunning;

        PhaseText = _bot.Phase switch
        {
            TimedKeyPhase.Waiting => UiText.Get("已按键 · 等待 12 秒"),
            TimedKeyPhase.Cooldown => UiText.Get("等待下一轮 · 10 分 05 秒"),
            _ => UiText.Get("未运行")
        };

        var remaining = _bot.Remaining;
        RemainingText = IsRunning && _bot.Phase != TimedKeyPhase.Idle
            ? string.Format("{0:00}:{1:00}", (int)remaining.TotalMinutes, remaining.Seconds)
            : "--:--";

        PressCount = _bot.PressCount;

        if (_bot.LastSkipReason is { } reason)
        {
            NoticeText = UiText.Get("本次已跳过：") + UiText.Get(reason);
        }
        else if (_bot.LastPressAt is { } pressedAt)
        {
            NoticeText = $"{UiText.Get("已发送按键")} {TimedKey.ToUpperInvariant()} · {pressedAt:HH:mm:ss}";
        }
        else
        {
            NoticeText = UiText.Get("等待开始");
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _bot.StateChanged -= OnBotStateChanged;
        _settings.PropertyChanged -= OnSettingsChanged;
    }
}
