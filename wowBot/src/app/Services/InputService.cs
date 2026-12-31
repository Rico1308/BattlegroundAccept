using System.Runtime.InteropServices;

namespace WowBot.Services;

/// <summary>模拟键盘输入（SendInput）。</summary>
public static class InputService
{
    public static bool TryGetVirtualKey(string? key, out ushort virtualKey)
    {
        var text = (key ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        virtualKey = 0;
        if (text.Length == 1 && text[0] is >= '0' and <= '9' or >= 'A' and <= 'Z')
            virtualKey = text[0];
        else if (text.Length == 1 && SymbolKeys.TryGetValue(text[0], out var symbolKey))
            virtualKey = symbolKey;
        else if (text.StartsWith("F") && int.TryParse(text[1..], out var f) && f is >= 1 and <= 24)
            virtualKey = (ushort)(0x70 + f - 1);
        else if (text.StartsWith("NUMPAD") && int.TryParse(text[6..], out var n) && n is >= 0 and <= 9)
            virtualKey = (ushort)(0x60 + n);
        else if (text.StartsWith("小键盘") && int.TryParse(text[3..], out n) && n is >= 0 and <= 9)
            virtualKey = (ushort)(0x60 + n);
        else if (text is "SPACE" or "空格") virtualKey = 0x20;
        return virtualKey != 0;
    }

    /// <summary>US 布局上可发送的标点键（- = [ ] \ ` ; ' , . /）。</summary>
    private static readonly Dictionary<char, ushort> SymbolKeys = new()
    {
        ['-'] = 0xBD, // VK_OEM_MINUS
        ['='] = 0xBB, // VK_OEM_PLUS
        ['['] = 0xDB, // VK_OEM_4
        [']'] = 0xDD, // VK_OEM_6
        ['\\'] = 0xDC, // VK_OEM_5
        ['`'] = 0xC0, // VK_OEM_3
        [';'] = 0xBA, // VK_OEM_1
        ['\''] = 0xDE, // VK_OEM_7
        [','] = 0xBC, // VK_OEM_COMMA
        ['.'] = 0xBE, // VK_OEM_PERIOD
        ['/'] = 0xBF  // VK_OEM_2
    };

    /// <summary>按下并释放一个虚拟键。只发单个按键，绝不向游戏逐字输入文本，避免游戏把文本当聊天消息发出去。</summary>
    public static void PressKey(ushort virtualKey, int holdMs = 40)
    {
        SendKey(virtualKey, false);
        SendKey(virtualKey, true);

        if (holdMs > 0)
        {
            Thread.Sleep(holdMs);
        }
    }

    private static void SendKey(ushort virtualKey, bool keyUp)
    {
        var scanCode = (ushort)NativeMethods.MapVirtualKey(virtualKey, 0);
        var input = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.INPUTUNION
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = virtualKey,
                    wScan = scanCode,
                    dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0
                }
            }
        };

        NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    /// <summary>把配置里的按键文本转成虚拟键码，支持 0-9 / A-Z / F1-F24 / Space / NumPad0-9 / 标点符号。</summary>
    public static ushort ToVirtualKey(string? key)
    {
        var text = (key ?? "1").Trim();
        if (text.Length == 0)
        {
            return 0x31; // '1'
        }

        if (text.Length == 1)
        {
            var c = char.ToUpperInvariant(text[0]);
            if (c is >= '0' and <= '9' or >= 'A' and <= 'Z')
            {
                return c;
            }

            if (SymbolKeys.TryGetValue(text[0], out var symbolKey))
            {
                return symbolKey;
            }

            if (text[0] == ' ')
            {
                return 0x20;
            }
        }

        var normalized = text.ToUpperInvariant().Replace(" ", string.Empty);

        if (normalized.StartsWith("F", StringComparison.Ordinal)
            && int.TryParse(normalized[1..], out var f) && f is >= 1 and <= 24)
        {
            return (ushort)(0x70 + f - 1);
        }

        if (normalized.StartsWith("NUMPAD", StringComparison.Ordinal)
            && int.TryParse(normalized[6..], out var num) && num is >= 0 and <= 9)
        {
            return (ushort)(0x60 + num);
        }

        if (normalized.StartsWith("小键盘", StringComparison.Ordinal)
            && int.TryParse(normalized[3..], out var cn) && cn is >= 0 and <= 9)
        {
            return (ushort)(0x60 + cn);
        }

        if (normalized is "SPACE" or "空格")
        {
            return 0x20;
        }

        return 0x31;
    }
}
