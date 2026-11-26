// HexPicker - tiny tray eyedropper for Windows.
// Hotkey: Ctrl+Alt+C  (or left-click the tray icon)
// No networking code, no files written, history lives in RAM only.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Native
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] public static extern IntPtr CreateIconIndirect(ref ICONINFO ii);
    [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO ii);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int x1, int y1, int rop);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("kernel32.dll")] public static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr min, IntPtr max);

    [StructLayout(LayoutKind.Sequential)]
    public struct ICONINFO
    {
        public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public IntPtr hbmMask;
        public IntPtr hbmColor;
    }
}

static class Dropper
{
    // Draws a 32x32 eyedropper. Tip (hotspot) is at (3,28).
    public static Bitmap Draw()
    {
        Bitmap b = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // white outline pass, then colour pass
            Stroke(g, 21, 11, 25, 7, 8, Color.White, 3);
            Stroke(g, 8, 23, 20, 11, 6, Color.White, 3);
            Stroke(g, 3, 28, 8, 23, 2, Color.White, 3);
            Stroke(g, 21, 11, 25, 7, 8, Color.FromArgb(50, 50, 50), 0);
            Stroke(g, 8, 23, 20, 11, 6, Color.FromArgb(120, 120, 120), 0);
            Stroke(g, 3, 28, 8, 23, 2, Color.Black, 0);
        }
        return b;
    }

    static void Stroke(Graphics g, float x1, float y1, float x2, float y2, float w, Color c, float extra)
    {
        using (Pen p = new Pen(c, w + extra))
        {
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            g.DrawLine(p, x1, y1, x2, y2);
        }
    }

    public static Cursor MakeCursor(Bitmap bmp, int hx, int hy)
    {
        IntPtr hIcon = bmp.GetHicon();
        Native.ICONINFO ii;
        Native.GetIconInfo(hIcon, out ii);
        ii.fIcon = false;
        ii.xHotspot = hx;
        ii.yHotspot = hy;
        IntPtr hc = Native.CreateIconIndirect(ref ii);
        Native.DeleteObject(ii.hbmMask);
        Native.DeleteObject(ii.hbmColor);
        Native.DestroyIcon(hIcon);
        return new Cursor(hc);
    }
}

// Full-screen overlay showing a frozen screenshot; click = pick, Esc/right-click = cancel.
class PickerForm : Form
{
    Bitmap shot;
    Point mouse;
    bool hasMouse;
    Font font = new Font("Consolas", 11f, FontStyle.Bold);
    public string Result;

    public PickerForm(Cursor cursor)
    {
        Rectangle vs = SystemInformation.VirtualScreen;
        shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(shot))
        {
            IntPtr hdcDest = g.GetHdc();
            IntPtr hdcSrc = Native.GetDC(IntPtr.Zero);
            // SRCCOPY (0x00CC0020) | CAPTUREBLT (0x40000000) also captures layered windows
            Native.BitBlt(hdcDest, 0, 0, vs.Width, vs.Height, hdcSrc, vs.X, vs.Y, 0x00CC0020 | 0x40000000);
            Native.ReleaseDC(IntPtr.Zero, hdcSrc);
            g.ReleaseHdc(hdcDest);
        }

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = vs;
        TopMost = true;
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        Cursor = cursor;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Rectangle vs = SystemInformation.VirtualScreen;
        Bounds = vs;
        Activate();
        mouse = PointToClient(Cursor.Position);
        hasMouse = true;
        Invalidate();
    }

    Rectangle LabelRect(Point p)
    {
        int w = 96, h = 28;
        int x = p.X + 12, y = p.Y + 12;
        if (x + w > ClientSize.Width) x = p.X - 12 - w;
        if (y + h > ClientSize.Height) y = p.Y - 12 - h;
        return new Rectangle(x, y, w, h);
    }

    Color PixelAt(Point p)
    {
        int x = Math.Max(0, Math.Min(shot.Width - 1, p.X));
        int y = Math.Max(0, Math.Min(shot.Height - 1, p.Y));
        return shot.GetPixel(x, y);
    }

    public static string Hex(Color c)
    {
        return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Rectangle clip = e.ClipRectangle;
        g.DrawImage(shot, clip, clip, GraphicsUnit.Pixel);
        if (!hasMouse) return;

        Rectangle r = LabelRect(mouse);
        if (!r.IntersectsWith(clip)) return;

        Color px = PixelAt(mouse);
        using (SolidBrush fill = new SolidBrush(px))
            g.FillRectangle(fill, r);
        g.DrawRectangle(Pens.Black, r);
        Rectangle inner = Rectangle.Inflate(r, -1, -1);
        g.DrawRectangle(Pens.White, inner);

        double lum = 0.299 * px.R + 0.587 * px.G + 0.114 * px.B;
        Color txt = lum > 150 ? Color.Black : Color.White;
        using (SolidBrush tb = new SolidBrush(txt))
        using (StringFormat sf = new StringFormat())
        {
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            g.DrawString(Hex(px), font, tb, r, sf);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Rectangle old = LabelRect(mouse);
        mouse = e.Location;
        hasMouse = true;
        Rectangle now = LabelRect(mouse);
        Invalidate(Rectangle.Inflate(Rectangle.Union(old, now), 3, 3));
        base.OnMouseMove(e);
    }

    // Act on mouse UP so the click is fully consumed and doesn't leak to the app underneath.
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            Result = Hex(PixelAt(e.Location));
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        base.OnKeyDown(e);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        shot.Dispose();
        font.Dispose();
    }
}

class HotkeyWindow : NativeWindow, IDisposable
{
    const int WM_HOTKEY = 0x0312;
    public event Action Pressed;

    public HotkeyWindow()
    {
        CreateHandle(new CreateParams());
    }

    public bool Register()
    {
        // Ctrl + Alt + C   (MOD_ALT=1, MOD_CONTROL=2, MOD_NOREPEAT=0x4000)
        return Native.RegisterHotKey(Handle, 1, 0x4000 | 2 | 1, (uint)Keys.C);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && Pressed != null) Pressed();
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Native.UnregisterHotKey(Handle, 1);
        DestroyHandle();
    }
}

class TrayApp : ApplicationContext
{
    const string AppName = "HexPicker";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const int MaxHistory = 5;

    NotifyIcon tray;
    ContextMenuStrip menu;
    HotkeyWindow hotkey;
    Cursor cursor;
    PickerForm picker;
    List<string> history = new List<string>();   // RAM only
    ToolStripMenuItem[] slots = new ToolStripMenuItem[MaxHistory];
    ToolStripMenuItem noneItem;
    ToolStripMenuItem autoItem;
    List<Image> swatches = new List<Image>();

    public TrayApp()
    {
        Bitmap bmp = Dropper.Draw();
        cursor = Dropper.MakeCursor(bmp, 3, 28);

        menu = new ContextMenuStrip();
        menu.Items.Add(new ToolStripMenuItem("Pick color   (Ctrl+Alt+C)", null,
            delegate { PickDelayed(); }));
        menu.Items.Add(new ToolStripSeparator());

        ToolStripMenuItem header = new ToolStripMenuItem("Recent colors");
        header.Enabled = false;
        menu.Items.Add(header);

        noneItem = new ToolStripMenuItem("(none yet)");
        noneItem.Enabled = false;
        menu.Items.Add(noneItem);

        for (int i = 0; i < MaxHistory; i++)
        {
            ToolStripMenuItem it = new ToolStripMenuItem();
            it.Visible = false;
            it.Click += delegate(object s, EventArgs e)
            {
                ToolStripMenuItem mi = (ToolStripMenuItem)s;
                SetClipboard(mi.Tag as string);
            };
            slots[i] = it;
            menu.Items.Add(it);
        }

        menu.Items.Add(new ToolStripSeparator());
        autoItem = new ToolStripMenuItem("Start with Windows");
        autoItem.Click += delegate { SetAutostart(!IsAutostart()); };
        menu.Items.Add(autoItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitApp(); }));
        menu.Opening += delegate { RefreshMenu(); };

        tray = new NotifyIcon();
        try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { tray.Icon = Icon.FromHandle(bmp.GetHicon()); }
        if (tray.Icon == null) tray.Icon = Icon.FromHandle(bmp.GetHicon());
        tray.Text = "HexPicker - Ctrl+Alt+C";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Pick();
        };
        tray.Visible = true;

        hotkey = new HotkeyWindow();
        hotkey.Pressed += Pick;
        if (!hotkey.Register())
        {
            tray.ShowBalloonTip(4000, "HexPicker",
                "Ctrl+Alt+C is already used by another program. You can still click the tray icon.",
                ToolTipIcon.Warning);
        }

        TrimMemory();
    }

    void Pick()
    {
        if (picker != null) return;
        PickerForm p = new PickerForm(cursor);
        picker = p;
        p.FormClosed += delegate
        {
            if (picker != p) return;   // ignore duplicate close notifications
            string result = p.Result;
            picker = null;
            if (result != null) Commit(result);
            TrimMemory();
        };
        p.Show();
    }

    // When started from the menu, wait for the menu to disappear before taking the screenshot.
    void PickDelayed()
    {
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
        t.Interval = 250;
        t.Tick += delegate { t.Stop(); t.Dispose(); Pick(); };
        t.Start();
    }

    void Commit(string hex)
    {
        history.Remove(hex);
        history.Insert(0, hex);
        while (history.Count > MaxHistory) history.RemoveAt(history.Count - 1);
        SetClipboard(hex);
    }

    static void SetClipboard(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        for (int i = 0; i < 5; i++)
        {
            try { Clipboard.SetDataObject(text, true); return; }
            catch { Thread.Sleep(40); }
        }
    }

    void RefreshMenu()
    {
        foreach (Image im in swatches) im.Dispose();
        swatches.Clear();

        noneItem.Visible = history.Count == 0;
        for (int i = 0; i < MaxHistory; i++)
        {
            if (i < history.Count)
            {
                string hex = history[i];
                Bitmap sw = new Bitmap(16, 16);
                using (Graphics g = Graphics.FromImage(sw))
                {
                    g.Clear(ColorTranslator.FromHtml(hex));
                    g.DrawRectangle(Pens.Gray, 0, 0, 15, 15);
                }
                swatches.Add(sw);
                slots[i].Text = hex;
                slots[i].Tag = hex;
                slots[i].Image = sw;
                slots[i].Visible = true;
            }
            else
            {
                slots[i].Visible = false;
                slots[i].Image = null;
            }
        }
        autoItem.Checked = IsAutostart();
    }

    static bool IsAutostart()
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            return k != null && k.GetValue(AppName) != null;
    }

    static void SetAutostart(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
        {
            if (k == null) return;
            if (on) k.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
            else k.DeleteValue(AppName, false);
        }
    }

    static void TrimMemory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Native.SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
    }

    void ExitApp()
    {
        tray.Visible = false;
        hotkey.Dispose();
        tray.Dispose();
        ExitThread();
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        using (Mutex m = new Mutex(true, @"Local\HexPicker_SingleInstance", out created))
        {
            if (!created) return;

            try { Native.SetProcessDpiAwarenessContext((IntPtr)(-4)); }   // per-monitor v2
            catch { try { Native.SetProcessDPIAware(); } catch { } }

            Application.EnableVisualStyles();
            Application.Run(new TrayApp());
        }
    }
}
