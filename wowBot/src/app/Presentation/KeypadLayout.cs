using System.Windows;
using Prism.Mvvm;
using WowBot.Services;

namespace WowBot.Presentation;

/// <summary>键盘图上的一枚按键（Value 是写入设置的值，小键盘键显示为纯数字）。</summary>
public sealed class KeypadKey : BindableBase
{
    public KeypadKey(string text, string value, double width = 20)
    {
        Text = text;
        Value = value;
        Width = width;
    }

    public string Text { get; }

    public string Value { get; }

    public double Width { get; }

    private bool _isSelected;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>键盘图的一行按键，Indent 让字母行像真实键盘一样错位。</summary>
public sealed class KeypadRow
{
    public KeypadRow(double indent, IReadOnlyList<KeypadKey> keys)
    {
        Indent = indent;
        Keys = keys;
    }

    public double Indent { get; }

    public IReadOnlyList<KeypadKey> Keys { get; }

    public Thickness Margin => new(Indent, 0, 0, 0);
}

/// <summary>
/// 全键盘布局（F1-F12、主键盘区、右侧小键盘区）。
/// 每个键盘选择控件持有一份独立实例，互不干扰选中高亮。
/// </summary>
public sealed class KeypadLayout
{
    private static readonly IReadOnlyList<string> KnownValues =
        new KeypadLayout()._allKeys.Select(key => key.Value).ToArray();

    private readonly IReadOnlyList<KeypadKey> _allKeys;

    public KeypadLayout()
    {
        MainRows = BuildMainRows();
        NumpadRows = BuildNumpadRows();
        _allKeys = MainRows.Concat(NumpadRows).SelectMany(row => row.Keys).ToArray();
    }

    /// <summary>主键盘区，按真实键盘分行排列（含字母行的错位）。</summary>
    public IReadOnlyList<KeypadRow> MainRows { get; }

    /// <summary>右侧小键盘区。</summary>
    public IReadOnlyList<KeypadRow> NumpadRows { get; }

    /// <summary>把设置里的按键映射回键盘图上的规范写法（不在图上时返回 null）。</summary>
    public static string? NormalizeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;

        var trimmed = key.Trim();
        foreach (var value in KnownValues)
        {
            if (string.Equals(value, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>让键盘图上只有当前按键处于选中态（按虚拟键码比对，兼容 NumPad1 / 小键盘1 等写法）。</summary>
    public void Select(string? key)
    {
        var hasVirtualKey = InputService.TryGetVirtualKey(key, out var virtualKey);
        foreach (var item in _allKeys)
        {
            item.IsSelected = hasVirtualKey
                && InputService.TryGetVirtualKey(item.Value, out var itemKey)
                && itemKey == virtualKey;
        }
    }

    private static KeypadRow[] BuildMainRows()
    {
        return
        [
            new KeypadRow(0, Range("F", 1, 12)),
            new KeypadRow(0, Chars("`1234567890-=")),
            new KeypadRow(0, Chars("QWERTYUIOP[]\\")),
            new KeypadRow(10, Chars("ASDFGHJKL;'")),
            new KeypadRow(20, Chars("ZXCVBNM,./")),
            new KeypadRow(44, [new KeypadKey("空格", "空格", 132)])
        ];
    }

    private static KeypadRow[] BuildNumpadRows()
    {
        return
        [
            new KeypadRow(0, Numpad(7, 8, 9)),
            new KeypadRow(0, Numpad(4, 5, 6)),
            new KeypadRow(0, Numpad(1, 2, 3)),
            new KeypadRow(0, [new KeypadKey("0", "小键盘0", 41)])
        ];
    }

    private static KeypadKey[] Range(string prefix, int from, int count) =>
        Enumerable.Range(from, count).Select(i => new KeypadKey(prefix + i, prefix + i)).ToArray();

    private static KeypadKey[] Chars(string chars) =>
        chars.Select(c => new KeypadKey(c.ToString(), c.ToString())).ToArray();

    private static KeypadKey[] Numpad(params int[] digits) =>
        digits.Select(d => new KeypadKey(d.ToString(), "小键盘" + d)).ToArray();
}
