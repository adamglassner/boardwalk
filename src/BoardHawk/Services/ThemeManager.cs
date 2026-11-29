using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace BoardHawk.Services;

/// <summary>
/// Builds the colour palette in code and swaps it into Application.Resources.
/// Every control uses DynamicResource, so switching is instant.
/// </summary>
public static class ThemeManager
{
    public static bool IsDark { get; private set; }

    public static readonly (string Name, Color Light, Color Dark)[] Accents =
    {
        ("Indigo",   C("#4F5BD5"), C("#8C96F7")),
        ("Ocean",    C("#0B6FB8"), C("#5EB3F0")),
        ("Teal",     C("#0E7C7E"), C("#4CC7C9")),
        ("Forest",   C("#2E7D32"), C("#7CCB80")),
        ("Rose",     C("#B5245E"), C("#F07AA6")),
        ("Amber",    C("#A35A00"), C("#FFB55C")),
        ("Graphite", C("#4A5568"), C("#A9B4C6")),
    };

    public static event Action ThemeChanged;

    private static ResourceDictionary _current;

    public static bool SystemUsesDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var v = key?.GetValue("AppsUseLightTheme");
            if (v is int i) return i == 0;
        }
        catch { }
        return false;
    }

    public static void Apply(AppSettings s)
    {
        IsDark = s.Theme switch
        {
            ThemeMode.Dark => true,
            ThemeMode.Light => false,
            _ => SystemUsesDark(),
        };

        var accent = Accents.FirstOrDefault(a => a.Name == s.Accent);
        if (accent.Name == null) accent = Accents[0];
        // Dark mode uses a deeper shade than before so buttons keep white text, like the other Bytehawk apps
        var acc = IsDark ? Blend(accent.Light, accent.Dark, 0.35) : accent.Light;

        var d = new ResourceDictionary();
        void B(string key, Color c) { var b = new SolidColorBrush(c); b.Freeze(); d[key] = b; d[key + "Color"] = c; }

        if (!IsDark)
        {
            B("WindowBg", C("#F4F5F8"));
            B("ChromeBg", C("#F4F5F8"));
            B("RibbonBg", C("#FBFBFB"));
            B("RibbonBorder", C("#E3E3E3"));
            B("Text", C("#141A24"));
            B("TextSecondary", C("#5A6474"));
            B("TextDisabled", C("#A0A0A0"));
            B("ControlBg", C("#00FFFFFF"));
            B("ControlHoverBg", C("#0F000000"));
            B("ControlPressedBg", C("#1A000000"));
            B("ControlBorder", C("#D5DAE3"));
            B("InputBg", C("#FFFFFF"));
            B("InputBorder", C("#CDD3DD"));
            B("ButtonBg", C("#FFFFFF"));
            B("ButtonHoverBg", C("#F6F6F6"));
            B("CanvasBg", C("#E6E7EB"));
            B("PageShadow", C("#33000000"));
            B("RulerBg", C("#FFFFFF"));
            B("RulerMargin", C("#E2E3E7"));
            B("RulerText", C("#5C5C5C"));
            B("StatusBg", C("#FFFFFF"));
            B("Divider", C("#E1E5EC"));
            B("MenuBg", C("#FFFFFF"));
            B("MenuHover", C("#EEF1F6"));
            B("ToolTipBg", C("#FAFAFA"));
            B("ScrollThumb", C("#8A8A8A"));
            B("ScrollThumbHover", C("#5E5E5E"));
            B("DialogBg", C("#F7F8FB"));
            B("CardBg", C("#FFFFFF"));
            B("DangerText", C("#C42B1C"));
            B("SidebarBg", C("#141A24"));
            B("ColumnBg", C("#ECEFF4"));
            B("ColumnBorder", C("#E1E5EC"));
            B("BoardBg", C("#F4F5F8"));
            B("CardBorder", C("#DFE3EA"));
            B("CardHoverBorder", C("#B5BDCB"));
            B("WarnText", C("#B54708"));
            B("WarnBg", C("#FEF0C7"));
            // Sidebar: always dark, like WillowWallet, Guardrail and Sumthing
            B("SidebarText", C("#FFFFFF"));
            B("SidebarMuted", C("#A9B4C6"));
            B("SidebarHover", C("#1D2533"));
            B("SidebarSelected", C("#253048"));
            B("SidebarCard", C("#1D2533"));
            B("Hero", C("#141A24"));
            B("HeroText", C("#FFFFFF"));
            B("HeroMuted", C("#A9B4C6"));
            B("Positive", C("#16A34A"));
            B("ToastBg", C("#141A24"));
            B("ToastText", C("#FFFFFF"));
        }
        else
        {
            B("WindowBg", C("#0F131A"));
            B("ChromeBg", C("#0F131A"));
            B("RibbonBg", C("#171D27"));
            B("RibbonBorder", C("#2A3342"));
            B("Text", C("#E6EBF3"));
            B("TextSecondary", C("#9AA5B6"));
            B("TextDisabled", C("#6E6E6E"));
            B("ControlBg", C("#00FFFFFF"));
            B("ControlHoverBg", C("#18FFFFFF"));
            B("ControlPressedBg", C("#26FFFFFF"));
            B("ControlBorder", C("#2E3746"));
            B("InputBg", C("#121821"));
            B("InputBorder", C("#344052"));
            B("ButtonBg", C("#212937"));
            B("ButtonHoverBg", C("#2A3343"));
            B("CanvasBg", C("#161616"));
            B("PageShadow", C("#66000000"));
            B("RulerBg", C("#2B2B2B"));
            B("RulerMargin", C("#202020"));
            B("RulerText", C("#C8C8C8"));
            B("StatusBg", C("#141A23"));
            B("Divider", C("#252E3B"));
            B("MenuBg", C("#1B222D"));
            B("MenuHover", C("#283142"));
            B("ToolTipBg", C("#1B222D"));
            B("ScrollThumb", C("#8A8A8A"));
            B("ScrollThumbHover", C("#BBBBBB"));
            B("DialogBg", C("#151B24"));
            B("CardBg", C("#1A212C"));
            B("DangerText", C("#FF99A4"));
            B("SidebarBg", C("#0B0F16"));
            B("ColumnBg", C("#141A23"));
            B("ColumnBorder", C("#222A36"));
            B("BoardBg", C("#0F131A"));
            B("CardBorder", C("#2C3644"));
            B("CardHoverBorder", C("#46526A"));
            B("WarnText", C("#FDB022"));
            B("WarnBg", C("#3A2A0A"));
            B("SidebarText", C("#FFFFFF"));
            B("SidebarMuted", C("#8F9BB0"));
            B("SidebarHover", C("#151B26"));
            B("SidebarSelected", C("#1C2638"));
            B("SidebarCard", C("#151B26"));
            B("Hero", C("#1C2638"));
            B("HeroText", C("#FFFFFF"));
            B("HeroMuted", C("#A9B4C6"));
            B("Positive", C("#4ADE80"));
            B("ToastBg", C("#E6EBF3"));
            B("ToastText", C("#0F131A"));
        }

        B("Accent", acc);
        B("AccentHover", Blend(acc, IsDark ? Colors.White : Colors.Black, 0.12));
        B("AccentText", Colors.White);
        B("AccentSoft", Color.FromArgb((byte)(IsDark ? 0x40 : 0x26), acc.R, acc.G, acc.B));
        B("AccentSoftHover", Color.FromArgb((byte)(IsDark ? 0x55 : 0x38), acc.R, acc.G, acc.B));
        B("Selection", Color.FromArgb(0x66, acc.R, acc.G, acc.B));
        B("SidebarAccent", Blend(accent.Dark, Colors.White, 0.15));
        B("FocusRing", acc);

        var app = Application.Current;
        if (_current != null) app.Resources.MergedDictionaries.Remove(_current);
        app.Resources.MergedDictionaries.Insert(0, d);
        _current = d;

        foreach (Window w in app.Windows) ApplyTitleBar(w);
        ThemeChanged?.Invoke();
    }

    // ---------- native dark title bar ----------
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void ApplyTitleBar(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        int on = IsDark ? 1 : 0;
        // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE (Win10 20H1+ / Win11); 19 on older Win10 builds.
        if (DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, 19, ref on, sizeof(int));
        // Nudge Windows 10 to repaint the non-client area.
        if (w.IsVisible && Environment.OSVersion.Version.Build < 22000)
        {
            var s = w.WindowState;
            if (s == WindowState.Normal) { w.Width += 1; w.Width -= 1; }
        }
    }

    /// <summary>Call from each window so it picks up the title bar colour once it has a handle.</summary>
    public static void Attach(Window w)
    {
        w.SourceInitialized += (_, _) => ApplyTitleBar(w);
    }

    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static Color Blend(Color a, Color b, double t) => Color.FromArgb(a.A,
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
