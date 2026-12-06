using System.Windows;
namespace Eits.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var smoke = e.Args.Contains("--smoke",StringComparer.OrdinalIgnoreCase);
        var window = new MainWindow(isolatedSettings:smoke);
        MainWindow = window;
        if (smoke)
            window.ContentRendered += (_,_) => {
                try { window.Smoke(); Shutdown(0); } catch (Exception exception) { Console.Error.WriteLine(exception); Shutdown(1); }
            };
        else
            window.ContentRendered += (_,_) => window.ShowTourIfFirstRun();
        window.Show();
    }
}
