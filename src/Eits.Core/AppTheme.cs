namespace Eits.Core;

/// <summary>
/// Workspace appearance names and the brush keys both theme dictionaries must define.
/// Dark stays the default. The choice is stored in app settings, not in the lab file.
/// High-contrast roles name system colors; the desktop maps them when Windows high contrast is on.
/// </summary>
public static class AppTheme
{
    public const string Dark = "Dark";
    public const string Light = "Light";

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return Dark;
        return value.Trim().Equals(Light, StringComparison.OrdinalIgnoreCase) ? Light : Dark;
    }

    /// <summary>Plain brush keys shared by Themes/Dark.xaml and Themes/Light.xaml.</summary>
    public static readonly string[] BrushKeys =
    [
        "Bg", "Panel", "Raised", "Stroke", "Text", "Muted", "Accent", "WorkspaceBlue",
        "ControlHover", "ControlSelected", "SelectedText",
        "PrimaryFill", "PrimaryStroke", "PrimaryText",
        "CanvasFill", "CanvasDot", "CanvasScrim", "LogoFill",
        "Danger", "LinkUp", "LinkDown", "PacketFail",
        "DeviceRouter", "DeviceSwitch", "DeviceFirewall", "DeviceServer", "DeviceComputer", "DevicePrinter",
        "TicketComboSurface", "TicketComboText", "TicketComboSelected", "TicketComboDisabled",
        "TraceComboSurface", "TraceComboText", "TraceComboSelected", "TraceComboAccent", "TraceComboPrompt",
        "CommandSurface", "CommandText"
    ];

    /// <summary>Which system color each brush follows while Windows high contrast is on.</summary>
    public static readonly IReadOnlyDictionary<string, string> HighContrastRoles =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Bg"] = "Window",
            ["Panel"] = "Window",
            ["Raised"] = "Window",
            ["Stroke"] = "Highlight",
            ["Text"] = "WindowText",
            ["Muted"] = "WindowText",
            ["Accent"] = "Highlight",
            ["WorkspaceBlue"] = "Window",
            ["ControlHover"] = "Highlight",
            ["ControlSelected"] = "Highlight",
            ["SelectedText"] = "HighlightText",
            ["PrimaryFill"] = "Control",
            ["PrimaryStroke"] = "Highlight",
            ["PrimaryText"] = "ControlText",
            ["CanvasFill"] = "Window",
            ["CanvasDot"] = "Highlight",
            ["CanvasScrim"] = "Window",
            ["LogoFill"] = "Window",
            ["Danger"] = "Highlight",
            ["LinkUp"] = "WindowText",
            ["LinkDown"] = "Highlight",
            ["PacketFail"] = "Highlight",
            ["DeviceRouter"] = "WindowText",
            ["DeviceSwitch"] = "WindowText",
            ["DeviceFirewall"] = "WindowText",
            ["DeviceServer"] = "WindowText",
            ["DeviceComputer"] = "WindowText",
            ["DevicePrinter"] = "WindowText",
            ["TicketComboSurface"] = "Window",
            ["TicketComboText"] = "WindowText",
            ["TicketComboSelected"] = "Highlight",
            ["TicketComboDisabled"] = "WindowText",
            ["TraceComboSurface"] = "Window",
            ["TraceComboText"] = "WindowText",
            ["TraceComboSelected"] = "Highlight",
            ["TraceComboAccent"] = "Highlight",
            ["TraceComboPrompt"] = "WindowText",
            ["CommandSurface"] = "Window",
            ["CommandText"] = "WindowText"
        };
}
