// Click particles: 8 bright dots burst out on every left click.
// Windows can't animate a cursor on click, so this overlay draws them itself.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ConfettiCursor
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var ctx = new TrayContext())
                Application.Run(ctx);
        }
    }

    sealed class TrayContext : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly Hook hook;

        public TrayContext()
        {
            tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "Confetti Cursor", Visible = true };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Quit", null, (s, e) => { hook.Dispose(); tray.Visible = false; ExitThread(); });
            tray.ContextMenuStrip = menu;
            hook = new Hook();
            hook.Clicked += Burst.Spawn;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { hook.Dispose(); tray.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // Global left-button hook. Passive: never swallows the click.
    sealed class Hook : IDisposable
    {
        delegate IntPtr Proc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr hMod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string n);

        IntPtr handle;
        readonly Proc proc;
        public event Action<int, int> Clicked;

        public Hook()
        {
            proc = Callback;
            handle = SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
            if (handle == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        }

        IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // WM_LBUTTONDOWN; skip ctrl+click
            if (nCode >= 0 && wParam == (IntPtr)0x0201 && (GetAsyncKeyState(0x11) & 0x8000) == 0)
            {
                int x = Marshal.ReadInt32(lParam);
                int y = Marshal.ReadInt32(lParam, 4);
                try { Clicked(x, y); } catch { }
            }
            return CallNextHookEx(handle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) { UnhookWindowsHookEx(handle); handle = IntPtr.Zero; }
            GC.KeepAlive(proc);
        }
    }

    // One short-lived click-through overlay per click.
    sealed class Burst : Form
    {
        const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int CX, CY; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

        // bright, high-contrast dot colors
        static readonly Color[] Palette =
        {
            Color.FromArgb(0xFF, 0x4F, 0xA8), Color.FromArgb(0xFF, 0xBE, 0x0B), Color.FromArgb(0x1F, 0xF0, 0xA5),
            Color.FromArgb(0x9D, 0x6B, 0xFF), Color.FromArgb(0x2E, 0xC8, 0xFF)
        };

        struct Particle { public float ox, oy, dx, dy, size, dur; public Color color; }

        readonly List<Particle> particles = new List<Particle>();
        readonly Stopwatch clock = new Stopwatch();
        readonly Timer timer = new Timer();
        readonly float scale;
        readonly int size;
        Bitmap canvas;
        int[] bits;

        Burst(int clickX, int clickY, float k)
        {
            scale = k;
            size = (int)Math.Ceiling(140 * k);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            Bounds = new Rectangle(clickX - size / 2, clickY - size / 2, size, size);
            var rnd = new Random();
            float cx = clickX - Left, cy = clickY - Top;
            for (int i = 0; i < 8; i++)
            {
                double angle = i / 8.0 * Math.PI * 2 + (rnd.NextDouble() - 0.5) * 0.3;
                float distance = (float)(18 + rnd.NextDouble() * 18);
                particles.Add(new Particle
                {
                    ox = cx, oy = cy,
                    dx = (float)Math.Cos(angle) * distance * k,
                    dy = (float)Math.Sin(angle) * distance * k,
                    size = (i % 3 == 0 ? 2f : 3f) * k,
                    dur = (420 + i * 12),
                    color = Palette[i % Palette.Length]
                });
            }
            canvas = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            var data = canvas.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            bits = new int[size * size];
            canvas.UnlockBits(data);
            timer.Interval = 15;
            timer.Tick += (s, e) => Render();
        }

        public static void Spawn(int x, int y)
        {
            float k;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            var b = new Burst(x, y, k);
            b.Show();
            b.clock.Start();
            b.Render();
            b.timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        // cubic-bezier(.2,.7,.4,1)
        static float Bezier(float t)
        {
            float lo = 0, hi = 1;
            for (int i = 0; i < 18; i++)
            {
                float s = (lo + hi) / 2;
                float x = 3 * (1 - s) * (1 - s) * s * 0.2f + 3 * (1 - s) * s * s * 0.4f + s * s * s;
                if (x < t) lo = s; else hi = s;
            }
            float u = (lo + hi) / 2;
            return 3 * (1 - u) * (1 - u) * u * 0.7f + 3 * (1 - u) * u * u + u * u * u;
        }

        void Render()
        {
            long ms = clock.ElapsedMilliseconds;
            Array.Clear(bits, 0, bits.Length);
            bool alive = false;
            foreach (var p in particles)
            {
                float u = ms / p.dur;
                if (u < 0) continue;
                if (u >= 1) continue;
                alive = true;
                float e, px, py, alpha, sc;
                if (u < 0.55f)
                {
                    e = Bezier(u / 0.55f);
                    px = -1 * scale + (p.dx * 0.75f + 1 * scale) * e;
                    py = -1 * scale + (p.dy * 0.65f + 1 * scale) * e;
                    alpha = 0.95f + (0.85f - 0.95f) * e;
                    sc = 1f;
                }
                else
                {
                    e = Bezier((u - 0.55f) / 0.45f);
                    px = (-1 * scale + p.dx * 0.75f) + (p.dx * 0.25f + 1 * scale) * e;
                    py = (-1 * scale + p.dy * 0.65f) + (p.dy * 0.35f + 8 * scale + 1 * scale) * e;
                    alpha = 0.85f * (1 - e);
                    sc = 1f + (0.3f - 1f) * e;
                }
                float half = p.size / 2f;
                // scale about the dot's centre
                float ccx = p.ox + px + half, ccy = p.oy + py + half;
                float r = half * sc;
                int a = (int)Math.Round(alpha * 255);
                for (int yy = (int)Math.Floor(ccy - r); yy < (int)Math.Ceiling(ccy + r); yy++)
                {
                    if (yy < 0 || yy >= size) continue;
                    for (int xx = (int)Math.Floor(ccx - r); xx < (int)Math.Ceiling(ccx + r); xx++)
                    {
                        if (xx < 0 || xx >= size) continue;
                        int inside = 0;
                        for (int sy = 0; sy < 16; sy++)
                        {
                            float dy = yy + (sy + 0.5f) / 16f - ccy;
                            for (int sx = 0; sx < 16; sx++)
                            {
                                float dx = xx + (sx + 0.5f) / 16f - ccx;
                                if (dx * dx + dy * dy <= r * r) inside++;
                            }
                        }
                        if (inside == 0) continue;
                        int a8 = (a * inside + 128) / 256;
                        if (a8 <= 0) continue;
                        bits[yy * size + xx] = (a8 << 24) | ((p.color.R * a8 / 255) << 16) | ((p.color.G * a8 / 255) << 8) | (p.color.B * a8 / 255);
                    }
                }
            }
            Present();
            if (!alive) { timer.Stop(); Close(); }
        }

        void Present()
        {
            var data = canvas.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(bits, 0, data.Scan0, bits.Length);
            canvas.UnlockBits(data);

            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr mem = CreateCompatibleDC(screen);
            IntPtr hbmp = canvas.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(mem, hbmp);
            var dst = new POINT { X = Left, Y = Top };
            var src = new POINT { X = 0, Y = 0 };
            var sz = new SIZE { CX = size, CY = size };
            var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref dst, ref sz, mem, ref src, 0, ref blend, 2);
            SelectObject(mem, old);
            DeleteObject(hbmp);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, screen);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); if (canvas != null) { canvas.Dispose(); canvas = null; } }
            base.Dispose(disposing);
        }
    }
}
