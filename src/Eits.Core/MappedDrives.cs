namespace Eits.Core;

// These paths are lab identifiers, never passed to an OS file or network API.
public sealed record MappedDrive(char Letter, string Server, string Share)
{
    public string Path => $@"\\{Server}\{Share}";
    public override string ToString() => $"{Letter}:  {Path}";

    internal static bool TryParse(string value, out MappedDrive drive)
    {
        drive = null!;
        if (value.Length < 8 || !char.IsAsciiLetter(value[0]) || value[1] != ':' ||
            value[2] != ' ' || !value.AsSpan(3).StartsWith(@"\\", StringComparison.Ordinal))
            return false;
        var parts = value[5..].Split('\\');
        static bool Valid(string name) => name.Length is > 0 and <= 64 &&
            name is not ("." or "..") && name == name.Trim() &&
            name.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ' ');
        if (parts.Length != 2 || !Valid(parts[0]) || !Valid(parts[1])) return false;
        drive = new(char.ToUpperInvariant(value[0]),parts[0],parts[1]);
        return true;
    }
}
