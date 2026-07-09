using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Input;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Input;

/// <summary>
/// 全局键盘快捷键管理器，基于 Win32 WH_KEYBOARD_LL 低级钩子。
/// </summary>
[SupportedOSPlatform("windows10.0.19041.0")]
public class HotkeyManager : IDisposable
{
    private readonly ILogger<HotkeyManager> _logger;
    private IntPtr _hookId = IntPtr.Zero;
    private readonly LowLevelKeyboardProc _proc;
    private readonly Dictionary<HotkeyCombination, Action> _hotkeys = new();
    private readonly Dictionary<int, bool> _pressedKeys = new();

    public HotkeyManager(ILogger<HotkeyManager> logger)
    {
        _logger = logger;
        _proc = HookCallback;
    }

    /// <summary>注册快捷键</summary>
    public void Register(string combo, Action action)
    {
        var keys = ParseCombo(combo);
        _hotkeys[keys] = action;
        _logger.LogInformation("Hotkey registered: {Combo}", combo);
    }

    /// <summary>注销快捷键</summary>
    public void Unregister(string combo)
    {
        var keys = ParseCombo(combo);
        _hotkeys.Remove(keys);
        _logger.LogInformation("Hotkey unregistered: {Combo}", combo);
    }

    /// <summary>启动钩子</summary>
    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;

        using var curProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        if (curModule == null) return;

        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc,
            GetModuleHandle(curModule.ModuleName), 0);

        if (_hookId == IntPtr.Zero)
        {
            _logger.LogError("Failed to set keyboard hook");
        }
        else
        {
            _logger.LogInformation("Keyboard hook installed");
        }
    }

    /// <summary>停止钩子</summary>
    public void Stop()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
            _logger.LogInformation("Keyboard hook removed");
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var vkCode = Marshal.ReadInt32(lParam);
            var isKeyDown = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
            var isKeyUp = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;

            if (isKeyDown)
            {
                _pressedKeys[vkCode] = true;
                CheckHotkeys();
            }
            else if (isKeyUp)
            {
                _pressedKeys[vkCode] = false;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void CheckHotkeys()
    {
        var currentModifiers = GetCurrentModifiers();

        // 获取当前按下的非修饰键
        var activeKey = _pressedKeys
            .Where(kv => kv.Value && !IsModifier(kv.Key))
            .Select(kv => kv.Key)
            .FirstOrDefault();

        if (activeKey == 0) return;

        var activeMods = currentModifiers;
        var activeModKey = KeyInterop.KeyFromVirtualKey(activeKey);

        foreach (var (combo, action) in _hotkeys)
        {
            if (combo.Matches(activeMods, activeModKey))
            {
                _logger.LogDebug("Hotkey triggered: {Mods}+{Key}",
                    combo.Modifiers, combo.Key);
                // 在 UI 线程上执行
                System.Windows.Application.Current?.Dispatcher.InvokeAsync(action);
                break;
            }
        }
    }

    private ModifierKeys GetCurrentModifiers()
    {
        var mods = ModifierKeys.None;
        if (_pressedKeys.GetValueOrDefault(VK_CONTROL) || _pressedKeys.GetValueOrDefault(VK_LCONTROL) || _pressedKeys.GetValueOrDefault(VK_RCONTROL))
            mods |= ModifierKeys.Control;
        if (_pressedKeys.GetValueOrDefault(VK_SHIFT) || _pressedKeys.GetValueOrDefault(VK_LSHIFT) || _pressedKeys.GetValueOrDefault(VK_RSHIFT))
            mods |= ModifierKeys.Shift;
        if (_pressedKeys.GetValueOrDefault(VK_MENU) || _pressedKeys.GetValueOrDefault(VK_LMENU) || _pressedKeys.GetValueOrDefault(VK_RMENU))
            mods |= ModifierKeys.Alt;
        if (_pressedKeys.GetValueOrDefault(VK_LWIN) || _pressedKeys.GetValueOrDefault(VK_RWIN))
            mods |= ModifierKeys.Windows;
        return mods;
    }

    private static bool IsModifier(int vkCode) =>
        vkCode is VK_CONTROL or VK_LCONTROL or VK_RCONTROL
            or VK_SHIFT or VK_LSHIFT or VK_RSHIFT
            or VK_MENU or VK_LMENU or VK_RMENU
            or VK_LWIN or VK_RWIN;

    private static HotkeyCombination ParseCombo(string combo) =>
        HotkeyCombination.FromString(combo);

    // Win32 constants
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int VK_CONTROL = 0x11;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_SHIFT = 0x10;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;
    private const int VK_MENU = 0x12;
    private const int VK_LMENU = 0xA4;
    private const int VK_RMENU = 0xA5;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn,
        IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode,
        IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    public void Dispose() => Stop();
}

/// <summary>
/// 快捷键组合数据模型
/// </summary>
public readonly struct HotkeyCombination : IEquatable<HotkeyCombination>
{
    public ModifierKeys Modifiers { get; }
    public Key Key { get; }

    public HotkeyCombination(ModifierKeys modifiers, Key key)
    {
        Modifiers = modifiers;
        Key = key;
    }

    public bool Matches(ModifierKeys currentMods, Key currentKey) =>
        Modifiers == currentMods && Key == currentKey;

    public static HotkeyCombination FromString(string combo)
    {
        var parts = combo.Split('+', StringSplitOptions.TrimEntries);
        var mods = ModifierKeys.None;
        Key key = Key.None;

        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL": mods |= ModifierKeys.Control; break;
                case "SHIFT": mods |= ModifierKeys.Shift; break;
                case "ALT": mods |= ModifierKeys.Alt; break;
                case "WIN": mods |= ModifierKeys.Windows; break;
                default:
                    if (Enum.TryParse<Key>(part, ignoreCase: true, out var parsedKey))
                        key = parsedKey;
                    break;
            }
        }

        return new HotkeyCombination(mods, key);
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if ((Modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((Modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((Modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((Modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");
        parts.Add(Key.ToString());
        return string.Join("+", parts);
    }

    public bool Equals(HotkeyCombination other) =>
        Modifiers == other.Modifiers && Key == other.Key;

    public override bool Equals(object? obj) =>
        obj is HotkeyCombination other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(Modifiers, Key);
}
