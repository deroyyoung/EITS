namespace Eits.Core;

/// <summary>
/// Read-only, IOS-style contextual help for the lab router and switch CLIs. A line that ends in <c>?</c> lists what may come
/// next in the current mode: <c>show ?</c> lists the next words, <c>sh?</c> lists the words that start with "sh", and
/// <c>&lt;cr&gt;</c> means the command is complete. It only reads the syntax list it is given; it never runs a command or
/// changes the lab.
/// </summary>
public static class ConsoleHelp
{
    public const string Complete = "<cr>";
    public const string Unrecognized = "Unrecognized command in this mode. Type ? for the commands you can use here.";

    /// <summary>True when the line asks for contextual help, that is, it ends with a question mark.</summary>
    public static bool IsRequest(string line) => line.TrimEnd().EndsWith('?');

    /// <summary>
    /// Lists the choices for a help request. Each syntax entry is a space-separated command shape: plain words are keywords,
    /// <c>a|b</c> offers either keyword, <c>&lt;...&gt;</c> is a value, and a value ending in <c>...&gt;</c> takes the rest of the line.
    /// Keywords must be typed in full before the last word; there are no abbreviations yet.
    /// </summary>
    public static (bool Found, string Text) Answer(string line, IEnumerable<string> syntax)
    {
        var body = line.TrimEnd();
        body = body[..^1];
        string? partial = null;
        var words = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant()).ToList();
        if (body.Length > 0 && !char.IsWhiteSpace(body[^1]) && words.Count > 0)
        {
            partial = words[^1];
            words.RemoveAt(words.Count - 1);
        }
        // Match every shape against the full words. A value matches any word, but where some shape has a keyword for that
        // word (show ip interface brief), shapes that took the same word as a value are dropped.
        var matches = new List<(string[] Shape, int Next, bool FreeText, bool[] Literal)>();
        foreach (var entry in syntax)
        {
            var shape = entry.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var literal = new bool[words.Count];
            int i = 0; bool matched = true; bool rest = false;
            for (int w = 0; w < words.Count; w++)
            {
                if (i >= shape.Length) { matched = false; break; }
                var token = shape[i];
                if (IsValue(token))
                {
                    if (token.EndsWith("...>", StringComparison.Ordinal)) rest = true;
                    else i++;
                    continue;
                }
                if (!token.Split('|').Contains(words[w])) { matched = false; break; }
                literal[w] = true; i++;
            }
            if (matched) matches.Add((shape, i, rest, literal));
        }
        for (int w = 0; w < words.Count; w++)
            if (matches.Any(m => m.Literal[w])) matches.RemoveAll(m => !m.Literal[w]);

        var keywords = new SortedSet<string>(StringComparer.Ordinal);
        var values = new SortedSet<string>(StringComparer.Ordinal);
        bool complete = false;
        foreach (var (shape, i, rest, _) in matches)
        {
            if (rest)
            {
                // A free-text value has started: more text may follow, or the command can end here.
                values.Add(shape[i]);
                if (partial is null && i == shape.Length - 1) complete = true;
                continue;
            }
            if (i == shape.Length)
            {
                if (partial is null) complete = true;
                continue;
            }
            var next = shape[i];
            if (IsValue(next)) values.Add(next);
            else
                foreach (var choice in next.Split('|'))
                    if (partial is null || choice.StartsWith(partial, StringComparison.Ordinal)) keywords.Add(choice);
        }
        var lines = new List<string>(keywords);
        if (partial is null || keywords.Count == 0) lines.AddRange(values);
        if (complete) lines.Add(Complete);
        return lines.Count == 0 ? (false, Unrecognized) : (true, string.Join("\n", lines.Select(l => "  " + l)));
    }

    static bool IsValue(string token) => token.StartsWith('<') && token.EndsWith('>');
}
