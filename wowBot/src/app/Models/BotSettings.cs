using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WowBot.Models;

/// <summary>机器人配置，直接与界面双向绑定，并持久化为 %AppData%\wowBot\settings.json。</summary>
public sealed class BotSettings : INotifyPropertyChanged
{
    private string _castKey = "1";
    private string _interactKey = "F";
    private string _timedKey = "1";
    private string _battlegroundKey = "0";
    private bool _battlegroundLeaderMode;
    private bool _battlegroundSoloQueue;
    private string _battlegroundTargetKey = "9";
    private string _battlegroundInteractKey = "`";
    private int _battlegroundIntervalSeconds = 5;
    private bool _useBetterFishing;
    private string _betterFishingKey = "F";
    private int _biteTimeoutSeconds = 35;
    private double _audioMatchThreshold = 0.50;
    private int _maxFish;
    private string _displayLanguage = "zh";
    private string _displayTheme = "dark";

    public string DisplayLanguage
    {
        get => _displayLanguage;
        set => Set(ref _displayLanguage, value == "en" ? "en" : "zh");
    }

    public string DisplayTheme
    {
        get => _displayTheme;
        set => Set(ref _displayTheme, value == "light" ? "light" : "dark");
    }

    /// <summary>抛竿按键，例如 "1"、"F1"、"NumPad1"。</summary>
    public string CastKey
    {
        get => _castKey;
        set => Set(ref _castKey, value);
    }

    /// <summary>游戏内的互动按键，例如 "F"、"E"。</summary>
    public string InteractKey
    {
        get => _interactKey;
        set => Set(ref _interactKey, value);
    }

    /// <summary>定时按键工具使用的触发按键，例如 "1"、"F1"、"NumPad1"。</summary>
    public string TimedKey
    {
        get => _timedKey;
        set => Set(ref _timedKey, value);
    }

    /// <summary>战场确认宏绑定的按键（游戏里宏内容为 /click PVPReadyDialogEnterBattleButton）。</summary>
    public string BattlegroundKey
    {
        get => _battlegroundKey;
        set => Set(ref _battlegroundKey, value);
    }

    /// <summary>队长模式：需要自己排队（自动选 NPC 目标并交互、点「我想去战场。」）。</summary>
    public bool BattlegroundLeaderMode
    {
        get => _battlegroundLeaderMode;
        set => Set(ref _battlegroundLeaderMode, value);
    }

    /// <summary>队长模式下是否单排（单排时不等队伍满员）。</summary>
    public bool BattlegroundSoloQueue
    {
        get => _battlegroundSoloQueue;
        set => Set(ref _battlegroundSoloQueue, value);
    }

    /// <summary>队长模式下选目标宏绑定的按键（玩家自己在游戏里做的 /target 宏，默认 9）。</summary>
    public string BattlegroundTargetKey
    {
        get => _battlegroundTargetKey;
        set => Set(ref _battlegroundTargetKey, value ?? "");
    }

    /// <summary>队长模式下与目标 NPC 交互（打开对话）的按键，默认是反引号键。</summary>
    public string BattlegroundInteractKey
    {
        get => _battlegroundInteractKey;
        set => Set(ref _battlegroundInteractKey, value ?? "");
    }

    /// <summary>战场确认每隔多少秒按一次进入键。</summary>
    public int BattlegroundIntervalSeconds
    {
        get => _battlegroundIntervalSeconds;
        set => Set(ref _battlegroundIntervalSeconds, Math.Clamp(value, 2, 120));
    }

    /// <summary>是否启用 Better Fishing 单键模式：抛竿与收杆共用同一个按键。</summary>
    public bool UseBetterFishing
    {
        get => _useBetterFishing;
        set => Set(ref _useBetterFishing, value);
    }

    /// <summary>Better Fishing 插件里绑定的 Cast and Interact 按键，例如 "F"、"K"。</summary>
    public string BetterFishingKey
    {
        get => _betterFishingKey;
        set => Set(ref _betterFishingKey, value);
    }

    /// <summary>等待咬钩超时（秒），超时后重新抛竿。</summary>
    public int BiteTimeoutSeconds
    {
        get => _biteTimeoutSeconds;
        set => Set(ref _biteTimeoutSeconds, Math.Clamp(value, 5, 300));
    }

    /// <summary>声音指纹匹配阈值（0~1，越大越严格）。超过 0.9 基本不可能命中，这里直接封顶。</summary>
    public double AudioMatchThreshold
    {
        get => _audioMatchThreshold;
        set => Set(ref _audioMatchThreshold, Math.Clamp(value, 0.3, 0.9));
    }

    /// <summary>钓满多少条自动停止，0 表示不限制。</summary>
    public int MaxFish
    {
        get => _maxFish;
        set => Set(ref _maxFish, Math.Max(0, value));
    }

    public void ApplyFishingParameters(FishingParameterDefaults defaults)
    {
        defaults.Validate();
        CastKey = defaults.CastKey!;
        InteractKey = defaults.InteractKey!;
        AudioMatchThreshold = defaults.AudioMatchThreshold!.Value;
        BiteTimeoutSeconds = defaults.BiteTimeoutSeconds!.Value;
        MaxFish = defaults.MaxFish!.Value;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
