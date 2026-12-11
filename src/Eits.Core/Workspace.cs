namespace Eits.Core;

/// <summary>Commands the topology canvas accepts from single-key shortcuts.</summary>
public enum CanvasCommand { None, Select, ConnectCable, AddressPlan, DeleteSelection, Cancel }

/// <summary>
/// Maps canvas keys to commands. Shortcuts work only while the canvas has keyboard focus and no
/// modifier is held, so typing V, C, A or Delete in the Inspector, console or any other field never triggers them.
/// </summary>
public static class CanvasShortcuts
{
    /// <param name="key">The key name as WPF reports it (for example "V", "Delete", "Escape").</param>
    public static CanvasCommand Resolve(string key,bool canvasFocused,bool modifierHeld)
    {
        if(!canvasFocused||modifierHeld)return CanvasCommand.None;
        return key switch
        {
            "V"=>CanvasCommand.Select,
            "C"=>CanvasCommand.ConnectCable,
            "A"=>CanvasCommand.AddressPlan,
            "Delete"=>CanvasCommand.DeleteSelection,
            "Escape"=>CanvasCommand.Cancel,
            _=>CanvasCommand.None
        };
    }

    /// <summary>Text for Help → Keyboard shortcuts.</summary>
    public const string Summary =
        "Anywhere in the main window\n" +
        "  Ctrl+N  New lab        Ctrl+O  Open        Ctrl+S  Save\n" +
        "  Ctrl+G  Grade          Ctrl+B  Show or hide the DEVICES rail\n" +
        "  Ctrl+=  Zoom in        Ctrl+-  Zoom out    Ctrl+0  Reset zoom\n" +
        "  F1      Documentation\n" +
        "  Alt+A, then L or D     Appearance: Light or Dark\n\n" +
        "Only while the canvas has focus (teal ring around it)\n" +
        "  V       Select         C       Connect cable\n" +
        "  A       Address Plan   Del     Delete the selected device or cable\n" +
        "  Esc     Cancel cable mode or close the Address Plan\n\n" +
        "Click an empty part of the canvas to give it focus. Typing in a field never triggers V, C, A or Del.";
}

/// <summary>A grading result shaped for both the Practice lab pane and the centered result card.</summary>
public sealed record GradeReport(IReadOnlyList<GradeItem> Items)
{
    public int Passed => Items.Count(x => x.Pass);
    public int Total => Items.Count;
    public bool HasGrade => Total > 0;
    public bool AllPassed => HasGrade && Passed == Total;
    public string Headline => !HasGrade ? "Nothing to grade" : AllPassed ? "Passed" : "Not passed yet";
    public string Score => HasGrade ? $"{Passed}/{Total}" : "—";

    /// <summary>Exactly the text the Practice lab pane has always shown.</summary>
    public string PaneText => !HasGrade ? "Free build has no grade. Open a practice lab."
        : $"{Passed} / {Total} objectives met\n" + string.Join("\n", Items.Select(x => $"{(x.Pass ? "PASS" : "TODO")}  {x.Label}"));

    public static GradeReport Of(LabState lab) => new(Exercises.Grade(lab));
}

/// <summary>
/// What minimizing a device workspace does. Workspaces open as modal windows, so a minimized one used to leave the
/// topology disabled (and with no taskbar button to restore it) until it was closed. Minimizing now puts the
/// workspace away and returns to the topology. A powered-on PC keeps its desktop session, so double-clicking it
/// brings the desktop back where the learner left it; other workspaces keep their settings in the lab.
/// </summary>
public static class WorkspaceMinimize
{
    public static string Status(Device device) => device is {Kind:DeviceKind.Computer,Online:true}
        ? $"{device.Name} minimized. Double-click {device.Name} on the canvas to bring its desktop back where you left it."
        : $"{device.Name} minimized. Double-click {device.Name} on the canvas to reopen its workspace; its settings are kept.";
}
