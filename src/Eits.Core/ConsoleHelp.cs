namespace Eits.Core;

/// <summary>
/// Read-only, IOS-style contextual help for the lab router and switch CLIs. A line that ends in <c>?</c> lists what may come
/// next in the current mode: <c>show ?</c> lists the next words, <c>sh?</c> lists the words that start with "sh", and
/// <c>&lt;cr&gt;</c> means the command is complete. It only reads the syntax list it is given; it never runs a command or
/// changes the lab.
/// </summary>
/// <remarks>
/// Each syntax entry is a space-separated command shape: plain words are keywords, <c>a|b</c> offers either keyword,
/// <c>&lt;...&gt;</c> is a value, and a value ending in <c>...&gt;</c> takes the rest of the line. A value named
/// <c>&lt;string&gt;</c> or ending in <c>...&gt;</c> is free text. Keywords must be typed in full before the last word;
/// there are no abbreviations yet.
/// </remarks>
public static class ConsoleHelp
{
    public const string Complete = "<cr>";
    public const string Unrecognized = "Unrecognized command in this mode. Type ? for the commands you can use here.";

    sealed record Candidate(string[] Shape, int Next, bool InFreeText, bool[] Literal);

    /// <summary>
    /// True when the line asks for contextual help: it ends with a question mark that is not part of free text. A <c>?</c>
    /// typed straight after a free-text value, as in <c>snmp-server location Room 5?</c>, belongs to the text, so the command
    /// runs and saves it. With a space before it (<c>snmp-server location ?</c>) it still asks for help.
    /// </summary>
    public static bool IsRequest(string line, IEnumerable<string> syntax)
    {
        if (!line.TrimEnd().EndsWith('?')) return false;
        var (partial, matches) = Match(line, syntax);
        return partial is null || !matches.Any(m => m.InFreeText || (m.Next < m.Shape.Length && IsFreeText(m.Shape[m.Next])));
    }

    /// <summary>Lists the choices for a help request, or reports that nothing in this mode starts that way.</summary>
    public static (bool Found, string Text) Answer(string line, IEnumerable<string> syntax)
    {
        var (partial, matches) = Match(line, syntax);
        var keywords = new SortedSet<string>(StringComparer.Ordinal);
        var values = new SortedSet<string>(StringComparer.Ordinal);
        bool complete = false;
        foreach (var (shape, i, inFreeText, _) in matches)
        {
            if (inFreeText)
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

    /// <summary>
    /// Splits the line before its final <c>?</c> into full words and an unfinished last word, then matches every shape
    /// against the full words. A value matches any word, but where some shape has a keyword for that word
    /// (show ip interface brief), shapes that took the same word as a value are dropped.
    /// </summary>
    static (string? Partial, List<Candidate> Matches) Match(string line, IEnumerable<string> syntax)
    {
        var body = line.TrimEnd()[..^1];
        string? partial = null;
        var words = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant()).ToList();
        if (body.Length > 0 && !char.IsWhiteSpace(body[^1]) && words.Count > 0)
        {
            partial = words[^1];
            words.RemoveAt(words.Count - 1);
        }
        var matches = new List<Candidate>();
        foreach (var entry in syntax)
        {
            var shape = entry.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var literal = new bool[words.Count];
            int i = 0; bool matched = true; bool inFreeText = false;
            for (int w = 0; w < words.Count; w++)
            {
                if (i >= shape.Length) { matched = false; break; }
                var token = shape[i];
                if (IsValue(token))
                {
                    if (TakesRest(token)) inFreeText = true;
                    else i++;
                    continue;
                }
                if (!token.Split('|').Contains(words[w])) { matched = false; break; }
                literal[w] = true; i++;
            }
            if (matched) matches.Add(new(shape, i, inFreeText, literal));
        }
        for (int w = 0; w < words.Count; w++)
            if (matches.Any(m => m.Literal[w])) matches.RemoveAll(m => !m.Literal[w]);
        return (partial, matches);
    }

    static bool IsValue(string token) => token.StartsWith('<') && token.EndsWith('>');
    static bool TakesRest(string token) => token.EndsWith("...>", StringComparison.Ordinal);
    static bool IsFreeText(string token) => token == "<string>" || (IsValue(token) && TakesRest(token));
}
