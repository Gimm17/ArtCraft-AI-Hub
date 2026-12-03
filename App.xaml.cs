using System;
using System.IO;
using System.Windows;

namespace ArtCraftAIHub;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            try
            {
                string logFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                File.WriteAllText(logFile, args.ExceptionObject.ToString());
            }
            catch { }
        };

        this.DispatcherUnhandledException += (s, args) =>
        {
            try
            {
                string logFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                File.WriteAllText(logFile, args.Exception.ToString());
            }
            catch { }
            args.Handled = true; // prevent exit
        };
    }
}
