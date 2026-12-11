using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Eits.Core;

/// <summary>
/// The user guide bundled inside the app for Help → User Guide. The chapters are the repository's
/// <c>docs/user-guide/*.md</c> files, embedded at build time, so the Markdown stays the single source.
/// Reading never uses the network; only an explicit click on an https link leaves the app.
/// </summary>
public static class UserGuide
{
    public const string IndexFile = "README.md";
    const string ResourcePrefix = "UserGuide/";

    static readonly Lazy<IReadOnlyList<GuideChapter>> chapters = new(Load);

    /// <summary>The contents page first, then every chapter in the order the contents page lists them.</summary>
    public static IReadOnlyList<GuideChapter> Chapters => chapters.Value;

    public static GuideChapter? Find(string file) =>
        Chapters.FirstOrDefault(c => c.File.Equals(file, StringComparison.OrdinalIgnoreCase));

    /// <summary>The names of the embedded Markdown files, for the coverage check.</summary>
    public static IReadOnlyList<string> EmbeddedFiles() =>
        [.. typeof(UserGuide).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            .Select(n => n[ResourcePrefix.Length..])
            .Order(StringComparer.Ordinal)];

    static IReadOnlyList<GuideChapter> Load()
    {
        var assembly = typeof(UserGuide).Assembly;
        var parsed = EmbeddedFiles().ToDictionary(f => f, f => GuideMarkdown.Parse(f, Read(assembly, f)), StringComparer.OrdinalIgnoreCase);
        if (!parsed.TryGetValue(IndexFile, out var index))
            throw new InvalidDataException("The user guide contents page is missing from this build.");
        // The contents page lists chapters as links; that order is the reading order.
        var ordered = new List<GuideChapter> { index };
        foreach (var link in index.Blocks.SelectMany(GuideMarkdown.Links))
            if (Resolve(IndexFile, link) is { Kind: GuideLinkKind.Chapter } target &&
                parsed.TryGetValue(target.File, out var chapter) && !ordered.Contains(chapter))
                ordered.Add(chapter);
        // A chapter the contents page forgets still ships, at the end, so nothing is silently dropped.
        ordered.AddRange(parsed.Values.Where(c => !ordered.Contains(c)).OrderBy(c => c.File, StringComparer.Ordinal));
        return ordered;
    }

    static string Read(Assembly assembly, string file)
    {
        using var stream = assembly.GetManifestResourceStream(ResourcePrefix + file)
            ?? throw new InvalidDataException($"The user guide page {file} is missing from this build.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n");
    }

    /// <summary>Works out where a link in <paramref name="fromFile"/> leads. Nothing is opened here.</summary>
    public static GuideLink Resolve(string fromFile, string target)
    {
        target = target.Trim();
        if (target.Length == 0) return new(GuideLinkKind.Broken, "", "", target);
        if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            Uri.TryCreate(target, UriKind.Absolute, out var web) && web.Scheme == Uri.UriSchemeHttps)
            return new(GuideLinkKind.External, "", "", web.AbsoluteUri);
        if (target.Contains("://", StringComparison.Ordinal) || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith("//", StringComparison.Ordinal))
            return new(GuideLinkKind.Broken, "", "", target);
        var hash = target.IndexOf('#');
        var path = hash < 0 ? target : target[..hash];
        var anchor = hash < 0 ? "" : target[(hash + 1)..];
        if (path.Length == 0) return new(GuideLinkKind.Chapter, fromFile, anchor, target);
        // Guide pages all sit in one folder, so a bare file name is another chapter. Anything with a folder leaves the guide.
        if (!path.Contains('/') && !path.Contains('\\') && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            return new(GuideLinkKind.Chapter, path, anchor, target);
        return new(GuideLinkKind.OutsideGuide, "", "", RepositoryPath(path));
    }

    /// <summary>A link like <c>../tutorials/00-getting-started.md</c> as a repository path, for the message shown instead.</summary>
    static string RepositoryPath(string path)
    {
        var parts = new List<string> { "docs", "user-guide" };
        foreach (var part in path.Replace('\\', '/').Split('/'))
        {
            if (part is "" or ".") continue;
            if (part == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); }
            else parts.Add(part);
        }
        return string.Join('/', parts);
    }

    /// <summary>
    /// True only for an https address that a bundled page links to. The reader opens nothing else in the browser,
    /// and only after the learner clicks that link.
    /// </summary>
    public static bool IsGuideExternalLink(string address) =>
        Chapters.Any(c => c.Blocks.SelectMany(GuideMarkdown.Links)
            .Select(l => Resolve(c.File, l)).Any(l => l.Kind == GuideLinkKind.External && l.Address == address));

    /// <summary>What the reader says instead of following a link that leaves the bundled guide.</summary>
    public static string OutsideMessage(GuideLink link) =>
        link.Address.StartsWith("docs/tutorials/", StringComparison.Ordinal)
            ? $"That link goes to a tutorial ({link.Address}), which isn't part of the user guide. Open Help → Tutorials to follow the tutorials inside EITS."
            : $"That link goes to {link.Address} in the EITS repository, which isn't bundled with the app.";
}

public sealed record GuideChapter(string File, string Title, IReadOnlyList<GuideBlock> Blocks)
{
    public override string ToString() => Title;
    public bool HasAnchor(string anchor) =>
        anchor.Length == 0 || Blocks.OfType<GuideHeading>().Any(h => h.Anchor.Equals(anchor, StringComparison.OrdinalIgnoreCase));
}

public enum GuideLinkKind { Chapter, External, OutsideGuide, Broken }
/// <summary>A resolved link. <see cref="File"/> and <see cref="Anchor"/> are set for a chapter; <see cref="Address"/> otherwise.</summary>
public sealed record GuideLink(GuideLinkKind Kind, string File, string Anchor, string Address);

public abstract record GuideBlock;
public sealed record GuideHeading(int Level, IReadOnlyList<GuideInline> Text, string Anchor) : GuideBlock;
public sealed record GuideParagraph(IReadOnlyList<GuideInline> Text) : GuideBlock;
public sealed record GuideQuote(IReadOnlyList<GuideInline> Text) : GuideBlock;
public sealed record GuideCode(string Text) : GuideBlock;
/// <summary>One list entry. <see cref="Ordered"/> is per item, so a numbered list can hold nested bullets.</summary>
public sealed record GuideListItem(int Depth, IReadOnlyList<GuideInline> Text, bool Ordered = false);
public sealed record GuideList(bool Ordered, int Start, IReadOnlyList<GuideListItem> Items) : GuideBlock;
public sealed record GuideTable(IReadOnlyList<IReadOnlyList<GuideInline>> Header, IReadOnlyList<IReadOnlyList<IReadOnlyList<GuideInline>>> Rows) : GuideBlock;

public enum GuideStyle { Plain, Bold, Italic, Code }
/// <summary>A run of text. <see cref="Link"/> is the raw Markdown target when the run is a link.</summary>
public sealed record GuideInline(string Text, GuideStyle Style = GuideStyle.Plain, string? Link = null);

/// <summary>
/// The Markdown the guide uses, and only that: ATX headings, paragraphs, bullet and numbered lists (nested by indent),
/// pipe tables, fenced code, block quotes, and inline code, bold, italic and links. Raw HTML is shown as text.
/// </summary>
public static partial class GuideMarkdown
{
    public static GuideChapter Parse(string file, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var blocks = new List<GuideBlock>();
        var anchors = new Dictionary<string, int>(StringComparer.Ordinal);
        var paragraph = new List<string>();
        string? title = null;
        void FlushParagraph()
        {
            if (paragraph.Count == 0) return;
            blocks.Add(new GuideParagraph(Inline(string.Join(' ', paragraph.Select(p => p.Trim())))));
            paragraph.Clear();
        }
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i]);
                if (i >= lines.Length) throw new InvalidDataException($"{file}: a code block is not closed.");
                blocks.Add(new GuideCode(string.Join('\n', code)));
                continue;
            }
            if (line.Trim().Length == 0) { FlushParagraph(); continue; }
            if (HeadingPattern().Match(line) is { Success: true } h)
            {
                FlushParagraph();
                var text = h.Groups[2].Value.Trim();
                title ??= h.Groups[1].Length == 1 ? Plain(Inline(text)) : null;
                blocks.Add(new GuideHeading(h.Groups[1].Length, Inline(text), UniqueAnchor(Slug(Plain(Inline(text))), anchors)));
                continue;
            }
            if (line.TrimStart().StartsWith('|') && i + 1 < lines.Length && SeparatorPattern().IsMatch(lines[i + 1]))
            {
                FlushParagraph();
                var header = Cells(line);
                var rows = new List<IReadOnlyList<IReadOnlyList<GuideInline>>>();
                for (i += 2; i < lines.Length && lines[i].TrimStart().StartsWith('|'); i++)
                {
                    var cells = Cells(lines[i]);
                    while (cells.Count < header.Count) cells.Add([]);
                    if (cells.Count > header.Count) throw new InvalidDataException($"{file}: a table row has more cells than its header.");
                    rows.Add(cells);
                }
                i--;
                blocks.Add(new GuideTable(header, rows));
                continue;
            }
            if (line.StartsWith('>'))
            {
                FlushParagraph();
                var quote = new List<string>();
                for (; i < lines.Length && lines[i].StartsWith('>'); i++) quote.Add(lines[i].TrimStart('>').Trim());
                i--;
                blocks.Add(new GuideQuote(Inline(string.Join(' ', quote))));
                continue;
            }
            if (ListPattern().Match(line) is { Success: true } first)
            {
                FlushParagraph();
                bool ordered = char.IsDigit(first.Groups[2].Value[0]);
                int start = ordered ? int.Parse(first.Groups[2].Value.TrimEnd('.')) : 1;
                var items = new List<(int Depth, bool Ordered, StringBuilder Text)>();
                var indents = new List<int>();
                for (; i < lines.Length; i++)
                {
                    var l = lines[i];
                    if (ListPattern().Match(l) is { Success: true } m)
                    {
                        int indent = m.Groups[1].Length;
                        while (indents.Count > 0 && indents[^1] > indent) indents.RemoveAt(indents.Count - 1);
                        if (indents.Count == 0 || indents[^1] < indent) indents.Add(indent);
                        items.Add((indents.Count - 1, char.IsDigit(m.Groups[2].Value[0]), new StringBuilder(m.Groups[3].Value.Trim())));
                    }
                    else if (l.Trim().Length > 0 && l.StartsWith(' ') && items.Count > 0) items[^1].Text.Append(' ').Append(l.Trim());
                    else break;
                }
                i--;
                blocks.Add(new GuideList(ordered, start, [.. items.Select(x => new GuideListItem(x.Depth, Inline(x.Text.ToString()), x.Ordered))]));
                continue;
            }
            paragraph.Add(line);
        }
        FlushParagraph();
        return new GuideChapter(file, title ?? Path.GetFileNameWithoutExtension(file), blocks);
    }

    static List<IReadOnlyList<GuideInline>> Cells(string row)
    {
        var text = row.Trim();
        if (text.StartsWith('|')) text = text[1..];
        if (text.EndsWith('|') && !text.EndsWith("\\|", StringComparison.Ordinal)) text = text[..^1];
        var cells = new List<IReadOnlyList<GuideInline>>();
        var cell = new StringBuilder();
        bool inCode = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length && text[i + 1] == '|') { cell.Append('\\').Append('|'); i++; continue; }
            if (c == '`') inCode = !inCode;
            if (c == '|' && !inCode) { cells.Add(Inline(cell.ToString().Trim())); cell.Clear(); continue; }
            cell.Append(c);
        }
        cells.Add(Inline(cell.ToString().Trim()));
        return cells;
    }

    /// <summary>Inline code, bold, italic and links. A backslash escapes the next punctuation character.</summary>
    public static IReadOnlyList<GuideInline> Inline(string text)
    {
        var result = new List<GuideInline>();
        var plain = new StringBuilder();
        void Add(GuideInline run)
        {
            if (plain.Length > 0) { result.Add(new(plain.ToString())); plain.Clear(); }
            result.Add(run);
        }
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length && char.IsPunctuation(text[i + 1]) || c == '\\' && i + 1 < text.Length && char.IsSymbol(text[i + 1]))
            { plain.Append(text[++i]); continue; }
            if (c == '`' && text.IndexOf('`', i + 1) is var close and > 0)
            {
                Add(new(text[(i + 1)..close].Replace("\\|", "|"), GuideStyle.Code));
                i = close; continue;
            }
            if (c == '[' && LinkPattern().Match(text, i) is { Success: true } link && link.Index == i)
            {
                foreach (var run in Inline(link.Groups[1].Value))
                    Add(run with { Link = link.Groups[2].Value, Style = run.Style });
                i += link.Length - 1; continue;
            }
            if (c == '*' && i + 1 < text.Length && text[i + 1] == '*' && text.IndexOf("**", i + 2, StringComparison.Ordinal) is var end and > 0)
            {
                foreach (var run in Inline(text[(i + 2)..end]))
                    Add(run.Style == GuideStyle.Plain ? run with { Style = GuideStyle.Bold } : run);
                i = end + 1; continue;
            }
            if ((c == '*' || c == '_' && (i == 0 || !char.IsLetterOrDigit(text[i - 1]))) &&
                i + 1 < text.Length && !char.IsWhiteSpace(text[i + 1]) && ItalicEnd(text, i + 1, c) is var stop and > 0)
            {
                foreach (var run in Inline(text[(i + 1)..stop]))
                    Add(run.Style == GuideStyle.Plain ? run with { Style = GuideStyle.Italic } : run);
                i = stop; continue;
            }
            plain.Append(c);
        }
        if (plain.Length > 0) result.Add(new(plain.ToString()));
        return result;
    }

    static int ItalicEnd(string text, int from, char marker)
    {
        for (int i = from; i < text.Length; i++)
        {
            if (text[i] == '`') { var close = text.IndexOf('`', i + 1); if (close < 0) return -1; i = close; continue; }
            if (text[i] == marker && !char.IsWhiteSpace(text[i - 1]) &&
                (marker == '*' ? i + 1 >= text.Length || text[i + 1] != '*' : i + 1 >= text.Length || !char.IsLetterOrDigit(text[i + 1])))
                return i;
        }
        return -1;
    }

    public static string Plain(IEnumerable<GuideInline> runs) => string.Concat(runs.Select(r => r.Text));

    /// <summary>GitHub's heading anchors: lower case, punctuation dropped (except - and _), spaces become hyphens.</summary>
    public static string Slug(string heading)
    {
        var sb = new StringBuilder();
        foreach (var c in heading.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_') sb.Append(c);
            else if (c == ' ') sb.Append('-');
        }
        return sb.ToString();
    }

    static string UniqueAnchor(string slug, Dictionary<string, int> seen)
    {
        if (!seen.TryGetValue(slug, out var n)) { seen[slug] = 1; return slug; }
        seen[slug] = n + 1;
        return $"{slug}-{n}";
    }

    /// <summary>Every link target in a block, for the coverage check and the contents order.</summary>
    public static IEnumerable<string> Links(GuideBlock block)
    {
        IEnumerable<IReadOnlyList<GuideInline>> texts = block switch
        {
            GuideHeading h => [h.Text],
            GuideParagraph p => [p.Text],
            GuideQuote q => [q.Text],
            GuideList l => l.Items.Select(x => x.Text),
            GuideTable t => t.Header.Concat(t.Rows.SelectMany(r => r)),
            _ => [],
        };
        return texts.SelectMany(t => t).Where(r => r.Link is not null).Select(r => r.Link!).Distinct();
    }

    [GeneratedRegex(@"^(#{1,6})\s+(.+?)\s*#*\s*$")] private static partial Regex HeadingPattern();
    [GeneratedRegex(@"^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$")] private static partial Regex SeparatorPattern();
    [GeneratedRegex(@"^(\s*)([-*+]|\d+\.)\s+(.*)$")] private static partial Regex ListPattern();
    [GeneratedRegex(@"\[((?:[^\[\]]|\[[^\[\]]*\])*)\]\(([^()\s]*(?:\([^()\s]*\))?[^()\s]*)\)")] private static partial Regex LinkPattern();
}
