using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Frostfire
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "Frostfire.once", out first))
            {
                if (!first) return;
                SetProcessDPIAware();
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    Theme.K = g.DpiX / 96f;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(Array.IndexOf(args, "--tray") >= 0));
            }
        }
    }
}
