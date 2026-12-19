// WipeLock - blacks out every screen and swallows all keyboard and mouse input
// until you type the unlock word, so you can wipe the keyboard, mouse and screens.
//
// Usage:  WipeLock.exe [unlockWord] [autoUnlockMinutes] [--demo]
//   defaults: unlock word "unlock", auto-unlock after 10 minutes (safety net).
//   --demo plays the screens without blocking anything; any key or click closes it.
// Ctrl+Alt+Del cannot be blocked by any app; it stays as an emergency exit.
//
// Screens: red light while counting down (hands off), green light "Clean!" once
// input is locked, then it fades to black so smudges are easy to see.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        string word = "unlock";
        double minutes = 10;
        bool demo = false;
        var rest = new List<string>();
        foreach (var a in args)
        {
            if (a.Equals("--demo", StringComparison.OrdinalIgnoreCase)) demo = true;
            else rest.Add(a);
        }
        if (rest.Count > 0 && rest[0].Trim().Length > 0) word = rest[0].Trim();
        if (rest.Count > 1)
        {
            double m;
            if (double.TryParse(rest[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out m) && m > 0) minutes = m;
        }

        // Only letters and digits can be detected; drop anything else.
        var clean = new StringBuilder();
        foreach (char c in word.ToUpperInvariant())
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) clean.Append(c);
        if (clean.Length < 3) clean = new StringBuilder("UNLOCK");

        // Work in real pixels so the overlay and its text line up on scaled displays.
        try { SetProcessDPIAware(); } catch { }
        Application.EnableVisualStyles();
        Application.Run(new LockContext(clean.ToString(), TimeSpan.FromMinutes(minutes), demo));
    }
}

class LockContext : ApplicationContext
{
    const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
    const int WM_KEYDOWN = 0x0100, WM_SYSKEYDOWN = 0x0104;
    const double ArmSeconds = 3;     // red light countdown
    const double GreenSeconds = 2;   // green "Clean!" before fading
    const double FadeSeconds = 1.2;  // green to black
    const double DemoSeconds = 12;   // demo closes itself after this

    static readonly Color Red = Color.FromArgb(200, 24, 32);
    static readonly Color Green = Color.FromArgb(22, 170, 72);
    static readonly Color Dim = Color.FromArgb(110, 110, 110);
    static readonly Color Dimmer = Color.FromArgb(70, 70, 70);

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int n, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);

    readonly string word;
    readonly TimeSpan autoUnlock;
    readonly bool demo;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly OverlayForm[] forms;
    readonly Timer timer = new Timer();
    readonly HookProc kbProc, mouseProc; // kept as fields so the GC never frees them
    IntPtr kbHook = IntPtr.Zero, mouseHook = IntPtr.Zero;
    string typed = "";
    bool armed, done;

    public LockContext(string word, TimeSpan autoUnlock, bool demo)
    {
        this.word = word;
        this.autoUnlock = autoUnlock;
        this.demo = demo;
        kbProc = KeyboardHook;
        mouseProc = MouseHook;

        var screens = Screen.AllScreens;
        forms = new OverlayForm[screens.Length];
        for (int i = 0; i < screens.Length; i++)
        {
            forms[i] = new OverlayForm(screens[i].Bounds, screens[i].Primary);
            if (demo)
            {
                forms[i].KeyDown += delegate { Unlock(); };
                forms[i].MouseDown += delegate { Unlock(); };
            }
            forms[i].Show();
        }
        if (!demo) Cursor.Hide();

        timer.Interval = 40;
        timer.Tick += delegate { Tick(); };
        timer.Start();
        Tick();
    }

    void Tick()
    {
        if (done) return;
        double t = clock.Elapsed.TotalSeconds;

        if (!armed && t >= ArmSeconds)
        {
            armed = true;
            if (!demo)
            {
                // Arm after the countdown so keys still held from launching are released first.
                IntPtr mod = GetModuleHandle(null);
                kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, kbProc, mod, 0);
                mouseHook = SetWindowsHookEx(WH_MOUSE_LL, mouseProc, mod, 0);
                if (kbHook == IntPtr.Zero || mouseHook == IntPtr.Zero)
                {
                    Unlock();
                    MessageBox.Show("WipeLock could not block input (hook failed).", "WipeLock");
                    return;
                }
            }
        }

        double sinceArm = Math.Max(0, t - ArmSeconds);
        TimeSpan left = autoUnlock - TimeSpan.FromSeconds(sinceArm);
        if (armed && left <= TimeSpan.Zero) { Unlock(); return; }
        if (demo && t >= DemoSeconds) { Unlock(); return; }

        string hint = demo ? "Demo: input is not blocked. Press any key or click to close."
                           : string.Format("Auto-unlock in {0}:{1:00}   ·   Ctrl+Alt+Del still works",
                                 (int)left.TotalMinutes, left.Seconds);

        Color back; string big; float bigSize; Color bigColor; string line1, line2;
        if (!armed)
        {
            // Red light: hands off.
            back = Red;
            big = Math.Ceiling(ArmSeconds - t).ToString();
            bigSize = 120f; bigColor = Color.White;
            line1 = "Hands off the keyboard and mouse";
            line2 = "";
        }
        else
        {
            line1 = "Type  " + word.ToLowerInvariant() + "  to unlock        " + Progress();
            line2 = hint;
            if (sinceArm < GreenSeconds + FadeSeconds)
            {
                // Green light: go clean. Then fade to black.
                double k = Math.Max(0, (sinceArm - GreenSeconds) / FadeSeconds);
                back = Lerp(Green, Color.Black, k);
                big = "Clean!";
                bigSize = 96f;
                bigColor = Lerp(Color.White, Dim, k);
            }
            else
            {
                back = Color.Black;
                big = "Locked for cleaning";
                bigSize = 28f; bigColor = Dim;
            }
        }

        foreach (var f in forms)
        {
            f.TopMost = true;
            f.SetView(back, big, bigSize, bigColor, line1, line2);
        }
    }

    static Color Lerp(Color a, Color b, double k)
    {
        k = Math.Min(1, Math.Max(0, k));
        return Color.FromArgb(
            (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }

    string Progress()
    {
        int got = MatchedPrefix();
        var sb = new StringBuilder();
        for (int i = 0; i < word.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(i < got ? word[i] : '_');
        }
        return sb.ToString();
    }

    // How many letters of the word have been typed so far (longest prefix that ends the buffer).
    int MatchedPrefix()
    {
        for (int n = Math.Min(word.Length, typed.Length); n > 0; n--)
            if (typed.EndsWith(word.Substring(0, n), StringComparison.Ordinal)) return n;
        return 0;
    }

    IntPtr KeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || done) return CallNextHookEx(kbHook, nCode, wParam, lParam);

        int msg = wParam.ToInt32();
        if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
        {
            int vk = Marshal.ReadInt32(lParam);
            if ((vk >= 0x41 && vk <= 0x5A) || (vk >= 0x30 && vk <= 0x39))
            {
                // Ignore auto-repeat of the same key so a held key does not flood the buffer.
                char c = (char)vk;
                if (typed.Length == 0 || typed[typed.Length - 1] != c || MatchedPrefix() == 0)
                    typed += c;
                if (typed.Length > 64) typed = typed.Substring(typed.Length - 32);
                if (typed.EndsWith(word, StringComparison.Ordinal))
                    forms[0].BeginInvoke((Action)Unlock);
            }
        }
        return (IntPtr)1; // swallow every key, including Win, Alt+Tab, Ctrl+Esc
    }

    IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0 || done) return CallNextHookEx(mouseHook, nCode, wParam, lParam);
        return (IntPtr)1; // swallow moves, clicks and wheel
    }

    void Unlock()
    {
        if (done) return;
        done = true;
        timer.Stop();
        if (kbHook != IntPtr.Zero) UnhookWindowsHookEx(kbHook);
        if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
        if (!demo) Cursor.Show();
        foreach (var f in forms) f.Close();
        ExitThread();
    }
}

class OverlayForm : Form
{
    public readonly bool IsPrimary;
    string big = "", line1 = "", line2 = "";
    float bigSize = 28f;
    Color bigColor = Color.White;
    Font bigFont;
    readonly Font bodyFont = new Font("Segoe UI", 14f, FontStyle.Regular);

    public OverlayForm(Rectangle bounds, bool primary)
    {
        IsPrimary = primary;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = bounds;
        BackColor = Color.Black;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        Text = "WipeLock";
        bigFont = new Font("Segoe UI Semibold", bigSize);
    }

    public void SetView(Color back, string b, float size, Color color, string l1, string l2)
    {
        bool changed = false;
        if (BackColor != back) { BackColor = back; changed = true; }
        if (size != bigSize) { bigSize = size; bigFont.Dispose(); bigFont = new Font("Segoe UI Semibold", size); changed = true; }
        if (b != big || color != bigColor || l1 != line1 || l2 != line2) changed = true;
        big = b; bigColor = color; line1 = l1; line2 = l2;
        if (changed) Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far };
        int w = ClientSize.Width, cy = ClientSize.Height / 2;

        // Big word on every screen, sitting just above the middle.
        using (var bb = new SolidBrush(bigColor))
            g.DrawString(big, bigFont, bb, new RectangleF(0, 0, w, cy - 6), fmt);

        if (!IsPrimary) return;
        // Small status lines on the main screen only. White-ish on colour, dim on black.
        bool dark = BackColor.R + BackColor.G + BackColor.B < 90;
        Color c1 = dark ? Color.FromArgb(110, 110, 110) : Color.FromArgb(235, 255, 255, 255);
        Color c2 = dark ? Color.FromArgb(70, 70, 70) : Color.FromArgb(180, 255, 255, 255);
        var top = new StringFormat { Alignment = StringAlignment.Center };
        using (var b1 = new SolidBrush(c1))
        using (var b2 = new SolidBrush(c2))
        {
            float s = g.DpiY / 96f;
            g.DrawString(line1, bodyFont, b1, new RectangleF(0, cy + 14 * s, w, 40 * s), top);
            g.DrawString(line2, bodyFont, b2, new RectangleF(0, cy + 54 * s, w, 40 * s), top);
        }
    }
}
