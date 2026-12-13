namespace Eits.Core;

/// <summary>How a line of a help topic body is shown.</summary>
public enum StudyLineKind { Text, Command, Output }

public sealed record StudyLine(StudyLineKind Kind,string Text);

/// <summary>
/// Splits a help topic body into lines. A line wrapped in single backticks is a command to type
/// (shown on its own line in bold monospace); a line wrapped in double backticks is expected output
/// (shown on its own line in monospace). Every other line is plain text.
/// </summary>
public static class StudyText
{
    public static IReadOnlyList<StudyLine> Lines(string body) =>
        body.Replace("\r\n","\n").Split('\n').Select(Line).ToList();

    static StudyLine Line(string raw)
    {
        var t=raw.Trim();
        if(t.Length>4 && t.StartsWith("``",StringComparison.Ordinal) && t.EndsWith("``",StringComparison.Ordinal))
            return new(StudyLineKind.Output,t[2..^2]);
        if(t.Length>2 && t[0]=='`' && t[^1]=='`' && !t[1..^1].Contains('`'))
            return new(StudyLineKind.Command,t[1..^1]);
        return new(StudyLineKind.Text,raw);
    }

    /// <summary>The body as plain text, without the line markers.</summary>
    public static string Plain(string body) => string.Join("\n",Lines(body).Select(l=>l.Text));
}
