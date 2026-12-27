using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RedNight
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MAGCOLOREFFECT
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
        public float[] transform;
    }

    internal static class NativeMethods
    {
        [DllImport("Magnification.dll", CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        public static extern bool MagInitialize();

        [DllImport("Magnification.dll", CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        public static extern bool MagUninitialize();

        [DllImport("Magnification.dll", CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        public static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT pEffect);
    }

    public sealed class MainForm : Form
    {
        private readonly Button _toggleButton;
        private readonly TrackBar _intensitySlider;
        private readonly Label _statusLabel;
        private readonly Label _intensityLabel;
        private readonly PictureBox _creditLogo;
        private readonly Label _creditLabel;
        private bool _magReady;
        private bool _enabled;

        public MainForm()
        {
            Text = "Red Night";
            Size = new Size(340, 208);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(20, 10, 10);
            ForeColor = Color.FromArgb(235, 90, 80);

            Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (appIcon != null)
            {
                Icon = appIcon;
            }

            _statusLabel = new Label
            {
                Text = "Filter: OFF (Normal)",
                Location = new Point(20, 16),
                Size = new Size(290, 24),
                Font = new Font("Segoe UI", 11, FontStyle.Bold)
            };

            _toggleButton = new Button
            {
                Text = "Enable Red Night Filter",
                Location = new Point(20, 48),
                Size = new Size(284, 42),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(90, 18, 18),
                ForeColor = Color.FromArgb(255, 140, 130),
                Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };
            _toggleButton.FlatAppearance.BorderColor = Color.FromArgb(180, 45, 45);
            _toggleButton.Click += delegate { ToggleFilter(); };

            _intensityLabel = new Label
            {
                Text = "Red Gain: 85%",
                Location = new Point(20, 108),
                Size = new Size(105, 22),
                Font = new Font("Segoe UI", 9)
            };

            _intensitySlider = new TrackBar
            {
                Location = new Point(126, 104),
                Size = new Size(178, 28),
                BackColor = BackColor,
                TickStyle = TickStyle.None,
                Minimum = 20,
                Maximum = 100,
                Value = 85
            };
            _intensitySlider.ValueChanged += delegate
            {
                _intensityLabel.Text = string.Format("Red Gain: {0}%", _intensitySlider.Value);
                if (_enabled) ApplyCurrentEffect();
            };

            _creditLogo = new PictureBox
            {
                Location = new Point(78, 145),
                Size = new Size(16, 16),
                BackColor = BackColor
            };
            _creditLogo.Paint += PaintGeminiSparkle;

            _creditLabel = new Label
            {
                Text = "Built with Google Gemini",
                Location = new Point(98, 144),
                Size = new Size(165, 18),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(125, 42, 38),
                Font = new Font("Segoe UI", 8, FontStyle.Italic)
            };

            Controls.Add(_statusLabel);
            Controls.Add(_toggleButton);
            Controls.Add(_intensityLabel);
            Controls.Add(_intensitySlider);
            Controls.Add(_creditLogo);
            Controls.Add(_creditLabel);

            _magReady = NativeMethods.MagInitialize();
            if (!_magReady)
            {
                _toggleButton.Enabled = false;
                _statusLabel.Text = "Magnification API unavailable (WDDM required)";
            }
        }

        private static void PaintGeminiSparkle(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float w = _staticWidth();
            PointF top = new PointF(w * 0.5f, w * 0.06f);
            PointF right = new PointF(w * 0.94f, w * 0.5f);
            PointF bottom = new PointF(w * 0.5f, w * 0.94f);
            PointF left = new PointF(w * 0.06f, w * 0.5f);
            PointF center = new PointF(w * 0.5f, w * 0.5f);

            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddBezier(top, center, center, right);
                path.AddBezier(right, center, center, bottom);
                path.AddBezier(bottom, center, center, left);
                path.AddBezier(left, center, center, top);
                path.CloseFigure();

                using (SolidBrush brush = new SolidBrush(Color.FromArgb(165, 58, 52)))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        private static float _staticWidth()
        {
            return 16f;
        }

        private void ToggleFilter()
        {
            _enabled = !_enabled;
            ApplyCurrentEffect();
        }

        private void ApplyCurrentEffect()
        {
            if (!_magReady) return;

            MAGCOLOREFFECT effect = _enabled
                ? CreateMonochromeRedMatrix(_intensitySlider.Value / 100f)
                : CreateIdentityMatrix();

            if (!NativeMethods.MagSetFullscreenColorEffect(ref effect))
            {
                _enabled = false;
                MessageBox.Show(
                    "Failed to apply the fullscreen color effect. Check that Desktop Composition / WDDM is active.",
                    "Red Night",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }

            UpdateUi();
        }

        private void UpdateUi()
        {
            _statusLabel.Text = _enabled
                ? string.Format("Filter: ON ({0}% red)", _intensitySlider.Value)
                : "Filter: OFF (Normal)";
            _toggleButton.Text = _enabled ? "Disable Red Night Filter" : "Enable Red Night Filter";
            _toggleButton.BackColor = _enabled
                ? Color.FromArgb(145, 22, 22)
                : Color.FromArgb(90, 18, 18);
        }

        // Step 1: Luma weights (0.299, 0.587, 0.114) convert to monochrome.
        // Step 2: Only the red column receives luminance; green and blue are 0.
        private static MAGCOLOREFFECT CreateMonochromeRedMatrix(float redGain)
        {
            return new MAGCOLOREFFECT
            {
                transform = new[]
                {
                    0.299f * redGain, 0.0f, 0.0f, 0.0f, 0.0f,
                    0.587f * redGain, 0.0f, 0.0f, 0.0f, 0.0f,
                    0.114f * redGain, 0.0f, 0.0f, 0.0f, 0.0f,
                    0.0f,             0.0f, 0.0f, 1.0f, 0.0f,
                    0.0f,             0.0f, 0.0f, 0.0f, 1.0f
                }
            };
        }

        private static MAGCOLOREFFECT CreateIdentityMatrix()
        {
            return new MAGCOLOREFFECT
            {
                transform = new[]
                {
                    1.0f, 0.0f, 0.0f, 0.0f, 0.0f,
                    0.0f, 1.0f, 0.0f, 0.0f, 0.0f,
                    0.0f, 0.0f, 1.0f, 0.0f, 0.0f,
                    0.0f, 0.0f, 0.0f, 1.0f, 0.0f,
                    0.0f, 0.0f, 0.0f, 0.0f, 1.0f
                }
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_magReady)
            {
                if (_enabled)
                {
                    var identity = CreateIdentityMatrix();
                    NativeMethods.MagSetFullscreenColorEffect(ref identity);
                }
                NativeMethods.MagUninitialize();
                _magReady = false;
            }
            base.OnFormClosing(e);
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}