using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Eits.Core;
using WpfList = System.Windows.Documents.List;

namespace Eits.Desktop;

/// <summary>
/// Help → User Guide. Renders the bundled <c>docs/user-guide</c> Markdown (see <see cref="UserGuide"/>) offline.
/// In-guide links navigate here, links that leave the guide explain where they lead, and an https link opens
/// in the browser only when the learner clicks it.
/// </summary>
public partial class UserGuideWindow : Window
{
    readonly Stack<(string File, string Anchor)> history = new();
    readonly Dictionary<string, Block> anchors = new(StringComparer.OrdinalIgnoreCase);
    bool selecting;

    internal string CurrentFile { get; private set; } = "";
    internal string CurrentAnchor { get; private set; } = "";

    public UserGuideWindow()
    {
        InitializeComponent();
        ContentsList.ItemsSource = UserGuide.Chapters;
        CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack, (_, _) => GoBack(), (_, e) => e.CanExecute = history.Count > 0));
        InputBindings.Add(new KeyBinding(NavigationCommands.BrowseBack, Key.Left, ModifierKeys.Alt));
        Show(UserGuide.IndexFile, "", remember: false);
        Loaded += (_, _) => ContentsList.Focus();
    }

    void ContentsChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (selecting || ContentsList.SelectedItem is not GuideChapter chapter || chapter.File == CurrentFile) return;
        Show(chapter.File, "", remember: true);
    }

    void BackClick(object sender, RoutedEventArgs e) => GoBack();

    void GoBack()
    {
        if (history.Count == 0) return;
        var (file, anchor) = history.Pop();
        Show(file, anchor, remember: false);
    }

    void Show(string file, string anchor, bool remember)
    {
        if (UserGuide.Find(file) is not { } chapter) { Say($"That page ({file}) is not in this guide."); return; }
        if (remember && CurrentFile.Length > 0) history.Push((CurrentFile, CurrentAnchor));
        if (!chapter.File.Equals(CurrentFile, StringComparison.OrdinalIgnoreCase))
        {
            Viewer.Document = Render(chapter);
            CurrentFile = chapter.File;
            selecting = true;
            try { ContentsList.SelectedItem = chapter; ContentsList.ScrollIntoView(chapter); }
            finally { selecting = false; }
        }
        CurrentAnchor = chapter.HasAnchor(anchor) ? anchor : "";
        BackButton.IsEnabled = history.Count > 0;
        Say(anchor.Length > 0 && CurrentAnchor.Length == 0 ? $"{chapter.Title} has no section “{anchor}”; showing the top of the page." : "");
        // Scroll once the page has been laid out.
        Dispatcher.BeginInvoke(() =>
        {
            if (CurrentAnchor.Length > 0 && anchors.TryGetValue(CurrentAnchor, out var block)) block.BringIntoView();
            else (Viewer.Document?.Blocks.FirstBlock)?.BringIntoView();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void Follow(string fromFile, string target)
    {
        var link = UserGuide.Resolve(fromFile, target);
        switch (link.Kind)
        {
            case GuideLinkKind.Chapter:
                Show(link.File, link.Anchor, remember: true);
                Viewer.Focus();
                break;
            case GuideLinkKind.External:
                OpenExternal(link.Address);
                break;
            case GuideLinkKind.OutsideGuide:
                Say(UserGuide.OutsideMessage(link));
                break;
            default:
                Say($"That link ({target}) can't be opened from the guide.");
                break;
        }
    }

    void OpenExternal(string address)
    {
        if (!UserGuide.IsGuideExternalLink(address)) { Say("That address is not one of the guide's links, so it was not opened."); return; }
        try
        {
            using var browser = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
            Say($"Opened {address} in your browser.");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Say($"The browser could not open this link. Copy it from here: {address}");
        }
    }

    void Say(string message)
    {
        Feedback.Text = message;
        if (message.Length > 0)
            (UIElementAutomationPeer.FromElement(Feedback) ?? UIElementAutomationPeer.CreatePeerForElement(Feedback))
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    // ---- Rendering: Markdown blocks to a FlowDocument, using shared brushes ----

    FlowDocument Render(GuideChapter chapter)
    {
        anchors.Clear();
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(18, 12, 18, 18),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = G(14),
            LineHeight = G(21),
            TextAlignment = TextAlignment.Left,
            IsHyphenationEnabled = false,
        };
        Bind(doc, FlowDocument.ForegroundProperty, "Text");
        Bind(doc, FlowDocument.BackgroundProperty, "Panel");
        foreach (var block in chapter.Blocks)
            doc.Blocks.Add(Render(chapter.File, block));
        return doc;
    }

    Block Render(string file, GuideBlock block)
    {
        switch (block)
        {
            case GuideHeading h:
            {
                var p = Para(file, h.Text);
                p.FontWeight = FontWeights.SemiBold;
                p.FontSize = G(h.Level switch { 1 => 24, 2 => 19, 3 => 16, _ => 15 });
                p.Margin = new Thickness(0, h.Level == 1 ? 0 : 16, 0, 6);
                p.Tag = h.Anchor;
                anchors.TryAdd(h.Anchor, p);
                AutomationProperties.SetName(p, GuideMarkdown.Plain(h.Text));
                return p;
            }
            case GuideParagraph para:
                return Para(file, para.Text);
            case GuideQuote q:
            {
                var p = Para(file, q.Text);
                Bind(p, Block.BorderBrushProperty, "Accent");
                p.BorderThickness = new Thickness(3, 0, 0, 0);
                p.Padding = new Thickness(10, 4, 4, 4);
                Bind(p, TextElement.ForegroundProperty, "Muted");
                return p;
            }
            case GuideCode c:
            {
                var p = new Paragraph
                {
                    FontFamily = new FontFamily("Cascadia Mono, Consolas, Courier New"),
                    FontSize = G(13),
                    LineHeight = G(19),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 4, 0, 10),
                };
                Bind(p, TextElement.BackgroundProperty, "Raised");
                Bind(p, Block.BorderBrushProperty, "Stroke");
                var lines = c.Text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i > 0) p.Inlines.Add(new LineBreak());
                    p.Inlines.Add(new Run(lines[i]));
                }
                AutomationProperties.SetName(p, "Code example");
                return p;
            }
            case GuideList l:
                return RenderList(file, l);
            case GuideTable t:
                return RenderTable(file, t);
            default:
                return new Paragraph();
        }
    }

    Block RenderList(string file, GuideList list)
    {
        var top = NewList(list.Items.Count > 0 && list.Items[0].Ordered, list.Start);
        var stack = new List<WpfList> { top };
        foreach (var item in list.Items)
        {
            while (stack.Count > item.Depth + 1) stack.RemoveAt(stack.Count - 1);
            while (stack.Count < item.Depth + 1)
            {
                var parent = stack[^1];
                if (parent.ListItems.LastListItem is not { } last) { last = new ListItem(); parent.ListItems.Add(last); }
                var nested = NewList(item.Ordered, 1);
                nested.Margin = new Thickness(0, 2, 0, 2);
                last.Blocks.Add(nested);
                stack.Add(nested);
            }
            var p = Para(file, item.Text);
            p.Margin = new Thickness(0, 1, 0, 3);
            stack[^1].ListItems.Add(new ListItem(p));
        }
        return top;
    }

    static WpfList NewList(bool ordered, int start) => new()
    {
        MarkerStyle = ordered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
        StartIndex = Math.Max(1, start),
        Margin = new Thickness(0, 2, 0, 10),
        Padding = new Thickness(22, 0, 0, 0),
    };

    Block RenderTable(string file, GuideTable table)
    {
        var t = new Table { CellSpacing = 0, BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 0, 12) };
        Bind(t, Block.BorderBrushProperty, "Stroke");
        for (int i = 0; i < table.Header.Count; i++)
            t.Columns.Add(new TableColumn { Width = new GridLength(i == table.Header.Count - 1 ? 2 : 1, GridUnitType.Star) });
        var group = new TableRowGroup();
        group.Rows.Add(Row(file, table.Header, header: true));
        foreach (var row in table.Rows) group.Rows.Add(Row(file, row, header: false));
        t.RowGroups.Add(group);
        return t;
    }

    TableRow Row(string file, IReadOnlyList<IReadOnlyList<GuideInline>> cells, bool header)
    {
        var row = new TableRow();
        if (header) Bind(row, TextElement.BackgroundProperty, "Raised");
        foreach (var cell in cells)
        {
            var p = Para(file, cell);
            p.Margin = new Thickness(0);
            if (header) p.FontWeight = FontWeights.SemiBold;
            var tableCell = new TableCell(p) { BorderThickness = new Thickness(0, 0, 1, 1), Padding = new Thickness(8, 5, 8, 5) };
            Bind(tableCell, TableCell.BorderBrushProperty, "Stroke");
            row.Cells.Add(tableCell);
        }
        return row;
    }

    Paragraph Para(string file, IReadOnlyList<GuideInline> runs)
    {
        var p = new Paragraph { Margin = new Thickness(0, 0, 0, 10) };
        // Adjacent runs from one Markdown link become one Hyperlink.
        Hyperlink? open = null;
        string? openTarget = null;
        foreach (var run in runs)
        {
            Inline inline = Styled(run);
            if (run.Link is null) { Close(); p.Inlines.Add(inline); continue; }
            if (open is null || openTarget != run.Link) { Close(); open = NewLink(file, run.Link); openTarget = run.Link; }
            open.Inlines.Add(inline);
        }
        Close();
        return p;

        void Close()
        {
            if (open is null) return;
            var link = UserGuide.Resolve(file, openTarget!);
            p.Inlines.Add(open);
            var marker = link.Kind switch { GuideLinkKind.External => " ↗", GuideLinkKind.OutsideGuide => " (not in app)", _ => "" };
            if (marker.Length > 0) { var note = new Run(marker); Bind(note, TextElement.ForegroundProperty, "Muted"); p.Inlines.Add(note); }
            open = null; openTarget = null;
        }
    }

    Hyperlink NewLink(string file, string target)
    {
        var link = UserGuide.Resolve(file, target);
        var h = new Hyperlink { Tag = target };
        var help = link.Kind switch
        {
            GuideLinkKind.Chapter when UserGuide.Find(link.File) is { } to =>
                link.File.Equals(file, StringComparison.OrdinalIgnoreCase) ? "Go to this section on this page" : $"Open {to.Title} in the guide",
            GuideLinkKind.External => $"Opens {link.Address} in your browser",
            GuideLinkKind.OutsideGuide => $"{link.Address} is not part of the guide",
            _ => "This link can't be opened from the guide",
        };
        h.ToolTip = help;
        AutomationProperties.SetHelpText(h, help);
        h.Click += (_, _) => Follow(file, target);
        return h;
    }

    static Inline Styled(GuideInline run)
    {
        var r = new Run(run.Text);
        switch (run.Style)
        {
            case GuideStyle.Bold: r.FontWeight = FontWeights.SemiBold; break;
            case GuideStyle.Italic: r.FontStyle = FontStyles.Italic; break;
            case GuideStyle.Code:
                r.FontFamily = new FontFamily("Cascadia Mono, Consolas, Courier New");
                Bind(r, TextElement.BackgroundProperty, "Raised");
                break;
        }
        return r;
    }

    /// <summary>Follows the shared brush by key, so the page recolors when the app's theme dictionary changes.</summary>
    // The guide's sizes were designed for Standard text, so Standard keeps its layout and Large/Extra Large scale it.
    static double G(double standardSize) => AppTextSize.FromStandard(standardSize, AppTextHost.Choice);

    static void Bind(FrameworkContentElement element, DependencyProperty property, string key) => element.SetResourceReference(property, key);

    // ---- Smoke check, run by MainWindow --smoke (and so by the packaged-app check) ----

    internal void SmokeContentsLayout()
    {
        static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }

        bool wrapped = false;
        foreach (var chapter in UserGuide.Chapters)
        {
            ContentsList.ScrollIntoView(chapter);
            UpdateLayout();
            if (ContentsList.ItemContainerGenerator.ContainerFromItem(chapter) is not System.Windows.Controls.ListBoxItem row ||
                AutomationProperties.GetName(row) != chapter.Title ||
                Descendants(row).OfType<System.Windows.Controls.TextBlock>().SingleOrDefault(t => t.Text == chapter.Title) is not { ActualWidth: > 0 } label)
                throw new InvalidOperationException($"User guide: contents row '{chapter.Title}' did not render with its full name.");
            var text = new FormattedText(chapter.Title, System.Globalization.CultureInfo.CurrentUICulture, label.FlowDirection,
                new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch),
                label.FontSize, label.Foreground, VisualTreeHelper.GetDpi(label).PixelsPerDip);
            bool needsWrap = text.Width > label.ActualWidth + 0.5;
            text.MaxTextWidth = label.ActualWidth;
            if (label.TextWrapping != TextWrapping.Wrap || label.ActualHeight + 0.75 < text.Height)
                throw new InvalidOperationException($"User guide: contents title '{chapter.Title}' was clipped at {AppTextHost.Choice}.");
            wrapped |= needsWrap;
        }
        if (!wrapped) throw new InvalidOperationException("User guide: the contents smoke did not exercise a title that needs wrapping.");
    }

    internal void Smoke()
    {
        static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException("User guide: " + message); }
        Check(ContentsList.Items.Count == UserGuide.Chapters.Count && UserGuide.Chapters.Count >= 15, "the contents list is missing chapters.");
        Check(CurrentFile == UserGuide.IndexFile && Viewer.Document is not null, "it did not open on the contents page.");
        // Every chapter renders, and every in-guide link points at a rendered heading.
        foreach (var chapter in UserGuide.Chapters)
        {
            ContentsList.SelectedItem = chapter;
            Check(CurrentFile == chapter.File && Viewer.Document!.Blocks.Count == chapter.Blocks.Count, $"{chapter.File} did not render.");
            foreach (var heading in chapter.Blocks.OfType<GuideHeading>())
                Check(anchors.ContainsKey(heading.Anchor), $"{chapter.File} lost the anchor {heading.Anchor}.");
            // Each Markdown link becomes one Hyperlink, inside paragraphs, lists and table cells alike.
            var expected = chapter.Blocks.Sum(LinkGroups);
            Check(Hyperlinks(Viewer.Document!).Count() == expected, $"{chapter.File} rendered {Hyperlinks(Viewer.Document!).Count()} links, not {expected}.");
        }
        history.Clear();
        Show(UserGuide.IndexFile, "", remember: false);
        // The contents page links every chapter.
        var contentsLinks = Hyperlinks(Viewer.Document!).Select(h => h.Tag as string).ToHashSet();
        foreach (var chapter in UserGuide.Chapters.Skip(1))
            Check(contentsLinks.Contains(chapter.File), $"the contents page has no link to {chapter.File}.");
        // The page follows shared brushes by key, so a theme swap (Appearance, Windows high contrast) recolors it.
        Check(Follows("Text", () => Viewer.Document!.Foreground) && Follows("Accent", () => Hyperlinks(Viewer.Document!).First().Foreground) &&
              Follows("Panel", () => Background), "the guide did not follow a shared brush change.");
        // Activate rendered links the way a click, Enter or Narrator does, so the click wiring is checked too.
        Activate("routers.md");
        Check(CurrentFile == "routers.md" && BackButton.IsEnabled, "clicking a contents link did not open the chapter.");
        var sameRouterPage = Hyperlinks(Viewer.Document!).First(h => (h.Tag as string)?.StartsWith('#') == true);
        Activate((string)sameRouterPage.Tag);
        Check(CurrentFile == "routers.md" && CurrentAnchor == ((string)sameRouterPage.Tag)[1..], "clicking a same-page link did not move to its section.");
        GoBack();
        GoBack();
        Check(CurrentFile == UserGuide.IndexFile && !BackButton.IsEnabled, "Back did not return through clicked links.");
        Activate("../tutorials/00-getting-started.md");
        Check(CurrentFile == UserGuide.IndexFile && Feedback.Text.Contains("Help → Tutorials"), "clicking a tutorial link did not explain where it leads.");
        Say("");
        // A cross-page anchor, a same-page anchor, Back, and a link that leaves the guide.
        Follow("glossary.md", "routers.md#static-nat");
        Check(CurrentFile == "routers.md" && CurrentAnchor == "static-nat" && BackButton.IsEnabled, "a cross-page anchor link did not open its section.");
        Follow("routers.md", "#ospf");
        Check(CurrentFile == "routers.md" && CurrentAnchor == "ospf", "a same-page anchor link did not move.");
        Check(Viewer.Document!.Blocks.OfType<Table>().Any() && Viewer.Document.Blocks.OfType<Paragraph>().Any(p => p.FontFamily.Source.Contains("Consolas")),
            "router tables or code examples did not render.");
        GoBack();
        Check(CurrentFile == "routers.md" && CurrentAnchor == "static-nat", "Back did not return to the previous section.");
        GoBack();
        Check(CurrentFile == UserGuide.IndexFile && !BackButton.IsEnabled, "Back did not return to the contents page.");
        Follow("limitations.md", "../tutorials/00-getting-started.md");
        Check(CurrentFile == UserGuide.IndexFile && Feedback.Text.Contains("Help → Tutorials"), "a tutorial link did not explain where it leads.");
        Follow("routers.md", "http://example.com");
        Check(CurrentFile == UserGuide.IndexFile && Feedback.Text.Contains("can't be opened"), "an unsafe link was not refused.");
        OpenExternal("https://example.com/not-in-the-guide");
        Check(Feedback.Text.Contains("was not opened"), "an address outside the guide's links was not refused.");
    }

    /// <summary>Temporarily overrides one app brush and reports whether <paramref name="read"/> picked it up; restores it after.</summary>
    static bool Follows(string key, Func<Brush> read)
    {
        var resources = Application.Current.Resources;
        bool own = resources.Keys.Cast<object>().Contains(key);
        var original = own ? resources[key] : null;
        var probe = new SolidColorBrush(Color.FromRgb(1, 2, 3));
        try
        {
            resources[key] = probe;
            return ReferenceEquals(read(), probe);
        }
        finally
        {
            if (own) resources[key] = original; else resources.Remove(key);
        }
    }

    /// <summary>Invokes the rendered hyperlink for <paramref name="target"/> on the current page through its automation peer.</summary>
    void Activate(string target)
    {
        var link = Hyperlinks(Viewer.Document!).FirstOrDefault(h => h.Tag as string == target)
            ?? throw new InvalidOperationException($"User guide: {CurrentFile} has no rendered link to {target}.");
        var peer = new HyperlinkAutomationPeer(link);
        if (peer.GetPattern(PatternInterface.Invoke) is not System.Windows.Automation.Provider.IInvokeProvider invoke)
            throw new InvalidOperationException("User guide: a rendered link cannot be invoked.");
        invoke.Invoke();
    }

    static int LinkGroups(GuideBlock block)
    {
        IEnumerable<IReadOnlyList<GuideInline>> texts = block switch
        {
            GuideHeading h => [h.Text],
            GuideParagraph p => [p.Text],
            GuideQuote q => [q.Text],
            GuideList l => l.Items.Select(i => i.Text),
            GuideTable t => t.Header.Concat(t.Rows.SelectMany(r => r)),
            _ => [],
        };
        // Matches Para(): consecutive runs with the same target form one Hyperlink.
        return texts.Sum(runs => runs.Where((r, i) => r.Link is not null && (i == 0 || runs[i - 1].Link != r.Link)).Count());
    }

    /// <summary>Every Hyperlink in the page, walking WPF's block and inline collections explicitly.</summary>
    static IEnumerable<Hyperlink> Hyperlinks(FlowDocument doc) => doc.Blocks.SelectMany(InBlock);

    static IEnumerable<Hyperlink> InBlock(Block block) => block switch
    {
        Paragraph p => p.Inlines.SelectMany(InInline),
        Section s => s.Blocks.SelectMany(InBlock),
        WpfList l => l.ListItems.SelectMany(i => i.Blocks.SelectMany(InBlock)),
        Table t => t.RowGroups.SelectMany(g => g.Rows).SelectMany(r => r.Cells).SelectMany(c => c.Blocks.SelectMany(InBlock)),
        _ => [],
    };

    static IEnumerable<Hyperlink> InInline(Inline inline) => inline switch
    {
        Hyperlink h => new[] { h }.Concat(h.Inlines.SelectMany(InInline)),
        Span s => s.Inlines.SelectMany(InInline),
        _ => [],
    };
}
