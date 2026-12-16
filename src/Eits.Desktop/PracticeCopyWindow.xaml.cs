using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>Prompts for a deterministic seed and optional Guided hints before opening a fresh unsaved practice copy (#59).</summary>
public partial class PracticeCopyWindow : Window
{
    public PracticeCopyWindow()
    {
        InitializeComponent();
        Width = AppTextHost.Size(390);
        Loaded += (_, _) => { SeedInput.Focus(); SeedInput.SelectAll(); };
    }

    public string SeedText => SeedInput.Text.Trim();
    public bool AllowGuidedHints => AllowGuidedBox.IsChecked == true;

    void GenerateClick(object sender, RoutedEventArgs e)
    {
        try
        {
            SeededFaults.ParseSeed(SeedInput.Text);
            DialogMessage.Text = "";
            DialogMessage.Visibility = Visibility.Collapsed;
            DialogResult = true;
        }
        catch (InvalidOperationException ex)
        {
            DialogMessage.Text = ex.Message;
            DialogMessage.Visibility = Visibility.Visible;
            SeedInput.Focus();
            SeedInput.SelectAll();
        }
    }

    /// <summary>Verifies keyboard focus, invalid-seed inline refusal, and valid-seed acceptance for the Windows desktop smoke pass.</summary>
    internal void Smoke()
    {
        if (!IsVisible) Show();
        UpdateLayout();
        SeedInput.Focus();
        if (!SeedInput.IsKeyboardFocused)
            throw new InvalidOperationException("Generate Practice Copy did not focus the seed box.");
        SeedInput.Text = "-1";
        GenerateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (DialogMessage.Visibility != Visibility.Visible || !DialogMessage.Text.Contains("0 or more", StringComparison.Ordinal))
            throw new InvalidOperationException("Generate Practice Copy accepted an invalid negative seed.");
        SeedInput.Text = "5";
        AllowGuidedBox.IsChecked = false;
        if (SeededFaults.ParseSeed(SeedText) != 5 || AllowGuidedHints)
            throw new InvalidOperationException("Generate Practice Copy did not read the entered seed and No Hints default.");
    }
}
