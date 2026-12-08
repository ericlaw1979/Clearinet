using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Clearinet
{
    public partial class frmSplashScreen : Form
    {
        private static frmSplashScreen _Instance;

        // Getting a Window Handle has to happen on the UI thread? Weird.
        internal static IntPtr GetWindowHandleIfExists()
        {
            if (_Instance == null) return IntPtr.Zero;
            if (_Instance.InvokeRequired)
            {
                return (IntPtr)_Instance.Invoke(
                    new Func<IntPtr>(GetWindowHandleIfExists)
                    );
            }
            return _Instance.Handle;
        }

        internal frmSplashScreen()
        {
            InitializeComponent();
            Region = Region.FromHrgn(PlatformAPI.CreateRoundRectRgn(0, 0, Width, Height, 25, 25));
            // TODO: Need to do something smarter for DarkMode, as the white background is a /lot/.
            this.Opacity = CONFIG.isDarkMode ? 0.6 : 0.95;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        /// <summary>
        /// Create the Splash Screen on its own message loop so that
        /// activity on the UI thread of the main form doesn't prevent
        /// the splash screen from updating and repainting.
        /// </summary>
        internal static void CreateAndShow()
        {
            if (_Instance != null) return;

            // Use a ManualResetEventSlim to signal when the SplashScreen is ready, otherwise
            // someone could call SetStatusText before the Splashscreen UI is created.
            using (ManualResetEventSlim mresWaitForReady = new ManualResetEventSlim(false))
            {
                // Create a new thread dedicated to running the second form
                Thread threadSplashUI = new Thread(() =>
                {
                    try
                    {
                        // Create the form instance on this specific thread
                        _Instance = new frmSplashScreen();
                        if (!CONFIG.isQuietMode)
                        {
                            //_Instance.Show();
                            Label lblVer = new Label()
                            {
                                Parent = _Instance.pbSplash,
                                AutoSize = true,
                                BackColor = System.Drawing.Color.White,
                                ForeColor = System.Drawing.Color.DarkSlateGray,
                                Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point),
                                Text = $"v{Application.ProductVersion}",
                            };
                            _Instance.Text = "Starting Clearinet...";
                            _Instance.Controls.Add(lblVer);
                            lblVer.Location = new System.Drawing.Point(_Instance.Width - lblVer.Width - 5, 5);
                            lblVer.BringToFront();
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Error creating splash screen: {ex}");
                        mresWaitForReady.Set();
                        return;
                    }
                    // Start a completely independent message loop for this form
                    mresWaitForReady.Set();
                    Application.Run(_Instance);
                });

                threadSplashUI.SetApartmentState(ApartmentState.STA); // CRITICAL: Required for WinForms UI threads.
                threadSplashUI.IsBackground = true;                   // Don't block process exit.
                threadSplashUI.Start();                               // Start the thread
                mresWaitForReady.Wait();                              // Wait for SplashScreen UI to be ready.
            }
        }

        internal static void CloseSplashScreen()
        {
            if (null == _Instance) return;
            if (_Instance.InvokeRequired)
            {
                _Instance.Invoke(new Action(CloseSplashScreen));
                return;
            }
            _Instance.Close();
            _Instance = null;
        }

        internal static void SetStatusText(string sStatus)
        {
            if (null == _Instance) { Debug.Assert(false); return; }
            if (_Instance.InvokeRequired)
            {
                _Instance.Invoke(new Action<string>(SetStatusText), sStatus);
                return;
            }

            _Instance.lblStatus.Text = sStatus;
        }

        #region AllowDragEverywhere
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;
        private void pbSplash_MouseDown(object sender, MouseEventArgs e)
        {
            // Dragging anywhere on the SplashScreen picturebox will move the form.
            if (e.Button == MouseButtons.Left)
            {
                this.Activate();
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
        }
        /*
        // TODO: Form drag seems a little flaky -- like if the form didn't have focus, I gotta click twice. 
        // hrmph. But the code below doesn't seem to help that.
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int MA_ACTIVATE = 1;
        private const int WM_NCHITTEST = 0x84;
        private const int HTCLIENT = 0x1;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE)
            {
                Trace.WriteLine("Mouse activated splash screen.");
                m.Result = (IntPtr)MA_ACTIVATE;
                return;
            }

            base.WndProc(ref m);

            if (m.Msg == WM_NCHITTEST)
            {
                m.Result = (IntPtr)HTCAPTION;
            }
        }*/
        #endregion AllowDragEverywhere
    }
}
