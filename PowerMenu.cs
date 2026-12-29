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
        public const int DWMWCP_DONOTROUND = 1;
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

    internal sealed class ThemePalette
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsDark { get; set; }
        public bool IsClassic { get; set; }
        public bool UseDwmRound { get; set; }
        public int CardRadius { get; set; }
        public int ButtonRadius { get; set; }
        public int OuterRadius { get; set; }
        public string FontFamily { get; set; }
        public string BoldFontFamily { get; set; }

        public Color BgColor { get; set; }
        public Color OuterBorderColor { get; set; }
        public Color DividerColor { get; set; }
        public Color HeaderBgStart { get; set; }
        public Color HeaderBgEnd { get; set; }
        public Color HeaderTextColor { get; set; }
        public Color TitleTextColor { get; set; }
        public Color SubtitleTextColor { get; set; }
        public Color MutedTextColor { get; set; }
        public Color CardBg { get; set; }
        public Color CardBorder { get; set; }
        public Color SelectedRowTextColor { get; set; }
        public Color SelectedRowSubColor { get; set; }
        public Color ButtonHoverBg { get; set; }
        public Color ButtonPressedBg { get; set; }
        public Color IconBoxIdleBg { get; set; }
        public Color IconIdleColor { get; set; }
        public Color BadgeIdleBg { get; set; }
        public Color BadgeIdleBorder { get; set; }
        public Color ToggleOffBg { get; set; }

        public Color PrimaryAccent { get; set; }
        public Color PrimaryHover { get; set; }
        public Color PrimaryPressed { get; set; }
        public Color AccentGreen { get; set; }
        public Color AccentAmber { get; set; }
        public Color AccentRed { get; set; }

        public Color ShutdownAccent { get; set; }
        public Color RestartAccent { get; set; }
        public Color LogoffAccent { get; set; }
        public Color ScreenOffAccent { get; set; }
    }

    internal static class UiTheme
    {
        public static readonly ThemePalette[] Themes = new ThemePalette[]
        {
            new ThemePalette
            {
                Id = "dark",
                Name = "Dark",
                IsDark = true,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 10,
                ButtonRadius = 7,
                OuterRadius = 12,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(26, 26, 30),
                OuterBorderColor = Color.FromArgb(54, 54, 62),
                DividerColor = Color.FromArgb(42, 42, 48),
                HeaderBgStart = Color.FromArgb(26, 26, 30),
                HeaderBgEnd = Color.FromArgb(26, 26, 30),
                HeaderTextColor = Color.FromArgb(243, 244, 246),
                TitleTextColor = Color.FromArgb(243, 244, 246),
                SubtitleTextColor = Color.FromArgb(156, 163, 175),
                MutedTextColor = Color.FromArgb(120, 122, 132),
                CardBg = Color.FromArgb(34, 34, 40),
                CardBorder = Color.FromArgb(46, 46, 54),
                SelectedRowTextColor = Color.White,
                SelectedRowSubColor = Color.FromArgb(200, 206, 216),
                ButtonHoverBg = Color.FromArgb(52, 52, 60),
                ButtonPressedBg = Color.FromArgb(64, 64, 74),
                IconBoxIdleBg = Color.FromArgb(46, 46, 54),
                IconIdleColor = Color.FromArgb(196, 200, 210),
                BadgeIdleBg = Color.FromArgb(44, 44, 52),
                BadgeIdleBorder = Color.FromArgb(62, 62, 72),
                ToggleOffBg = Color.FromArgb(62, 62, 72),
                PrimaryAccent = Color.FromArgb(59, 130, 246),
                PrimaryHover = Color.FromArgb(96, 165, 250),
                PrimaryPressed = Color.FromArgb(37, 99, 235),
                AccentGreen = Color.FromArgb(34, 197, 94),
                AccentAmber = Color.FromArgb(245, 158, 11),
                AccentRed = Color.FromArgb(239, 68, 68),
                ShutdownAccent = Color.FromArgb(239, 68, 68),
                RestartAccent = Color.FromArgb(245, 158, 11),
                LogoffAccent = Color.FromArgb(59, 130, 246),
                ScreenOffAccent = Color.FromArgb(20, 184, 166)
            },
            new ThemePalette
            {
                Id = "classic",
                Name = "Windows Classic",
                IsDark = false,
                IsClassic = true,
                UseDwmRound = false,
                CardRadius = 0,
                ButtonRadius = 0,
                OuterRadius = 0,
                FontFamily = "Tahoma",
                BoldFontFamily = "Tahoma",
                BgColor = Color.FromArgb(192, 192, 192),
                OuterBorderColor = Color.FromArgb(128, 128, 128),
                DividerColor = Color.FromArgb(128, 128, 128),
                HeaderBgStart = Color.FromArgb(0, 0, 128),
                HeaderBgEnd = Color.FromArgb(16, 132, 208),
                HeaderTextColor = Color.White,
                TitleTextColor = Color.Black,
                SubtitleTextColor = Color.FromArgb(64, 64, 64),
                MutedTextColor = Color.FromArgb(64, 64, 64),
                CardBg = Color.FromArgb(212, 208, 200),
                CardBorder = Color.FromArgb(128, 128, 128),
                SelectedRowTextColor = Color.Black,
                SelectedRowSubColor = Color.FromArgb(32, 32, 32),
                ButtonHoverBg = Color.FromArgb(224, 220, 214),
                ButtonPressedBg = Color.FromArgb(184, 180, 172),
                IconBoxIdleBg = Color.FromArgb(192, 192, 192),
                IconIdleColor = Color.FromArgb(40, 40, 40),
                BadgeIdleBg = Color.FromArgb(192, 192, 192),
                BadgeIdleBorder = Color.FromArgb(128, 128, 128),
                ToggleOffBg = Color.FromArgb(128, 128, 128),
                PrimaryAccent = Color.FromArgb(0, 0, 128),
                PrimaryHover = Color.FromArgb(16, 60, 150),
                PrimaryPressed = Color.FromArgb(0, 0, 96),
                AccentGreen = Color.FromArgb(0, 112, 0),
                AccentAmber = Color.FromArgb(148, 86, 0),
                AccentRed = Color.FromArgb(180, 0, 0),
                ShutdownAccent = Color.FromArgb(180, 0, 0),
                RestartAccent = Color.FromArgb(176, 102, 0),
                LogoffAccent = Color.FromArgb(0, 0, 148),
                ScreenOffAccent = Color.FromArgb(0, 108, 108)
            },
            new ThemePalette
            {
                Id = "win10",
                Name = "Windows 10",
                IsDark = true,
                IsClassic = false,
                UseDwmRound = false,
                CardRadius = 0,
                ButtonRadius = 0,
                OuterRadius = 0,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(31, 31, 31),
                OuterBorderColor = Color.FromArgb(0, 120, 215),
                DividerColor = Color.FromArgb(52, 52, 52),
                HeaderBgStart = Color.FromArgb(31, 31, 31),
                HeaderBgEnd = Color.FromArgb(31, 31, 31),
                HeaderTextColor = Color.White,
                TitleTextColor = Color.White,
                SubtitleTextColor = Color.FromArgb(180, 180, 180),
                MutedTextColor = Color.FromArgb(140, 140, 140),
                CardBg = Color.FromArgb(43, 43, 43),
                CardBorder = Color.FromArgb(62, 62, 62),
                SelectedRowTextColor = Color.White,
                SelectedRowSubColor = Color.FromArgb(224, 224, 224),
                ButtonHoverBg = Color.FromArgb(61, 61, 61),
                ButtonPressedBg = Color.FromArgb(78, 78, 78),
                IconBoxIdleBg = Color.FromArgb(56, 56, 56),
                IconIdleColor = Color.FromArgb(220, 220, 220),
                BadgeIdleBg = Color.FromArgb(54, 54, 54),
                BadgeIdleBorder = Color.FromArgb(76, 76, 76),
                ToggleOffBg = Color.FromArgb(88, 88, 88),
                PrimaryAccent = Color.FromArgb(0, 120, 215),
                PrimaryHover = Color.FromArgb(26, 134, 219),
                PrimaryPressed = Color.FromArgb(0, 95, 175),
                AccentGreen = Color.FromArgb(16, 196, 105),
                AccentAmber = Color.FromArgb(255, 185, 0),
                AccentRed = Color.FromArgb(232, 17, 35),
                ShutdownAccent = Color.FromArgb(232, 17, 35),
                RestartAccent = Color.FromArgb(255, 140, 0),
                LogoffAccent = Color.FromArgb(0, 120, 215),
                ScreenOffAccent = Color.FromArgb(0, 178, 148)
            },
            new ThemePalette
            {
                Id = "win11",
                Name = "Windows 11",
                IsDark = false,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 8,
                ButtonRadius = 6,
                OuterRadius = 12,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(243, 243, 243),
                OuterBorderColor = Color.FromArgb(204, 204, 204),
                DividerColor = Color.FromArgb(226, 226, 226),
                HeaderBgStart = Color.FromArgb(243, 243, 243),
                HeaderBgEnd = Color.FromArgb(243, 243, 243),
                HeaderTextColor = Color.FromArgb(26, 26, 26),
                TitleTextColor = Color.FromArgb(26, 26, 26),
                SubtitleTextColor = Color.FromArgb(95, 95, 95),
                MutedTextColor = Color.FromArgb(115, 115, 115),
                CardBg = Color.White,
                CardBorder = Color.FromArgb(224, 224, 224),
                SelectedRowTextColor = Color.FromArgb(18, 18, 18),
                SelectedRowSubColor = Color.FromArgb(72, 72, 72),
                ButtonHoverBg = Color.FromArgb(232, 232, 232),
                ButtonPressedBg = Color.FromArgb(218, 218, 218),
                IconBoxIdleBg = Color.FromArgb(242, 242, 245),
                IconIdleColor = Color.FromArgb(76, 76, 84),
                BadgeIdleBg = Color.FromArgb(242, 242, 245),
                BadgeIdleBorder = Color.FromArgb(214, 214, 220),
                ToggleOffBg = Color.FromArgb(138, 138, 144),
                PrimaryAccent = Color.FromArgb(0, 103, 192),
                PrimaryHover = Color.FromArgb(24, 118, 201),
                PrimaryPressed = Color.FromArgb(0, 82, 156),
                AccentGreen = Color.FromArgb(15, 123, 15),
                AccentAmber = Color.FromArgb(157, 93, 0),
                AccentRed = Color.FromArgb(196, 43, 28),
                ShutdownAccent = Color.FromArgb(196, 43, 28),
                RestartAccent = Color.FromArgb(202, 106, 0),
                LogoffAccent = Color.FromArgb(0, 103, 192),
                ScreenOffAccent = Color.FromArgb(0, 133, 120)
            },
            new ThemePalette
            {
                Id = "nord",
                Name = "Nord",
                IsDark = true,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 10,
                ButtonRadius = 7,
                OuterRadius = 12,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(46, 52, 64),
                OuterBorderColor = Color.FromArgb(76, 86, 106),
                DividerColor = Color.FromArgb(62, 70, 86),
                HeaderBgStart = Color.FromArgb(46, 52, 64),
                HeaderBgEnd = Color.FromArgb(46, 52, 64),
                HeaderTextColor = Color.FromArgb(236, 239, 244),
                TitleTextColor = Color.FromArgb(236, 239, 244),
                SubtitleTextColor = Color.FromArgb(182, 192, 208),
                MutedTextColor = Color.FromArgb(142, 154, 174),
                CardBg = Color.FromArgb(59, 66, 82),
                CardBorder = Color.FromArgb(72, 81, 100),
                SelectedRowTextColor = Color.FromArgb(248, 250, 252),
                SelectedRowSubColor = Color.FromArgb(216, 222, 233),
                ButtonHoverBg = Color.FromArgb(76, 86, 106),
                ButtonPressedBg = Color.FromArgb(88, 99, 120),
                IconBoxIdleBg = Color.FromArgb(67, 76, 94),
                IconIdleColor = Color.FromArgb(216, 222, 233),
                BadgeIdleBg = Color.FromArgb(67, 76, 94),
                BadgeIdleBorder = Color.FromArgb(86, 98, 120),
                ToggleOffBg = Color.FromArgb(76, 86, 106),
                PrimaryAccent = Color.FromArgb(136, 192, 208),
                PrimaryHover = Color.FromArgb(152, 204, 218),
                PrimaryPressed = Color.FromArgb(112, 168, 186),
                AccentGreen = Color.FromArgb(163, 190, 140),
                AccentAmber = Color.FromArgb(235, 203, 139),
                AccentRed = Color.FromArgb(191, 97, 106),
                ShutdownAccent = Color.FromArgb(191, 97, 106),
                RestartAccent = Color.FromArgb(235, 203, 139),
                LogoffAccent = Color.FromArgb(129, 161, 193),
                ScreenOffAccent = Color.FromArgb(136, 192, 208)
            },
            new ThemePalette
            {
                Id = "espresso",
                Name = "Espresso",
                IsDark = false,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 11,
                ButtonRadius = 8,
                OuterRadius = 14,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(246, 240, 230),
                OuterBorderColor = Color.FromArgb(212, 198, 178),
                DividerColor = Color.FromArgb(226, 215, 198),
                HeaderBgStart = Color.FromArgb(246, 240, 230),
                HeaderBgEnd = Color.FromArgb(246, 240, 230),
                HeaderTextColor = Color.FromArgb(62, 44, 34),
                TitleTextColor = Color.FromArgb(62, 44, 34),
                SubtitleTextColor = Color.FromArgb(118, 96, 82),
                MutedTextColor = Color.FromArgb(136, 114, 98),
                CardBg = Color.FromArgb(255, 252, 247),
                CardBorder = Color.FromArgb(225, 214, 198),
                SelectedRowTextColor = Color.FromArgb(46, 32, 24),
                SelectedRowSubColor = Color.FromArgb(92, 72, 58),
                ButtonHoverBg = Color.FromArgb(234, 224, 209),
                ButtonPressedBg = Color.FromArgb(222, 210, 192),
                IconBoxIdleBg = Color.FromArgb(240, 232, 220),
                IconIdleColor = Color.FromArgb(106, 82, 68),
                BadgeIdleBg = Color.FromArgb(240, 232, 220),
                BadgeIdleBorder = Color.FromArgb(216, 204, 186),
                ToggleOffBg = Color.FromArgb(168, 152, 134),
                PrimaryAccent = Color.FromArgb(180, 101, 74),
                PrimaryHover = Color.FromArgb(196, 116, 88),
                PrimaryPressed = Color.FromArgb(156, 84, 60),
                AccentGreen = Color.FromArgb(74, 124, 89),
                AccentAmber = Color.FromArgb(174, 114, 28),
                AccentRed = Color.FromArgb(184, 72, 64),
                ShutdownAccent = Color.FromArgb(184, 72, 64),
                RestartAccent = Color.FromArgb(192, 120, 42),
                LogoffAccent = Color.FromArgb(78, 116, 146),
                ScreenOffAccent = Color.FromArgb(74, 132, 106)
            },
            new ThemePalette
            {
                Id = "forest",
                Name = "Waldgrün",
                IsDark = true,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 11,
                ButtonRadius = 8,
                OuterRadius = 14,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(22, 32, 27),
                OuterBorderColor = Color.FromArgb(52, 74, 62),
                DividerColor = Color.FromArgb(38, 54, 46),
                HeaderBgStart = Color.FromArgb(22, 32, 27),
                HeaderBgEnd = Color.FromArgb(22, 32, 27),
                HeaderTextColor = Color.FromArgb(232, 243, 237),
                TitleTextColor = Color.FromArgb(232, 243, 237),
                SubtitleTextColor = Color.FromArgb(160, 186, 172),
                MutedTextColor = Color.FromArgb(124, 150, 136),
                CardBg = Color.FromArgb(31, 45, 38),
                CardBorder = Color.FromArgb(46, 66, 56),
                SelectedRowTextColor = Color.FromArgb(244, 250, 246),
                SelectedRowSubColor = Color.FromArgb(202, 224, 212),
                ButtonHoverBg = Color.FromArgb(46, 66, 56),
                ButtonPressedBg = Color.FromArgb(58, 82, 68),
                IconBoxIdleBg = Color.FromArgb(40, 58, 49),
                IconIdleColor = Color.FromArgb(182, 208, 194),
                BadgeIdleBg = Color.FromArgb(40, 58, 49),
                BadgeIdleBorder = Color.FromArgb(58, 82, 70),
                ToggleOffBg = Color.FromArgb(58, 80, 68),
                PrimaryAccent = Color.FromArgb(82, 183, 136),
                PrimaryHover = Color.FromArgb(104, 198, 154),
                PrimaryPressed = Color.FromArgb(64, 158, 114),
                AccentGreen = Color.FromArgb(116, 198, 157),
                AccentAmber = Color.FromArgb(233, 196, 106),
                AccentRed = Color.FromArgb(231, 111, 81),
                ShutdownAccent = Color.FromArgb(231, 111, 81),
                RestartAccent = Color.FromArgb(233, 196, 106),
                LogoffAccent = Color.FromArgb(114, 176, 198),
                ScreenOffAccent = Color.FromArgb(82, 183, 136)
            },
            new ThemePalette
            {
                Id = "synthwave",
                Name = "Synthwave",
                IsDark = true,
                IsClassic = false,
                UseDwmRound = true,
                CardRadius = 11,
                ButtonRadius = 8,
                OuterRadius = 14,
                FontFamily = "Segoe UI",
                BoldFontFamily = "Segoe UI Semibold",
                BgColor = Color.FromArgb(26, 16, 44),
                OuterBorderColor = Color.FromArgb(104, 58, 162),
                DividerColor = Color.FromArgb(56, 34, 88),
                HeaderBgStart = Color.FromArgb(26, 16, 44),
                HeaderBgEnd = Color.FromArgb(26, 16, 44),
                HeaderTextColor = Color.FromArgb(250, 240, 255),
                TitleTextColor = Color.FromArgb(250, 240, 255),
                SubtitleTextColor = Color.FromArgb(188, 164, 218),
                MutedTextColor = Color.FromArgb(148, 122, 182),
                CardBg = Color.FromArgb(39, 24, 63),
                CardBorder = Color.FromArgb(72, 44, 112),
                SelectedRowTextColor = Color.White,
                SelectedRowSubColor = Color.FromArgb(228, 212, 246),
                ButtonHoverBg = Color.FromArgb(62, 38, 98),
                ButtonPressedBg = Color.FromArgb(78, 48, 122),
                IconBoxIdleBg = Color.FromArgb(54, 34, 86),
                IconIdleColor = Color.FromArgb(218, 196, 244),
                BadgeIdleBg = Color.FromArgb(54, 34, 86),
                BadgeIdleBorder = Color.FromArgb(88, 54, 134),
                ToggleOffBg = Color.FromArgb(76, 48, 116),
                PrimaryAccent = Color.FromArgb(255, 77, 148),
                PrimaryHover = Color.FromArgb(255, 108, 168),
                PrimaryPressed = Color.FromArgb(224, 54, 124),
                AccentGreen = Color.FromArgb(56, 232, 180),
                AccentAmber = Color.FromArgb(255, 184, 77),
                AccentRed = Color.FromArgb(255, 77, 148),
                ShutdownAccent = Color.FromArgb(255, 77, 148),
                RestartAccent = Color.FromArgb(255, 184, 77),
                LogoffAccent = Color.FromArgb(168, 120, 255),
                ScreenOffAccent = Color.FromArgb(56, 189, 248)
            }
        };

        private static ThemePalette _current = Themes[0];

        public static ThemePalette Current
        {
            get { return _current; }
        }

        public static ThemePalette FindById(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                string key = id.Trim().ToLowerInvariant();
                for (int i = 0; i < Themes.Length; i++)
                {
                    if (Themes[i].Id == key)
                        return Themes[i];
                }
            }
            return Themes[0];
        }

        public static void SetTheme(string id)
        {
            _current = FindById(id);
        }

        public static Color BgColor { get { return _current.BgColor; } }
        public static Color OuterBorderColor { get { return _current.OuterBorderColor; } }
        public static Color DividerColor { get { return _current.DividerColor; } }
        public static Color TitleTextColor { get { return _current.TitleTextColor; } }
        public static Color SubtitleTextColor { get { return _current.SubtitleTextColor; } }
        public static Color MutedTextColor { get { return _current.MutedTextColor; } }
        public static Color CardBg { get { return _current.CardBg; } }
        public static Color CardBorder { get { return _current.CardBorder; } }
        public static Color ButtonHoverBg { get { return _current.ButtonHoverBg; } }
        public static Color ButtonPressedBg { get { return _current.ButtonPressedBg; } }
        public static Color AccentBlue { get { return _current.PrimaryAccent; } }
        public static Color AccentGreen { get { return _current.AccentGreen; } }
        public static Color AccentAmber { get { return _current.AccentAmber; } }
        public static Color AccentRed { get { return _current.AccentRed; } }

        public static Color GetActionAccent(PowerActionKind kind)
        {
            switch (kind)
            {
                case PowerActionKind.Shutdown: return _current.ShutdownAccent;
                case PowerActionKind.Restart: return _current.RestartAccent;
                case PowerActionKind.Logoff: return _current.LogoffAccent;
                case PowerActionKind.ScreenOff: return _current.ScreenOffAccent;
                default: return _current.PrimaryAccent;
            }
        }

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
            string family = preferredFamily;
            if (_current.IsClassic)
            {
                family = _current.FontFamily;
                if (preferredFamily.Contains("Semibold"))
                    style |= FontStyle.Bold;
            }

            try
            {
                Font f = new Font(family, sizePt, style, GraphicsUnit.Point);
                if (f.Name.Equals(family, StringComparison.OrdinalIgnoreCase))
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
                int darkMode = _current.IsDark ? 1 : 0;
                NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

                int cornerPref = _current.UseDwmRound ? NativeMethods.DWMWCP_ROUND : NativeMethods.DWMWCP_DONOTROUND;
                int hr = NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
                return _current.UseDwmRound && hr == 0;
            }
            catch
            {
                return false;
            }
        }

        public static void DrawClassicBevel(Graphics g, Rectangle rect, bool sunken, bool outerWindow)
        {
            Color tlOuter = sunken ? Color.FromArgb(128, 128, 128) : (outerWindow ? Color.FromArgb(223, 223, 223) : Color.White);
            Color tlInner = sunken ? Color.FromArgb(64, 64, 64) : Color.White;
            Color brOuter = sunken ? Color.White : Color.FromArgb(64, 64, 64);
            Color brInner = sunken ? Color.FromArgb(223, 223, 223) : Color.FromArgb(128, 128, 128);

            if (outerWindow && !sunken)
            {
                tlOuter = Color.White;
                tlInner = Color.FromArgb(223, 223, 223);
                brOuter = Color.FromArgb(0, 0, 0);
                brInner = Color.FromArgb(128, 128, 128);
            }

            using (Pen p1 = new Pen(tlOuter))
            using (Pen p2 = new Pen(tlInner))
            using (Pen p3 = new Pen(brOuter))
            using (Pen p4 = new Pen(brInner))
            {
                g.DrawLine(p1, rect.Left, rect.Top, rect.Right - 1, rect.Top);
                g.DrawLine(p1, rect.Left, rect.Top, rect.Left, rect.Bottom - 1);
                g.DrawLine(p3, rect.Left, rect.Bottom - 1, rect.Right - 1, rect.Bottom - 1);
                g.DrawLine(p3, rect.Right - 1, rect.Top, rect.Right - 1, rect.Bottom - 1);

                g.DrawLine(p2, rect.Left + 1, rect.Top + 1, rect.Right - 2, rect.Top + 1);
                g.DrawLine(p2, rect.Left + 1, rect.Top + 1, rect.Left + 1, rect.Bottom - 2);
                g.DrawLine(p4, rect.Left + 1, rect.Bottom - 2, rect.Right - 2, rect.Bottom - 2);
                g.DrawLine(p4, rect.Right - 2, rect.Top + 1, rect.Right - 2, rect.Bottom - 2);
            }
        }

        public static void DrawHeaderBar(Graphics g, int width, int headerHeight, float scale)
        {
            if (_current.IsClassic)
            {
                Rectangle bar = new Rectangle((int)Math.Round(4 * scale), (int)Math.Round(4 * scale), width - (int)Math.Round(8 * scale), headerHeight - (int)Math.Round(6 * scale));
                using (LinearGradientBrush lgb = new LinearGradientBrush(bar, _current.HeaderBgStart, _current.HeaderBgEnd, LinearGradientMode.Horizontal))
                {
                    g.FillRectangle(lgb, bar);
                }
            }
            else
            {
                using (Pen divPen = new Pen(_current.DividerColor, 1f))
                {
                    g.DrawLine(divPen, (int)Math.Round(18 * scale), headerHeight, width - (int)Math.Round(18 * scale), headerHeight);
                }
            }
        }

        public static void DrawOuterFrame(Graphics g, int width, int height, bool usedDwmRound, float scale)
        {
            if (_current.IsClassic)
            {
                DrawClassicBevel(g, new Rectangle(0, 0, width, height), false, true);
                return;
            }

            Rectangle borderRect = new Rectangle(0, 0, width - 1, height - 1);
            int outerRadius = _current.UseDwmRound ? (usedDwmRound ? (int)Math.Round(8 * scale) : (int)Math.Round(_current.OuterRadius * scale)) : 0;
            float penWidth = _current.Id == "win10" ? 1.0f : 1.0f;
            using (GraphicsPath borderPath = CreateRoundedRect(borderRect, outerRadius))
            using (Pen borderPen = new Pen(_current.OuterBorderColor, penWidth))
            {
                g.DrawPath(borderPen, borderPath);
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
            if (_current.IsClassic)
            {
                using (Brush b = new SolidBrush(Color.FromArgb(192, 192, 192)))
                {
                    g.FillRectangle(b, rect);
                }
                DrawClassicBevel(g, rect, pressed, false);
                int shift = pressed ? 1 : 0;
                int cx0 = rect.Left + rect.Width / 2 + shift;
                int cy0 = rect.Top + rect.Height / 2 + shift;
                int h0 = (int)Math.Round(4.5f * scale);
                using (Pen p = new Pen(Color.Black, Math.Max(1.6f, 1.8f * scale)))
                {
                    g.DrawLine(p, cx0 - h0, cy0 - h0, cx0 + h0, cy0 + h0);
                    g.DrawLine(p, cx0 + h0, cy0 - h0, cx0 - h0, cy0 + h0);
                }
                return;
            }

            if (hovered || pressed)
            {
                Color bg = pressed ? ButtonPressedBg : ButtonHoverBg;
                int r = (int)Math.Round(_current.ButtonRadius * scale);
                using (GraphicsPath path = CreateRoundedRect(rect, r))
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
            Color holeColor;
            Color color;

            if (_current.IsClassic)
            {
                using (Brush b = new SolidBrush(Color.FromArgb(192, 192, 192)))
                {
                    g.FillRectangle(b, rect);
                }
                DrawClassicBevel(g, rect, pressed, false);
                color = Color.Black;
                holeColor = Color.FromArgb(192, 192, 192);
            }
            else
            {
                if (hovered || pressed)
                {
                    Color bg = pressed ? ButtonPressedBg : ButtonHoverBg;
                    int r = (int)Math.Round(_current.ButtonRadius * scale);
                    using (GraphicsPath path = CreateRoundedRect(rect, r))
                    using (Brush b = new SolidBrush(bg))
                    {
                        g.FillPath(b, path);
                    }
                    holeColor = bg;
                }
                else
                {
                    holeColor = BgColor;
                }
                color = hovered ? TitleTextColor : MutedTextColor;
            }

            int shift = (_current.IsClassic && pressed) ? 1 : 0;
            float cx = rect.Left + rect.Width / 2f + shift;
            float cy = rect.Top + rect.Height / 2f + shift;
            float outerR = 7.0f * scale;
            float midR = 5.1f * scale;
            float innerR = 2.4f * scale;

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

            using (Brush hole = new SolidBrush(holeColor))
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
        public string ThemeId { get; set; }

        public AppSettings()
        {
            HotkeyModifiers = DefaultModifiers;
            HotkeyKey = DefaultKey;
            BackgroundEnabled = true;
            ThemeId = "dark";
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

                        case "theme":
                            s.ThemeId = UiTheme.FindById(v).Id;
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
            sb.AppendLine("theme=" + UiTheme.FindById(ThemeId).Id);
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
                    Accent = UiTheme.Current.ScreenOffAccent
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

        public void ApplyTheme()
        {
            BackColor = UiTheme.BgColor;
            if (IsHandleCreated)
            {
                _usedDwmRound = UiTheme.ApplyDwmRounding(Handle);
                ApplyWindowRegionIfNeeded();
            }
            ApplyDpiLayout(IsHandleCreated ? UiTheme.GetWindowScale(Handle) : UiTheme.GetInitialScale());
            Invalidate();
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
            string bFont = UiTheme.Current.BoldFontFamily;
            string rFont = UiTheme.Current.FontFamily;
            _headerFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 9.5f : 11.0f, FontStyle.Regular);
            _titleFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 9.2f : 10.5f, FontStyle.Regular);
            _subtitleFont = UiTheme.CreateFont(rFont, UiTheme.Current.IsClassic ? 8.0f : 8.5f, FontStyle.Regular);
            _badgeFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 7.6f : 7.8f, FontStyle.Regular);
            _footerFont = UiTheme.CreateFont(rFont, UiTheme.Current.IsClassic ? 7.8f : 8.0f, FontStyle.Regular);

            int width = S(396);
            int padX = S(18);
            int headerHeight = UiTheme.Current.IsClassic ? S(34) : S(50);
            int topAfterHeader = headerHeight + S(12);
            int rowHeight = S(62);
            int rowGap = S(8);
            int btnSize = UiTheme.Current.IsClassic ? S(22) : S(30);
            int rightMargin = UiTheme.Current.IsClassic ? S(9) : S(12);

            _closeRect = new Rectangle(width - rightMargin - btnSize, UiTheme.Current.IsClassic ? (S(4) + (headerHeight - S(6) - btnSize) / 2) : (headerHeight - btnSize) / 2, btnSize, btnSize);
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
            if (_usedDwmRound || UiTheme.Current.OuterRadius <= 0)
            {
                Region = null;
                return;
            }

            using (GraphicsPath path = UiTheme.CreateRoundedRect(new Rectangle(0, 0, Width, Height), S(UiTheme.Current.OuterRadius)))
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

            ThemePalette theme = UiTheme.Current;
            g.Clear(theme.BgColor);

            int headerH = theme.IsClassic ? S(34) : S(50);
            UiTheme.DrawHeaderBar(g, Width, headerH, _scale);

            int rightReserve = _showSettingsButton ? S(92) : S(60);
            int titleLeft = theme.IsClassic ? S(12) : S(20);
            int titleTop = theme.IsClassic ? S(4) : S(1);
            int titleHeight = theme.IsClassic ? headerH - S(6) : S(49);
            Rectangle headerTextRect = new Rectangle(titleLeft, titleTop, Width - rightReserve, titleHeight);
            using (Brush titleBrush = new SolidBrush(theme.HeaderTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Near })
            {
                g.DrawString(_dryRun ? "Energieoptionen (Test)" : "Energieoptionen", _headerFont, titleBrush, headerTextRect, sf);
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
            using (Brush footerBrush = new SolidBrush(theme.MutedTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                g.DrawString("↑↓ Auswählen   ·   Enter Ausführen   ·   Esc Abbrechen", _footerFont, footerBrush, footerRect, sf);
            }

            UiTheme.DrawOuterFrame(g, Width, Height, _usedDwmRound, _scale);
        }

        private void DrawActionRow(Graphics g, Rectangle rect, PowerActionItem item, bool isSelected, bool isPressed)
        {
            ThemePalette theme = UiTheme.Current;
            Color accent = UiTheme.GetActionAccent(item.Kind);
            int radius = S(theme.CardRadius);

            if (theme.IsClassic)
            {
                Color cFill = isSelected
                    ? UiTheme.BlendColors(theme.CardBg, accent, isPressed ? 0.16f : 0.10f)
                    : theme.CardBg;
                using (Brush fillBrush = new SolidBrush(cFill))
                {
                    g.FillRectangle(fillBrush, rect);
                }
                UiTheme.DrawClassicBevel(g, rect, isPressed, false);
                if (isSelected)
                {
                    Rectangle focusRect = new Rectangle(rect.Left + S(4), rect.Top + S(4), rect.Width - S(8), rect.Height - S(8));
                    using (Pen fp = new Pen(accent, 1f))
                    {
                        fp.DashStyle = DashStyle.Dot;
                        g.DrawRectangle(fp, focusRect);
                    }
                }
            }
            else
            {
                Color fill;
                Color border;
                float borderWidth;

                if (isSelected)
                {
                    float tint = theme.IsDark ? (isPressed ? 0.19f : 0.13f) : (isPressed ? 0.14f : 0.09f);
                    fill = UiTheme.BlendColors(theme.CardBg, accent, tint);
                    border = Color.FromArgb(isPressed ? 235 : (theme.IsDark ? 205 : 195), accent.R, accent.G, accent.B);
                    borderWidth = Math.Max(1.4f, 1.5f * _scale);
                }
                else
                {
                    fill = theme.CardBg;
                    border = theme.CardBorder;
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
            }

            int iconBoxSize = S(38);
            Rectangle iconBox = new Rectangle(
                rect.Left + S(12),
                rect.Top + (rect.Height - iconBoxSize) / 2,
                iconBoxSize,
                iconBoxSize
            );

            Color iconBg = isSelected
                ? Color.FromArgb(theme.IsDark ? 48 : 34, accent.R, accent.G, accent.B)
                : theme.IconBoxIdleBg;
            Color iconColor = isSelected ? accent : theme.IconIdleColor;

            if (theme.IsClassic)
            {
                using (Brush iconBgBrush = new SolidBrush(iconBg))
                    g.FillRectangle(iconBgBrush, iconBox);
                UiTheme.DrawClassicBevel(g, iconBox, true, false);
            }
            else
            {
                int iconRadius = theme.CardRadius > 0 ? S(Math.Max(4, theme.CardRadius - 1)) : 0;
                using (GraphicsPath iconPath = UiTheme.CreateRoundedRect(iconBox, iconRadius))
                using (Brush iconBgBrush = new SolidBrush(iconBg))
                {
                    g.FillPath(iconBgBrush, iconPath);
                }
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

            if (theme.IsClassic)
            {
                Color bBg = isSelected ? accent : theme.BadgeIdleBg;
                using (Brush b = new SolidBrush(bBg))
                    g.FillRectangle(b, badgeRect);
                UiTheme.DrawClassicBevel(g, badgeRect, !isSelected, false);
                using (Brush fg = new SolidBrush(isSelected ? Color.White : Color.Black))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(badgeText, _badgeFont, fg, badgeRect, sf);
                }
            }
            else
            {
                Color badgeBg = isSelected
                    ? Color.FromArgb(theme.IsDark ? 56 : 36, accent.R, accent.G, accent.B)
                    : theme.BadgeIdleBg;
                Color badgeBorder = isSelected
                    ? Color.FromArgb(theme.IsDark ? 128 : 138, accent.R, accent.G, accent.B)
                    : theme.BadgeIdleBorder;
                Color badgeFg = isSelected ? (theme.IsDark ? theme.TitleTextColor : accent) : theme.MutedTextColor;
                int br = theme.ButtonRadius > 0 ? S(Math.Max(3, theme.ButtonRadius - 1)) : 0;

                using (GraphicsPath badgePath = UiTheme.CreateRoundedRect(badgeRect, br))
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
            }

            int textLeft = iconBox.Right + S(14);
            int textWidth = badgeRect.Left - S(10) - textLeft;
            Rectangle titleRect = new Rectangle(textLeft, rect.Top + S(11), textWidth, S(22));
            Rectangle subRect = new Rectangle(textLeft, rect.Top + S(32), textWidth, S(18));

            using (Brush tb = new SolidBrush(isSelected ? theme.SelectedRowTextColor : theme.TitleTextColor))
            using (Brush sb = new SolidBrush(isSelected ? theme.SelectedRowSubColor : theme.SubtitleTextColor))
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
        private string _pendingThemeId;
        private readonly string _initialThemeId;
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
        private Rectangle[] _themeRects;
        private Rectangle _cancelBtnRect;
        private Rectangle _saveBtnRect;
        private int _hoveredThemeIndex = -1;
        private int _pressedThemeIndex = -1;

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
            ThemeCard,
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
        public string SelectedThemeId { get { return _pendingThemeId; } }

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
            _initialThemeId = UiTheme.FindById(currentSettings.ThemeId).Id;
            _pendingThemeId = _initialThemeId;
            _themeRects = new Rectangle[UiTheme.Themes.Length];
            UiTheme.SetTheme(_pendingThemeId);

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
            string bFont = UiTheme.Current.BoldFontFamily;
            string rFont = UiTheme.Current.FontFamily;
            _headerFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 9.5f : 11.0f, FontStyle.Regular);
            _sectionFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 8.0f : 8.5f, FontStyle.Regular);
            _titleFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 9.0f : 9.6f, FontStyle.Regular);
            _subtitleFont = UiTheme.CreateFont(rFont, UiTheme.Current.IsClassic ? 7.8f : 8.1f, FontStyle.Regular);
            _badgeFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 9.0f : 9.5f, FontStyle.Regular);
            _btnFont = UiTheme.CreateFont(bFont, UiTheme.Current.IsClassic ? 8.2f : 8.8f, FontStyle.Regular);

            int width = S(508);
            int padX = S(20);
            int innerW = width - padX * 2;
            int headerH = UiTheme.Current.IsClassic ? S(34) : S(50);
            int btnSize = UiTheme.Current.IsClassic ? S(22) : S(30);
            int rightMargin = UiTheme.Current.IsClassic ? S(9) : S(12);

            _closeRect = new Rectangle(width - rightMargin - btnSize, UiTheme.Current.IsClassic ? (S(4) + (headerH - S(6) - btnSize) / 2) : (headerH - btnSize) / 2, btnSize, btnSize);

            int y = headerH + S(12);
            y += S(20);
            _hotkeyBoxRect = new Rectangle(padX, y, innerW, S(44));

            int actionBtnH = S(30);
            int resetW = S(92);
            int changeW = S(118);
            _changeBtnRect = new Rectangle(padX, y + S(51), changeW, actionBtnH);
            _resetBtnRect = new Rectangle(_changeBtnRect.Right + S(8), y + S(51), resetW, actionBtnH);

            y = _changeBtnRect.Bottom + S(42);

            _bgCardRect = new Rectangle(padX, y, innerW, S(54));
            y = _bgCardRect.Bottom + S(8);
            _autoCardRect = new Rectangle(padX, y, innerW, S(54));
            y = _autoCardRect.Bottom + S(8);
            _adminCardRect = new Rectangle(padX, y, innerW, S(54));
            y = _adminCardRect.Bottom + S(32); // space for "Fenster-Thema" label

            int cols = 4;
            int gap = S(8);
            int cardW = (innerW - gap * (cols - 1)) / cols;
            int cardH = S(54);
            for (int i = 0; i < _themeRects.Length; i++)
            {
                int col = i % cols;
                int row = i / cols;
                _themeRects[i] = new Rectangle(padX + col * (cardW + gap), y + row * (cardH + gap), cardW, cardH);
            }

            int themeRows = (_themeRects.Length + cols - 1) / cols;
            y = y + themeRows * cardH + (themeRows - 1) * gap + S(18);

            int footerBtnW = S(104);
            int footerBtnH = S(34);
            _saveBtnRect = new Rectangle(width - padX - footerBtnW, y, footerBtnW, footerBtnH);
            _cancelBtnRect = new Rectangle(_saveBtnRect.Left - S(10) - footerBtnW, y, footerBtnW, footerBtnH);

            ClientSize = new Size(width, _saveBtnRect.Bottom + S(16));
        }

        private void ApplyWindowRegionIfNeeded()
        {
            if (_usedDwmRound || UiTheme.Current.OuterRadius <= 0)
            {
                Region = null;
                return;
            }

            using (GraphicsPath path = UiTheme.CreateRoundedRect(new Rectangle(0, 0, Width, Height), S(UiTheme.Current.OuterRadius)))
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
                UiTheme.SetTheme(_initialThemeId);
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

        private void ApplyLiveTheme(string themeId)
        {
            _pendingThemeId = UiTheme.FindById(themeId).Id;
            UiTheme.SetTheme(_pendingThemeId);
            BackColor = UiTheme.BgColor;
            if (IsHandleCreated)
            {
                _usedDwmRound = UiTheme.ApplyDwmRounding(Handle);
                ApplyWindowRegionIfNeeded();
            }
            ApplyDpiLayout(IsHandleCreated ? UiTheme.GetWindowScale(Handle) : UiTheme.GetInitialScale());
            if (!_isRecording)
            {
                UpdateDefaultStatus();
            }
            Invalidate();
        }

        private int HitTestTheme(Point p)
        {
            for (int i = 0; i < _themeRects.Length; i++)
            {
                if (_themeRects[i].Contains(p))
                    return i;
            }
            return -1;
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
            if (HitTestTheme(p) >= 0) return HitTarget.ThemeCard;
            if (_cancelBtnRect.Contains(p)) return HitTarget.CancelBtn;
            if (_saveBtnRect.Contains(p)) return HitTarget.SaveBtn;
            return HitTarget.None;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            HitTarget h = HitTest(e.Location);
            int th = HitTestTheme(e.Location);
            if (h != _hovered || th != _hoveredThemeIndex)
            {
                _hovered = h;
                _hoveredThemeIndex = th;
                Cursor = h == HitTarget.None ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hovered != HitTarget.None || _hoveredThemeIndex != -1)
            {
                _hovered = HitTarget.None;
                _hoveredThemeIndex = -1;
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
                _pressedThemeIndex = HitTestTheme(e.Location);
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
            int pressedTheme = _pressedThemeIndex;
            _pressed = HitTarget.None;
            _pressedThemeIndex = -1;
            HitTarget released = HitTest(e.Location);
            int releasedTheme = HitTestTheme(e.Location);

            if (pressed != HitTarget.None && pressed == released)
            {
                switch (pressed)
                {
                    case HitTarget.Close:
                    case HitTarget.CancelBtn:
                        UiTheme.SetTheme(_initialThemeId);
                        DialogResult = DialogResult.Cancel;
                        Close();
                        return;

                    case HitTarget.ThemeCard:
                        if (pressedTheme >= 0 && pressedTheme == releasedTheme && pressedTheme < UiTheme.Themes.Length)
                        {
                            ApplyLiveTheme(UiTheme.Themes[pressedTheme].Id);
                            return;
                        }
                        break;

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

            ThemePalette theme = UiTheme.Current;
            g.Clear(theme.BgColor);

            // Header
            int headerH = theme.IsClassic ? S(34) : S(50);
            UiTheme.DrawHeaderBar(g, Width, headerH, _scale);

            Rectangle headerRect = new Rectangle(theme.IsClassic ? S(12) : S(20), theme.IsClassic ? S(4) : S(1), Width - S(72), theme.IsClassic ? headerH - S(6) : S(49));
            using (Brush tb = new SolidBrush(theme.HeaderTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Einstellungen", _headerFont, tb, headerRect, sf);
            }

            UiTheme.DrawCloseIcon(g, _closeRect, _scale, _hovered == HitTarget.Close, _pressed == HitTarget.Close);

            // Hotkey Section Label
            Rectangle sectionRect = new Rectangle(S(20), headerH + S(11), Width - S(40), S(18));
            using (Brush sb = new SolidBrush(theme.SubtitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Globaler Hotkey (Menü öffnen / nach ≥ 1 s schließen)", _sectionFont, sb, sectionRect, sf);
            }

            // Hotkey Display / Recorder Box
            Color boxBorder = _isRecording
                ? theme.AccentAmber
                : (_hovered == HitTarget.HotkeyBox ? theme.PrimaryAccent : theme.CardBorder);
            Color boxBg = _isRecording
                ? UiTheme.BlendColors(theme.CardBg, theme.AccentAmber, 0.14f)
                : theme.CardBg;

            if (theme.IsClassic)
            {
                using (Brush b = new SolidBrush(_isRecording ? Color.FromArgb(255, 250, 210) : Color.White))
                    g.FillRectangle(b, _hotkeyBoxRect);
                UiTheme.DrawClassicBevel(g, _hotkeyBoxRect, true, false);
            }
            else
            {
                using (GraphicsPath bp = UiTheme.CreateRoundedRect(_hotkeyBoxRect, S(theme.CardRadius)))
                {
                    using (Brush b = new SolidBrush(boxBg)) g.FillPath(b, bp);
                    using (Pen p = new Pen(boxBorder, _isRecording ? Math.Max(1.5f, 1.6f * _scale) : 1.1f)) g.DrawPath(p, bp);
                }
            }

            string hotkeyText = _isRecording
                ? "Tastenkombination drücken…"
                : AppSettings.FormatHotkey(_pendingModifiers, _pendingKey);

            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (Brush hb = new SolidBrush(_isRecording ? theme.AccentAmber : theme.TitleTextColor))
            {
                g.DrawString(hotkeyText, _badgeFont, hb, _hotkeyBoxRect, sf);
            }

            // Action Buttons under Hotkey Box
            DrawButton(g, _changeBtnRect, _isRecording ? "Abbrechen" : "Taste ändern", false,
                _hovered == HitTarget.ChangeBtn, _pressed == HitTarget.ChangeBtn);
            DrawButton(g, _resetBtnRect, "Standard", false,
                _hovered == HitTarget.ResetBtn, _pressed == HitTarget.ResetBtn);

            // Helper + live status lines
            Rectangle helperRect = new Rectangle(S(20), _changeBtnRect.Bottom + S(6), Width - S(40), S(16));
            Rectangle statusRect = new Rectangle(S(20), helperRect.Bottom + S(1), Width - S(40), S(17));
            using (Brush m = new SolidBrush(theme.MutedTextColor))
            using (Brush st = new SolidBrush(_statusColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString("Einzeltaste (z. B. Pos1) oder Kombi (z. B. Strg + E) · Standardfunktion wird ersetzt", _subtitleFont, m, helperRect, sf);
                g.DrawString(_statusMessage, _subtitleFont, st, statusRect, sf);
            }

            // Toggle Cards
            DrawToggleCard(g, _bgCardRect, "Im Hintergrund weiterlaufen",
                "Bleibt im Tray aktiv, damit der Hotkey jederzeit funktioniert.",
                _pendingBackground, _hovered == HitTarget.BgCard, _pressed == HitTarget.BgCard);

            DrawToggleCard(g, _autoCardRect, "Mit Windows starten (Autostart)",
                "Startet PowerMenu automatisch minimiert im System-Tray.",
                _pendingAutoStart, _hovered == HitTarget.AutoCard, _pressed == HitTarget.AutoCard);

            DrawToggleCard(g, _adminCardRect, "Auch über Admin-Apps (Task Manager)",
                "Startet per Aufgabenplanung mit Admin-Rechten (einmal UAC).",
                _pendingAdminMode, _hovered == HitTarget.AdminCard, _pressed == HitTarget.AdminCard);

            // Theme Picker Section
            Rectangle themeLabelRect = new Rectangle(S(20), _adminCardRect.Bottom + S(10), Width - S(40), S(18));
            using (Brush sb = new SolidBrush(theme.SubtitleTextColor))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
            {
                g.DrawString("Fenster-Thema (Live-Vorschau)", _sectionFont, sb, themeLabelRect, sf);
            }

            for (int i = 0; i < UiTheme.Themes.Length; i++)
            {
                DrawThemeCard(g, _themeRects[i], UiTheme.Themes[i],
                    UiTheme.Themes[i].Id == _pendingThemeId,
                    i == _hoveredThemeIndex,
                    i == _pressedThemeIndex);
            }

            // Footer Buttons
            if (!theme.IsClassic)
            {
                using (Pen div2 = new Pen(theme.DividerColor, 1f))
                {
                    int divY = _saveBtnRect.Top - S(10);
                    g.DrawLine(div2, S(18), divY, Width - S(18), divY);
                }
            }

            DrawButton(g, _cancelBtnRect, "Abbrechen", false,
                _hovered == HitTarget.CancelBtn, _pressed == HitTarget.CancelBtn);
            DrawButton(g, _saveBtnRect, "Speichern", true,
                _hovered == HitTarget.SaveBtn, _pressed == HitTarget.SaveBtn);

            UiTheme.DrawOuterFrame(g, Width, Height, _usedDwmRound, _scale);
        }

        private void DrawThemeCard(Graphics g, Rectangle rect, ThemePalette palette, bool selected, bool hovered, bool pressed)
        {
            ThemePalette cur = UiTheme.Current;
            int radius = S(Math.Min(cur.CardRadius, 8));

            if (cur.IsClassic)
            {
                using (Brush b = new SolidBrush(selected ? UiTheme.BlendColors(cur.CardBg, cur.PrimaryAccent, 0.14f) : cur.CardBg))
                    g.FillRectangle(b, rect);
                UiTheme.DrawClassicBevel(g, rect, selected || pressed, false);
            }
            else
            {
                Color bg = selected
                    ? UiTheme.BlendColors(cur.CardBg, cur.PrimaryAccent, cur.IsDark ? 0.18f : 0.10f)
                    : (hovered ? UiTheme.BlendColors(cur.CardBg, cur.TitleTextColor, 0.05f) : cur.CardBg);
                Color border = selected
                    ? cur.PrimaryAccent
                    : (hovered ? UiTheme.BlendColors(cur.CardBorder, cur.TitleTextColor, 0.25f) : cur.CardBorder);

                using (GraphicsPath p = UiTheme.CreateRoundedRect(rect, radius))
                {
                    using (Brush b = new SolidBrush(bg)) g.FillPath(b, p);
                    using (Pen pen = new Pen(border, selected ? Math.Max(1.5f, 1.6f * _scale) : 1f)) g.DrawPath(pen, p);
                }
            }

            // Mini preview swatch bar (background + card + accent strip)
            int swPad = S(8);
            int swH = S(18);
            Rectangle swRect = new Rectangle(rect.Left + swPad, rect.Top + S(7), rect.Width - swPad * 2, swH);
            int swRadius = palette.CardRadius > 0 ? S(4) : 0;

            using (GraphicsPath sp = UiTheme.CreateRoundedRect(swRect, swRadius))
            {
                using (Brush bgB = new SolidBrush(palette.BgColor))
                    g.FillPath(bgB, sp);

                if (palette.IsClassic)
                {
                    Rectangle miniTitle = new Rectangle(swRect.Left + 1, swRect.Top + 1, swRect.Width - 2, S(5));
                    using (Brush mt = new SolidBrush(palette.HeaderBgStart))
                        g.FillRectangle(mt, miniTitle);
                }

                // Mini card & accent pills inside swatch
                int cardTop = palette.IsClassic ? swRect.Top + S(8) : swRect.Top + S(4);
                int cardH = palette.IsClassic ? S(7) : swRect.Height - S(8);
                Rectangle miniCard = new Rectangle(swRect.Left + S(5), cardTop, swRect.Width - S(10), cardH);
                using (GraphicsPath mcp = UiTheme.CreateRoundedRect(miniCard, palette.CardRadius > 0 ? S(2) : 0))
                using (Brush mc = new SolidBrush(palette.CardBg))
                    g.FillPath(mc, mcp);

                int dotSize = S(6);
                int dotY = miniCard.Top + (miniCard.Height - dotSize) / 2;
                using (Brush d1 = new SolidBrush(palette.ShutdownAccent))
                    g.FillEllipse(d1, miniCard.Left + S(4), dotY, dotSize, dotSize);
                using (Brush d2 = new SolidBrush(palette.PrimaryAccent))
                    g.FillEllipse(d2, miniCard.Left + S(13), dotY, dotSize, dotSize);
                using (Brush d3 = new SolidBrush(palette.ScreenOffAccent))
                    g.FillEllipse(d3, miniCard.Left + S(22), dotY, dotSize, dotSize);

                using (Pen borderP = new Pen(palette.OuterBorderColor, 1f))
                    g.DrawPath(borderP, sp);
            }

            // Theme label
            Rectangle textRect = new Rectangle(rect.Left + S(4), swRect.Bottom + S(3), rect.Width - S(8), S(20));
            using (Brush tb = new SolidBrush(selected ? (cur.IsDark ? Color.White : cur.PrimaryAccent) : cur.TitleTextColor))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(palette.Name, _subtitleFont, tb, textRect, sf);
            }
        }

        private void DrawButton(Graphics g, Rectangle rect, string text, bool primary, bool hovered, bool pressed)
        {
            ThemePalette theme = UiTheme.Current;
            if (theme.IsClassic)
            {
                Color cBg = primary ? theme.PrimaryAccent : theme.CardBg;
                Color cFg = primary ? Color.White : Color.Black;
                using (Brush b = new SolidBrush(cBg)) g.FillRectangle(b, rect);
                UiTheme.DrawClassicBevel(g, rect, pressed, false);
                Rectangle textR = pressed ? new Rectangle(rect.X + 1, rect.Y + 1, rect.Width, rect.Height) : rect;
                using (Brush fb = new SolidBrush(cFg))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(text, _btnFont, fb, textR, sf);
                }
                return;
            }

            Color bg;
            Color border;
            Color fg = theme.TitleTextColor;

            if (primary)
            {
                bg = pressed ? theme.PrimaryPressed : (hovered ? theme.PrimaryHover : theme.PrimaryAccent);
                border = bg;
                fg = (theme.Id == "nord") ? Color.FromArgb(24, 28, 36) : Color.White;
            }
            else
            {
                bg = pressed ? theme.ButtonPressedBg : (hovered ? theme.ButtonHoverBg : theme.CardBg);
                border = hovered ? UiTheme.BlendColors(theme.CardBorder, theme.TitleTextColor, 0.25f) : theme.CardBorder;
            }

            using (GraphicsPath p = UiTheme.CreateRoundedRect(rect, S(theme.ButtonRadius)))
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
            ThemePalette theme = UiTheme.Current;

            if (theme.IsClassic)
            {
                using (Brush b = new SolidBrush(theme.CardBg)) g.FillRectangle(b, rect);
                UiTheme.DrawClassicBevel(g, rect, pressed, false);
            }
            else
            {
                Color bg = pressed
                    ? UiTheme.BlendColors(theme.CardBg, theme.PrimaryAccent, theme.IsDark ? 0.14f : 0.08f)
                    : (hovered ? UiTheme.BlendColors(theme.CardBg, theme.TitleTextColor, 0.04f) : theme.CardBg);
                Color border = checkedState
                    ? Color.FromArgb(theme.IsDark ? 125 : 155, theme.PrimaryAccent.R, theme.PrimaryAccent.G, theme.PrimaryAccent.B)
                    : (hovered ? UiTheme.BlendColors(theme.CardBorder, theme.TitleTextColor, 0.2f) : theme.CardBorder);

                using (GraphicsPath p = UiTheme.CreateRoundedRect(rect, S(theme.CardRadius)))
                {
                    using (Brush b = new SolidBrush(bg)) g.FillPath(b, p);
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, p);
                }
            }

            int swW = S(38);
            int swH = S(20);
            Rectangle swRect = new Rectangle(rect.Right - S(14) - swW, rect.Top + (rect.Height - swH) / 2, swW, swH);

            if (theme.IsClassic)
            {
                int cbSize = S(16);
                Rectangle cbRect = new Rectangle(rect.Right - S(16) - cbSize, rect.Top + (rect.Height - cbSize) / 2, cbSize, cbSize);
                using (Brush b = new SolidBrush(Color.White)) g.FillRectangle(b, cbRect);
                UiTheme.DrawClassicBevel(g, cbRect, true, false);
                if (checkedState)
                {
                    using (Pen cp = new Pen(Color.Black, Math.Max(1.8f, 2.0f * _scale)))
                    {
                        g.DrawLine(cp, cbRect.Left + S(3), cbRect.Top + S(8), cbRect.Left + S(6), cbRect.Top + S(12));
                        g.DrawLine(cp, cbRect.Left + S(6), cbRect.Top + S(12), cbRect.Right - S(3), cbRect.Top + S(4));
                    }
                }
            }
            else
            {
                Color trackColor = checkedState ? theme.PrimaryAccent : theme.ToggleOffBg;
                int tr = theme.ButtonRadius > 0 ? swH / 2 : 0;
                using (GraphicsPath tp = UiTheme.CreateRoundedRect(swRect, tr))
                using (Brush tb = new SolidBrush(trackColor))
                {
                    g.FillPath(tb, tp);
                }

                int knobSize = S(14);
                int knobPad = (swH - knobSize) / 2;
                int knobX = checkedState ? (swRect.Right - knobPad - knobSize) : (swRect.Left + knobPad);
                Color knobColor = (checkedState && theme.Id == "nord") ? Color.FromArgb(24, 28, 36) : Color.White;
                using (Brush kb = new SolidBrush(knobColor))
                {
                    if (theme.ButtonRadius > 0)
                        g.FillEllipse(kb, knobX, swRect.Top + knobPad, knobSize, knobSize);
                    else
                        g.FillRectangle(kb, knobX, swRect.Top + knobPad, knobSize, knobSize);
                }
            }

            int textLeft = rect.Left + S(14);
            int textW = swRect.Left - S(10) - textLeft;
            Rectangle tRect = new Rectangle(textLeft, rect.Top + S(8), textW, S(20));
            Rectangle sRect = new Rectangle(textLeft, rect.Top + S(28), textW, S(17));

            using (Brush titleB = new SolidBrush(theme.TitleTextColor))
            using (Brush subB = new SolidBrush(theme.SubtitleTextColor))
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
            UiTheme.SetTheme(_settings.ThemeId);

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
                    _settings.ThemeId = sf.SelectedThemeId;
                    UiTheme.SetTheme(_settings.ThemeId);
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
            _menuForm.ApplyTheme();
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
            string overrideTheme = null;

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string raw = args[i];
                    if (string.IsNullOrEmpty(raw))
                        continue;

                    string arg = raw.Trim().ToLowerInvariant();
                    if ((arg == "--theme" || arg == "/theme") && i + 1 < args.Length)
                    {
                        overrideTheme = args[++i];
                        continue;
                    }
                    if (arg.StartsWith("--theme="))
                    {
                        overrideTheme = arg.Substring(8);
                        continue;
                    }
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
                AppSettings previewSettings = AppSettings.Load();
                if (!string.IsNullOrEmpty(overrideTheme))
                {
                    previewSettings.ThemeId = UiTheme.FindById(overrideTheme).Id;
                }
                UiTheme.SetTheme(previewSettings.ThemeId);

                if (openSettings)
                {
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
                        using (SettingsForm sf = new SettingsForm(previewSettings, AdminHelper.GetEffectiveAutoStartEnabled(), AdminHelper.IsAdminTaskInstalled(), AdminHelper.IsRunningAsAdmin(), true, "", true))
                        {
                            if (sf.ShowDialog(previewForm) == DialogResult.OK)
                            {
                                previewSettings.ThemeId = sf.SelectedThemeId;
                                UiTheme.SetTheme(previewSettings.ThemeId);
                                previewForm.ApplyTheme();
                            }
                            else
                            {
                                UiTheme.SetTheme(previewSettings.ThemeId);
                                previewForm.ApplyTheme();
                            }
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
