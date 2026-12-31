using System.Windows.Threading;
using Prism.Commands;
using Prism.Mvvm;
using WowBot.Models;
using WowBot.Presentation;
using WowBot.Services;

namespace WowBot.ViewModels;

public sealed class BattlegroundViewModel : BindableBase, IDisposable
{
    private readonly BotSettings _settings;
    private readonly IBattlegroundAcceptBot _bot;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private bool _isRunning;
    private string _noticeText = "";
    private int _acceptCount;

    public BattlegroundViewModel(BotSettings settings, IBattlegroundAcceptBot bot, Dispatcher dispatcher)
    {
        _settings = settings;
        _bot = bot;
        _dispatcher = dispatcher;

        StartCommand = new DelegateCommand(Start, () => CanStart)
            .ObservesProperty(() => KeyValid)
            .ObservesProperty(() => TargetKeyValid)
            .ObservesProperty(() => InteractKeyValid)
            .ObservesProperty(() => LeaderMode)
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

        Refresh();
    }

    public DelegateCommand StartCommand { get; }

    public DelegateCommand StopCommand { get; }

    public bool LeaderMode
    {
        get => _settings.BattlegroundLeaderMode;
        set
        {
            if (_settings.BattlegroundLeaderMode == value) return;
            _settings.BattlegroundLeaderMode = value;
        }
    }

    /// <summary>队长模式下单排：不等队伍满员，直接排队。</summary>
    public bool SoloQueue
    {
        get => _settings.BattlegroundSoloQueue;
        set
        {
            if (_settings.BattlegroundSoloQueue == value) return;
            _settings.BattlegroundSoloQueue = value;
        }
    }

    /// <summary>队长模式下选目标宏（/target 宏）绑定的按键，默认 9。</summary>
    public string TargetKey
    {
        get => _settings.BattlegroundTargetKey;
        set
        {
            if (_settings.BattlegroundTargetKey == value) return;
            _settings.BattlegroundTargetKey = value;
        }
    }

    public bool TargetKeyValid =>
        InputService.TryGetVirtualKey(_settings.BattlegroundTargetKey, out var virtualKey) &&
        virtualKey is not (0x77 or 0x78 or 0x79);

    public string TargetKeyHint => TargetKeyValid
        ? UiText.Get("自己在游戏里做选中 NPC 的宏放到快捷栏并绑定这个按键（默认 9）")
        : UiText.Get("选目标按键无效或与全局热键冲突，避开 F8 / F9 / F10");

    public string InteractKey
    {
        get => _settings.BattlegroundInteractKey;
        set
        {
            if (_settings.BattlegroundInteractKey == value) return;
            _settings.BattlegroundInteractKey = value;
        }
    }

    public bool InteractKeyValid =>
        InputService.TryGetVirtualKey(_settings.BattlegroundInteractKey, out var virtualKey) && virtualKey != 0;

    public string InteractKeyHint => InteractKeyValid
        ? UiText.Get("与游戏里「与目标互动」按键保持一致（默认 ` 键）；队伍未满时插件会临时屏蔽它，不会打开对话")
        : UiText.Get("交互按键无效，请点输入框后按一下键盘按键（如 ` 键）");

    public string BattlegroundKey
    {
        // 键盘图里的按键统一用规范写法显示（例如设置里存的是 "k"，显示为 "K"）。
        get => KeypadLayout.NormalizeKey(_settings.BattlegroundKey) ?? _settings.BattlegroundKey;
        set
        {
            if (_settings.BattlegroundKey == value) return;
            _settings.BattlegroundKey = value;
        }
    }

    public bool KeyValid =>
        InputService.TryGetVirtualKey(_settings.BattlegroundKey, out var virtualKey) &&
        virtualKey is not (0x77 or 0x78 or 0x79);

    public string KeyHint => KeyValid
        ? UiText.Get("与游戏内宏按键保持一致，支持 0-9 / A-Z / F1-F24 / 小键盘 / 空格 / 常用符号")
        : UiText.Get("按键无效或与全局热键冲突，避开 F8 / F9 / F10");

    public int IntervalSeconds
    {
        get => _settings.BattlegroundIntervalSeconds;
        set
        {
            _settings.BattlegroundIntervalSeconds = value;
            RaisePropertyChanged(nameof(IntervalSeconds));
            RaisePropertyChanged(nameof(IntervalHint));
        }
    }

    public string IntervalHint => UiText.Format("每隔 {0} 秒发送一次进入键（2–120 秒）", _settings.BattlegroundIntervalSeconds);

    public string Step1 => UiText.Get(_settings.BattlegroundLeaderMode
        ? "1. 确认游戏插件 BGAutoTurnIn 已启用（自动交战场任务并选择「我想去战场。」排队）。"
        : "1. 游戏里已有 /click PVPReadyDialogEnterBattleButton 的快捷栏宏并绑定到进入按键。");

    public string Step2 => UiText.Get(_settings.BattlegroundLeaderMode
        ? "2. 自己做一个选中战场军官的宏（如 /targetexact 莱兰迪斯）放快捷栏绑定 9；进入宏绑定 0；交互键设为 `。"
        : "2. 把这个宏绑定的按键填到上方「进入按键」里。");

    public string Step3 => UiText.Get(_settings.BattlegroundLeaderMode
        ? (_settings.BattlegroundSoloQueue
            ? "3. 单排：点「开始运行」后每轮按 9、`、0，不检查队伍人数，直接排队；就绪弹窗出现时 0 自动点「进入」。"
            : "3. 点「开始运行」：每轮按 9 选目标；队伍未满时插件会屏蔽 ` 不打开对话，满员后按 ` 交互并由插件自动排队，就绪弹窗出现时 0 自动点「进入」。")
        : "3. 排队后点「开始运行」，程序只负责定时按这个键，弹窗出现时自动点「进入」。");

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (!SetProperty(ref _isRunning, value)) return;
            RaisePropertyChanged(nameof(CanStart));
            RaisePropertyChanged(nameof(StatusText));
        }
    }

    public bool CanStart => KeyValid && (!LeaderMode || (TargetKeyValid && InteractKeyValid)) && !IsRunning;

    public string StatusText => UiText.Get(IsRunning ? "● 正在运行" : "未运行");

    public string NoticeText
    {
        get => _noticeText;
        private set => SetProperty(ref _noticeText, value);
    }

    public int AcceptCount
    {
        get => _acceptCount;
        private set => SetProperty(ref _acceptCount, value);
    }

    private void Start()
    {
        if (!CanStart) return;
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
        if (e.PropertyName == nameof(BotSettings.BattlegroundKey))
        {
            RaisePropertyChanged(nameof(BattlegroundKey));
            RaisePropertyChanged(nameof(KeyValid));
            RaisePropertyChanged(nameof(KeyHint));
            RaisePropertyChanged(nameof(CanStart));
        }
        else if (e.PropertyName == nameof(BotSettings.BattlegroundTargetKey))
        {
            RaisePropertyChanged(nameof(TargetKey));
            RaisePropertyChanged(nameof(TargetKeyValid));
            RaisePropertyChanged(nameof(TargetKeyHint));
            RaisePropertyChanged(nameof(CanStart));
        }
        else if (e.PropertyName == nameof(BotSettings.BattlegroundInteractKey))
        {
            RaisePropertyChanged(nameof(InteractKey));
            RaisePropertyChanged(nameof(InteractKeyValid));
            RaisePropertyChanged(nameof(InteractKeyHint));
            RaisePropertyChanged(nameof(CanStart));
        }
        else if (e.PropertyName == nameof(BotSettings.BattlegroundIntervalSeconds))
        {
            RaisePropertyChanged(nameof(IntervalSeconds));
            RaisePropertyChanged(nameof(IntervalHint));
        }
        else if (e.PropertyName == nameof(BotSettings.BattlegroundSoloQueue))
        {
            RaisePropertyChanged(nameof(SoloQueue));
            RaisePropertyChanged(nameof(Step3));
        }
        else if (e.PropertyName == nameof(BotSettings.BattlegroundLeaderMode))
        {
            RaisePropertyChanged(nameof(LeaderMode));
            RaisePropertyChanged(nameof(CanStart));
            RaisePropertyChanged(nameof(Step1));
            RaisePropertyChanged(nameof(Step2));
            RaisePropertyChanged(nameof(Step3));
        }

    }

    private void Refresh()
    {
        IsRunning = _bot.IsRunning;
        AcceptCount = _bot.AcceptCount;

        if (_bot.LastSkipReason is { } reason)
        {
            NoticeText = UiText.Get("本次已跳过：") + UiText.Get(reason);
        }
        else if (_bot.LastAcceptAt is { } acceptedAt)
        {
            NoticeText = $"{UiText.Get("已发送进入键")} {BattlegroundKey.ToUpperInvariant()} · {acceptedAt:HH:mm:ss}";
        }
        else
        {
            NoticeText = UiText.Get(IsRunning ? "正在定时发送进入键…" : "等待开始");
        }
    }

    public void Dispose()
    {
        _timer.Stop();
        _bot.StateChanged -= OnBotStateChanged;
        _settings.PropertyChanged -= OnSettingsChanged;
    }
}
