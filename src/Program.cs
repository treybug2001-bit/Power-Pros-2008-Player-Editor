using System;
using System.Linq;
using System.Windows;

namespace PlayerEditor
{
    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a.Length > 1 && a[0] == "--test") { if (a[1] == "window") return WindowTest.Run(a.Skip(2).ToArray()); if (a[1] == "rosters") return WindowTest.Rosters(a.Skip(2).ToArray()); return Tests.Run(a.Skip(1).ToArray()); }
            var app = new Application(); app.Resources = Style.Load();
            app.DispatcherUnhandledException += (s, e) => { MessageBox.Show(e.Exception.Message, "Power Pros 2008 Player Editor"); e.Handled = true; };
            var w = new MainWindow(); w.Loaded += (s, e) => w.Start(a.Length > 0 ? a[0] : null); return app.Run(w);
        }
    }
}
