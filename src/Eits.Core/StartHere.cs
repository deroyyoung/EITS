namespace Eits.Core;

/// <summary>
/// The always-available way into the beginner lab. First launch and the tour's last step open it too.
/// Start Here is what remains after the tour is skipped or dismissed, and on every later launch.
/// </summary>
public static class StartHere
{
    public const string Label = "Start Here";
    /// <summary>Shown on the collapsed Devices rail. A play triangle read as media, so this stays a word in the app font.</summary>
    public const string CollapsedLabel = "Start";
    /// <summary>Same lab the tour opens. Change <see cref="FirstRunTour.LaunchLabId"/> if the beginner lab changes.</summary>
    public const string LabId = FirstRunTour.LaunchLabId;

    public const string FirstRunStatus =
        "Start with the First Steps brief, or open a blank lab from File → New lab. Start Here stays in Help and on the DEVICES rail.";
    public const string ReturningStatus =
        "Open Start Here, in Help or on the DEVICES rail, for the First Steps lab. File → New lab starts a blank lab.";
    public const string AfterTourClosed =
        "Tour closed. Start Here, in Help and on the DEVICES rail, opens the First Steps lab. Replay the tour from Help → Show tour again.";

    public static LabState Open() => Exercises.Create(LabId);

    /// <summary>
    /// Replacing the open lab is allowed only when nothing is unsaved, or the user explicitly confirmed discard.
    /// A silent replace of unsaved work is never allowed.
    /// </summary>
    public static bool AllowReplace(bool hasUnsavedChanges, bool userConfirmedDiscard) =>
        !hasUnsavedChanges || userConfirmedDiscard;
}
