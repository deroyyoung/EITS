using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using Eits.Core;

namespace Eits.Desktop;

public enum TourEnd { Skipped, Closed, LaunchLab }

/// <summary>
/// First-run coach marks drawn over the main window: a dimmed layer with a cut-out around the
/// current target, an accent ring, and a card with Back / Next / Skip. Targets are resolved by
/// x:Name at show time, so the overlay follows whatever layout the window currently has.
/// UNTESTED ON WINDOWS: compiled on Linux only.
/// </summary>
public sealed class TourOverlay : Grid
{
    readonly Func<string,FrameworkElement?> find;
    readonly IReadOnlyList<TourStep> steps;
    readonly Path dim = new() { IsHitTestVisible = false };
    // The ring and card live on a Canvas. A Canvas never constrains a child to the space left after a margin, so
    // measuring the card (size) and choosing where it goes (position) are separate steps and the card cannot clip.
    readonly Canvas layer = new() { ClipToBounds = false };
    readonly Border ring = new() { BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8), IsHitTestVisible = false };
    readonly Border card = new() { Width = CardWidth, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
        Padding = new Thickness(16,14,16,12), IsHitTestVisible = true };
    const double CardWidth = 360, CardEdge = 12, CardGap = 14;
    readonly ScrollViewer bodyScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    readonly TextBlock stepLabel = new() { FontWeight = FontWeights.SemiBold };
    readonly TextBlock title = new() { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,6,0,6), TextWrapping = TextWrapping.Wrap };
    readonly TextBlock body = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
    readonly TextBlock keys = new() { Margin = new Thickness(0,10,0,0), TextWrapping = TextWrapping.Wrap, Text = "Esc skips  ·  Enter or → next  ·  ← back  ·  Help ▸ Show tour again" };
    readonly Button back = new() { Content = "Back" };
    readonly Button next = new();
    readonly Button skip = new();
    int index;

    public event Action<TourEnd>? Ended;
    public int Index => index;
    public int Count => steps.Count;
    /// <summary>Spotlight rectangle in overlay coordinates; Rect.Empty for centered steps.</summary>
    public Rect Spotlight { get; private set; } = Rect.Empty;
    public FrameworkElement? CurrentTarget { get; private set; }
    /// <summary>True when the step's own control is hidden (moved into a menu or collapsed panel) and a menu stand-in is shown.</summary>
    public bool UsingMenuFallback { get; private set; }
    /// <summary>Where the card was placed, in overlay coordinates. Used by the smoke test to prove it is fully on screen.</summary>
    public Rect CardBounds { get; private set; } = Rect.Empty;
    public bool NextVisibleInCard => next.IsVisible && card.IsVisible;
    public Rect NextButtonBounds => next.TransformToVisual(this).TransformBounds(new Rect(0, 0, next.ActualWidth, next.ActualHeight));

    public TourOverlay(FrameworkElement host, Func<string,FrameworkElement?> find, IReadOnlyList<TourStep> steps)
    {
        if (steps.Count == 0) throw new ArgumentException("The tour needs at least one step.", nameof(steps));
        this.find = find; this.steps = steps;
        Background = Brushes.Transparent; // swallow clicks so the lab cannot change underneath the tour
        Focusable = true;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        Panel.SetZIndex(this, 1000);
        AutomationProperties.SetName(this, "Guided tour");

        void Bind(FrameworkElement element, DependencyProperty property, string key) => element.SetResourceReference(property, key);
        bool highContrast = SystemParameters.HighContrast;
        dim.Fill = highContrast
            ? new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0))
            : new SolidColorBrush(Color.FromArgb(0xBD, 4, 7, 12));
        Bind(ring, Border.BorderBrushProperty, "Accent");
        ring.BorderThickness = new Thickness(highContrast ? 3 : 2);
        if (!highContrast && host.TryFindResource("Accent") is SolidColorBrush accentBrush)
            ring.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = accentBrush.Color, BlurRadius = 18, ShadowDepth = 0, Opacity = .45 };
        Bind(card, Border.BackgroundProperty, "Raised");
        Bind(card, Border.BorderBrushProperty, "Accent");
        card.BorderThickness = new Thickness(highContrast ? 2 : 1);
        Bind(stepLabel, TextBlock.ForegroundProperty, "Accent");
        Bind(title, TextBlock.ForegroundProperty, "Text");
        Bind(body, TextBlock.ForegroundProperty, "Text");
        Bind(keys, TextBlock.ForegroundProperty, "Muted");
        Bind(stepLabel, TextBlock.FontSizeProperty, "Font11");
        Bind(title, TextBlock.FontSizeProperty, "Font16");
        Bind(keys, TextBlock.FontSizeProperty, "Font11");
        next.Style = (Style)host.FindResource("Primary");
        back.Click += (_,_) => Back();
        next.Click += (_,_) => Next();
        skip.Click += (_,_) => End(index == steps.Count - 1 ? TourEnd.Closed : TourEnd.Skipped);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0) };
        foreach (var b in new[] { skip, back, next }) { b.Margin = new Thickness(8,0,0,0); buttons.Children.Add(b); }
        // The body scrolls if a small window cannot hold the whole card; the buttons stay pinned below it.
        bodyScroll.Content = body;
        var grid = new Grid();
        for (int i = 0; i < 5; i++) grid.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        int row = 0;
        foreach (var e in new UIElement[] { stepLabel, title, bodyScroll, buttons, keys }) { Grid.SetRow(e, row++); grid.Children.Add(e); }
        card.Child = grid;
        layer.Children.Add(ring); layer.Children.Add(card);
        Children.Add(dim); Children.Add(layer);

        PreviewKeyDown += OnKey;
        SizeChanged += (_,_) => Layout();
        Loaded += (_,_) => { Layout(); next.Focus(); };
        Show(0); // sets text now; layout waits until the overlay has a size
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: End(TourEnd.Skipped); break;
            case Key.Right: case Key.Enter when Keyboard.FocusedElement is not Button || Keyboard.FocusedElement == next: Next(); break;
            case Key.Left: Back(); break;
            default: return;
        }
        e.Handled = true;
    }

    public void Next()
    {
        if (index == steps.Count - 1) End(TourEnd.LaunchLab);
        else Show(index + 1);
    }

    public void Back() { if (index > 0) Show(index - 1); }

    public void End(TourEnd how)
    {
        if (Parent is Panel panel) panel.Children.Remove(this);
        Ended?.Invoke(how);
        Ended = null;
    }

    public void Show(int step)
    {
        index = Math.Clamp(step, 0, steps.Count - 1);
        var s = steps[index];
        bool first = index == 0, last = index == steps.Count - 1;
        stepLabel.Text = $"STEP {index + 1} OF {steps.Count}";
        title.Text = s.Title;
        ResolveTarget(s);
        back.Visibility = first ? Visibility.Collapsed : Visibility.Visible;
        next.Content = last ? $"Start {FirstRunTour.LaunchLabName}" : first ? "Start tour" : "Next";
        skip.Content = last ? "Close" : "Skip tour";
        Layout();
        next.Focus();
    }

    static bool Usable(FrameworkElement? e) => e is { IsVisible: true, ActualWidth: > 0, ActualHeight: > 0 };

    /// <summary>
    /// Picks the control to point at: the step's own target, or if that is hidden (moved into a menu or a collapsed
    /// panel) the first visible stand-in, and sets the matching text.
    /// </summary>
    void ResolveTarget(TourStep s)
    {
        CurrentTarget = null; UsingMenuFallback = false;
        string text = s.Body;
        if (s.Target is not null)
        {
            var own = find(s.Target);
            if (Usable(own)) CurrentTarget = own;
            else if (s.MenuTargets is { } names)
            {
                foreach (var name in names)
                {
                    var stand = find(name);
                    if (!Usable(stand)) continue;
                    CurrentTarget = stand; UsingMenuFallback = true;
                    if (s.MenuBody is not null) text = s.MenuBody;
                    break;
                }
            }
            CurrentTarget ??= own; // not usable yet (before first layout) or missing: Layout shows a centered card
        }
        body.Text = text;
        AutomationProperties.SetName(card, s.Title);
        AutomationProperties.SetHelpText(card, text);
    }

    void Layout()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        ResolveTarget(steps[index]);
        Spotlight = Rect.Empty;
        if (Usable(CurrentTarget) && CurrentTarget is { } target)
        {
            var r = target.TransformToVisual(this).TransformBounds(new Rect(0, 0, target.ActualWidth, target.ActualHeight));
            r.Inflate(4, 4);
            r.Intersect(bounds);
            if (!r.IsEmpty && r.Width > 0 && r.Height > 0) Spotlight = r;
        }
        Geometry full = new RectangleGeometry(bounds);
        dim.Data = Spotlight.IsEmpty ? full : new CombinedGeometry(GeometryCombineMode.Exclude, full, new RectangleGeometry(Spotlight, 8, 8));
        ring.Visibility = Spotlight.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        if (!Spotlight.IsEmpty) { Canvas.SetLeft(ring, Spotlight.X); Canvas.SetTop(ring, Spotlight.Y); ring.Width = Spotlight.Width; ring.Height = Spotlight.Height; }

        // Keep the usual card unless it overlaps the target. On a short/narrow display, try a smaller
        // side lane first, then a shorter lane above/below; the text body scrolls independently of Next.
        Size MeasureCard(double width, double maxHeight)
        {
            card.Width = width;
            card.MaxHeight = maxHeight;
            card.Measure(new Size(width, maxHeight));
            return new Size(width, card.DesiredSize.Height);
        }

        var normalWidth = Math.Min(CardWidth, Math.Max(1, bounds.Width - 2 * CardEdge));
        var normalHeight = Math.Max(1, bounds.Height - 2 * CardEdge);
        var size = MeasureCard(normalWidth, normalHeight);
        var at = Place(Spotlight, size, bounds);
        if (!Spotlight.IsEmpty && new Rect(at, size).IntersectsWith(Spotlight))
        {
            double widestSide = Math.Max(Spotlight.Left - CardEdge - CardGap, bounds.Right - CardEdge - Spotlight.Right - CardGap);
            double tallestEnd = Math.Max(Spotlight.Top - CardEdge - CardGap, bounds.Bottom - CardEdge - Spotlight.Bottom - CardGap);
            var compact = new[]
            {
                new Size(Math.Min(normalWidth, Math.Max(0, widestSide)), normalHeight),
                new Size(normalWidth, Math.Min(normalHeight, Math.Max(0, tallestEnd)))
            };
            foreach (var lane in compact)
            {
                if (lane.Width < 268 || lane.Height < 160 || (lane.Width == normalWidth && lane.Height == normalHeight)) continue;
                var candidateSize = MeasureCard(lane.Width, lane.Height);
                var candidate = Place(Spotlight, candidateSize, bounds);
                if (new Rect(candidate, candidateSize).IntersectsWith(Spotlight)) continue;
                size = candidateSize;
                at = candidate;
                break;
            }
            if (new Rect(at, size).IntersectsWith(Spotlight))
                size = MeasureCard(normalWidth, normalHeight);
        }
        card.Arrange(new Rect(new Point(), size));
        Canvas.SetLeft(card, at.X); Canvas.SetTop(card, at.Y);
        CardBounds = new Rect(at, size);
    }

    /// <summary>Right, left, below, above the target; otherwise inside it (large targets) or centered (no target).</summary>
    internal static Point Place(Rect target, Size card, Rect bounds)
    {
        const double gap = CardGap, edge = CardEdge;
        Point Clamp(Point p) => new(Math.Clamp(p.X, edge, Math.Max(edge, bounds.Width - card.Width - edge)),
                                    Math.Clamp(p.Y, edge, Math.Max(edge, bounds.Height - card.Height - edge)));
        if (target.IsEmpty) return Clamp(new((bounds.Width - card.Width) / 2, (bounds.Height - card.Height) / 2));
        var candidates = new[]
        {
            new Point(target.Right + gap, target.Top),
            new Point(target.Left - gap - card.Width, target.Top),
            new Point(target.Left, target.Bottom + gap),
            new Point(target.Left, target.Top - gap - card.Height),
        };
        foreach (var c in candidates)
        {
            var fit = Clamp(c);
            var placed = new Rect(fit, card);
            if (!placed.IntersectsWith(target)) return fit;
        }
        return Clamp(new(target.Left + (target.Width - card.Width) / 2, target.Top + (target.Height - card.Height) / 2));
    }
}
