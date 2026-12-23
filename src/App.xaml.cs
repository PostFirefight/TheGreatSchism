using System;
using System.Threading;
using System.Windows;

namespace TheGreatSchism
{
    public partial class App : Application
    {
        Mutex single;
        EventWaitHandle showSignal;

        /// <summary>Windows is shutting down: no questions can be asked.</summary>
        public static bool WindowsIsClosing { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            string id = typeof(App).Assembly.GetName().Name;
            single = new Mutex(true, @"Local\" + id, out bool first);
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + id + ".show");
            if (!first)
            {
                // A window is already open: bring it to the front instead of opening another.
                showSignal.Set();
                Shutdown();
                return;
            }
            SessionEnding += delegate { WindowsIsClosing = true; };
            var window = new MainWindow();
            MainWindow = window;
            ThreadPool.RegisterWaitForSingleObject(showSignal,
                delegate { Dispatcher.BeginInvoke(new Action(window.BringToFront)); }, null, Timeout.Infinite, false);
            window.Show();
        }
    }
}
