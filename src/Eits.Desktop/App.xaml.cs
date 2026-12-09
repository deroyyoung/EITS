using System.Windows;
namespace Eits.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var smoke = e.Args.Contains("--smoke",StringComparer.OrdinalIgnoreCase);
        if (!smoke)
        {
            var window=new MainWindow();
            MainWindow=window;
            window.ContentRendered+=(_,_)=>window.ShowTourIfFirstRun();
            window.Show();
            return;
        }

        // Own the smoke exit code even while the disposable WPF windows are closing.
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        try
        {
            var window=new MainWindow(isolatedSettings:true);
            MainWindow=window;
            EventHandler? run=null;
            run=(_,_)=>{
                window.ContentRendered-=run;
                try { window.Smoke(); }
                catch(Exception exception) { FailSmoke(exception); return; }
                Shutdown(0);
            };
            window.ContentRendered+=run;
            window.Show();
        }
        catch(Exception exception) { FailSmoke(exception); }
    }

    void FailSmoke(Exception exception)
    {
        try { Console.Error.WriteLine(exception); }
        finally { Shutdown(1); }
    }
}
