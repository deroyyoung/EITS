using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Eits.Core;
using Microsoft.Win32;
namespace Eits.Desktop;

/// <summary>Lab Builder (approved mockup A09). Pages edit a draft. The live panel calls <see cref="LabBuilder.Preview"/>,
/// which grades a copy so a VRRP election cannot change the open lab. The lab changes only on Apply. Cancel and Esc discard the draft.</summary>
public partial class LabBuilderWindow : Window
{
    readonly LabState lab;
    readonly string? sourcePath;
    readonly List<LabGoal> goals;
    LabBuilderStep step = LabBuilderStep.Brief;
    const double NarrowWidth = 640;
    record Choice(Guid Id, string Name) { public override string ToString() => Name; }

    public LabBuilderWindow(LabState lab, string? sourcePath)
    {
        this.lab = lab; this.sourcePath = sourcePath;
        goals = lab.CustomExercise?.Goals.ToList() ?? [];
        InitializeComponent();
        LabTitle.Text = lab.CustomExercise?.Title ?? lab.Name;
        Ticket.Text = lab.CustomExercise?.Ticket ?? "";
        Hints.Text = string.Join(Environment.NewLine, lab.CustomExercise?.Hints ?? []);
        var choices = lab.Devices.Where(d => d.Kind != DeviceKind.Switch).Select(d => new Choice(d.Id, d.Name)).ToArray();
        Source.ItemsSource = Target.ItemsSource = choices;
        Source.SelectedIndex = 0; Target.SelectedIndex = choices.Length > 1 ? 1 : -1; Type.SelectedIndex = 0;
        RefreshGoals();
        ShowPage();
        ApplyWidth(Width);
        Loaded += (_, _) => FocusPage();
        Activated += (_, _) => RefreshGrade();
    }

    internal LabBuilderStep Step => step;
    internal bool IsNarrowLayout => StepScroller.Visibility == Visibility.Collapsed;

    void RefreshGoals() => Goals.ItemsSource = goals.Select(g => LabBuilder.Describe(lab, g)).ToArray();
    List<string> HintLines() => Hints.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    CustomLab Definition() => new(LabTitle.Text.Trim(), Ticket.Text.Trim(), [..goals], HintLines());

    void RefreshGrade()
    {
        if (goals.Count == 0)
        {
            GoalResults.Text = "No goals yet. Each goal's pass or fail appears here as you add it.";
            return;
        }
        GoalResults.Text = string.Join(Environment.NewLine,
            LabBuilder.Preview(lab, new(LabTitle.Text.Trim(), Ticket.Text.Trim(), [..goals], [])).Select(g => $"{(g.Pass ? "PASS" : "TODO")}  {g.Label}"));
    }

    void SetMessage(string? text)
    {
        BuilderMessage.Text = text ?? "";
        BuilderMessage.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    void Try(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { SetMessage(e.Message); }
    }

    void ShowPage(bool clearMessage = true)
    {
        BriefPage.Visibility = step == LabBuilderStep.Brief ? Visibility.Visible : Visibility.Collapsed;
        GoalsPage.Visibility = step == LabBuilderStep.Goals ? Visibility.Visible : Visibility.Collapsed;
        HintsPage.Visibility = step == LabBuilderStep.Hints ? Visibility.Visible : Visibility.Collapsed;
        ReviewPage.Visibility = step == LabBuilderStep.Review ? Visibility.Visible : Visibility.Collapsed;
        var index = Array.IndexOf(LabBuilder.Steps, step);
        PageHeading.Text = LabBuilder.StepTitle(step);
        StepCounter.Text = $"Step {index + 1} of {LabBuilder.Steps.Length} · {LabBuilder.StepTitle(step)}";
        var review = step == LabBuilderStep.Review;
        SaveDraft.Visibility = ExportGuided.Visibility = ExportPlain.Visibility = review ? Visibility.Visible : Visibility.Collapsed;
        PreviousButton.IsEnabled = index > 0;
        NextButton.IsEnabled = !review;
        if (review)
            ReviewSummary.Text = $"{LabTitle.Text.Trim()}{Environment.NewLine}{goals.Count} {(goals.Count == 1 ? "goal" : "goals")}, {HintLines().Count} {(HintLines().Count == 1 ? "hint" : "hints")}.";
        StepList.Children.Clear();
        for (var i = 0; i < LabBuilder.Steps.Length; i++)
        {
            var page = LabBuilder.Steps[i];
            var current = page == step;
            var link = new Button
            {
                Content = (i < index ? "✓ " : "") + LabBuilder.StepTitle(page),
                Style = (Style)FindResource("StepLink"),
                IsEnabled = i <= index,
                FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal,
                BorderBrush = (Brush)FindResource("Accent"),
                BorderThickness = new Thickness(current ? 3 : 0, 0, 0, 0),
                Tag = page,
            };
            if (current) link.Foreground = (Brush)FindResource("Text");
            AutomationProperties.SetName(link, LabBuilder.StepTitle(page) + (current ? " (current page)" : i < index ? " (completed)" : ""));
            link.Click += (_, _) =>
            {
                if (link.Tag is LabBuilderStep target && target != step && Array.IndexOf(LabBuilder.Steps, target) <= Array.IndexOf(LabBuilder.Steps, step))
                { step = target; ShowPage(); FocusPage(); }
            };
            StepList.Children.Add(link);
        }
        RefreshGrade();
        if (clearMessage) SetMessage(null);
    }

    void FocusPage()
    {
        Control target = step switch
        {
            LabBuilderStep.Brief => LabTitle,
            LabBuilderStep.Goals => Type,
            LabBuilderStep.Hints => Hints,
            _ => SaveDraft,
        };
        target.Focus();
    }

    void NextClick(object sender, RoutedEventArgs e)
    {
        var problem = LabBuilder.StepProblem(step, lab, LabTitle.Text, Ticket.Text, goals, HintLines());
        if (problem is not null) { SetMessage(problem); return; }
        var index = Array.IndexOf(LabBuilder.Steps, step);
        if (index < 0 || index >= LabBuilder.Steps.Length - 1) return;
        step = LabBuilder.Steps[index + 1];
        ShowPage();
        FocusPage();
    }

    void PreviousClick(object sender, RoutedEventArgs e)
    {
        var index = Array.IndexOf(LabBuilder.Steps, step);
        if (index <= 0) return;
        step = LabBuilder.Steps[index - 1];
        ShowPage();
        FocusPage();
    }

    void CancelClick(object sender, RoutedEventArgs e) => Close();

    void BuilderKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { CancelClick(sender, e); e.Handled = true; return; }
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is ButtonBase) return;
        if (e.OriginalSource is TextBox { AcceptsReturn: true }) return;
        if (step == LabBuilderStep.Review) return;
        NextClick(sender, e);
        e.Handled = true;
    }

    void BuilderSizeChanged(object sender, SizeChangedEventArgs e) => ApplyWidth(e.NewSize.Width);

    /// <summary>In a narrow window the step list folds into a step counter and the live grade moves under the page.</summary>
    void ApplyWidth(double width)
    {
        var narrow = width < NarrowWidth;
        StepColumn.Width = narrow ? new GridLength(0) : new GridLength(168);
        StepScroller.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        StepCounter.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        GradeColumn.Width = narrow ? new GridLength(0) : new GridLength(240);
        Grid.SetColumn(GradePanel, narrow ? 0 : 1);
        Grid.SetRow(GradePanel, narrow ? 1 : 0);
        GradePanel.Margin = narrow ? new Thickness(0, 12, 0, 0) : new Thickness(14, 0, 0, 0);
    }

    void AddGoalClick(object sender, RoutedEventArgs e) => Try(() =>
    {
        if (Source.SelectedItem is not Choice a || Target.SelectedItem is not Choice b || Type.SelectedIndex < 0)
            throw new InvalidOperationException("Choose a goal type and two devices.");
        var goal = new LabGoal((GoalKind)Type.SelectedIndex, a.Id, b.Id);
        LabBuilder.Check(lab, new("Goal", "Validate this option.", [goal], []));
        if (goals.Count == LabBuilder.MaxGoals || goals.Contains(goal)) throw new InvalidOperationException("Choose a new goal. A lab can have up to 12.");
        goals.Add(goal); RefreshGoals(); RefreshGrade(); SetMessage(null);
    });

    void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (Goals.SelectedIndex < 0) return;
        goals.RemoveAt(Goals.SelectedIndex); RefreshGoals(); RefreshGrade(); SetMessage(null);
    }

    void ApplyClick(object sender, RoutedEventArgs e) => Try(() =>
    {
        LabBuilder.Apply(lab, Definition());
        SetMessage("Applied. Use Save in the main window to keep the authoring lab.");
    });

    void ExportGuidedClick(object sender, RoutedEventArgs e) => Export(true);
    void ExportNoHintsClick(object sender, RoutedEventArgs e) => Export(false);
    void Export(bool guided) => Try(() =>
    {
        var starter = LabBuilder.LearnerCopy(lab, Definition(), guided);
        var save = new SaveFileDialog
        {
            Filter = "EITS lab (*.eits.json)|*.eits.json", DefaultExt = ".eits.json",
            AddExtension = true, FileName = "Learner starter.eits.json", OverwritePrompt = true,
        };
        if (save.ShowDialog(this) != true) return;
        if (sourcePath is not null && Path.GetFullPath(sourcePath).Equals(Path.GetFullPath(save.FileName), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Save the learner starter as a separate file from the authoring lab.");
        Persistence.Write(save.FileName, starter);
        SetMessage(guided ? "Starter exported. It includes the optional Guided mode." : "Starter exported. Hint text is not in the file.");
    });

    void EnsureShown()
    {
        if (!IsVisible) Show();
        UpdateLayout();
    }

    void Press(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target) ?? PresentationSource.FromVisual(this)
            ?? throw new InvalidOperationException("Lab Builder has no window source for keyboard smoke.");
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    }

    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static void Fail(string message) => throw new InvalidOperationException("Lab Builder: " + message);

    /// <summary>Esc closes the window and does not apply. The caller checks the lab.</summary>
    internal void SmokeDiscard()
    {
        EnsureShown();
        LabTitle.Text = "Discarded draft";
        Press(this, Key.Escape);
        if (IsVisible) Fail("Esc did not close Lab Builder.");
        if (lab.CustomExercise is not null) Fail("Esc applied a draft.");
    }

    internal void Smoke()
    {
        EnsureShown();
        FocusPage();
        if (Step != LabBuilderStep.Brief || PreviousButton.IsEnabled || !NextButton.IsEnabled || PageHeading.Text != "Brief")
            Fail("did not open on Brief with only Next and Cancel.");
        if (!LabTitle.IsKeyboardFocused) Fail("did not focus the learner title.");
        LabTitle.Text = "Custom connectivity";
        Press(LabTitle, Key.Enter);
        if (Step != LabBuilderStep.Brief || BuilderMessage.Visibility != Visibility.Visible)
            Fail("Enter without a ticket left Brief or hid the message.");
        Ticket.Text = "Restore reachability inside the lab.";
        Press(Ticket, Key.Enter);
        if (Step != LabBuilderStep.Brief) Fail("Enter in the ticket skipped Brief.");
        Click(NextButton);
        if (Step != LabBuilderStep.Goals || !Type.IsKeyboardFocused) Fail("Next did not open Goals on the goal type.");
        if (lab.CustomExercise is not null) Fail("opening Goals applied a draft.");
        Click(AddGoal);
        if (lab.CustomExercise is not null) Fail("adding a goal applied a draft.");
        if (!GoalResults.Text.StartsWith("PASS", StringComparison.Ordinal)) Fail("adding a goal did not show a live pass.");
        Goals.SelectedIndex = 0;
        Click(RemoveGoal);
        if (GoalResults.Text.StartsWith("PASS", StringComparison.Ordinal)) Fail("removing the goal left a stale pass.");
        Click(AddGoal);
        if (!GoalResults.Text.StartsWith("PASS", StringComparison.Ordinal)) Fail("the live grade did not return after the goal was added again.");
        Click(PreviousButton);
        if (Step != LabBuilderStep.Brief || LabTitle.Text != "Custom connectivity") Fail("Previous did not keep the brief.");
        Click(NextButton);
        Click(NextButton);
        if (Step != LabBuilderStep.Hints || !Hints.IsKeyboardFocused) Fail("Next did not open Hints on the hint box.");
        Press(Hints, Key.Enter);
        if (Step != LabBuilderStep.Hints) Fail("Enter in the hints skipped the step.");
        Click(NextButton);
        if (Step != LabBuilderStep.Review || !SaveDraft.IsKeyboardFocused || SaveDraft.Visibility != Visibility.Visible)
            Fail("Review did not focus Apply.");
        var names = StepList.Children.OfType<Button>().Select(AutomationProperties.GetName).ToArray();
        if (names.Length != 4 || names[0]?.Contains("completed", StringComparison.Ordinal) != true
            || names[1]?.Contains("completed", StringComparison.Ordinal) != true
            || names[3]?.Contains("current page", StringComparison.Ordinal) != true)
            Fail("the step list did not mark earlier steps completed and Review current.");
        Click(StepList.Children.OfType<Button>().ElementAt(1));
        if (Step != LabBuilderStep.Goals) Fail("the step list did not go back to Goals.");
        Click(NextButton);
        Click(NextButton);
        if (Step != LabBuilderStep.Review) Fail("Next did not return to Review.");
        var wide = Width;
        Width = MinWidth + 20;
        UpdateLayout();
        if (!IsNarrowLayout || StepCounter.Visibility != Visibility.Visible || !StepCounter.Text.Contains("Review", StringComparison.Ordinal))
            Fail("a narrow window did not fold the step list into a step counter.");
        if (!GoalResults.Text.StartsWith("PASS", StringComparison.Ordinal)) Fail("the live grade disappeared in a narrow window.");
        var root = (FrameworkElement)Content;
        foreach (var button in new[] { PreviousButton, NextButton, SaveDraft, ExportGuided, ExportPlain, CancelButton })
        {
            var corner = button.TranslatePoint(new Point(button.ActualWidth, button.ActualHeight), root);
            if (button.Visibility != Visibility.Visible || button.ActualWidth <= 0 || corner.X > root.ActualWidth + 0.5 || corner.Y > root.ActualHeight + 0.5)
                Fail($"{AutomationProperties.GetName(button)} is clipped in a narrow window.");
        }
        Width = wide;
        UpdateLayout();
        if (IsNarrowLayout) Fail("the step list did not come back in a wide window.");
        Click(SaveDraft);
        if (lab.CustomExercise?.Goals.Count != 1) Fail("Apply did not write its goal.");
    }
}
