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

    /// <summary>
    /// A command as shown to the learner: the command word in capitals, every argument exactly as written.
    /// The consoles match command words in any case, while arguments such as signin passwords are case-sensitive.
    /// A command word with anything but letters, digits and hyphens is left alone.
    /// </summary>
    public static string DisplayCommand(string command)
    {
        var lead=command.Length-command.TrimStart().Length;
        var rest=command[lead..];
        var end=rest.IndexOf(' ');
        var verb=end<0?rest:rest[..end];
        if(verb.Length==0||!verb.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-')||!verb.Any(char.IsAsciiLetter))return command;
        return command[..lead]+verb.ToUpperInvariant()+rest[verb.Length..];
    }

    /// <summary>Splits a text line into prose and inline `command` spans. Unpaired backticks stay as text.</summary>
    public static IReadOnlyList<(string Text,bool IsCommand)> Spans(string line)
    {
        var spans=new List<(string,bool)>();
        var at=0;
        while(at<line.Length)
        {
            var open=line.IndexOf('`',at);
            var close=open<0?-1:line.IndexOf('`',open+1);
            if(open<0||close<0||close==open+1){spans.Add((line[at..],false));break;}
            if(open>at)spans.Add((line[at..open],false));
            spans.Add((line[(open+1)..close],true));
            at=close+1;
        }
        return spans;
    }

    /// <summary>A tutorial step line such as "3. Open the Practice lab tab."</summary>
    public static bool IsStep(string line)
    {
        var t=line.TrimStart();
        var digits=0;
        while(digits<t.Length&&char.IsAsciiDigit(t[digits]))digits++;
        return digits>0&&digits<=2&&t.Length>digits+1&&t[digits]=='.'&&t[digits+1]==' ';
    }

    /// <summary>A tutorial result line that starts with "Expected:".</summary>
    public static bool IsExpected(string line) => line.TrimStart().StartsWith("Expected:",StringComparison.Ordinal);

    /// <summary>The body as plain text, without the line markers.</summary>
    public static string Plain(string body) => string.Join("\n",Lines(body).Select(l=>l.Text));
}
