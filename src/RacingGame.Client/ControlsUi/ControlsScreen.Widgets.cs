using Godot;

namespace RacingGame.Client.ControlsUi;

// Widget factories shared by the tabs of the controls screen.
internal sealed partial class ControlsScreen
{
    private VBoxContainer BuildTab(string name)
    {
        MarginContainer tab = new() { Name = name };
        SetMargins(tab, 12, 12);
        _tabs.AddChild(tab);
        return Column(tab, 10);
    }

    private static VBoxContainer Column(Node parent, int separation = 8)
    {
        VBoxContainer column = new();
        column.AddThemeConstantOverride("separation", separation);
        parent.AddChild(column);
        return column;
    }

    private static HBoxContainer Row(Node parent, int separation = 8)
    {
        HBoxContainer row = new();
        row.AddThemeConstantOverride("separation", separation);
        parent.AddChild(row);
        return row;
    }

    private static VBoxContainer ScrollingColumn(Node parent, int separation = 8)
    {
        ScrollContainer scroll = new()
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FollowFocus = true
        };
        parent.AddChild(scroll);
        VBoxContainer column = Column(scroll, separation);
        column.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return column;
    }

    private static Label Text(Node parent, string value, int size = 15, Color? color = null, bool wrap = false)
    {
        Label label = new()
        {
            Text = value,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off
        };
        label.AddThemeFontSizeOverride("font_size", size);
        if (color is { } tint) label.AddThemeColorOverride("font_color", tint);
        parent.AddChild(label);
        return label;
    }

    private static Button ActionButton(Node parent, string title, Action action, bool primary = false)
    {
        Button button = new() { Text = title, CustomMinimumSize = new(0, 32) };
        if (primary)
        {
            button.AddThemeStyleboxOverride("normal", Box(Accent, 10));
            button.AddThemeColorOverride("font_color", Panel);
        }
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private static StyleBoxFlat Box(Color color, int padding)
    {
        StyleBoxFlat style = new()
        {
            BgColor = color,
            BorderColor = Border,
            ContentMarginLeft = padding,
            ContentMarginRight = padding,
            ContentMarginTop = padding * 0.55f,
            ContentMarginBottom = padding * 0.55f
        };
        style.SetCornerRadiusAll(8);
        style.SetBorderWidthAll(1);
        return style;
    }

    private static void SetMargins(MarginContainer margin, int horizontal, int vertical)
    {
        margin.AddThemeConstantOverride("margin_left", horizontal);
        margin.AddThemeConstantOverride("margin_right", horizontal);
        margin.AddThemeConstantOverride("margin_top", vertical);
        margin.AddThemeConstantOverride("margin_bottom", vertical);
    }

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
