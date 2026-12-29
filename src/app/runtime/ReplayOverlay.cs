using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed class ReplayOverlay : Form
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point location,
        ref Size size, IntPtr source, ref Point origin, uint key, ref uint blend, uint flags);

    readonly Stopwatch clock = new Stopwatch();
    readonly Timer timer = new Timer { Interval = 16 };
    readonly string detail;
    readonly Color accent;
    readonly bool success;
    readonly int targetX;
    readonly float scale;
    readonly int cardWidth;
    const int PaddingPx = 14;
    readonly float SizeMultiplier = Setting("OBS_REPLAY_SIZE", 116, 80, 180) / 100f;
    readonly double DurationMs = Setting("OBS_REPLAY_DURATION", 5000, 1000, 15000);
    static int Setting(string key, int fallback, int min, int max) {
        int value;
        if (!int.TryParse(Environment.GetEnvironmentVariable(key), out value)) return fallback;
        return Math.Max(min, Math.Min(max, value));
    }
    const double FadeMs = 240;
    IntPtr dc;
    Bitmap card;

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            // NOACTIVATE | TOOLWINDOW | LAYERED | TRANSPARENT (pass mouse input through)
            cp.ExStyle |= 0x080800A0;
            return cp;
        }
    }

    ReplayOverlay(string text, bool ok, IntPtr foreground, int duration = 0, int percent = 0) {
        if (duration > 0) DurationMs = duration;
        if (percent > 0) SizeMultiplier = percent / 100f;
        detail = text;
        success = ok;
        accent = ok ? Color.FromArgb(157, 238, 103) : Color.FromArgb(255, 191, 95);
        Text = "OBS Replay Overlay";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        var area = Screen.FromHandle(foreground).WorkingArea;
        Location = area.Location;
        uint dpi = GetDpiForWindow(Handle);
        scale = (dpi == 0 ? 96 : dpi) / 96f * SizeMultiplier;
        using (var g = CreateGraphics())
        using (var font = new Font("Segoe UI", Px(13), GraphicsUnit.Pixel)) {
            cardWidth = Math.Min(360, Math.Max(246, 92 + (int)Math.Ceiling(g.MeasureString(text, font).Width / scale)));
        }
        ClientSize = new Size(Px(cardWidth + 2 * PaddingPx), Px(72 + 2 * PaddingPx));
        targetX = area.Right - Width - Px(24 - PaddingPx);
        Location = new Point(targetX, area.Top + Px(24 - PaddingPx));
        timer.Tick += Animate;
    }

    int Px(float value) { return (int)Math.Round(value * scale); }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        // Ask compatible Windows capture APIs to omit the banner.
        SetWindowDisplayAffinity(Handle, 0x11);
        card = RenderCard();
        dc = CreateCompatibleDC(IntPtr.Zero);
        clock.Start();
        timer.Start();
    }

    void Animate(object sender, EventArgs e) {
        double ms = clock.Elapsed.TotalMilliseconds;
        if (ms >= DurationMs) { timer.Stop(); Close(); return; }
        double enter = 1 - Math.Pow(1 - Math.Min(1, ms / FadeMs), 3);
        double exit = Math.Pow(Math.Max(0, (ms - DurationMs + FadeMs) / FadeMs), 2);
        var position = new Point(targetX + Px((float)(18 * (1 - enter) + 8 * exit)), Top);
        var origin = Point.Empty;
        var size = ClientSize;
        // AC_SRC_ALPHA with a global opacity for the entrance and exit.
        uint blend = 0x01000000u | ((uint)Math.Round(255 * enter * (1 - exit)) << 16);
        using (var frame = (Bitmap)card.Clone()) {
            DrawCountdown(frame, 1 - ms / DurationMs);
            var bitmap = frame.GetHbitmap(Color.FromArgb(0));
            var original = SelectObject(dc, bitmap);
            try {
                if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size, dc, ref origin, 0, ref blend, 2))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            } finally {
                SelectObject(dc, original);
                DeleteObject(bitmap);
            }
        }
        timer.Interval = ms >= FadeMs && ms < DurationMs - FadeMs ? 32 : 16;
    }

    void DrawCountdown(Bitmap frame, double remaining) {
        using (var g = Graphics.FromImage(frame))
        using (var track = new Pen(Color.FromArgb(42, Color.White), Px(2)))
        using (var fill = new Pen(accent, Px(2))) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float left = Px(PaddingPx + 17), right = Px(PaddingPx + cardWidth - 17);
            float y = Px(PaddingPx + 64) + (Px(2) % 2) * .5f;
            track.StartCap = track.EndCap = fill.StartCap = fill.EndCap = LineCap.Round;
            g.DrawLine(track, left, y, right, y);
            g.DrawLine(fill, left, y, left + (right-left) * (float)remaining, y);
        }
    }

    static GraphicsPath Rounded(float x, float y, float width, float height, float radius) {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + width - d, y, d, d, 270, 90);
        p.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        p.AddArc(x, y + height - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    Bitmap RenderCard() {
        // Supersample curves once. Draw text afterwards at the monitor's native
        // pixel size so downsampling never softens the glyphs.
        var image = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
        int samples = scale < 2 ? 3 : 2;
        using (var art = new Bitmap(image.Width * samples, image.Height * samples, PixelFormat.Format32bppPArgb))
        using (var g = Graphics.FromImage(image)) {
            using (var vector = Graphics.FromImage(art)) DrawSurface(vector, scale * samples);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(art, new Rectangle(0,0,image.Width,image.Height), 0,0,art.Width,art.Height,GraphicsUnit.Pixel);
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var title = new Font("Segoe UI Semibold", Px(16), GraphicsUnit.Pixel))
            using (var subtitle = new Font("Segoe UI", Px(13), GraphicsUnit.Pixel))
            using (var muted = new SolidBrush(Color.FromArgb(196, 203, 212)))
            using (var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter,
                                                   FormatFlags = StringFormatFlags.NoWrap }) {
                g.DrawString(success ? "Replay saved" : "Check replay folder", title, Brushes.White,
                    Px(PaddingPx + 69), Px(PaddingPx + 14));
                g.DrawString(detail, subtitle, muted, new RectangleF(Px(PaddingPx + 70),
                    Px(PaddingPx + 37), Px(cardWidth - 86), Px(23)), format);
            }
        }
        return image;
    }

    void DrawSurface(Graphics g, float resolution) {
        using (var face = Rounded(0, 0, cardWidth, 72, 15))
        using (var surface = new LinearGradientBrush(new Rectangle(0,0,cardWidth,72),
                Color.FromArgb(251, 31, 35, 40), Color.FromArgb(249, 16, 18, 22), 25f))
        using (var edge = new Pen(Color.FromArgb(42, Color.White), 1))
        using (var tint = new SolidBrush(Color.FromArgb(25, accent)))
        using (var pen = new Pen(accent, 2.2f)) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(resolution, resolution);
            g.TranslateTransform(PaddingPx, PaddingPx);
            for (int i = 10; i >= 1; i--)
                using (var shadow = Rounded(-i, 3-i, cardWidth+2*i, 72+2*i, 15+i))
                using (var shade = new SolidBrush(Color.FromArgb(2*(11-i), Color.Black)))
                    g.FillPath(shade, shadow);
            g.FillPath(surface, face);
            g.DrawPath(edge, face);
            g.FillEllipse(tint, 16, 15, 42, 42);
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            if (success) {
                g.DrawArc(pen, 26, 25, 22, 22, 222, 315);
                g.DrawLines(pen, new Point[] { new Point(26,24), new Point(26,30), new Point(32,30) });
                g.DrawLines(pen, new Point[] { new Point(33,36), new Point(36,39), new Point(41,34) });
            } else {
                g.DrawLine(pen, 37, 27, 37, 38);
                g.DrawLine(pen, 37, 43, 37, 44);
            }
        }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            timer.Dispose();
            if (card != null) { card.Dispose(); card = null; }
            if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; }
        }
        base.Dispose(disposing);
    }

    public static void Display(string text, bool ok, IntPtr foreground) {
        ShowOverlay(text, ok, foreground, 0, 0);
    }

    static void ShowOverlay(string text, bool ok, IntPtr foreground, int duration, int percent) {
        if (foreground == IntPtr.Zero) foreground = GetForegroundWindow();
        var old = SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            using (var form = new ReplayOverlay(text, ok, foreground, duration, percent)) Application.Run(form);
        } finally {
            if (old != IntPtr.Zero) SetThreadDpiAwarenessContext(old);
        }
    }

    public static void Preview(int duration, int percent) {
        ShowOverlay("Test notification", true, IntPtr.Zero, duration, percent);
    }
}
