using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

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
        public const int WM_HOTKEY = 0x0312;

        public const int CS_DROPSHADOW = 0x00020000;
        public const int WS_EX_TOPMOST = 0x00000008;

        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWCP_ROUND = 2;
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        public const int MOD_NONE = 0x0000;
        public const int MOD_ALT = 0x0001;
        public const int MOD_CONTROL = 0x0002;
        public const int MOD_SHIFT = 0x0004;
        public const int MOD_WIN = 0x0008;
        public const int MOD_NOREPEAT = 0x4000;

        public const int VK_CONTROL = 0x11;
        public const int VK_SHIFT = 0x10;
        public const int VK_MENU = 0x12;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;

        public const int ERROR_HOTKEY_ALREADY_REGISTERED = 1409;

        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_SHOW = 5;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        public static readonly uint WM_POWERMENU_SHOW = RegisterWindowMessage("PowerMenu_ShowWindow_v1");

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern uint RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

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
            }

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }
        }

        public static bool IsKeyDown(int vKey)
        {
            return (GetAsyncKeyState(vKey) & 0x8000) != 0;
        }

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
                        keybd_event((byte)VK_MENU, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
                        altDown = true;
                        TryAttachAndFocus(hWnd);
                    }
                    finally
                    {
                        if (altDown)
                        {
                            keybd_event((byte)VK_MENU, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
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

    internal static class UiTheme
    {
        public static readonly Color BgColor = Color.FromArgb(26, 26, 30);
        public static readonly Color OuterBorderColor = Color.FromArgb(54, 54, 62);
        public static readonly Color DividerColor = Color.FromArgb(42, 42, 48);
        public static readonly Color TitleTextColor = Color.FromArgb(243, 244, 246);
        public static readonly Color SubtitleTextColor = Color.FromArgb(156, 163, 175);
        public static readonly Color MutedTextColor = Color.FromArgb(120, 122, 132);
        public static readonly Color CardBg = Color.FromArgb(34, 34, 40);
        public static readonly Color CardBorder = Color.FromArgb(46, 46, 54);
        public static readonly Color ButtonHoverBg = Color.FromArgb(52, 52, 60);
        public static readonly Color ButtonPressedBg = Color.FromArgb(64, 64, 74);
        public static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        public static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        public static readonly Color AccentRed = Color.FromArgb(239, 68, 68);
        public static readonly Color AccentTeal = Color.FromArgb(20, 184, 166);

        public static float GetInitialScale()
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

        public static float GetWindowScale(IntPtr hWnd)
        {
            try
            {
                uint dpi = NativeMethods.GetDpiForWindow(hWnd);
                if (dpi > 0)
                    return dpi / 96.0f;
            }
            catch
            {
            }
            return GetInitialScale();
        }

        public static Font CreateFont(string preferredFamily, float sizePt, FontStyle style)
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

        public static bool ApplyDwmRounding(IntPtr handle)
        {
            try
            {
                int darkMode = 1;
                NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                int cornerPref = NativeMethods.DWMWCP_ROUND;
                int hr = NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                return hr == 0;
            }
            catch
            {
                return false;
            }
        }

        public static Color BlendColors(Color baseColor, Color overlay, float amount)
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

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            return CreateRoundedRectF(new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), radius);
        }

        public static GraphicsPath CreateRoundedRectF(RectangleF bounds, float radius)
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

        public static void DrawCloseIcon(Graphics g, Rectangle rect, float scale, bool hovered, bool pressed)
        {
            if (hovered || pressed)
            {
                Color bg = pressed ? ButtonPressedBg : ButtonHoverBg;
                using (GraphicsPath path = CreateRoundedRect(rect, (int)Math.Round(7 * scale)))
                using (Brush b = new SolidBrush(bg))
                {
                    g.FillPath(b, path);
                }
            }

            Color xColor = hovered ? TitleTextColor : MutedTextColor;
            int cx = rect.Left + rect.Width / 2;
            int cy = rect.Top + rect.Height / 2;
            int half = (int)Math.Round(5 * scale);
            using (Pen p = new Pen(xColor, Math.Max(1.4f, 1.5f * scale)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - half, cy - half, cx + half, cy + half);
                g.DrawLine(p, cx + half, cy - half, cx - half, cy + half);
            }
        }

        public static void DrawGearIcon(Graphics g, Rectangle rect, float scale, bool hovered, bool pressed)
        {
            if (hovered || pressed)
            {
                Color bg = pressed ? ButtonPressedBg : ButtonHoverBg;
                using (GraphicsPath path = CreateRoundedRect(rect, (int)Math.Round(7 * scale)))
                using (Brush b = new SolidBrush(bg))
                {
                    g.FillPath(b, path);
                }
            }

            Color color = hovered ? TitleTextColor : MutedTextColor;
            float cx = rect.Left + rect.Width / 2f;
            float cy = rect.Top + rect.Height / 2f;
            float outerR = 7.4f * scale;
            float midR = 5.4f * scale;
            float innerR = 2.6f * scale;

            // 8 rounded gear teeth around a crisp ring
            const int teeth = 8;
            using (GraphicsPath gp = new GraphicsPath())
            {
                List<PointF> pts = new List<PointF>();
                double step = (Math.PI * 2.0) / teeth;
                for (int i = 0; i < teeth; i++)
                {
                    double a = i * step;
                    pts.Add(PointOnCircle(cx, cy, midR, a - step * 0.24));
                    pts.Add(PointOnCircle(cx, cy, outerR, a - step * 0.14));
                    pts.Add(PointOnCircle(cx, cy, outerR, a + step * 0.14));
                    pts.Add(PointOnCircle(cx, cy, midR, a + step * 0.24));
                }
                gp.AddPolygon(pts.ToArray());

                using (Brush b = new SolidBrush(color))
                {
                    g.FillPath(b, gp);
                }
            }

            using (Brush hole = new SolidBrush(hovered || pressed ? (pressed ? ButtonPressedBg : ButtonHoverBg) : BgColor))
            {
                g.FillEllipse(hole, cx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
            }
        }

        private static PointF PointOnCircle(float cx, float cy, float r, double angleRad)
        {
            return new PointF(cx + (float)(r * Math.Cos(angleRad)), cy + (float)(r * Math.Sin(angleRad)));
        }
    }

    internal sealed class AppSettings
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "PowerMenu";

        public const int DefaultModifiers = NativeMethods.MOD_NONE;
        public const Keys DefaultKey = Keys.Home;

        public int HotkeyModifiers { get; set; }
        public Keys HotkeyKey { get; set; }
        public bool BackgroundEnabled { get; set; }

        public AppSettings()
        {
            HotkeyModifiers = DefaultModifiers;
            HotkeyKey = DefaultKey;
            BackgroundEnabled = true;
        }

        public static string SettingsDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "PowerMenu"
                );
            }
        }

        public static string SettingsFilePath
        {
            get
            {
                return Path.Combine(SettingsDirectory, "settings.ini");
            }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path))
                    return s;

                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    if (string.IsNullOrEmpty(raw))
                        continue;

                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;

                    string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = line.Substring(eq + 1).Trim();

                    int intVal;
                    bool boolVal;
                    switch (k)
                    {
                        case "hotkey_modifiers":
                            if (int.TryParse(v, out intVal))
                            {
                                s.HotkeyModifiers = intVal & (NativeMethods.MOD_ALT | NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT | NativeMethods.MOD_WIN);
                            }
                            break;

                        case "hotkey_key":
                            if (int.TryParse(v, out intVal) && intVal > 0 && intVal < 255)
                            {
                                s.HotkeyKey = (Keys)intVal;
                            }
                            break;

                        case "background_enabled":
                            if (bool.TryParse(v, out boolVal))
                            {
                                s.BackgroundEnabled = boolVal;
                            }
                            break;
                    }
                }
            }
            catch
            {
            }

            if (s.HotkeyKey == Keys.None || IsModifierOnlyKey(s.HotkeyKey))
            {
                s.HotkeyModifiers = DefaultModifiers;
                s.HotkeyKey = DefaultKey;
            }

            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(SettingsDirectory);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# PowerMenu Einstellungen");
            sb.AppendLine("hotkey_modifiers=" + HotkeyModifiers);
            sb.AppendLine("hotkey_key=" + ((int)HotkeyKey));
            sb.AppendLine("background_enabled=" + (BackgroundEnabled ? "true" : "false"));
            File.WriteAllText(SettingsFilePath, sb.ToString(), new UTF8Encoding(false));
        }

        public static bool GetAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null)
                        return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetAutoStartEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
            {
                if (key == null)
                    return;

                if (enabled)
                {
                    string cmd = "\"" + Application.ExecutablePath + "\" --background";
                    key.SetValue(RunValueName, cmd, RegistryValueKind.String);
                }
                else
                {
                    if (key.GetValue(RunValueName) != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
        }

        public string HotkeyDisplayText
        {
            get { return FormatHotkey(HotkeyModifiers, HotkeyKey); }
        }

        public static bool IsModifierOnlyKey(Keys key)
        {
            switch (key)
            {
                case Keys.None:
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.LWin:
                case Keys.RWin:
                case Keys.Control:
                case Keys.Shift:
                case Keys.Alt:
                    return true;
                default:
                    return false;
            }
        }

        public static int ReadCurrentModifiers()
        {
            int mods = 0;
            if (NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL))
                mods |= NativeMethods.MOD_CONTROL;
            if (NativeMethods.IsKeyDown(NativeMethods.VK_MENU))
                mods |= NativeMethods.MOD_ALT;
            if (NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT))
                mods |= NativeMethods.MOD_SHIFT;
            if (NativeMethods.IsKeyDown(NativeMethods.VK_LWIN) || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN))
                mods |= NativeMethods.MOD_WIN;
            return mods;
        }

        public static string FormatHotkey(int modifiers, Keys key)
        {
            List<string> parts = new List<string>();
            if ((modifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Strg");
            if ((modifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Umschalt");
            if ((modifiers & NativeMethods.MOD_WIN) != 0) parts.Add("Win");
            parts.Add(FormatKeyName(key));
            return string.Join(" + ", parts.ToArray());
        }

        public static string FormatKeyName(Keys key)
        {
            switch (key)
            {
                case Keys.Home: return "Pos1";
                case Keys.End: return "Ende";
                case Keys.PageUp: return "Bild ↑";
                case Keys.PageDown: return "Bild ↓";
                case Keys.Insert: return "Einfg";
                case Keys.Delete: return "Entf";
                case Keys.Space: return "Leertaste";
                case Keys.Back: return "Rücktaste";
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.Tab: return "Tab";
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Pause: return "Pause";
                case Keys.PrintScreen: return "Druck";
                case Keys.Scroll: return "Rollen";
                case Keys.Capital: return "Feststell";
                case Keys.NumLock: return "Num";
                case Keys.D0: return "0";
                case Keys.D1: return "1";
                case Keys.D2: return "2";
                case Keys.D3: return "3";
                case Keys.D4: return "4";
                case Keys.D5: return "5";
                case Keys.D6: return "6";
                case Keys.D7: return "7";
                case Keys.D8: return "8";
                case Keys.D9: return "9";
                case Keys.NumPad0: return "Num 0";
                case Keys.NumPad1: return "Num 1";
                case Keys.NumPad2: return "Num 2";
                case Keys.NumPad3: return "Num 3";
                case Keys.NumPad4: return "Num 4";
                case Keys.NumPad5: return "Num 5";
                case Keys.NumPad6: return "Num 6";
                case Keys.NumPad7: return "Num 7";
                case Keys.NumPad8: return "Num 8";
                case Keys.NumPad9: return "Num 9";
                case Keys.Oemplus: return "+";
                case Keys.OemMinus: return "-";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.Oemtilde: return "Ö";
                case Keys.Oem1: return "Ü";
                case Keys.Oem7: return "Ä";
                case Keys.OemOpenBrackets: return "ß";
                default: return key.ToString();
            }
        }
    }

    internal static class AdminHelper
    {
        public const string TaskName = "PowerMenu";

        public static bool IsRunningAsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsAdminTaskInstalled()
        {
            string output;
            return RunSchtasks("/Query /TN \"" + TaskName + "\"", out output) == 0;
        }

        public static bool GetEffectiveAutoStartEnabled()
        {
            if (IsAdminTaskInstalled())
            {
                string xml;
                if (RunSchtasks("/Query /TN \"" + TaskName + "\" /XML", out xml) == 0 && !string.IsNullOrEmpty(xml))
                {
                    int idx = xml.IndexOf("<LogonTrigger", StringComparison.OrdinalIgnoreCase);
                    if (idx >= 0)
                    {
                        int endIdx = xml.IndexOf("</LogonTrigger>", idx, StringComparison.OrdinalIgnoreCase);
                        string section = endIdx > idx ? xml.Substring(idx, endIdx - idx) : xml.Substring(idx);
                        if (section.IndexOf("<Enabled>false</Enabled>", StringComparison.OrdinalIgnoreCase) >= 0)
                            return false;
                        return true;
                    }
                    return false;
                }
            }

            return AppSettings.GetAutoStartEnabled();
        }

        public static string BuildTaskXml(string exePath, bool withLogonTrigger, string userSid)
        {
            string escapedExe = SecurityElement.Escape(exePath);
            string escapedSid = SecurityElement.Escape(userSid);
            string enabledText = withLogonTrigger ? "true" : "false";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-16\"?>");
            sb.AppendLine("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">");
            sb.AppendLine("  <RegistrationInfo>");
            sb.AppendLine("    <Description>PowerMenu Hintergrunddienst (mit Admin-Rechten, damit der Hotkey auch über Task Manager und Admin-Apps funktioniert).</Description>");
            sb.AppendLine("  </RegistrationInfo>");
            sb.AppendLine("  <Triggers>");
            sb.AppendLine("    <LogonTrigger>");
            sb.AppendLine("      <Enabled>" + enabledText + "</Enabled>");
            sb.AppendLine("      <UserId>" + escapedSid + "</UserId>");
            sb.AppendLine("    </LogonTrigger>");
            sb.AppendLine("  </Triggers>");
            sb.AppendLine("  <Principals>");
            sb.AppendLine("    <Principal id=\"Author\">");
            sb.AppendLine("      <UserId>" + escapedSid + "</UserId>");
            sb.AppendLine("      <LogonType>InteractiveToken</LogonType>");
            sb.AppendLine("      <RunLevel>HighestAvailable</RunLevel>");
            sb.AppendLine("    </Principal>");
            sb.AppendLine("  </Principals>");
            sb.AppendLine("  <Settings>");
            sb.AppendLine("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>");
            sb.AppendLine("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.AppendLine("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.AppendLine("    <AllowHardTerminate>true</AllowHardTerminate>");
            sb.AppendLine("    <StartWhenAvailable>true</StartWhenAvailable>");
            sb.AppendLine("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>");
            sb.AppendLine("    <AllowStartOnDemand>true</AllowStartOnDemand>");
            sb.AppendLine("    <Enabled>true</Enabled>");
            sb.AppendLine("    <Hidden>false</Hidden>");
            sb.AppendLine("    <RunOnlyIfIdle>false</RunOnlyIfIdle>");
            sb.AppendLine("    <WakeToRun>false</WakeToRun>");
            sb.AppendLine("    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>");
            sb.AppendLine("    <Priority>5</Priority>");
            sb.AppendLine("  </Settings>");
            sb.AppendLine("  <Actions Context=\"Author\">");
            sb.AppendLine("    <Exec>");
            sb.AppendLine("      <Command>" + escapedExe + "</Command>");
            sb.AppendLine("      <Arguments>--background</Arguments>");
            sb.AppendLine("    </Exec>");
            sb.AppendLine("  </Actions>");
            sb.AppendLine("</Task>");
            return sb.ToString();
        }

        public static bool InstallAdminTask(string exePath, bool withLogonTrigger, out string errorMessage)
        {
            errorMessage = "";
            string tempXml = Path.Combine(Path.GetTempPath(), "PowerMenu_Task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                string userSid;
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    userSid = id.User.Value;
                }

                string xml = BuildTaskXml(exePath, withLogonTrigger, userSid);
                File.WriteAllText(tempXml, xml, Encoding.Unicode);

                string output;
                int code = RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + tempXml + "\" /F", out output);
                if (code != 0)
                {
                    errorMessage = string.IsNullOrEmpty(output) ? ("schtasks Exit-Code " + code) : output.Trim();
                    return false;
                }

                // Remove duplicate HKCU\Run entry so PowerMenu does not start twice at logon
                try { AppSettings.SetAutoStartEnabled(false); } catch { }
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
            }
        }

        public static bool UninstallAdminTask(out string errorMessage)
        {
            errorMessage = "";
            if (!IsAdminTaskInstalled())
                return true;

            string output;
            int code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", out output);
            if (code != 0)
            {
                errorMessage = string.IsNullOrEmpty(output) ? ("schtasks Exit-Code " + code) : output.Trim();
                return false;
            }
            return true;
        }

        public static bool RunAdminTask()
        {
            string output;
            return RunSchtasks("/Run /TN \"" + TaskName + "\"", out output) == 0;
        }

        public static bool RunSelfElevated(string arguments, bool waitForExit, out int exitCode, out bool cancelledByUser)
        {
            exitCode = -1;
            cancelledByUser = false;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = arguments,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process proc = Process.Start(psi);
                if (proc == null)
                    return false;

                if (waitForExit)
                {
                    proc.WaitForExit();
                    exitCode = proc.ExitCode;
                    return exitCode == 0;
                }

                exitCode = 0;
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                {
                    cancelledByUser = true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static int RunSchtasks(string arguments, out string output)
        {
            output = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    output = (string.IsNullOrEmpty(stderr) ? stdout : stderr).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return -1;
            }
        }

        public static Mutex CreateCurrentUserMutex(string name, out bool createdNew)
        {
            try
            {
                SecurityIdentifier userSid = WindowsIdentity.GetCurrent().User;
                MutexSecurity sec = new MutexSecurity();
                sec.AddAccessRule(new MutexAccessRule(userSid, MutexRights.FullControl, AccessControlType.Allow));
                return new Mutex(true, name, out createdNew, sec);
            }
            catch
            {
                return new Mutex(true, name, out createdNew);
            }
        }

        public static EventWaitHandle CreateCurrentUserEvent(string name)
        {
            try
            {
                SecurityIdentifier userSid = WindowsIdentity.GetCurrent().User;
                EventWaitHandleSecurity sec = new EventWaitHandleSecurity();
                sec.AddAccessRule(new EventWaitHandleAccessRule(userSid, EventWaitHandleRights.FullControl, AccessControlType.Allow));
                bool created;
                return new EventWaitHandle(false, EventResetMode.AutoReset, name, out created, sec);
            }
            catch
            {
                return new EventWaitHandle(false, EventResetMode.AutoReset, name);
            }
        }
    }

    internal sealed class DaemonHostForm : Form
    {
        private const int HotkeyId = 0x504D;
        private bool _hotkeyRegistered = false;

        public event EventHandler HotkeyPressed;
        public event EventHandler ShowRequested;

        public bool HotkeyRegistered
        {
            get { return _hotkeyRegistered; }
        }

        public string LastHotkeyError { get; private set; }

        public DaemonHostForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            Size = new Size(1, 1);
            Opacity = 0.0;
            LastHotkeyError = "";
            // Force handle creation immediately so RegisterHotKey and WndProc work while hidden
            IntPtr h = Handle;
        }

        public bool RegisterHotkey(int modifiers, Keys key)
        {
            UnregisterHotkey();
            LastHotkeyError = "";

            if (key == Keys.None || AppSettings.IsModifierOnlyKey(key))
            {
                LastHotkeyError = "Ungültige Taste.";
                return false;
            }

            uint baseMods = (uint)(modifiers & (NativeMethods.MOD_ALT | NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT | NativeMethods.MOD_WIN));
            uint vk = (uint)key;

            // Try with MOD_NOREPEAT so holding down the key does not repeatedly toggle
            bool ok = NativeMethods.RegisterHotKey(Handle, HotkeyId, baseMods | NativeMethods.MOD_NOREPEAT, vk);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != NativeMethods.ERROR_HOTKEY_ALREADY_REGISTERED)
                {
                    // Fallback for older environments without MOD_NOREPEAT
                    ok = NativeMethods.RegisterHotKey(Handle, HotkeyId, baseMods, vk);
                }

                if (!ok)
                {
                    err = Marshal.GetLastWin32Error();
                    if (err == NativeMethods.ERROR_HOTKEY_ALREADY_REGISTERED)
                    {
                        LastHotkeyError = "Diese Taste/Kombination ist bereits von einem anderen Programm oder Windows belegt.";
                    }
                    else
                    {
                        LastHotkeyError = "Hotkey konnte nicht registriert werden (Fehlercode " + err + ").";
                    }
                }
            }

            _hotkeyRegistered = ok;
            return ok;
        }

        public void UnregisterHotkey()
        {
            if (_hotkeyRegistered && IsHandleCreated)
            {
                NativeMethods.UnregisterHotKey(Handle, HotkeyId);
                _hotkeyRegistered = false;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                EventHandler h = HotkeyPressed;
                if (h != null) h(this, EventArgs.Empty);
                return;
            }

            if (NativeMethods.WM_POWERMENU_SHOW != 0 && (uint)m.Msg == NativeMethods.WM_POWERMENU_SHOW)
            {
                EventHandler h = ShowRequested;
                if (h != null) h(this, EventArgs.Empty);
                return;
            }

            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnregisterHotkey();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class PowerMenuForm : Form
    {
        private readonly PowerActionItem[] _items;
        private readonly bool _forceShutdown;
        private readonly bool _dryRun;
        private readonly bool _showSettingsButton;

        private int _selectedIndex = 0;
        private int _hoveredIndex = -1;
        private int _pressedIndex = -1;
        private bool _closeHovered = false;
        private bool _closePressed = false;
        private bool _gearHovered = false;
        private bool _gearPressed = false;
        private bool _usedDwmRound = false;
        private bool _actionInProgress = false;
        private bool _allowFocusGuard = true;
        private Point _lastMouseScreenPos;
        private bool _mouseMovedSinceShow = false;
        private Stopwatch _shownWatch;
        private System.Windows.Forms.Timer _focusGuardTimer;
        private bool _focusGuardReclaiming = false;

        private int _hotkeyModifiers = AppSettings.DefaultModifiers;
        private Keys _hotkeyKey = AppSettings.DefaultKey;

        private float _scale = 1.0f;

        private Font _headerFont;
        private Font _titleFont;
        private Font _subtitleFont;
        private Font _badgeFont;
        private Font _footerFont;

        private Rectangle _closeRect;
        private Rectangle _gearRect;
        private Rectangle[] _rowRects;

        public event EventHandler<PowerActionEventArgs> ActionSelected;
        public event EventHandler DismissRequested;
        public event EventHandler SettingsRequested;

        public PowerMenuForm(bool forceShutdown, bool dryRun, bool showSettingsButton)
        {
            _forceShutdown = forceShutdown;
            _dryRun = dryRun;
            _showSettingsButton = showSettingsButton;

            _items = new PowerActionItem[]
            {
                new PowerActionItem
                {
                    Kind = PowerActionKind.Shutdown,
                    Title = "Herunterfahren",
                    Subtitle = forceShutdown ? "Sofort ausschalten (erzwingen)" : "Computer sofort ausschalten",
                    ShortcutLabel = "1",
                    Accent = UiTheme.AccentRed
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.Restart,
                    Title = "Neustarten",
                    Subtitle = forceShutdown ? "Sofort neu starten (erzwingen)" : "Computer sofort neu starten",
                    ShortcutLabel = "2",
                    Accent = UiTheme.AccentAmber
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.Logoff,
                    Title = "Abmelden",
                    Subtitle = "Aktuelle Benutzersitzung beenden",
                    ShortcutLabel = "3",
                    Accent = UiTheme.AccentBlue
                },
                new PowerActionItem
                {
                    Kind = PowerActionKind.ScreenOff,
                    Title = "Bildschirm aus",
                    Subtitle = "Bei Mausbewegung wieder an",
                    ShortcutLabel = "4",
                    Accent = UiTheme.AccentTeal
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
            BackColor = UiTheme.BgColor;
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

            ApplyDpiLayout(UiTheme.GetInitialScale());
            CenterOnCursorMonitor();
        }

        public void SetConfiguredHotkey(int modifiers, Keys key)
        {
            _hotkeyModifiers = modifiers;
            _hotkeyKey = key;
        }

        public void PrepareAndShow()
        {
            _actionInProgress = false;
            _allowFocusGuard = true;
            _selectedIndex = 0;
            _hoveredIndex = -1;
            _pressedIndex = -1;
            _closeHovered = false;
            _closePressed = false;
            _gearHovered = false;
            _gearPressed = false;

            float actualScale = IsHandleCreated ? UiTheme.GetWindowScale(Handle) : UiTheme.GetInitialScale();
            if (Math.Abs(actualScale - _scale) > 0.05f)
            {
                ApplyDpiLayout(actualScale);
                ApplyWindowRegionIfNeeded();
            }

            CenterOnCursorMonitor();

            if (!Visible)
            {
                Show();
            }

            _lastMouseScreenPos = Cursor.Position;
            _mouseMovedSinceShow = false;
            _shownWatch = Stopwatch.StartNew();

            AcquireFocus(false);
            BeginInvoke(new MethodInvoker(delegate
            {
                if (!IsDisposed && Visible && !_actionInProgress && _allowFocusGuard)
                {
                    AcquireFocus(true);
                }
            }));

            StartFocusGuard();
            Invalidate();
        }

        public void HideMenu()
        {
            _allowFocusGuard = false;
            StopFocusGuard();
            if (Visible)
            {
                Hide();
            }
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
            _usedDwmRound = UiTheme.ApplyDwmRounding(Handle);
            ApplyWindowRegionIfNeeded();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            float actualScale = UiTheme.GetWindowScale(Handle);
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
                if (!IsDisposed && Visible && !_actionInProgress && _allowFocusGuard)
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

            if (_allowFocusGuard && !_actionInProgress && !_focusGuardReclaiming && Visible && _shownWatch != null && _shownWatch.ElapsedMilliseconds < 650)
            {
                _focusGuardReclaiming = true;
                BeginInvoke(new MethodInvoker(delegate
                {
                    try
                    {
                        if (!IsDisposed && Visible && _allowFocusGuard && !_actionInProgress && !NativeMethods.IsForeground(Handle))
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

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _allowFocusGuard = false;
            _actionInProgress = true;
            StopFocusGuard();
            base.OnFormClosing(e);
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
                if (IsDisposed || !_allowFocusGuard || _actionInProgress || !Visible || _shownWatch == null || _shownWatch.ElapsedMilliseconds > 700)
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

        private int S(float px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void ApplyDpiLayout(float scale)
        {
            _scale = Math.Max(1.0f, Math.Min(3.0f, scale));

            DisposeFonts();
            _headerFont = UiTheme.CreateFont("Segoe UI Semibold", 11.0f, FontStyle.Regular);
            _titleFont = UiTheme.CreateFont("Segoe UI Semibold", 10.5f, FontStyle.Regular);
            _subtitleFont = UiTheme.CreateFont("Segoe UI", 8.5f, FontStyle.Regular);
            _badgeFont = UiTheme.CreateFont("Segoe UI Semibold", 7.8f, FontStyle.Regular);
            _footerFont = UiTheme.CreateFont("Segoe UI", 8.0f, FontStyle.Regular);

            int width = S(396);
            int padX = S(18);
            int headerHeight = S(50);
            int topAfterHeader = headerHeight + S(12);
            int rowHeight = S(62);
            int rowGap = S(8);
            int btnSize = S(30);

            _closeRect = new Rectangle(width - S(12) - btnSize, (headerHeight - btnSize) / 2, btnSize, btnSize);
            _gearRect = _showSettingsButton
                ? new Rectangle(_closeRect.Left - S(4) - btnSize, _closeRect.Top, btnSize, btnSize)
                : Rectangle.Empty;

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

        private void ApplyWindowRegionIfNeeded()
        {
            if (_usedDwmRound)
            {
                Region = null;
                return;
            }

            using (GraphicsPath path = UiTheme.CreateRoundedRect(new Rectangle(0, 0, Width, Height), S(12)))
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
            // Ignore leaked single-key hotkey release/repeat right after opening
            if (_shownWatch != null && _shownWatch.ElapsedMilliseconds < 350)
            {
                if (_hotkeyModifiers == 0 && keyData == _hotkeyKey)
                    return true;
                if (keyData == Keys.End)
                    return true;
            }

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
                    SetSelection(_items.Length - 1);
                    return true;

                case Keys.Enter:
                case Keys.Space:
                    ExecuteAction(_selectedIndex);
                    return true;

                case Keys.Escape:
                    RequestDismiss();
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

                case Keys.Oemcomma:
                case Keys.O:
                    if (_showSettingsButton)
                    {
                        RequestSettings();
                        return true;
                    }
                    break;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RequestDismiss()
        {
            _allowFocusGuard = false;
            StopFocusGuard();
            EventHandler h = DismissRequested;
            if (h != null)
            {
                h(this, EventArgs.Empty);
            }
            else
            {
                Close();
            }
        }

        private void RequestSettings()
        {
            _allowFocusGuard = false;
            StopFocusGuard();
            EventHandler h = SettingsRequested;
            if (h != null)
            {
                h(this, EventArgs.Empty);
            }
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
            bool gearHit = _showSettingsButton && _gearRect.Contains(e.Location);
            int rowHit = HitTestRow(e.Location);

            bool changed = false;
            if (closeHit != _closeHovered)
            {
                _closeHovered = closeHit;
                changed = true;
            }

            if (gearHit != _gearHovered)
            {
                _gearHovered = gearHit;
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

            Cursor = (closeHit || gearHit || rowHit >= 0) ? Cursors.Hand : Cursors.Default;

            if (changed)
                Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_closeHovered || _gearHovered || _hoveredIndex != -1)
            {
                _closeHovered = false;
                _gearHovered = false;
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

            if (_showSettingsButton && _gearRect.Contains(e.Location))
            {
                _gearPressed = true;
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
                    RequestDismiss();
                    return;
                }
                Invalidate();
            }

            if (_gearPressed)
            {
                _gearPressed = false;
                if (_showSettingsButton && _gearRect.Contains(e.Location))
                {
                    Invalidate();
                    RequestSettings();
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
            if (_actionInProgress || index < 0 || index >= _items.Length)
                return;

            _actionInProgress = true;
            _allowFocusGuard = false;
            StopFocusGuard();

            PowerActionItem item = _items[index];

            EventHandler<PowerActionEventArgs> handler = ActionSelected;
            if (handler != null)
            {
                handler(this, new PowerActionEventArgs(item, _forceShutdown, _dryRun));
                return;
            }

            Program.ExecutePowerAction(this, item, _forceShutdown, _dryRun, delegate
            {
                _actionInProgress = false;
            });
            if (!_dryRun && !IsDisposed)
            {
                Close();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            g.Clear(UiTheme.BgColor);

            int rightReserve = _showSettingsButton ? S(92) : S(60);
            Rectangle headerTextRect = new Rectangle(S(20), S(1), Width - rightReserve, S(49));
            using (Brush titleBrush = new SolidBrush(UiTheme.TitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Near })
            {
                g.DrawString(_dryRun ? "Energieoptionen (Test)" : "Energieoptionen", _headerFont, titleBrush, headerTextRect, sf);
            }

            using (Pen divPen = new Pen(UiTheme.DividerColor, 1f))
            {
                g.DrawLine(divPen, S(18), S(50), Width - S(18), S(50));
            }

            if (_showSettingsButton)
            {
                UiTheme.DrawGearIcon(g, _gearRect, _scale, _gearHovered, _gearPressed);
            }

            UiTheme.DrawCloseIcon(g, _closeRect, _scale, _closeHovered, _closePressed);

            for (int i = 0; i < _items.Length; i++)
            {
                DrawActionRow(g, _rowRects[i], _items[i], i == _selectedIndex, i == _pressedIndex);
            }

            Rectangle footerRect = new Rectangle(S(14), Height - S(36), Width - S(28), S(28));
            using (Brush footerBrush = new SolidBrush(UiTheme.MutedTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                g.DrawString("↑↓ Auswählen   ·   Enter Ausführen   ·   Esc Abbrechen", _footerFont, footerBrush, footerRect, sf);
            }

            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            int outerRadius = _usedDwmRound ? S(8) : S(12);
            using (GraphicsPath borderPath = UiTheme.CreateRoundedRect(borderRect, outerRadius))
            using (Pen borderPen = new Pen(UiTheme.OuterBorderColor, 1f))
            {
                g.DrawPath(borderPen, borderPath);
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
                fill = UiTheme.BlendColors(UiTheme.CardBg, item.Accent, tintAlpha / 255f);
                border = Color.FromArgb(isPressed ? 235 : 200, item.Accent.R, item.Accent.G, item.Accent.B);
                borderWidth = Math.Max(1.4f, 1.5f * _scale);
            }
            else
            {
                fill = UiTheme.CardBg;
                border = UiTheme.CardBorder;
                borderWidth = 1f;
            }

            using (GraphicsPath rowPath = UiTheme.CreateRoundedRect(rect, radius))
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

            using (GraphicsPath iconPath = UiTheme.CreateRoundedRect(iconBox, S(9)))
            using (Brush iconBgBrush = new SolidBrush(iconBg))
            {
                g.FillPath(iconBgBrush, iconPath);
            }

            DrawActionIcon(g, item.Kind, iconBox, iconColor);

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
            Color badgeFg = isSelected ? UiTheme.TitleTextColor : UiTheme.MutedTextColor;

            using (GraphicsPath badgePath = UiTheme.CreateRoundedRect(badgeRect, S(6)))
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

            int textLeft = iconBox.Right + S(14);
            int textWidth = badgeRect.Left - S(10) - textLeft;
            Rectangle titleRect = new Rectangle(textLeft, rect.Top + S(11), textWidth, S(22));
            Rectangle subRect = new Rectangle(textLeft, rect.Top + S(32), textWidth, S(18));

            using (Brush tb = new SolidBrush(isSelected ? Color.White : UiTheme.TitleTextColor))
            using (Brush sb = new SolidBrush(isSelected ? Color.FromArgb(200, 206, 216) : UiTheme.SubtitleTextColor))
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
                        g.DrawArc(pen, cx - r, cy - r + S(1), r * 2, r * 2, -52f, 284f);
                        g.DrawLine(pen, cx, cy - r - S(1), cx, cy + S(0.5f));
                        break;

                    case PowerActionKind.Restart:
                        g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, -25f, 295f);
                        float ax = cx;
                        float ay = cy - r;
                        float ahLen = S(4.2f);
                        float ahWid = S(3.2f);
                        g.DrawLine(pen, ax, ay, ax - ahLen, ay - ahWid);
                        g.DrawLine(pen, ax, ay, ax - ahLen, ay + ahWid);
                        break;

                    case PowerActionKind.Logoff:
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
                        float mw = S(18);
                        float mh = S(12.5f);
                        RectangleF screenRect = new RectangleF(cx - mw / 2f, cy - mh / 2f - S(2), mw, mh);
                        using (GraphicsPath mp = UiTheme.CreateRoundedRectF(screenRect, S(2.5f)))
                        {
                            g.DrawPath(pen, mp);
                        }
                        g.DrawLine(pen, cx, screenRect.Bottom, cx, screenRect.Bottom + S(3.5f));
                        g.DrawLine(pen, cx - S(4.5f), screenRect.Bottom + S(3.5f), cx + S(4.5f), screenRect.Bottom + S(3.5f));
                        g.DrawLine(pen, screenRect.Left + S(2), screenRect.Bottom - S(1.5f), screenRect.Right - S(2), screenRect.Top + S(1.5f));
                        break;
                }
            }
        }
    }

    internal sealed class PowerActionEventArgs : EventArgs
    {
        public PowerActionItem Item { get; private set; }
        public bool ForceShutdown { get; private set; }
        public bool DryRun { get; private set; }

        public PowerActionEventArgs(PowerActionItem item, bool forceShutdown, bool dryRun)
        {
            Item = item;
            ForceShutdown = forceShutdown;
            DryRun = dryRun;
        }
    }

    internal sealed class SettingsForm : Form
    {
        private readonly bool _dryRun;
        private readonly bool _initialRegistered;
        private readonly string _initialError;

        private int _pendingModifiers;
        private Keys _pendingKey;
        private bool _pendingBackground;
        private bool _pendingAutoStart;
        private bool _pendingAdminMode;
        private readonly bool _isRunningAsAdmin;
        private bool _isRecording = false;
        private string _statusMessage = "";
        private Color _statusColor = UiTheme.AccentGreen;

        private bool _usedDwmRound = false;
        private float _scale = 1.0f;

        private Font _headerFont;
        private Font _sectionFont;
        private Font _titleFont;
        private Font _subtitleFont;
        private Font _badgeFont;
        private Font _btnFont;

        private Rectangle _closeRect;
        private Rectangle _hotkeyBoxRect;
        private Rectangle _changeBtnRect;
        private Rectangle _resetBtnRect;
        private Rectangle _bgCardRect;
        private Rectangle _autoCardRect;
        private Rectangle _adminCardRect;
        private Rectangle _cancelBtnRect;
        private Rectangle _saveBtnRect;

        private enum HitTarget
        {
            None,
            Close,
            HotkeyBox,
            ChangeBtn,
            ResetBtn,
            BgCard,
            AutoCard,
            AdminCard,
            CancelBtn,
            SaveBtn
        }

        private HitTarget _hovered = HitTarget.None;
        private HitTarget _pressed = HitTarget.None;

        public int SelectedModifiers { get { return _pendingModifiers; } }
        public Keys SelectedKey { get { return _pendingKey; } }
        public bool SelectedBackground { get { return _pendingBackground; } }
        public bool SelectedAutoStart { get { return _pendingAutoStart; } }
        public bool SelectedAdminMode { get { return _pendingAdminMode; } }

        public Func<int, Keys, string> HotkeyValidator { get; set; }

        public SettingsForm(AppSettings currentSettings, bool autoStartEnabled, bool adminModeEnabled, bool isRunningAsAdmin, bool hotkeyRegistered, string hotkeyError, bool dryRun)
        {
            _dryRun = dryRun;
            _initialRegistered = hotkeyRegistered;
            _initialError = hotkeyError ?? "";
            _isRunningAsAdmin = isRunningAsAdmin;

            _pendingModifiers = currentSettings.HotkeyModifiers;
            _pendingKey = currentSettings.HotkeyKey;
            _pendingBackground = currentSettings.BackgroundEnabled;
            _pendingAutoStart = autoStartEnabled;
            _pendingAdminMode = adminModeEnabled;

            UpdateDefaultStatus();

            Text = "PowerMenu — Einstellungen";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = UiTheme.BgColor;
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

            ApplyDpiLayout(UiTheme.GetInitialScale());
            CenterOnCursorMonitor();
        }

        private void UpdateDefaultStatus()
        {
            if (_dryRun)
            {
                _statusMessage = "Testmodus — Änderungen werden nicht dauerhaft gespeichert.";
                _statusColor = UiTheme.AccentAmber;
            }
            else if (!_pendingBackground)
            {
                _statusMessage = "Hintergrunddienst deaktiviert (Hotkey nur bei geöffnetem Menü unnötig).";
                _statusColor = UiTheme.MutedTextColor;
            }
            else if (_initialRegistered)
            {
                string mode = _isRunningAsAdmin ? " (Admin)" : " (Standard)";
                _statusMessage = "● Aktiv: " + AppSettings.FormatHotkey(_pendingModifiers, _pendingKey) + mode;
                _statusColor = UiTheme.AccentGreen;
            }
            else if (!string.IsNullOrEmpty(_initialError))
            {
                _statusMessage = "● " + _initialError;
                _statusColor = UiTheme.AccentRed;
            }
            else
            {
                _statusMessage = "● Hotkey bereit: " + AppSettings.FormatHotkey(_pendingModifiers, _pendingKey);
                _statusColor = UiTheme.AccentGreen;
            }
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
            _usedDwmRound = UiTheme.ApplyDwmRounding(Handle);
            ApplyWindowRegionIfNeeded();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            float actualScale = UiTheme.GetWindowScale(Handle);
            if (Math.Abs(actualScale - _scale) > 0.05f)
            {
                ApplyDpiLayout(actualScale);
                CenterOnCursorMonitor();
                ApplyWindowRegionIfNeeded();
            }

            NativeMethods.ForceForeground(Handle, true);
            Activate();
            Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeFonts();
            }
            base.Dispose(disposing);
        }

        private void DisposeFonts()
        {
            if (_headerFont != null) { _headerFont.Dispose(); _headerFont = null; }
            if (_sectionFont != null) { _sectionFont.Dispose(); _sectionFont = null; }
            if (_titleFont != null) { _titleFont.Dispose(); _titleFont = null; }
            if (_subtitleFont != null) { _subtitleFont.Dispose(); _subtitleFont = null; }
            if (_badgeFont != null) { _badgeFont.Dispose(); _badgeFont = null; }
            if (_btnFont != null) { _btnFont.Dispose(); _btnFont = null; }
        }

        private int S(float px)
        {
            return (int)Math.Round(px * _scale);
        }

        private void ApplyDpiLayout(float scale)
        {
            _scale = Math.Max(1.0f, Math.Min(3.0f, scale));

            DisposeFonts();
            _headerFont = UiTheme.CreateFont("Segoe UI Semibold", 11.0f, FontStyle.Regular);
            _sectionFont = UiTheme.CreateFont("Segoe UI Semibold", 8.5f, FontStyle.Regular);
            _titleFont = UiTheme.CreateFont("Segoe UI Semibold", 9.8f, FontStyle.Regular);
            _subtitleFont = UiTheme.CreateFont("Segoe UI", 8.2f, FontStyle.Regular);
            _badgeFont = UiTheme.CreateFont("Segoe UI Semibold", 9.5f, FontStyle.Regular);
            _btnFont = UiTheme.CreateFont("Segoe UI Semibold", 8.8f, FontStyle.Regular);

            int width = S(476);
            int padX = S(20);
            int innerW = width - padX * 2;
            int headerH = S(50);
            int btnSize = S(30);

            _closeRect = new Rectangle(width - S(12) - btnSize, (headerH - btnSize) / 2, btnSize, btnSize);

            int y = headerH + S(16);
            // Hotkey section label drawn at y, box below
            y += S(22);
            _hotkeyBoxRect = new Rectangle(padX, y, innerW, S(50));

            int actionBtnH = S(32);
            int resetW = S(96);
            int changeW = S(124);
            _changeBtnRect = new Rectangle(padX, y + S(58), changeW, actionBtnH);
            _resetBtnRect = new Rectangle(_changeBtnRect.Right + S(8), y + S(58), resetW, actionBtnH);

            y = _changeBtnRect.Bottom + S(44); // room for helper + status text

            _bgCardRect = new Rectangle(padX, y, innerW, S(58));
            y = _bgCardRect.Bottom + S(10);
            _autoCardRect = new Rectangle(padX, y, innerW, S(58));
            y = _autoCardRect.Bottom + S(10);
            _adminCardRect = new Rectangle(padX, y, innerW, S(58));
            y = _adminCardRect.Bottom + S(20);

            int footerBtnW = S(104);
            int footerBtnH = S(34);
            _saveBtnRect = new Rectangle(width - padX - footerBtnW, y, footerBtnW, footerBtnH);
            _cancelBtnRect = new Rectangle(_saveBtnRect.Left - S(10) - footerBtnW, y, footerBtnW, footerBtnH);

            ClientSize = new Size(width, _saveBtnRect.Bottom + S(18));
        }

        private void ApplyWindowRegionIfNeeded()
        {
            if (_usedDwmRound)
            {
                Region = null;
                return;
            }

            using (GraphicsPath path = UiTheme.CreateRoundedRect(new Rectangle(0, 0, Width, Height), S(12)))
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

        private void StartRecording()
        {
            _isRecording = true;
            _statusMessage = "● Drücke jetzt eine Taste oder Kombination (z. B. Strg + E) · Esc = Abbruch";
            _statusColor = UiTheme.AccentAmber;
            Invalidate();
        }

        private void StopRecording(bool cancelled)
        {
            _isRecording = false;
            if (cancelled)
            {
                UpdateDefaultStatus();
            }
            else
            {
                _statusMessage = "● Neu ausgewählt: " + AppSettings.FormatHotkey(_pendingModifiers, _pendingKey) + " (Speichern zum Übernehmen)";
                _statusColor = UiTheme.AccentBlue;
            }
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys keyCode = keyData & Keys.KeyCode;

            if (_isRecording)
            {
                if (AppSettings.IsModifierOnlyKey(keyCode))
                    return true;

                int mods = AppSettings.ReadCurrentModifiers();
                if (keyCode == Keys.Escape && mods == 0)
                {
                    StopRecording(true);
                    return true;
                }

                _pendingModifiers = mods;
                _pendingKey = keyCode;
                StopRecording(false);
                return true;
            }

            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }

            if (keyData == Keys.Enter)
            {
                TrySaveAndClose();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void TrySaveAndClose()
        {
            if (!_dryRun && _pendingBackground && HotkeyValidator != null)
            {
                string err = HotkeyValidator(_pendingModifiers, _pendingKey);
                if (!string.IsNullOrEmpty(err))
                {
                    _statusMessage = "● " + err;
                    _statusColor = UiTheme.AccentRed;
                    Invalidate();
                    return;
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private HitTarget HitTest(Point p)
        {
            if (_closeRect.Contains(p)) return HitTarget.Close;
            if (_hotkeyBoxRect.Contains(p)) return HitTarget.HotkeyBox;
            if (_changeBtnRect.Contains(p)) return HitTarget.ChangeBtn;
            if (_resetBtnRect.Contains(p)) return HitTarget.ResetBtn;
            if (_bgCardRect.Contains(p)) return HitTarget.BgCard;
            if (_autoCardRect.Contains(p)) return HitTarget.AutoCard;
            if (_adminCardRect.Contains(p)) return HitTarget.AdminCard;
            if (_cancelBtnRect.Contains(p)) return HitTarget.CancelBtn;
            if (_saveBtnRect.Contains(p)) return HitTarget.SaveBtn;
            return HitTarget.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            HitTarget h = HitTest(e.Location);
            if (h != _hovered)
            {
                _hovered = h;
                Cursor = h == HitTarget.None ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hovered != HitTarget.None)
            {
                _hovered = HitTarget.None;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            HitTarget h = HitTest(e.Location);
            if (h != HitTarget.None)
            {
                _pressed = h;
                Invalidate();
                return;
            }

            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, new IntPtr(NativeMethods.HTCAPTION), IntPtr.Zero);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left)
                return;

            HitTarget pressed = _pressed;
            _pressed = HitTarget.None;
            HitTarget released = HitTest(e.Location);

            if (pressed != HitTarget.None && pressed == released)
            {
                switch (pressed)
                {
                    case HitTarget.Close:
                    case HitTarget.CancelBtn:
                        DialogResult = DialogResult.Cancel;
                        Close();
                        return;

                    case HitTarget.HotkeyBox:
                    case HitTarget.ChangeBtn:
                        if (_isRecording)
                            StopRecording(true);
                        else
                            StartRecording();
                        return;

                    case HitTarget.ResetBtn:
                        _isRecording = false;
                        _pendingModifiers = AppSettings.DefaultModifiers;
                        _pendingKey = AppSettings.DefaultKey;
                        _statusMessage = "● Zurückgesetzt auf Standard: " + AppSettings.FormatHotkey(_pendingModifiers, _pendingKey);
                        _statusColor = UiTheme.AccentBlue;
                        Invalidate();
                        return;

                    case HitTarget.BgCard:
                        _pendingBackground = !_pendingBackground;
                        if (!_isRecording) UpdateDefaultStatus();
                        Invalidate();
                        return;

                    case HitTarget.AutoCard:
                        _pendingAutoStart = !_pendingAutoStart;
                        Invalidate();
                        return;

                    case HitTarget.AdminCard:
                        _pendingAdminMode = !_pendingAdminMode;
                        Invalidate();
                        return;

                    case HitTarget.SaveBtn:
                        TrySaveAndClose();
                        return;
                }
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            g.Clear(UiTheme.BgColor);

            // Header
            Rectangle headerRect = new Rectangle(S(20), S(1), Width - S(68), S(49));
            using (Brush tb = new SolidBrush(UiTheme.TitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Einstellungen", _headerFont, tb, headerRect, sf);
            }

            using (Pen div = new Pen(UiTheme.DividerColor, 1f))
            {
                g.DrawLine(div, S(18), S(50), Width - S(18), S(50));
            }

            UiTheme.DrawCloseIcon(g, _closeRect, _scale, _hovered == HitTarget.Close, _pressed == HitTarget.Close);

            // Hotkey Section Label
            Rectangle sectionRect = new Rectangle(S(20), S(64), Width - S(40), S(20));
            using (Brush sb = new SolidBrush(UiTheme.SubtitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Globaler Hotkey (Menü öffnen / nach ≥ 1 s schließen)", _sectionFont, sb, sectionRect, sf);
            }

            // Hotkey Display / Recorder Box
            Color boxBorder = _isRecording
                ? UiTheme.AccentAmber
                : (_hovered == HitTarget.HotkeyBox ? UiTheme.AccentBlue : UiTheme.CardBorder);
            Color boxBg = _isRecording
                ? UiTheme.BlendColors(UiTheme.CardBg, UiTheme.AccentAmber, 0.14f)
                : UiTheme.CardBg;

            using (GraphicsPath bp = UiTheme.CreateRoundedRect(_hotkeyBoxRect, S(10)))
            {
                using (Brush b = new SolidBrush(boxBg)) g.FillPath(b, bp);
                using (Pen p = new Pen(boxBorder, _isRecording ? Math.Max(1.5f, 1.6f * _scale) : 1.1f)) g.DrawPath(p, bp);
            }

            string hotkeyText = _isRecording
                ? "Tastenkombination drücken…"
                : AppSettings.FormatHotkey(_pendingModifiers, _pendingKey);

            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (Brush hb = new SolidBrush(_isRecording ? UiTheme.AccentAmber : Color.White))
            {
                g.DrawString(hotkeyText, _badgeFont, hb, _hotkeyBoxRect, sf);
            }

            // Action Buttons under Hotkey Box
            DrawButton(g, _changeBtnRect, _isRecording ? "Abbrechen" : "Taste ändern", false,
                _hovered == HitTarget.ChangeBtn, _pressed == HitTarget.ChangeBtn);
            DrawButton(g, _resetBtnRect, "Standard", false,
                _hovered == HitTarget.ResetBtn, _pressed == HitTarget.ResetBtn);

            // Helper + live status lines
            Rectangle helperRect = new Rectangle(S(20), _changeBtnRect.Bottom + S(7), Width - S(40), S(16));
            Rectangle statusRect = new Rectangle(S(20), helperRect.Bottom + S(2), Width - S(40), S(18));
            using (Brush m = new SolidBrush(UiTheme.MutedTextColor))
            using (Brush st = new SolidBrush(_statusColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString("Einzeltaste (z. B. Pos1) oder Kombi (z. B. Strg + E) · Standardfunktion wird ersetzt", _subtitleFont, m, helperRect, sf);
                g.DrawString(_statusMessage, _subtitleFont, st, statusRect, sf);
            }

            // Checkbox Cards
            DrawToggleCard(g, _bgCardRect, "Im Hintergrund weiterlaufen",
                "Bleibt im Tray aktiv, damit der Hotkey jederzeit funktioniert.",
                _pendingBackground, _hovered == HitTarget.BgCard, _pressed == HitTarget.BgCard);

            DrawToggleCard(g, _autoCardRect, "Mit Windows starten (Autostart)",
                "Startet PowerMenu automatisch minimiert im System-Tray.",
                _pendingAutoStart, _hovered == HitTarget.AutoCard, _pressed == HitTarget.AutoCard);

            DrawToggleCard(g, _adminCardRect, "Auch über Admin-Apps (Task Manager)",
                "Startet per Aufgabenplanung mit Admin-Rechten (einmal UAC).",
                _pendingAdminMode, _hovered == HitTarget.AdminCard, _pressed == HitTarget.AdminCard);

            // Footer Buttons
            using (Pen div2 = new Pen(UiTheme.DividerColor, 1f))
            {
                int divY = _saveBtnRect.Top - S(11);
                g.DrawLine(div2, S(18), divY, Width - S(18), divY);
            }

            DrawButton(g, _cancelBtnRect, "Abbrechen", false,
                _hovered == HitTarget.CancelBtn, _pressed == HitTarget.CancelBtn);
            DrawButton(g, _saveBtnRect, "Speichern", true,
                _hovered == HitTarget.SaveBtn, _pressed == HitTarget.SaveBtn);

            // Outer border
            Rectangle borderRect = new Rectangle(0, 0, Width - 1, Height - 1);
            int outerRadius = _usedDwmRound ? S(8) : S(12);
            using (GraphicsPath borderPath = UiTheme.CreateRoundedRect(borderRect, outerRadius))
            using (Pen borderPen = new Pen(UiTheme.OuterBorderColor, 1f))
            {
                g.DrawPath(borderPen, borderPath);
            }
        }

        private void DrawButton(Graphics g, Rectangle rect, string text, bool primary, bool hovered, bool pressed)
        {
            Color bg;
            Color border;
            Color fg = UiTheme.TitleTextColor;

            if (primary)
            {
                bg = pressed ? Color.FromArgb(37, 99, 235) : (hovered ? Color.FromArgb(96, 165, 250) : UiTheme.AccentBlue);
                border = bg;
                fg = Color.White;
            }
            else
            {
                bg = pressed ? UiTheme.ButtonPressedBg : (hovered ? UiTheme.ButtonHoverBg : UiTheme.CardBg);
                border = hovered ? Color.FromArgb(80, 80, 92) : UiTheme.CardBorder;
            }

            using (GraphicsPath p = UiTheme.CreateRoundedRect(rect, S(7)))
            {
                using (Brush b = new SolidBrush(bg)) g.FillPath(b, p);
                using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, p);
            }

            using (Brush fb = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(text, _btnFont, fb, rect, sf);
            }
        }

        private void DrawToggleCard(Graphics g, Rectangle rect, string title, string subtitle, bool checkedState, bool hovered, bool pressed)
        {
            Color bg = pressed
                ? UiTheme.BlendColors(UiTheme.CardBg, UiTheme.AccentBlue, 0.14f)
                : (hovered ? UiTheme.BlendColors(UiTheme.CardBg, Color.White, 0.04f) : UiTheme.CardBg);
            Color border = checkedState
                ? Color.FromArgb(120, UiTheme.AccentBlue.R, UiTheme.AccentBlue.G, UiTheme.AccentBlue.B)
                : (hovered ? Color.FromArgb(72, 72, 84) : UiTheme.CardBorder);

            using (GraphicsPath p = UiTheme.CreateRoundedRect(rect, S(10)))
            {
                using (Brush b = new SolidBrush(bg)) g.FillPath(b, p);
                using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, p);
            }

            // Modern pill toggle switch on the right
            int swW = S(38);
            int swH = S(20);
            Rectangle swRect = new Rectangle(rect.Right - S(14) - swW, rect.Top + (rect.Height - swH) / 2, swW, swH);
            Color trackColor = checkedState ? UiTheme.AccentBlue : Color.FromArgb(62, 62, 72);
            using (GraphicsPath tp = UiTheme.CreateRoundedRect(swRect, swH / 2))
            using (Brush tb = new SolidBrush(trackColor))
            {
                g.FillPath(tb, tp);
            }

            int knobSize = S(14);
            int knobPad = (swH - knobSize) / 2;
            int knobX = checkedState ? (swRect.Right - knobPad - knobSize) : (swRect.Left + knobPad);
            using (Brush kb = new SolidBrush(Color.White))
            {
                g.FillEllipse(kb, knobX, swRect.Top + knobPad, knobSize, knobSize);
            }

            int textLeft = rect.Left + S(14);
            int textW = swRect.Left - S(10) - textLeft;
            Rectangle tRect = new Rectangle(textLeft, rect.Top + S(10), textW, S(20));
            Rectangle sRect = new Rectangle(textLeft, rect.Top + S(31), textW, S(17));

            using (Brush titleB = new SolidBrush(UiTheme.TitleTextColor))
            using (Brush subB = new SolidBrush(UiTheme.SubtitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(title, _titleFont, titleB, tRect, sf);
                g.DrawString(subtitle, _subtitleFont, subB, sRect, sf);
            }
        }
    }

    internal sealed class PowerMenuContext : ApplicationContext
    {
        private readonly AppSettings _settings;
        private readonly EventWaitHandle _showEvent;
        private readonly RegisteredWaitHandle _showWaitHandle;
        private readonly EventWaitHandle _settingsEvent;
        private readonly RegisteredWaitHandle _settingsWaitHandle;
        private readonly bool _forceShutdown;
        private readonly DaemonHostForm _host;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly PowerMenuForm _menuForm;
        private SettingsForm _settingsForm;
        private Stopwatch _openWatch;
        private bool _isExiting = false;

        public PowerMenuContext(bool forceShutdown, bool startInBackground, bool openSettingsImmediately, EventWaitHandle showEvent, EventWaitHandle settingsEvent)
        {
            _forceShutdown = forceShutdown;
            _showEvent = showEvent;
            _settingsEvent = settingsEvent;
            _settings = AppSettings.Load();

            _host = new DaemonHostForm();
            _host.HotkeyPressed += delegate { HandleHotkeyToggle(); };
            _host.ShowRequested += delegate { ShowMenu(); };

            _trayMenu = new ContextMenuStrip();
            ToolStripMenuItem openItem = new ToolStripMenuItem("PowerMenu öffnen");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowMenu(); };

            ToolStripMenuItem screenOffItem = new ToolStripMenuItem("Bildschirm ausschalten");
            screenOffItem.Click += delegate
            {
                HideMenu();
                ThreadPool.QueueUserWorkItem(delegate { NativeMethods.TurnOffScreen(350); });
            };

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Einstellungen…");
            settingsItem.Click += delegate { OpenSettings(); };

            _autoStartItem = new ToolStripMenuItem("Mit Windows starten (Autostart)");
            _autoStartItem.CheckOnClick = false;
            _autoStartItem.Checked = AdminHelper.GetEffectiveAutoStartEnabled();
            _autoStartItem.Click += delegate { ToggleAutoStartFromTray(); };

            ToolStripMenuItem restartAdminItem = null;
            if (!AdminHelper.IsRunningAsAdmin())
            {
                restartAdminItem = new ToolStripMenuItem("Als Administrator neu starten");
                restartAdminItem.Click += delegate { RestartAsAdmin(); };
            }

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Beenden");
            exitItem.Click += delegate { ExitApplication(); };

            _trayMenu.Items.Add(openItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(screenOffItem);
            _trayMenu.Items.Add(settingsItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_autoStartItem);
            if (restartAdminItem != null)
            {
                _trayMenu.Items.Add(restartAdminItem);
            }
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);

            Icon appIcon;
            try
            {
                appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                appIcon = SystemIcons.Application;
            }

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = appIcon;
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = _settings.BackgroundEnabled;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    ShowMenu();
                }
            };

            _menuForm = new PowerMenuForm(_forceShutdown, false, true);
            _menuForm.SetConfiguredHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);
            _menuForm.ActionSelected += HandleActionSelected;
            _menuForm.DismissRequested += delegate { HandleMenuDismiss(); };
            _menuForm.SettingsRequested += delegate { OpenSettings(); };

            ApplyHotkeyRegistration();

            if (_showEvent != null)
            {
                _showWaitHandle = ThreadPool.RegisterWaitForSingleObject(_showEvent, delegate
                {
                    if (!_isExiting && _host != null && !_host.IsDisposed && _host.IsHandleCreated)
                    {
                        try { _host.BeginInvoke(new MethodInvoker(ShowMenu)); } catch { }
                    }
                }, null, -1, false);
            }

            if (_settingsEvent != null)
            {
                _settingsWaitHandle = ThreadPool.RegisterWaitForSingleObject(_settingsEvent, delegate
                {
                    if (!_isExiting && _host != null && !_host.IsDisposed && _host.IsHandleCreated)
                    {
                        try { _host.BeginInvoke(new MethodInvoker(OpenSettings)); } catch { }
                    }
                }, null, -1, false);
            }

            if (openSettingsImmediately)
            {
                OpenSettings();
            }
            else if (!startInBackground)
            {
                ShowMenu();
            }
            else if (!_settings.BackgroundEnabled)
            {
                // If user launched --background while background mode is disabled, show the menu so it isn't invisible
                ShowMenu();
            }
        }

        private void ApplyHotkeyRegistration()
        {
            if (_settings.BackgroundEnabled)
            {
                _host.RegisterHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);
                _trayIcon.Visible = true;
                UpdateTrayTooltip();
            }
            else
            {
                _host.UnregisterHotkey();
                _trayIcon.Visible = false;
            }
        }

        private void UpdateTrayTooltip()
        {
            string mode = AdminHelper.IsRunningAsAdmin() ? " · Admin" : "";
            string tip = _host.HotkeyRegistered
                ? "PowerMenu (" + _settings.HotkeyDisplayText + mode + ")"
                : "PowerMenu (Hotkey nicht aktiv)";
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;
        }

        private void HandleHotkeyToggle()
        {
            if (_isExiting)
                return;

            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
                return;

            if (_menuForm.Visible)
            {
                // Close only after at least 1 second has elapsed since opening
                if (_openWatch != null && _openWatch.ElapsedMilliseconds >= 1000)
                {
                    HideMenu();
                }
            }
            else
            {
                ShowMenu();
            }
        }

        private void ShowMenu()
        {
            if (_isExiting)
                return;

            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                NativeMethods.ForceForeground(_settingsForm.Handle, true);
                return;
            }

            _menuForm.SetConfiguredHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);
            _menuForm.PrepareAndShow();
            _openWatch = Stopwatch.StartNew();
        }

        private void HideMenu()
        {
            _menuForm.HideMenu();
        }

        private void HandleMenuDismiss()
        {
            if (_settings.BackgroundEnabled)
            {
                HideMenu();
            }
            else
            {
                ExitApplication();
            }
        }

        private void HandleActionSelected(object sender, PowerActionEventArgs e)
        {
            HideMenu();

            if (e.Item.Kind == PowerActionKind.ScreenOff)
            {
                if (_settings.BackgroundEnabled)
                {
                    ThreadPool.QueueUserWorkItem(delegate { NativeMethods.TurnOffScreen(450); });
                }
                else
                {
                    NativeMethods.TurnOffScreen(450);
                    ExitApplication();
                }
                return;
            }

            bool ok = Program.ExecutePowerAction(_menuForm, e.Item, e.ForceShutdown, e.DryRun, null);
            if (ok)
            {
                ExitApplication();
            }
            else
            {
                ShowMenu();
            }
        }

        private void RestartAsAdmin()
        {
            if (AdminHelper.IsAdminTaskInstalled())
            {
                if (AdminHelper.RunAdminTask())
                {
                    ExitApplication();
                    return;
                }
            }

            int code;
            bool cancelled;
            if (AdminHelper.RunSelfElevated("--background", false, out code, out cancelled))
            {
                ExitApplication();
            }
            else if (!cancelled)
            {
                MessageBox.Show(
                    "PowerMenu konnte nicht mit Administratorrechten gestartet werden.",
                    "PowerMenu",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning
                );
            }
        }

        private void ToggleAutoStartFromTray()
        {
            try
            {
                bool target = !AdminHelper.GetEffectiveAutoStartEnabled();
                if (AdminHelper.IsAdminTaskInstalled())
                {
                    string args = target ? "--install-admin-task" : "--install-admin-task --no-autostart";
                    int code;
                    bool cancelled;
                    bool ok;
                    if (AdminHelper.IsRunningAsAdmin())
                    {
                        string err;
                        ok = AdminHelper.InstallAdminTask(Application.ExecutablePath, target, out err);
                        cancelled = false;
                        if (!ok)
                        {
                            MessageBox.Show("Aufgabenplanung konnte nicht aktualisiert werden:\n" + err, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }
                    }
                    else
                    {
                        ok = AdminHelper.RunSelfElevated(args, true, out code, out cancelled);
                        if (!ok)
                        {
                            if (!cancelled)
                            {
                                MessageBox.Show("Aufgabenplanung konnte nicht aktualisiert werden.", "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                            return;
                        }
                    }
                }
                else
                {
                    AppSettings.SetAutoStartEnabled(target);
                }
                _autoStartItem.Checked = target;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Autostart konnte nicht geändert werden:\n" + ex.Message,
                    "PowerMenu",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void OpenSettings()
        {
            if (_isExiting)
                return;

            if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
            {
                NativeMethods.ForceForeground(_settingsForm.Handle, true);
                return;
            }

            HideMenu();

            // Temporarily pause global hotkey so the user can record even the current key (e.g. Pos1)
            bool wasRegistered = _host.HotkeyRegistered;
            string prevErr = _host.LastHotkeyError;
            _host.UnregisterHotkey();

            bool adminTaskBefore = AdminHelper.IsAdminTaskInstalled();
            bool isRunningAdmin = AdminHelper.IsRunningAsAdmin();
            bool autoStartBefore = AdminHelper.GetEffectiveAutoStartEnabled();
            bool restartElevatedAfter = false;

            using (SettingsForm sf = new SettingsForm(_settings, autoStartBefore, adminTaskBefore, isRunningAdmin, wasRegistered, prevErr, false))
            {
                sf.HotkeyValidator = delegate(int mods, Keys key)
                {
                    bool ok = _host.RegisterHotkey(mods, key);
                    if (!ok)
                    {
                        return _host.LastHotkeyError;
                    }
                    return null;
                };

                _settingsForm = sf;
                DialogResult res = sf.ShowDialog();
                _settingsForm = null;

                if (res == DialogResult.OK)
                {
                    _settings.HotkeyModifiers = sf.SelectedModifiers;
                    _settings.HotkeyKey = sf.SelectedKey;
                    _settings.BackgroundEnabled = sf.SelectedBackground;
                    try
                    {
                        _settings.Save();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Einstellungen konnten nicht gespeichert werden:\n" + ex.Message, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }

                    bool wantAdmin = sf.SelectedAdminMode;
                    bool wantAuto = sf.SelectedAutoStart;

                    if (wantAdmin && (!adminTaskBefore || wantAuto != autoStartBefore))
                    {
                        string taskArgs = wantAuto ? "--install-admin-task" : "--install-admin-task --no-autostart";
                        bool ok;
                        bool cancelled = false;
                        string err = "";
                        if (isRunningAdmin)
                        {
                            ok = AdminHelper.InstallAdminTask(Application.ExecutablePath, wantAuto, out err);
                        }
                        else
                        {
                            int code;
                            ok = AdminHelper.RunSelfElevated(taskArgs, true, out code, out cancelled);
                            if (!ok && !cancelled) err = "Exit-Code " + code;
                        }

                        if (ok)
                        {
                            _autoStartItem.Checked = wantAuto;
                            if (!isRunningAdmin && _settings.BackgroundEnabled)
                            {
                                restartElevatedAfter = true;
                            }
                        }
                        else if (!cancelled)
                        {
                            MessageBox.Show("Admin-Aufgabe konnte nicht eingerichtet werden:\n" + err, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                    else if (!wantAdmin && adminTaskBefore)
                    {
                        bool ok;
                        bool cancelled = false;
                        string err = "";
                        if (isRunningAdmin)
                        {
                            ok = AdminHelper.UninstallAdminTask(out err);
                        }
                        else
                        {
                            int code;
                            ok = AdminHelper.RunSelfElevated("--uninstall-admin-task", true, out code, out cancelled);
                            if (!ok && !cancelled) err = "Exit-Code " + code;
                        }

                        if (ok)
                        {
                            try
                            {
                                AppSettings.SetAutoStartEnabled(wantAuto);
                                _autoStartItem.Checked = wantAuto;
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show("Autostart konnte nicht aktualisiert werden:\n" + ex.Message, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                        }
                        else if (!cancelled)
                        {
                            MessageBox.Show("Admin-Aufgabe konnte nicht entfernt werden:\n" + err, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                    else if (!wantAdmin)
                    {
                        try
                        {
                            AppSettings.SetAutoStartEnabled(wantAuto);
                            _autoStartItem.Checked = wantAuto;
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show("Autostart konnte nicht aktualisiert werden:\n" + ex.Message, "PowerMenu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
            }

            if (restartElevatedAfter)
            {
                ExitApplication();
                // Wait briefly so mutex is released before Task Scheduler launches the elevated instance
                Thread.Sleep(250);
                AdminHelper.RunAdminTask();
                return;
            }

            ApplyHotkeyRegistration();
            _menuForm.SetConfiguredHotkey(_settings.HotkeyModifiers, _settings.HotkeyKey);
            ShowMenu();
        }

        private void ExitApplication()
        {
            if (_isExiting)
                return;

            _isExiting = true;
            if (_showWaitHandle != null) _showWaitHandle.Unregister(null);
            if (_settingsWaitHandle != null) _settingsWaitHandle.Unregister(null);
            _host.UnregisterHotkey();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayMenu.Dispose();
            _menuForm.Dispose();
            _host.Dispose();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_trayMenu != null) _trayMenu.Dispose();
                if (_menuForm != null && !_menuForm.IsDisposed) _menuForm.Dispose();
                if (_host != null && !_host.IsDisposed) _host.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        private const string SingleInstanceMutexName = @"Local\PowerMenuApp_SingleInstance_v1";
        private const string ShowEventName = @"Local\PowerMenuApp_ShowEvent_v1";
        private const string SettingsEventName = @"Local\PowerMenuApp_SettingsEvent_v1";

        public static bool ExecutePowerAction(IWin32Window owner, PowerActionItem item, bool forceShutdown, bool dryRun, Action onCancel)
        {
            string shutdownFlags = forceShutdown ? "/f /t 0" : "/t 0";

            if (dryRun)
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
                    owner,
                    "Testmodus aktiv — es wurde nichts ausgeführt.\n\nAktion: " + item.Title + "\nBefehl: " + detail,
                    "Energieoptionen (Testmodus)",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
                if (onCancel != null) onCancel();
                return false;
            }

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
                        NativeMethods.TurnOffScreen(450);
                        break;
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    owner,
                    "Aktion konnte nicht ausgeführt werden:\n" + ex.Message,
                    "Fehler",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                if (onCancel != null) onCancel();
                return false;
            }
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

        [STAThread]
        private static int Main(string[] args)
        {
            bool screenOffOnly = false;
            bool forceShutdown = false;
            bool dryRun = false;
            bool showHelp = false;
            bool startInBackground = false;
            bool openSettings = false;
            bool installAdminTask = false;
            bool uninstallAdminTask = false;
            bool noAutostart = false;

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

                        case "--background":
                        case "/background":
                        case "--tray":
                        case "/tray":
                        case "--hidden":
                            startInBackground = true;
                            break;

                        case "--settings":
                        case "/settings":
                            openSettings = true;
                            break;

                        case "--install-admin-task":
                            installAdminTask = true;
                            break;

                        case "--uninstall-admin-task":
                            uninstallAdminTask = true;
                            break;

                        case "--no-autostart":
                            noAutostart = true;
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

            if (installAdminTask)
            {
                string err;
                bool ok = AdminHelper.InstallAdminTask(Application.ExecutablePath, !noAutostart, out err);
                return ok ? 0 : 1;
            }

            if (uninstallAdminTask)
            {
                string err;
                bool ok = AdminHelper.UninstallAdminTask(out err);
                return ok ? 0 : 1;
            }

            if (showHelp)
            {
                MessageBox.Show(
                    "PowerMenu.exe — Energieoptionen\n\n" +
                    "Ohne Argumente:\n" +
                    "  Öffnet das Auswahlfenster (Herunterfahren ist vorbelegt)\n" +
                    "  und läuft standardmäßig im System-Tray weiter.\n\n" +
                    "  • Globaler Hotkey : Menü öffnen / nach ≥ 1 s wieder schließen\n" +
                    "                      (Standard: Pos1 / Home, in Einstellungen anpassbar)\n" +
                    "  • Pfeil ↑ / ↓     : Auswahl wechseln\n" +
                    "  • Enter           : Ausgewählte Aktion sofort ausführen\n" +
                    "  • 1 / 2 / 3 / 4   : Direkt auswählen\n" +
                    "  • O oder ,        : Einstellungen öffnen (oder Zahnrad-Button)\n" +
                    "  • Esc             : Fenster schließen / ausblenden\n\n" +
                    "Optionale Parameter:\n" +
                    "  --background   Startet minimiert im System-Tray (für Autostart)\n" +
                    "  --settings     Öffnet direkt das Einstellungsfenster\n" +
                    "  --screen-off   Schaltet den Bildschirm sofort aus (ohne Fenster)\n" +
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

            // Isolated preview mode: does not touch the running daemon, mutex, registry, or settings file
            if (dryRun)
            {
                if (openSettings)
                {
                    AppSettings previewSettings = AppSettings.Load();
                    using (SettingsForm sf = new SettingsForm(previewSettings, AdminHelper.GetEffectiveAutoStartEnabled(), AdminHelper.IsAdminTaskInstalled(), AdminHelper.IsRunningAsAdmin(), true, "", true))
                    {
                        Application.Run(sf);
                    }
                    return 0;
                }

                using (PowerMenuForm previewForm = new PowerMenuForm(forceShutdown, true, true))
                {
                    previewForm.SettingsRequested += delegate
                    {
                        AppSettings previewSettings = AppSettings.Load();
                        using (SettingsForm sf = new SettingsForm(previewSettings, AdminHelper.GetEffectiveAutoStartEnabled(), AdminHelper.IsAdminTaskInstalled(), AdminHelper.IsRunningAsAdmin(), true, "", true))
                        {
                            sf.ShowDialog(previewForm);
                        }
                    };
                    Application.Run(previewForm);
                }
                return 0;
            }

            bool createdNew;
            using (Mutex mutex = AdminHelper.CreateCurrentUserMutex(SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Notify the already running background instance via named EventWaitHandle
                    if (!startInBackground)
                    {
                        string evtName = openSettings ? SettingsEventName : ShowEventName;
                        try
                        {
                            using (EventWaitHandle evt = EventWaitHandle.OpenExisting(evtName))
                            {
                                evt.Set();
                            }
                        }
                        catch
                        {
                            if (NativeMethods.WM_POWERMENU_SHOW != 0)
                            {
                                NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, NativeMethods.WM_POWERMENU_SHOW, IntPtr.Zero, IntPtr.Zero);
                            }
                        }
                    }
                    return 0;
                }

                using (EventWaitHandle showEvt = AdminHelper.CreateCurrentUserEvent(ShowEventName))
                using (EventWaitHandle settingsEvt = AdminHelper.CreateCurrentUserEvent(SettingsEventName))
                {
                    Application.Run(new PowerMenuContext(forceShutdown, startInBackground, openSettings, showEvt, settingsEvt));
                }
            }
            return 0;
        }
    }
}
