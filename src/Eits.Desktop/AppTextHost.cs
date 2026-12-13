using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>
/// Publishes the app-wide text size as resources. FontBase is the body size every window inherits;
/// Font{N} is the design size N (written for 12 DIP body text) at the chosen size. XAML uses
/// DynamicResource, so changing the choice resizes open windows without reopening them.
/// </summary>
static class AppTextHost
{
    static bool hooked;
    public static string Choice { get; private set; } = AppTextSize.Standard;

    public static void Apply(string? choice)
    {
        Choice = AppTextSize.Normalize(choice);
        var app = Application.Current ?? throw new InvalidOperationException("Text size can be applied only while the application is running.");
        app.Resources["FontBase"] = AppTextSize.Body(Choice);
        app.Resources["LineReading"] = AppTextSize.ReadingLineHeight(Choice);
        foreach (var size in AppTextSize.DesignSizes)
            app.Resources[$"Font{size}"] = AppTextSize.Size(size, Choice);
        if (hooked) return;
        hooked = true;
        // Every window, including ones built in code, takes its body size from FontBase.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) => Attach((Window)sender)));
        foreach (Window window in app.Windows) Attach(window);
    }

    /// <summary>Binds a window's inherited font size to FontBase unless it is already bound.</summary>
    public static void Attach(Window window)
    {
        if (window.ReadLocalValue(Control.FontSizeProperty) is not System.Windows.Expression)
            window.SetResourceReference(Control.FontSizeProperty, "FontBase");
    }

    /// <summary>A design size (written for 12 DIP body text) at the current choice, for elements built in code.</summary>
    public static double Size(double designSize) => AppTextSize.Size(designSize, Choice);
}
