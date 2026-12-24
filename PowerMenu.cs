using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PowerMenuApp
{
    internal enum PowerActionKind
    {
        Shutdown,
        Restart,
        Logoff,
        ScreenOff
    }

    internal sealed class PowerActionItem
    {
        public PowerActionKind Kind { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string ShortcutLabel { get; set; }
        public Color Accent { get; set; }
    }

    internal static class NativeMethods
    {
        public const int WM_SYSCOMMAND = 0x0112;
        public const int SC_MONITORPOWER = 0xF170;
        public const int MONITOR_OFF = 2;

        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 0x0002;

        public const int CS_DROPSHADOW = 0x00020000;
        public const int WS_EX_TOPMOST = 0x00000008;

        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;

        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_SHOW = 5;
        private const byte VK_MENU = 0x12;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetActiveWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        public static bool IsForeground(IntPtr hWnd)
        {
            return hWnd != IntPtr.Zero && GetForegroundWindow() == hWnd;
        }

        public static bool ForceForeground(IntPtr hWnd, bool allowAltFallback)
        {
            if (hWnd == IntPtr.Zero)
                return false;

            try
            {
                ShowWindow(hWnd, SW_SHOW);
                SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);

                if (GetForegroundWindow() == hWnd)
                {
                    SetActiveWindow(hWnd);
                    SetFocus(hWnd);
                    return true;
                }

                // Attempt 1: standard AttachThreadInput + SetForegroundWindow
                TryAttachAndFocus(hWnd);
                if (GetForegroundWindow() == hWnd)
                    return true;

                // Attempt 2: only if Windows' foreground lock rejected Attempt 1 (common with global hotkeys)
                if (allowAltFallback)
                {
                    bool altDown = false;
                    try
                    {
                        keybd_event(VK_MENU, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
                        altDown = true;
                        TryAttachAndFocus(hWnd);
                    }
                    finally
                    {
                        if (altDown)
                        {
                            keybd_event(VK_MENU, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
                        }
                    }
                }

                return GetForegroundWindow() == hWnd;
            }
            catch
            {
                return false;
            }
        }

        private static void TryAttachAndFocus(IntPtr hWnd)
        {
            IntPtr fgWnd = GetForegroundWindow();
            uint fgPid;
            uint fgThread = (fgWnd != IntPtr.Zero) ? GetWindowThreadProcessId(fgWnd, out fgPid) : 0;
            uint myThread = GetCurrentThreadId();
            bool attached = false;

            try
            {
                if (fgThread != 0 && fgThread != myThread)
                {
                    attached = AttachThreadInput(myThread, fgThread, true);
                }

                BringWindowToTop(hWnd);
                SetForegroundWindow(hWnd);
                SetActiveWindow(hWnd);
                SetFocus(hWnd);
            }
            finally
            {
                if (attached)
                {
                    AttachThreadInput(myThread, fgThread, false);
                }
            }
        }

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hWnd);

        public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        public static void EnableDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                    return;
            }
            catch
            {
                // Older Windows version: fall back below
            }

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }

        public static void TurnOffScreen(int delayMs)
        {
            if (delayMs > 0)
            {
                Thread.Sleep(delayMs);
            }

            using (Form dummy = new Form())
            {
                dummy.FormBorderStyle = FormBorderStyle.None;
                dummy.ShowInTaskbar = false;
                dummy.StartPosition = FormStartPosition.Manual;
                dummy.Location = new Point(-32000, -32000);
                dummy.Size = new Size(1, 1);
                dummy.Opacity = 0.0;
                IntPtr handle = dummy.Handle;
                SendMessage(handle, WM_SYSCOMMAND, new IntPtr(SC_MONITORPOWER), new IntPtr(MONITOR_OFF));
            }
        }
    }

    internal sealed class PowerMenuForm : Form
    {
        private static readonly Color BgColor = Color.FromArgb(26, 26, 30);
        private static readonly Color OuterBorderColor = Color.FromArgb(54, 54, 62);
        private static readonly Color DividerColor = Color.FromArgb(42, 42, 48);
        private static readonly Color TitleTextColor = Color.FromArgb(243, 244, 246);
        private static readonly Color SubtitleTextColor = Color.FromArgb(156, 163, 175);
        private static readonly Color MutedTextColor = Color.FromArgb(120, 122, 132);
        private static readonly Color RowIdleBg = Color.FromArgb(34, 34, 40);
        private static readonly Color RowIdleBorder = Color.FromArgb(46, 46, 54);
        private static readonly Color CloseHoverBg = Color.FromArgb(52, 52, 60);

        private readonly PowerActionItem[] _items;
        private readonly bool _forceShutdown;
        private readonly bool _dryRun;

        private int _selectedIndex = 0;
        private int _hoveredIndex = -1;
        private int _pressedIndex = -1;
        private bool _closeHovered = false;
        private bool _closePressed = false;
        private bool _usedDwmRound = false;
        private bool _actionExecuted = false;
        private Point _lastMouseScreenPos;
        private bool _mouseMovedSinceShow = false;
        private Stopwatch _shownWatch;
        private System.Windows.Forms.Timer _focusGuardTimer;
        private bool _focusGuardReclaiming = false;

        private float _scale = 1.0f;

        private Font _headerFont;
        private Font _titleFont;
        private Font _subtitleFont;
        private Font _badgeFont;
        private Font _footerFont;

        private Rectangle _closeRect;
        private Rectangle[] _rowRects;

        public PowerMenuForm(bool forceShutdown, bool dryRun)
        {
            _forceShutdown = forceShutdown;
            _dryRun = dryRun;

            _items = new PowerActionItem[]
            {
                new PowerActionItem
                {
                    Kind = PowerActionKind.Shutdown,
                    Title = "Herunterfahren",
                    Subtitle = forceShutdown ? "Sofort ausschalten (erzwingen)" : "Computer sofort ausschalten",
                    ShortcutLabel = "1",
                    Accent = Color.FromArgb(239, 68, 68)
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.Restart,
                    Title = "Neustarten",
                    Subtitle = forceShutdown ? "Sofort neu starten (erzwingen)" : "Computer sofort neu starten",
                    ShortcutLabel = "2",
                    Accent = Color.FromArgb(245, 158, 11)
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.Logoff,
                    Title = "Abmelden",
                    Subtitle = "Aktuelle Benutzersitzung beenden",
                    ShortcutLabel = "3",
                    Accent = Color.FromArgb(59, 130, 246)
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.ScreenOff,
                    Title = "Bildschirm aus",
                    Subtitle = "Bei Mausbewegung wieder an",
                    ShortcutLabel = "4",
                    Accent = Color.FromArgb(20, 184, 166)
                }
            };

            _rowRects = new Rectangle[_items.Length];

            Text = "Energieoptionen";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            TopMost = true;
            KeyPreview = true;
            BackColor = BgColor;
            DoubleBuffered = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            ApplyDpiLayout(GetInitialScale());
            CenterOnCursorMonitor();
        }

        protected override bool ShowWithoutActivation
        {
            get { return false; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
                cp.ExStyle |= NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            try
            {
                int darkMode = 1;
                NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                int cornerPref = NativeMethods.DWMWCP_ROUND;
                int hr = NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                _usedDwmRound = (hr == 0);
            }
            catch
            {
                _usedDwmRound = false;
            }

            ApplyWindowRegionIfNeeded();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            float actualScale = GetWindowScale();
            if (Math.Abs(actualScale - _scale) > 0.05f)
            {
                ApplyDpiLayout(actualScale);
                CenterOnCursorMonitor();
                ApplyWindowRegionIfNeeded();
            }

            _lastMouseScreenPos = Cursor.Position;
            _mouseMovedSinceShow = false;
            _selectedIndex = 0;
            _shownWatch = Stopwatch.StartNew();

            AcquireFocus(false);
            BeginInvoke(new MethodInvoker(delegate
            {
                if (!IsDisposed && !_actionExecuted)
                {
                    AcquireFocus(true);
                }
            }));

            StartFocusGuard();
            Invalidate();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);

            // Some hotkey launchers reclaim focus shortly after launching the exe.
            // Guard keyboard focus only during the brief startup window.
            if (!_actionExecuted && !_focusGuardReclaiming && _shownWatch != null && _shownWatch.ElapsedMilliseconds < 650)
            {
                _focusGuardReclaiming = true;
                BeginInvoke(new MethodInvoker(delegate
                {
                    try
                    {
                        if (!IsDisposed && Visible && !_actionExecuted && !NativeMethods.IsForeground(Handle))
                        {
                            AcquireFocus(true);
                        }
                    }
                    finally
                    {
                        _focusGuardReclaiming = false;
                    }
                }));
            }
        }

        private void AcquireFocus(bool allowAltFallback)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            BringToFront();
            Activate();
            Focus();
            NativeMethods.ForceForeground(Handle, allowAltFallback);
        }

        private void StartFocusGuard()
        {
            StopFocusGuard();
            _focusGuardTimer = new System.Windows.Forms.Timer();
            _focusGuardTimer.Interval = 60;
            _focusGuardTimer.Tick += delegate
            {
                if (IsDisposed || _actionExecuted || !Visible || _shownWatch == null || _shownWatch.ElapsedMilliseconds > 700)
                {
                    StopFocusGuard();
                    return;
                }

                if (!NativeMethods.IsForeground(Handle))
                {
                    AcquireFocus(true);
                }
            };
            _focusGuardTimer.Start();
        }

        private void StopFocusGuard()
        {
            if (_focusGuardTimer != null)
            {
                _focusGuardTimer.Stop();
                _focusGuardTimer.Dispose();
                _focusGuardTimer = null;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _actionExecuted = true;
            StopFocusGuard();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopFocusGuard();
                DisposeFonts();
            }
            base.Dispose(disposing);
        }

        private void DisposeFonts()
        {
            if (_headerFont != null) { _headerFont.Dispose(); _headerFont = null; }
            if (_titleFont != null) { _titleFont.Dispose(); _titleFont = null; }
            if (_subtitleFont != null) { _subtitleFont.Dispose(); _subtitleFont = null; }
            if (_badgeFont != null) { _badgeFont.Dispose(); _badgeFont = null; }
            if (_footerFont != null) { _footerFont.Dispose(); _footerFont = null; }
        }

        private float GetInitialScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0)
                        return g.DpiX / 96.0f;
                }
            }
            catch
            {
            }
            return 1.0f;
        }

        private float GetWindowScale()
        {
            try
            {
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi > 0)
                    return dpi / 96.0f;
            }
            catch
            {
            }
            return GetInitialScale();
        }

        private int S(float px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void ApplyDpiLayout(float scale)
        {
            _scale = Math.Max(1.0f, Math.Min(3.0f, scale));

            DisposeFonts();
            _headerFont = CreateFont("Segoe UI Semibold", 11.0f, FontStyle.Regular);
            _titleFont = CreateFont("Segoe UI Semibold", 10.5f, FontStyle.Regular);
            _subtitleFont = CreateFont("Segoe UI", 8.5f, FontStyle.Regular);
            _badgeFont = CreateFont("Segoe UI Semibold", 7.8f, FontStyle.Regular);
            _footerFont = CreateFont("Segoe UI", 8.0f, FontStyle.Regular);

            int width = S(396);
            int padX = S(18);
            int headerHeight = S(50);
            int topAfterHeader = headerHeight + S(12);
            int rowHeight = S(62);
            int rowGap = S(8);
            int closeSize = S(30);

            _closeRect = new Rectangle(width - S(12) - closeSize, (headerHeight - closeSize) / 2, closeSize, closeSize);

            int y = topAfterHeader;
            for (int i = 0; i < _items.Length; i++)
            {
                _rowRects[i] = new Rectangle(padX, y, width - padX * 2, rowHeight);
                y += rowHeight + (i < _items.Length - 1 ? rowGap : 0);
            }

            int footerHeight = S(40);
            int totalHeight = y + S(10) + footerHeight;

            ClientSize = new Size(width, totalHeight);
        }

        private static Font CreateFont(string preferredFamily, float sizePt, FontStyle style)
        {
            try
            {
                Font f = new Font(preferredFamily, sizePt, style, GraphicsUnit.Point);
                if (f.Name.Equals(preferredFamily, StringComparison.OrdinalIgnoreCase))
                    return f;
                f.Dispose();
            }
            catch
            {
            }
            return new Font("Segoe UI", sizePt, preferredFamily.Contains("Semibold") ? FontStyle.Bold : style, GraphicsUnit.Point);
        }

        private void ApplyWindowRegionIfNeeded()
        {
            if (_usedDwmRound)
            {
                Region = null;
                return;
            }

            using (GraphicsPath path = CreateRoundedRect(new Rectangle(0, 0, Width, Height), S(12)))
            {
                Region = new Region(path);
            }
        }

        private void CenterOnCursorMonitor()
        {
            Screen screen = Screen.FromPoint(Cursor.Position);
            Rectangle area = screen.WorkingArea;
            Location = new Point(
                area.Left + (area.Width - Width) / 2,
                area.Top + (area.Height - Height) / 2
            );
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Down:
                case Keys.Tab:
                    MoveSelection(1);
                    return true;

                case Keys.Up:
                case (Keys.Shift | Keys.Tab):
                    MoveSelection(-1);
                    return true;

                case Keys.Home:
                    SetSelection(0);
                    return true;

                case Keys.End:
                    // Ignore a stray key-release/repeat right after launch when opened via the "End" hotkey
                    if (_shownWatch != null && _shownWatch.ElapsedMilliseconds < 350)
                        return true;
                    SetSelection(_items.Length - 1);
                    return true;

                case Keys.Enter:
                case Keys.Space:
                    ExecuteAction(_selectedIndex);
                    return true;

                case Keys.Escape:
                    Close();
                    return true;

                case Keys.D1:
                case Keys.NumPad1:
                case Keys.H:
                    SetSelection(0);
                    return true;

                case Keys.D2:
                case Keys.NumPad2:
                case Keys.N:
                    SetSelection(1);
                    return true;

                case Keys.D3:
                case Keys.NumPad3:
                case Keys.A:
                    SetSelection(2);
                    return true;

                case Keys.D4:
                case Keys.NumPad4:
                case Keys.B:
                case Keys.S:
                    SetSelection(3);
                    return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void MoveSelection(int delta)
        {
            int next = (_selectedIndex + delta + _items.Length) % _items.Length;
            SetSelection(next);
        }

        private void SetSelection(int index)
        {
            if (index >= 0 && index < _items.Length && index != _selectedIndex)
            {
                _selectedIndex = index;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            Point screenPos = PointToScreen(e.Location);
            if (!_mouseMovedSinceShow)
            {
                if (Math.Abs(screenPos.X - _lastMouseScreenPos.X) <= 2 &&
                    Math.Abs(screenPos.Y - _lastMouseScreenPos.Y) <= 2)
                {
                    return;
                }
                _mouseMovedSinceShow = true;
            }
            _lastMouseScreenPos = screenPos;

            bool closeHit = _closeRect.Contains(e.Location);
            int rowHit = HitTestRow(e.Location);

            bool changed = false;
            if (closeHit != _closeHovered)
            {
                _closeHovered = closeHit;
                changed = true;
            }

            if (rowHit != _hoveredIndex)
            {
                _hoveredIndex = rowHit;
                if (rowHit >= 0)
                {
                    _selectedIndex = rowHit;
                }
                changed = true;
            }

            Cursor = (closeHit || rowHit >= 0) ? Cursors.Hand : Cursors.Default;

            if (changed)
                Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_closeHovered || _hoveredIndex != -1)
            {
                _closeHovered = false;
                _hoveredIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            if (_closeRect.Contains(e.Location))
            {
                _closePressed = true;
                Invalidate();
                return;
            }

            int rowHit = HitTestRow(e.Location);
            if (rowHit >= 0)
            {
                _pressedIndex = rowHit;
                _selectedIndex = rowHit;
                Invalidate();
                return;
            }

            // Allow dragging the window from the header or empty background
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left)
                return;

            if (_closePressed)
            {
                _closePressed = false;
                if (_closeRect.Contains(e.Location))
                {
                    Close();
                    return;
                }
                Invalidate();
            }

            if (_pressedIndex >= 0)
            {
                int pressed = _pressedIndex;
                _pressedIndex = -1;
                int released = HitTestRow(e.Location);
                if (released == pressed)
                {
                    ExecuteAction(pressed);
                    return;
                }
                Invalidate();
            }
        }

        private int HitTestRow(Point p)
        {
            for (int i = 0; i < _rowRects.Length; i++)
            {
                if (_rowRects[i].Contains(p))
                    return i;
            }
            return -1;
        }

        private void ExecuteAction(int index)
        {
            if (_actionExecuted || index < 0 || index >= _items.Length)
                return;

            _actionExecuted = true;
            StopFocusGuard();
            PowerActionItem item = _items[index];

            string shutdownFlags = _forceShutdown ? "/f /t 0" : "/t 0";

            if (_dryRun)
            {
                string detail;
                switch (item.Kind)
                {
                    case PowerActionKind.Shutdown:
                        detail = "shutdown.exe /s " + shutdownFlags;
                        break;
                    case PowerActionKind.Restart:
                        detail = "shutdown.exe /r " + shutdownFlags;
                        break;
                    case PowerActionKind.Logoff:
                        detail = "shutdown.exe /l";
                        break;
                    case PowerActionKind.ScreenOff:
                        detail = "SC_MONITORPOWER = 2 (Monitor aus)";
                        break;
                    default:
                        detail = "";
                        break;
                }

                MessageBox.Show(
                    this,
                    "Testmodus aktiv — es wurde nichts ausgeführt.\n\nAktion: " + item.Title + "\nBefehl: " + detail,
                    "Energieoptionen (Testmodus)",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                Close();
                return;
            }

            Hide();

            try
            {
                switch (item.Kind)
                {
                    case PowerActionKind.Shutdown:
                        RunShutdown("/s " + shutdownFlags);
                        break;

                    case PowerActionKind.Restart:
                        RunShutdown("/r " + shutdownFlags);
                        break;

                    case PowerActionKind.Logoff:
                        RunShutdown("/l");
                        break;

                    case PowerActionKind.ScreenOff:
                        // Short delay prevents key-up / mouse-up from immediately waking the monitor
                        NativeMethods.TurnOffScreen(450);
                        break;
                }
            }
            catch (Exception ex)
            {
                Show();
                _actionExecuted = false;
                MessageBox.Show(
                    this,
                    "Aktion konnte nicht ausgeführt werden:\n" + ex.Message,
                    "Fehler",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }

            Close();
        }

        private static void RunShutdown(string arguments)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "shutdown.exe",
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false
            };
            Process.Start(psi);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            g.Clear(BgColor);

            // Header title
            Rectangle headerTextRect = new Rectangle(S(20), S(1), Width - S(72), S(49));
            using (Brush titleBrush = new SolidBrush(TitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Near })
            {
                g.DrawString(_dryRun ? "Energieoptionen (Test)" : "Energieoptionen", _headerFont, titleBrush, headerTextRect, sf);
            }

            // Subtle header divider
            using (Pen divPen = new Pen(DividerColor, 1f))
            {
                g.DrawLine(divPen, S(18), S(50), Width - S(18), S(50));
            }

            // Close button
            DrawCloseButton(g);

            // Action rows
            for (int i = 0; i < _items.Length; i++)
            {
                DrawActionRow(g, _rowRects[i], _items[i], i == _selectedIndex, i == _pressedIndex);
            }

            // Footer hints
            Rectangle footerRect = new Rectangle(S(14), Height - S(36), Width - S(28), S(28));
            using (Brush footerBrush = new SolidBrush(MutedTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                g.DrawString("↑↓ Auswählen   ·   Enter Ausführen   ·   Esc Abbrechen", _footerFont, footerBrush, footerRect, sf);
            }

            // Outer border
            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            int outerRadius = _usedDwmRound ? S(8) : S(12);
            using (GraphicsPath borderPath = CreateRoundedRect(borderRect, outerRadius))
            using (Pen borderPen = new Pen(OuterBorderColor, 1f))
            {
                g.DrawPath(borderPen, borderPath);
            }
        }

        private void DrawCloseButton(Graphics g)
        {
            if (_closeHovered || _closePressed)
            {
                Color bg = _closePressed ? Color.FromArgb(64, 64, 74) : CloseHoverBg;
                using (GraphicsPath path = CreateRoundedRect(_closeRect, S(7)))
                using (Brush b = new SolidBrush(bg))
                {
                    g.FillPath(b, path);
                }
            }

            Color xColor = _closeHovered ? TitleTextColor : MutedTextColor;
            int cx = _closeRect.Left + _closeRect.Width / 2;
            int cy = _closeRect.Top + _closeRect.Height / 2;
            int half = S(5);
            using (Pen p = new Pen(xColor, Math.Max(1.4f, 1.5f * _scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - half, cy - half, cx + half, cy + half);
                g.DrawLine(p, cx + half, cy - half, cx - half, cy + half);
            }
        }

        private void DrawActionRow(Graphics g, Rectangle rect, PowerActionItem item, bool isSelected, bool isPressed)
        {
            int radius = S(10);
            Color fill;
            Color border;
            float borderWidth;

            if (isSelected)
            {
                int tintAlpha = isPressed ? 48 : 34;
                fill = BlendColors(RowIdleBg, item.Accent, tintAlpha / 255f);
                border = Color.FromArgb(isPressed ? 235 : 200, item.Accent.R, item.Accent.G, item.Accent.B);
                borderWidth = Math.Max(1.4f, 1.5f * _scale);
            }
            else
            {
                fill = RowIdleBg;
                border = RowIdleBorder;
                borderWidth = 1f;
            }

            using (GraphicsPath rowPath = CreateRoundedRect(rect, radius))
            {
                using (Brush fillBrush = new SolidBrush(fill))
                {
                    g.FillPath(fillBrush, rowPath);
                }
                using (Pen borderPen = new Pen(border, borderWidth))
                {
                    g.DrawPath(borderPen, rowPath);
                }
            }

            // Icon badge container
            int iconBoxSize = S(38);
            Rectangle iconBox = new Rectangle(
                rect.Left + S(12),
                rect.Top + (rect.Height - iconBoxSize) / 2,
                iconBoxSize,
                iconBoxSize
            );

            Color iconBg = isSelected
                ? Color.FromArgb(46, item.Accent.R, item.Accent.G, item.Accent.B)
                : Color.FromArgb(46, 46, 54);
            Color iconColor = isSelected ? item.Accent : Color.FromArgb(196, 200, 210);

            using (GraphicsPath iconPath = CreateRoundedRect(iconBox, S(9)))
            using (Brush iconBgBrush = new SolidBrush(iconBg))
            {
                g.FillPath(iconBgBrush, iconPath);
            }

            DrawActionIcon(g, item.Kind, iconBox, iconColor);

            // Right-aligned key badge
            string badgeText = isSelected ? "Enter" : item.ShortcutLabel;
            SizeF badgeSize = g.MeasureString(badgeText, _badgeFont);
            int badgeW = Math.Max(S(24), (int)Math.Ceiling(badgeSize.Width) + S(14));
            int badgeH = S(22);
            Rectangle badgeRect = new Rectangle(
                rect.Right - S(12) - badgeW,
                rect.Top + (rect.Height - badgeH) / 2,
                badgeW,
                badgeH
            );

            Color badgeBg = isSelected
                ? Color.FromArgb(52, item.Accent.R, item.Accent.G, item.Accent.B)
                : Color.FromArgb(44, 44, 52);
            Color badgeBorder = isSelected
                ? Color.FromArgb(120, item.Accent.R, item.Accent.G, item.Accent.B)
                : Color.FromArgb(62, 62, 72);
            Color badgeFg = isSelected ? TitleTextColor : MutedTextColor;

            using (GraphicsPath badgePath = CreateRoundedRect(badgeRect, S(6)))
            {
                using (Brush b = new SolidBrush(badgeBg))
                    g.FillPath(b, badgePath);
                using (Pen p = new Pen(badgeBorder, 1f))
                    g.DrawPath(p, badgePath);
            }

            using (Brush fg = new SolidBrush(badgeFg))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(badgeText, _badgeFont, fg, badgeRect, sf);
            }

            // Title & subtitle text
            int textLeft = iconBox.Right + S(14);
            int textWidth = badgeRect.Left - S(10) - textLeft;
            Rectangle titleRect = new Rectangle(textLeft, rect.Top + S(11), textWidth, S(22));
            Rectangle subRect = new Rectangle(textLeft, rect.Top + S(32), textWidth, S(18));

            using (Brush tb = new SolidBrush(isSelected ? Color.White : TitleTextColor))
            using (Brush sb = new SolidBrush(isSelected ? Color.FromArgb(200, 206, 216) : SubtitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(item.Title, _titleFont, tb, titleRect, sf);
                g.DrawString(item.Subtitle, _subtitleFont, sb, subRect, sf);
            }
        }

        private void DrawActionIcon(Graphics g, PowerActionKind kind, Rectangle box, Color color)
        {
            float cx = box.Left + box.Width / 2f;
            float cy = box.Top + box.Height / 2f;
            float r = S(8.5f);
            float penWidth = Math.Max(1.8f, 2.0f * _scale);

            using (Pen pen = new Pen(color, penWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (kind)
                {
                    case PowerActionKind.Shutdown:
                        // Open circle + top vertical stem
                        g.DrawArc(pen, cx - r, cy - r + S(1), r * 2, r * 2, -52f, 284f);
                        g.DrawLine(pen, cx, cy - r - S(1), cx, cy + S(0.5f));
                        break;

                    case PowerActionKind.Restart:
                        // Classic clockwise circular refresh arrow ending at 270° (top), pointing right into the gap
                        g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, -25f, 295f);
                        float ax = cx;
                        float ay = cy - r;
                        float ahLen = S(4.2f);
                        float ahWid = S(3.2f);
                        g.DrawLine(pen, ax, ay, ax - ahLen, ay - ahWid);
                        g.DrawLine(pen, ax, ay, ax - ahLen, ay + ahWid);
                        break;

                    case PowerActionKind.Logoff:
                        // Left bracket/door + right arrow
                        float left = cx - S(8);
                        float top = cy - S(7.5f);
                        float bottom = cy + S(7.5f);
                        float midX = cx - S(1);
                        g.DrawLine(pen, midX, top, left, top);
                        g.DrawLine(pen, left, top, left, bottom);
                        g.DrawLine(pen, left, bottom, midX, bottom);

                        float arrowLeft = cx - S(2.5f);
                        float arrowRight = cx + S(8.5f);
                        float ah = S(4.2f);
                        g.DrawLine(pen, arrowLeft, cy, arrowRight, cy);
                        g.DrawLine(pen, arrowRight - ah, cy - ah, arrowRight, cy);
                        g.DrawLine(pen, arrowRight - ah, cy + ah, arrowRight, cy);
                        break;

                    case PowerActionKind.ScreenOff:
                        // Monitor frame + stand + subtle diagonal slash
                        float mw = S(18);
                        float mh = S(12.5f);
                        RectangleF screenRect = new RectangleF(cx - mw / 2f, cy - mh / 2f - S(2), mw, mh);
                        using (GraphicsPath mp = CreateRoundedRectF(screenRect, S(2.5f)))
                        {
                            g.DrawPath(pen, mp);
                        }
                        g.DrawLine(pen, cx, screenRect.Bottom, cx, screenRect.Bottom + S(3.5f));
                        g.DrawLine(pen, cx - S(4.5f), screenRect.Bottom + S(3.5f), cx + S(4.5f), screenRect.Bottom + S(3.5f));
                        // Slash across monitor
                        g.DrawLine(pen, screenRect.Left + S(2), screenRect.Bottom - S(1.5f), screenRect.Right - S(2), screenRect.Top + S(1.5f));
                        break;
                }
            }
        }

        private static Color BlendColors(Color baseColor, Color overlay, float amount)
        {
            int r = (int)Math.Round(baseColor.R + (overlay.R - baseColor.R) * amount);
            int g = (int)Math.Round(baseColor.G + (overlay.G - baseColor.G) * amount);
            int b = (int)Math.Round(baseColor.B + (overlay.B - baseColor.B) * amount);
            return Color.FromArgb(ClampByte(r), ClampByte(g), ClampByte(b));
        }

        private static int ClampByte(int value)
        {
            if (value < 0) return 0;
            if (value > 255) return 255;
            return value;
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            return CreateRoundedRectF(new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), radius);
        }

        private static GraphicsPath CreateRoundedRectF(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;

            if (d <= 0.1f)
            {
                path.AddRectangle(bounds);
                path.CloseFigure();
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool screenOffOnly = false;
            bool forceShutdown = false;
            bool dryRun = false;
            bool showHelp = false;

            if (args != null)
            {
                foreach (string raw in args)
                {
                    if (string.IsNullOrEmpty(raw))
                        continue;

                    string arg = raw.Trim().ToLowerInvariant();
                    switch (arg)
                    {
                        case "--screen-off":
                        case "/screen-off":
                        case "--screen":
                        case "/screen":
                        case "-s":
                        case "screenoff":
                        case "screen-off":
                        case "--monitor-off":
                        case "/monitor-off":
                            screenOffOnly = true;
                            break;

                        case "--force":
                        case "/f":
                        case "-f":
                            forceShutdown = true;
                            break;

                        case "--dry-run":
                        case "--test":
                        case "/test":
                            dryRun = true;
                            break;

                        case "--help":
                        case "-h":
                        case "/?":
                        case "/h":
                            showHelp = true;
                            break;
                    }
                }
            }

            if (showHelp)
            {
                MessageBox.Show(
                    "PowerMenu.exe — Energieoptionen\n\n" +
                    "Ohne Argumente:\n" +
                    "  Öffnet das Auswahlfenster (Herunterfahren ist vorbelegt).\n" +
                    "  • Pfeil ↑ / ↓  : Auswahl wechseln\n" +
                    "  • Enter        : Ausgewählte Aktion sofort ausführen\n" +
                    "  • 1 / 2 / 3 / 4: Direkt auswählen\n" +
                    "  • Esc          : Abbrechen / Fenster schließen\n\n" +
                    "Optionale Parameter:\n" +
                    "  --screen-off   Schaltet den Bildschirm sofort aus (ohne Fenster)\n" +
                    "                 (wacht bei Mausbewegung wieder auf)\n" +
                    "  --force        Erzwingt das Schließen offener Programme (/f)\n" +
                    "  --dry-run      Testmodus (führt keine echte Aktion aus)\n" +
                    "  --help         Zeigt diese Hilfe an",
                    "PowerMenu.exe — Hilfe",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                return 0;
            }

            if (screenOffOnly)
            {
                if (dryRun)
                {
                    MessageBox.Show(
                        "Testmodus aktiv — Bildschirm würde jetzt ausgeschaltet (SC_MONITORPOWER = 2).",
                        "PowerMenu.exe (Testmodus)",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );
                    return 0;
                }

                NativeMethods.TurnOffScreen(350);
                return 0;
            }

            NativeMethods.EnableDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PowerMenuForm(forceShutdown, dryRun));
            return 0;
        }
    }
}
