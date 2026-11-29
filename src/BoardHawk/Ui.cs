using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using BoardHawk.Services;

namespace BoardHawk;

/// <summary>Small builders shared by the main window and the dialogs.</summary>
internal static class Ui
{
    private static readonly Dictionary<string, SolidColorBrush> _brushes = new();

    public static SolidColorBrush Brush(string hex)
    {
        if (_brushes.TryGetValue(hex, out var b)) return b;
        b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        _brushes[hex] = b;
        return b;
    }

    public static MenuItem Item(string header, Action onClick, string glyph = null, bool enabled = true)
    {
        var m = new MenuItem { Header = header, IsEnabled = enabled };
        if (glyph != null) m.Icon = glyph;
        if (onClick != null) m.Click += (_, e) => { e.Handled = true; onClick(); };
        return m;
    }

    public static void Open(FrameworkElement target, ContextMenu menu)
    {
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    public static StackPanel IconText(string glyph, string text)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.FindResource("Icon"), Text = glyph, FontSize = 12,
            Margin = new Thickness(0, 0, 8, 0),
        });
        sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return sp;
    }

    /// <summary>A small icon + text pair on a card (due date, checklist...), coloured by a theme brush key.</summary>
    public static StackPanel Meta(string glyph, string text, string brushKey)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
        if (glyph != null)
        {
            var icon = new TextBlock
            {
                Style = (Style)Application.Current.FindResource("Icon"), Text = glyph, FontSize = 12,
                Margin = new Thickness(0, 0, text.Length > 0 ? 4 : 0, 0),
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            sp.Children.Add(icon);
        }
        if (text.Length > 0)
        {
            var t = new TextBlock { Text = text, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            sp.Children.Add(t);
        }
        return sp;
    }

    /// <summary>Open / Closed / Merged badge for a card linked to a GitHub issue or pull request.</summary>
    public static StackPanel GitHubBadge(GitHubRef r, string state)
    {
        var (text, hex) = state switch
        {
            "open" => ("Open", "#16A34A"),
            "merged" => ("Merged", "#7C3AED"),
            "closed" => ("Closed", r.IsPull ? "#DC2626" : "#7C3AED"),
            _ => (state, "#64748B"),
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
        sp.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.FindResource("Icon"), Text = r.IsPull ? "" : "", FontSize = 11,
            Foreground = Brush(hex), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
        });
        sp.Children.Add(new TextBlock { Text = $"#{r.Number} {text}", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brush(hex), VerticalAlignment = VerticalAlignment.Center });
        return sp;
    }

    public static string PriorityColor(Priority p) => p switch
    {
        Priority.Urgent => "Red",
        Priority.High => "Orange",
        Priority.Medium => "Yellow",
        _ => "Gray",
    };

    public static StackPanel PriorityBadge(Priority p)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0), ToolTip = p + " priority" };
        var hex = BoardStore.Hex(PriorityColor(p));
        sp.Children.Add(new TextBlock
        {
            Style = (Style)Application.Current.FindResource("Icon"), Text = "", FontSize = 11,
            Foreground = Brush(hex), Margin = new Thickness(0, 0, 4, 0),
        });
        sp.Children.Add(new TextBlock { Text = p.ToString(), FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brush(hex), VerticalAlignment = VerticalAlignment.Center });
        return sp;
    }

    public static Border LabelPill(LabelDef l, bool selected = true)
    {
        var hex = BoardStore.Hex(l.Color);
        var text = new TextBlock { Text = l.Name, FontSize = 11.5, FontWeight = FontWeights.SemiBold };
        var pill = new Border
        {
            CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(0, 0, 4, 4),
            BorderThickness = new Thickness(1.5), BorderBrush = Brush(hex), Child = text,
        };
        if (selected) { pill.Background = Brush(hex); text.Foreground = Brushes.White; }
        else { pill.Background = Brushes.Transparent; text.Foreground = Brush(hex); }
        return pill;
    }

    public static string FriendlyDate(DateTime d)
    {
        int days = (d.Date - DateTime.Today).Days;
        return days switch
        {
            0 => "Today",
            1 => "Tomorrow",
            -1 => "Yesterday",
            _ => d.ToString(d.Year == DateTime.Today.Year ? "MMM d" : "MMM d, yyyy"),
        };
    }

    public static string SafeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return string.IsNullOrWhiteSpace(name) ? "Board" : name.Trim();
    }

    // =====================================================================
    //  Page kit: the pieces WillowWallet, Guardrail and Sumthing pages share
    // =====================================================================

    private static Style S(string key) => (Style)Application.Current.FindResource(key);

    /// <summary>Icon tile + big title + tagline, with optional content on the right.</summary>
    public static DockPanel Header(string glyph, string title, string tagline, UIElement right = null)
    {
        var dock = new DockPanel { Margin = new Thickness(0, 0, 0, 24) };
        if (right != null)
        {
            DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(right);
        }
        var tile = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
        tile.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        var icon = new TextBlock { Text = glyph, Style = S("Icon"), FontSize = 24 };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        tile.Child = icon;
        dock.Children.Add(tile);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = title, Style = S("PageTitle") });
        titles.Children.Add(Muted(tagline, 14).Also(t => t.Margin = new Thickness(0, 4, 0, 0)));
        dock.Children.Add(titles);
        return dock;
    }

    public static TextBlock Muted(string text, double size = 13.5)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        return t;
    }

    public static TextBlock Text(string text, double size = 13.5, bool bold = false, string brushKey = null)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        if (brushKey != null) t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return t;
    }

    public static T Also<T>(this T x, Action<T> a) { a(x); return x; }

    /// <summary>A rounded card, with an optional title (and something on the title's right).</summary>
    public static Border Card(UIElement content, string title = null, UIElement titleRight = null, double bottom = 18)
    {
        var card = new Border { Style = S("Card"), Margin = new Thickness(0, 0, 0, bottom) };
        if (title == null) { card.Child = content; return card; }
        var stack = new StackPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        if (titleRight != null)
        {
            DockPanel.SetDock(titleRight, Dock.Right);
            head.Children.Add(titleRight);
        }
        head.Children.Add(new TextBlock { Text = title, Style = S("CardTitle"), VerticalAlignment = VerticalAlignment.Center });
        stack.Children.Add(head);
        stack.Children.Add(content);
        card.Child = stack;
        return card;
    }

    public static Button Primary(string glyph, string text, Action onClick) => IconTextButton("PrimaryButton", glyph, text, onClick, "AccentText");
    public static Button Ghost(string glyph, string text, Action onClick) => IconTextButton("GhostButton", glyph, text, onClick, null);

    private static Button IconTextButton(string style, string glyph, string text, Action onClick, string iconBrush)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph != null)
        {
            var icon = new TextBlock { Text = glyph, Style = S("Icon"), FontSize = 14, Margin = new Thickness(0, 0, 8, 0) };
            if (iconBrush != null) icon.SetResourceReference(TextBlock.ForegroundProperty, iconBrush);
            content.Children.Add(icon);
        }
        content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = content, Style = S(style), HorizontalAlignment = HorizontalAlignment.Left };
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Button Link(string text, Action onClick)
    {
        var b = new Button { Content = text, Style = S("LinkButton"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += (_, e) => { e.Handled = true; onClick(); };
        return b;
    }

    /// <summary>A big radio tile with a title and a line of explanation (Sumthing-style settings).</summary>
    public static RadioButton ChoiceTile(string group, string title, string text, bool isChecked, Action onPick, double width = double.NaN)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        if (!string.IsNullOrEmpty(text)) sp.Children.Add(Muted(text, 12.5).Also(t => t.Margin = new Thickness(0, 2, 0, 0)));
        var rb = new RadioButton { Content = sp, GroupName = group, IsChecked = isChecked, Style = S("ChoiceTile"), Width = width };
        System.Windows.Automation.AutomationProperties.SetName(rb, title);
        rb.Checked += (_, _) => onPick();
        return rb;
    }

    /// <summary>Small caps label inside a card ("THEME", "ACCENT COLOUR").</summary>
    public static TextBlock Section(string text, double top = 14) =>
        new() { Text = text.ToUpperInvariant(), Style = S("SectionLabel"), Margin = new Thickness(0, top, 0, 8) };

    /// <summary>Two (or more) columns with gaps, sized by weight: Columns(1.25, 0.05, 1).</summary>
    public static Grid Columns(params double[] weights)
    {
        var g = new Grid();
        foreach (var w in weights) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        return g;
    }

    public static T At<T>(this T e, int column) where T : UIElement { Grid.SetColumn(e, column); return e; }

    /// <summary>A coloured note: accent (information) or danger.</summary>
    public static Border Banner(string glyph, string text, bool danger)
    {
        var border = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 14), BorderThickness = new Thickness(1) };
        border.SetResourceReference(Border.BorderBrushProperty, danger ? "DangerText" : "Accent");
        border.SetResourceReference(Border.BackgroundProperty, danger ? "CardBg" : "AccentSoft");
        var row = new DockPanel();
        var icon = new TextBlock { Text = glyph, Style = S("Icon"), FontSize = 15, Margin = new Thickness(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        icon.SetResourceReference(TextBlock.ForegroundProperty, danger ? "DangerText" : "Accent");
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(Text(text, brushKey: danger ? "DangerText" : "Text"));
        border.Child = row;
        return border;
    }

    /// <summary>A summary tile; <paramref name="hero"/> uses the dark highlight style.</summary>
    public static Border Kpi(string label, string value, string caption = null, bool hero = false)
    {
        var panel = new StackPanel();
        var l = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
        l.SetResourceReference(TextBlock.ForegroundProperty, hero ? "HeroMuted" : "TextSecondary");
        panel.Children.Add(l);
        var v = new TextBlock { Text = value, FontFamily = (FontFamily)Application.Current.FindResource("DisplayFont"), FontSize = 26, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 2) };
        v.SetResourceReference(TextBlock.ForegroundProperty, hero ? "HeroText" : "Text");
        panel.Children.Add(new Viewbox { Child = v, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left });
        if (caption != null)
        {
            var c = new TextBlock { Text = caption, FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
            c.SetResourceReference(TextBlock.ForegroundProperty, hero ? "SidebarAccent" : "TextSecondary");
            panel.Children.Add(c);
        }
        var border = new Border { Child = panel, Margin = new Thickness(0, 0, 14, 0) };
        if (hero)
        {
            border.CornerRadius = new CornerRadius(18);
            border.Padding = new Thickness(22, 20, 22, 20);
            border.SetResourceReference(Border.BackgroundProperty, "Hero");
        }
        else
        {
            border.Style = S("Card");
            border.Margin = new Thickness(0, 0, 14, 0);
        }
        return border;
    }

    public static System.Windows.Controls.Primitives.UniformGrid KpiRow(params Border[] tiles)
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 0, -14, 18) };
        foreach (var t in tiles) grid.Children.Add(t);
        return grid;
    }

    /// <summary>A small rounded status label.</summary>
    public static Border Pill(string text, string brushKey)
    {
        var t = new TextBlock { Text = text, FontSize = 11.5, FontWeight = FontWeights.SemiBold };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        var b = new Border { Child = t, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 2, 9, 3), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
        b.SetResourceReference(Border.BorderBrushProperty, brushKey);
        return b;
    }

    /// <summary>An icon in a soft accent square (for "how it works" lists and devices).</summary>
    public static Border IconTile(string glyph, double size = 38)
    {
        var tile = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.29), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top };
        tile.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        var icon = new TextBlock { Text = glyph, Style = S("Icon"), FontSize = size * 0.45 };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        tile.Child = icon;
        return tile;
    }

    /// <summary>A row of colour swatches; the chosen one shows a tick.</summary>
    public static WrapPanel Swatches(string selected, Action<string> onPick)
    {
        var wp = new WrapPanel();
        void Build(string sel)
        {
            wp.Children.Clear();
            foreach (var (name, hex) in BoardStore.Palette)
            {
                var btn = new Button
                {
                    Style = (Style)Application.Current.FindResource("SwatchButton"), Width = 28, Height = 28,
                    Margin = new Thickness(0, 0, 8, 8), Background = Brush(hex), BorderThickness = new Thickness(0), ToolTip = name,
                };
                if (name == sel)
                    btn.Content = new TextBlock { Text = "", FontFamily = (FontFamily)Application.Current.FindResource("IconFont"), Foreground = Brushes.White, FontSize = 13 };
                var n = name;
                btn.Click += (_, _) => { Build(n); onPick(n); };
                wp.Children.Add(btn);
            }
        }
        Build(selected);
        return wp;
    }
}
