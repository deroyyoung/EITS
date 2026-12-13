namespace Eits.Core;

/// <summary>
/// App-wide text size, stored in app settings beside the theme and never in a lab file.
/// Every size in the desktop app is written against the original 12 DIP body text and
/// multiplied by <see cref="Scale"/>, so headings keep their proportions at each choice.
/// Standard is the default and is already larger than the original 12 DIP body text.
/// </summary>
public static class AppTextSize
{
    public const string Standard = "Standard";
    public const string Large = "Large";
    public const string ExtraLarge = "Extra Large";

    public static readonly string[] Choices = [Standard, Large, ExtraLarge];

    /// <summary>The design size every desktop font size is written against.</summary>
    public const double DesignBody = 12;

    public static string Normalize(string? value)
    {
        var trimmed = value?.Trim() ?? "";
        foreach (var choice in Choices)
            if (string.Equals(trimmed, choice, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, choice.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))
                return choice;
        return Standard;
    }

    /// <summary>Body text in DIP for the choice: 14, 16 or 18.</summary>
    public static double Body(string? choice) => Normalize(choice) switch
    {
        Large => 16,
        ExtraLarge => 18,
        _ => 14
    };

    public static double Scale(string? choice) => Body(choice) / DesignBody;

    /// <summary>A design size (written for 12 DIP body text) at the chosen text size, rounded to half a DIP.</summary>
    public static double Size(double designSize, string? choice) =>
        Math.Round(designSize * Scale(choice) * 2, MidpointRounding.AwayFromZero) / 2;

    /// <summary>
    /// A size already designed for Standard body text (14 DIP), such as the User Guide, at the chosen size.
    /// Standard leaves it unchanged.
    /// </summary>
    public static double FromStandard(double standardSize, string? choice) =>
        Math.Round(standardSize * Body(choice) / Body(Standard) * 2, MidpointRounding.AwayFromZero) / 2;

    /// <summary>Line height in DIP for long reading text such as the Practice lab brief: one and a half times the body size.</summary>
    public static double ReadingLineHeight(string? choice) => Body(choice) * 1.5;

    /// <summary>Design sizes the desktop exposes as Font{N} resources. A XAML FontSize uses one of these keys.</summary>
    public static readonly int[] DesignSizes = [9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 26, 27, 28];
}
