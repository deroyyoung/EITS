using System.Windows;
using System.Windows.Controls;

[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]

namespace Eits.Desktop;

/// <summary>
/// Shared simulated sign-in stage for the server lock and the PC lock.
/// The account fields stay in the window that owns them, so names, labels and focus order do not move.
/// </summary>
public class SignInStage : Control
{
    static SignInStage()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(SignInStage), new FrameworkPropertyMetadata(typeof(SignInStage)));
    }

    public static readonly DependencyProperty BodyProperty =
        DependencyProperty.Register(nameof(Body), typeof(object), typeof(SignInStage));

    public static readonly DependencyProperty TilesProperty =
        DependencyProperty.Register(nameof(Tiles), typeof(object), typeof(SignInStage));

    public static readonly DependencyProperty ShowAvatarProperty =
        DependencyProperty.Register(nameof(ShowAvatar), typeof(bool), typeof(SignInStage), new PropertyMetadata(false));

    /// <summary>Centered account form. The window keeps the named fields.</summary>
    public object? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }

    /// <summary>Account tiles along the bottom. Hidden when unset.</summary>
    public object? Tiles
    {
        get => GetValue(TilesProperty);
        set => SetValue(TilesProperty, value);
    }

    /// <summary>Decorative mark above the form. Off for the locked screen, which has no account yet.</summary>
    public bool ShowAvatar
    {
        get => (bool)GetValue(ShowAvatarProperty);
        set => SetValue(ShowAvatarProperty, value);
    }
}
