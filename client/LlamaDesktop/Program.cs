using System;
using System.Threading;
using System.Windows.Forms;

namespace LlamaDesktop
{
    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            _mutex = new Mutex(true, "Local\\LlamaDesktop.SingleInstance", out createdNew);
            EventWaitHandle showEvent = null;
            if (!createdNew)
            {
                try
                {
                    using (var ev = EventWaitHandle.OpenExisting("Local\\LlamaDesktop.Show"))
                    {
                        ev.Set();
                    }
                }
                catch { }
                return;
            }

            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\LlamaDesktop.Show");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            var app = new AppController(_mutex, showEvent);
            app.RunFirst();
            Application.Run(app);
        }
    }
}
