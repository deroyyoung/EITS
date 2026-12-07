using System.Globalization;

namespace Eits.Core;

/// <summary>WCAG 2.x relative luminance and contrast ratio for #RRGGBB colors, used to check workspace text stays readable.</summary>
public static class ColorContrast
{
    /// <summary>WCAG AA minimum for normal-size text.</summary>
    public const double MinimumText = 4.5;

    public static double Luminance(byte r,byte g,byte b)
    {
        static double Linear(byte value)
        {
            var s=value/255.0;
            return s<=0.04045 ? s/12.92 : Math.Pow((s+0.055)/1.055,2.4);
        }
        return 0.2126*Linear(r)+0.7152*Linear(g)+0.0722*Linear(b);
    }

    public static double Ratio(byte r1,byte g1,byte b1,byte r2,byte g2,byte b2)
    {
        double a=Luminance(r1,g1,b1),b=Luminance(r2,g2,b2);
        return (Math.Max(a,b)+0.05)/(Math.Min(a,b)+0.05);
    }

    /// <param name="foreground">A color such as "#E6EFFA".</param>
    /// <param name="background">A color such as "#111F34".</param>
    public static double Ratio(string foreground,string background)
    {
        var (r1,g1,b1)=Parse(foreground);var (r2,g2,b2)=Parse(background);
        return Ratio(r1,g1,b1,r2,g2,b2);
    }

    static (byte R,byte G,byte B) Parse(string hex)
    {
        var s=hex.TrimStart('#');
        if(s.Length!=6||!int.TryParse(s,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var rgb))
            throw new FormatException("Use a #RRGGBB color.");
        return ((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    }
}
