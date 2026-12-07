namespace Eits.Core;

/// <summary>
/// A rectangle in one coordinate space (WPF device-independent pixels, or physical pixels).
/// A non-finite Left or Top means the window has no origin yet and should be centered.
/// </summary>
public readonly record struct PlacementRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
    public bool HasOrigin => double.IsFinite(Left) && double.IsFinite(Top);
    public bool HasSize => double.IsFinite(Width) && double.IsFinite(Height) && Width > 0 && Height > 0;
}

/// <summary>
/// Fits a window into a visible monitor work area.
/// WPF CenterScreen centers the requested size on the work area and does not shrink it, so a window
/// larger than that area (a small display, or 1440×900 device-independent pixels at 125% or 150%)
/// opens with its origin outside the work area. A restored position can miss every current monitor.
/// The whole window is kept inside one work area; the screen wins when it is smaller than the minimum.
/// </summary>
public static class WindowPlacement
{
    /// <summary>Gap kept inside the work area when a window has to be moved or shrunk, so the border stays grabbable.</summary>
    public const double EdgeMargin = 8;

    /// <summary>
    /// Returns a rectangle that lies fully inside one of <paramref name="workAreas"/>.
    /// The first area is the preferred host when the window has no origin yet (the monitor under the cursor).
    /// A rectangle that is already fully on one area is left where it is, including a size the user chose.
    /// </summary>
    public static PlacementRect Fit(PlacementRect requested, double minimumWidth, double minimumHeight, IReadOnlyList<PlacementRect>? workAreas)
    {
        var areas = Usable(workAreas);
        if (areas.Count == 0) return Sanitize(requested, minimumWidth, minimumHeight);

        var area = Choose(requested, areas);
        var (marginX, marginY, availW, availH) = Inset(area);
        double minW = NonNegative(minimumWidth);
        double minH = NonNegative(minimumHeight);
        if (requested.HasOrigin && requested.HasSize && Contains(area, requested, 0.5)
            && requested.Width + 0.5 >= Math.Min(minW, availW)
            && requested.Height + 0.5 >= Math.Min(minH, availH))
            return requested;

        double width = Axis(requested.HasSize ? requested.Width : double.NaN, minW, availW);
        double height = Axis(requested.HasSize ? requested.Height : double.NaN, minH, availH);
        bool center = !requested.HasOrigin || Overlap(requested, area) <= 0;
        double left = center
            ? area.Left + marginX + (availW - width) / 2
            : Clamp(requested.Left, area.Left + marginX, area.Left + marginX + availW - width);
        double top = center
            ? area.Top + marginY + (availH - height) / 2
            : Clamp(requested.Top, area.Top + marginY, area.Top + marginY + availH - height);
        return new(left, top, width, height);
    }

    /// <summary>The work area that should host this window. The first area is used when the window has no position yet.</summary>
    public static PlacementRect HostArea(PlacementRect requested, IReadOnlyList<PlacementRect>? workAreas)
    {
        var areas = Usable(workAreas);
        return areas.Count == 0 ? default : Choose(requested, areas);
    }

    public static bool IsInsideAny(PlacementRect window, IReadOnlyList<PlacementRect>? workAreas, double tolerance = 0.5) =>
        Usable(workAreas).Any(area => Contains(area, window, tolerance));

    static List<PlacementRect> Usable(IReadOnlyList<PlacementRect>? workAreas)
    {
        var areas = new List<PlacementRect>();
        if (workAreas is null) return areas;
        foreach (var area in workAreas)
            if (area.HasOrigin && area.HasSize) areas.Add(area);
        return areas;
    }

    static PlacementRect Choose(PlacementRect requested, List<PlacementRect> areas)
    {
        if (!requested.HasOrigin || !requested.HasSize) return areas[0];
        var best = areas[0];
        double bestOverlap = -1;
        foreach (var area in areas)
        {
            double overlap = Overlap(requested, area);
            if (overlap > bestOverlap) { best = area; bestOverlap = overlap; }
        }
        if (bestOverlap > 0) return best;
        best = areas[0];
        double bestDist = double.PositiveInfinity;
        foreach (var area in areas)
        {
            double dist = CenterDist2(requested, area);
            if (dist < bestDist) { best = area; bestDist = dist; }
        }
        return best;
    }

    static PlacementRect Sanitize(PlacementRect requested, double minimumWidth, double minimumHeight)
    {
        double minW = NonNegative(minimumWidth), minH = NonNegative(minimumHeight);
        double width = requested.HasSize ? requested.Width : (minW > 0 ? minW : 1);
        double height = requested.HasSize ? requested.Height : (minH > 0 ? minH : 1);
        if (minW > 0 && width < minW) width = minW;
        if (minH > 0 && height < minH) height = minH;
        return new(requested.HasOrigin ? requested.Left : 0, requested.HasOrigin ? requested.Top : 0, width, height);
    }

    static (double MarginX, double MarginY, double Width, double Height) Inset(PlacementRect area)
    {
        double marginX = area.Width > EdgeMargin * 2 + 1 ? EdgeMargin : 0;
        double marginY = area.Height > EdgeMargin * 2 + 1 ? EdgeMargin : 0;
        return (marginX, marginY, Math.Max(1, area.Width - 2 * marginX), Math.Max(1, area.Height - 2 * marginY));
    }

    static double Axis(double requested, double minimum, double available)
    {
        if (available < 1) available = 1;
        double size = double.IsFinite(requested) && requested > 0 ? requested : (minimum > 0 ? minimum : available);
        if (minimum > 0 && size < minimum) size = minimum;
        if (size > available) size = available;
        return size < 1 ? available : size;
    }

    static double Overlap(PlacementRect window, PlacementRect area)
    {
        if (!window.HasOrigin || !window.HasSize) return 0;
        double width = Math.Min(window.Right, area.Right) - Math.Max(window.Left, area.Left);
        double height = Math.Min(window.Bottom, area.Bottom) - Math.Max(window.Top, area.Top);
        return width > 0 && height > 0 ? width * height : 0;
    }

    static double CenterDist2(PlacementRect window, PlacementRect area)
    {
        double dx = (window.Left + window.Width / 2) - (area.Left + area.Width / 2);
        double dy = (window.Top + window.Height / 2) - (area.Top + area.Height / 2);
        return dx * dx + dy * dy;
    }

    static bool Contains(PlacementRect area, PlacementRect window, double tolerance) =>
        window.HasOrigin && window.HasSize
        && window.Left >= area.Left - tolerance && window.Top >= area.Top - tolerance
        && window.Right <= area.Right + tolerance && window.Bottom <= area.Bottom + tolerance;

    static double Clamp(double value, double min, double max)
    {
        if (!double.IsFinite(value) || max < min) return min;
        if (value < min) return min;
        if (value > max) return max;
        return value;
    }

    static double NonNegative(double value) => double.IsFinite(value) && value > 0 ? value : 0;
}
