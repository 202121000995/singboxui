using System;
using System.Drawing;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SboxUi
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        static Mutex instanceMutex;

        [STAThread]
        static void Main()
        {
            bool created;
            instanceMutex = new Mutex(true, "singbox-ui-single-instance", out created);
            if (!created)
            {
                MessageBox.Show("sing-box 本地代理 已在运行。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { SetProcessDPIAware(); }
            catch { }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    Theme.Scale = g.DpiX / 96f;
                }
            }
            catch { Theme.Scale = 1f; }
            try
            {
                // allow modern TLS for subscription fetching
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls;
            }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
