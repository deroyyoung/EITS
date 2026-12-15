using System.Text;
using System.Text.Json;

namespace Eits.Core;

/// <summary>
/// One coach mark. Target names a WPF element (x:Name); null shows a centered card with no spotlight.
/// If Target is missing or hidden because the control moved into a menu or a collapsed panel, the first visible name in
/// MenuTargets is spotlighted instead and MenuBody is shown, so the text never points at a button that is not on screen.
/// </summary>
public sealed record TourStep(string Id, string? Target, string Title, string Body, string[]? MenuTargets = null, string? MenuBody = null);

/// <summary>The first-run guided tour script. UI-free so it can be tested and reworded without touching WPF.</summary>
public static class FirstRunTour
{
    /// <summary>Bump when the steps change enough that returning users should see the tour again.</summary>
    public const int Version = 1;
    /// <summary>The lab the last step opens, with its tutorial beside it. Change here if the beginner lab changes.</summary>
    public const string LaunchLabId = FirstStepsLab.Id;
    public const string LaunchLabName = "First Steps";
    public const string LaunchLabTitle = "First steps: add a PC and ping it";

    public static IReadOnlyList<TourStep> Steps { get; } =
    [
        new("welcome", null, "Welcome to Enterprise IT Simulator",
            "This offline practice lab never touches your real computer or network. Appearance, on the menu bar, switches this workspace between Light and Dark."),
        new("labs", "LabsMenu", "Practice labs",
            "The Labs menu opens a ready-made network with a problem to fix. First Steps is first, Sales is listed there too, and File has New, Open and Save."),
        new("palette", "Palette", "DEVICES",
            "On the DEVICES rail, click a device to add it to the canvas, or drag it where you want it. Routers, switches, firewalls, Windows Server and Windows PCs are all simulated.",
            ["DevicesPanelRail", "DevicesPanelHeader"], "Open the DEVICES rail at the left edge, then click a device to add it to the canvas, or drag it where you want it."),
        new("cable", "CableModeButton", "Connect cable",
            "Click Connect cable on the canvas toolbar, or press C while the canvas has focus, then click two devices. Click a cable to set its ports or disconnect it.",
            ["EditMenu"], "Connect cable is also under Edit. Click it, then click two devices to join them."),
        new("canvas", "Viewport", "The canvas",
            "Your network drawing: click a device to see its settings in the Inspector. Double-click it to open its console or Windows desktop."),
        new("inspector", "InspectorTabs", "Inspector",
            "Settings for whatever you selected, such as addresses, gateways and ports. Change a value, then click the Apply button below it.",
            ["InspectorPanel"], "The Inspector is on the right. If Address Plan is open it hides the Inspector; close the drawer to see device settings."),
        new("brief", "LabTab", "Practice lab",
            "The lab's brief, objectives and hints. Read it first: it says what is broken and what done looks like."),
        new("console", "ConsoleTab", "Console",
            "Run commands such as ipconfig, ping and nslookup on the selected device. Type help to list every command."),
        new("trace", "PacketsTab", "Packet trace",
            "Send a ping here and replay it hop by hop to see exactly where a packet stops."),
        new("grade", "GradeButton", "Grade your work",
            "Click Grade at the top right to open a result card that says Passed or Not passed yet. The Practice lab tab lists each objective as PASS or TODO, and grading never changes your lab."),
        new("help", "HelpMenu", "Help",
            "Start Here opens the First Steps lab any time. User Guide, Documentation, Tutorials and Show tour again are here too."),
        new("finish", null, "Ready for your first lab?",
            "First Steps is a five-minute lab: add a PC, cable it, give it an address and ping it. Its tutorial opens beside it.")
    ];
}

/// <summary>Per-user app preferences, separate from lab files. Unknown or damaged content falls back to defaults.</summary>
public sealed class AppSettings
{
    public int TourVersionCompleted { get; set; }

    /// <summary>Workspace appearance for this PC. Dark when missing or unrecognized. Not stored in the lab file.</summary>
    public string Theme { get; set; } = AppTheme.Dark;

    /// <summary>App-wide text size for this PC (Standard, Large or Extra Large). Standard when missing or unrecognized.</summary>
    public string TextSize { get; set; } = AppTextSize.Standard;

    public bool ShouldShowTour => TourVersionCompleted < FirstRunTour.Version;

    const int MaxBytes = 16 * 1024;
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Default location: %LOCALAPPDATA%\EITS\settings.json (outside the install folder, so upgrades keep it).</summary>
    public static string DefaultPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EITS", "settings.json");

    /// <summary>A fresh temp settings file for --smoke, so the run never reads or writes the real user profile.</summary>
    public static string IsolatedSmokePath() =>
        Path.Combine(Path.GetTempPath(), $"eits-smoke-{Guid.NewGuid():N}", "settings.json");

    public static AppSettings Load(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxBytes) return new();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path, Encoding.UTF8));
            if (settings is null || settings.TourVersionCompleted < 0) return new();
            settings.Theme = AppTheme.Normalize(settings.Theme);
            settings.TextSize = AppTextSize.Normalize(settings.TextSize);
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or System.Security.SecurityException)
        {
            return new();
        }
    }

    /// <summary>Writes via a temporary file so a crash never leaves a half-written settings file.</summary>
    public void Save(string path)
    {
        Theme = AppTheme.Normalize(Theme);
        TextSize = AppTextSize.Normalize(TextSize);
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, $".settings-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Options), new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
