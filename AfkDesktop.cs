// AFK Desktop 1.6: a second Windows desktop (child session) plus a Roblox anti-AFK timer.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AfkDesktop
{
    static class Program
    {
        public static Icon AppIcon;
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 1 && (args[0] == "--enable" || args[0] == "--disable"))
                return Native.WTSEnableChildSessions(args[0] == "--enable") ? 0 : 1;
            try { Native.SetProcessDPIAware(); } catch (Exception) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Application.Run(new MainForm());
            return 0;
        }
    }

    class Settings
    {
        const string Path = @"HKEY_CURRENT_USER\Software\AfkDesktop";
        public int Minutes, HoldMs, Repeats, StopHours, Action, CustomKey, Resolution, Accent;
        public bool SwitchBack, AutoStart, KeepAwake, Tray, OnTop, Mute, GameMouse;

        public static Settings Load()
        {
            Settings s = new Settings();
            s.Minutes = Read("Minutes", 10, 1, 18);
            s.HoldMs = Read("HoldMs", 100, 50, 1000);
            s.Repeats = Read("Repeats", 1, 1, 5);
            s.StopHours = Read("StopHours", 0, 0, 48);
            s.Action = Read("Action", 0, 0, 4);
            s.CustomKey = Read("CustomKey", (int)Keys.E, 1, 254);
            s.Resolution = Read("Resolution", 1, 0, 3);
            s.Accent = Read("Accent", 0, 0, 3);
            s.SwitchBack = Read("SwitchBack", 1, 0, 1) == 1;
            s.AutoStart = Read("AutoStart", 0, 0, 1) == 1;
            s.KeepAwake = Read("KeepAwake", 1, 0, 1) == 1;
            s.Tray = Read("Tray", 0, 0, 1) == 1;
            s.OnTop = Read("OnTop", 0, 0, 1) == 1;
            s.Mute = Read("Mute", 0, 0, 1) == 1;
            s.GameMouse = Read("GameMouse", 1, 0, 1) == 1;
            return s;
        }

        static int Read(string name, int fallback, int min, int max)
        {
            object v = Registry.GetValue(Path, name, fallback);
            int n = v is int ? (int)v : fallback;
            return Math.Max(min, Math.Min(max, n));
        }

        public void Save()
        {
            Write("Minutes", Minutes); Write("HoldMs", HoldMs); Write("Repeats", Repeats);
            Write("StopHours", StopHours); Write("Action", Action); Write("CustomKey", CustomKey);
            Write("Resolution", Resolution); Write("Accent", Accent);
            Write("SwitchBack", SwitchBack ? 1 : 0); Write("AutoStart", AutoStart ? 1 : 0);
            Write("KeepAwake", KeepAwake ? 1 : 0); Write("Tray", Tray ? 1 : 0);
            Write("OnTop", OnTop ? 1 : 0); Write("Mute", Mute ? 1 : 0); Write("GameMouse", GameMouse ? 1 : 0);
        }

        static void Write(string name, int value) { Registry.SetValue(Path, name, value, RegistryValueKind.DWord); }
    }

    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(30, 30, 46);
        public static readonly Color Dark = Color.FromArgb(24, 24, 37);
        public static readonly Color Surface = Color.FromArgb(49, 50, 68);
        public static readonly Color Hover = Color.FromArgb(69, 71, 90);
        public static readonly Color Fore = Color.FromArgb(205, 214, 244);
        public static readonly Color Muted = Color.FromArgb(147, 153, 178);
        public static readonly Color Red = Color.FromArgb(243, 139, 168);
        public static readonly Color[] Accents =
        {
            Color.FromArgb(166, 227, 161), Color.FromArgb(137, 180, 250),
            Color.FromArgb(250, 179, 135), Color.FromArgb(203, 166, 247)
        };
        public static Color Accent = Accents[0];
        public static readonly Font Normal = Mono(9.5f, FontStyle.Regular);
        public static readonly Font Bold = Mono(9.5f, FontStyle.Bold);
        public static readonly Font Big = Mono(14f, FontStyle.Bold);

        static Font Mono(float size, FontStyle style)
        {
            foreach (string name in new string[] { "Cascadia Mono", "Consolas" })
            {
                Font f = new Font(name, size, style);
                if (f.Name == name) return f;
                f.Dispose();
            }
            return new Font(FontFamily.GenericMonospace, size, style);
        }

        public static void Fill(Graphics g, Color color, Rectangle r, int radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = radius * 2;
            using (GraphicsPath path = new GraphicsPath())
            using (SolidBrush brush = new SolidBrush(color))
            {
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        public static void Center(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            TextRenderer.DrawText(g, text, font, r, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    class Widget : Control
    {
        protected bool Hot;
        public Widget()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    class Btn : Widget
    {
        public bool Primary;
        protected override void OnPaint(PaintEventArgs e)
        {
            Color back = !Enabled ? Theme.Dark : Primary ? Theme.Accent : Hot ? Theme.Hover : Theme.Surface;
            Color fore = !Enabled ? Theme.Muted : Primary ? Theme.Dark : Theme.Fore;
            Theme.Fill(e.Graphics, back, ClientRectangle, 6);
            Theme.Center(e.Graphics, Text, Theme.Bold, fore, ClientRectangle);
        }
    }

    class NavItem : Widget
    {
        public bool Selected;
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Selected || Hot) Theme.Fill(e.Graphics, Selected ? Theme.Surface : Theme.Back, ClientRectangle, 6);
            TextRenderer.DrawText(e.Graphics, (Selected ? "> " : "  ") + Text, Selected ? Theme.Bold : Theme.Normal,
                ClientRectangle, Selected ? Theme.Accent : Theme.Muted, TextFormatFlags.VerticalCenter);
        }
    }

    class Toggle : Widget
    {
        bool on;
        public event EventHandler Changed;
        public bool Checked { get { return on; } set { on = value; Invalidate(); } }
        protected override void OnClick(EventArgs e)
        {
            Checked = !on;
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Fill(e.Graphics, on ? Theme.Accent : Theme.Surface, ClientRectangle, Height / 2 - 1);
            int knob = Height - 8;
            using (SolidBrush b = new SolidBrush(on ? Theme.Dark : Theme.Muted))
                e.Graphics.FillEllipse(b, on ? Width - knob - 5 : 4, 3.5f, knob, knob);
        }
    }

    class Stepper : Widget
    {
        public int Min, Max = 100, Step = 1;
        public string Suffix = "", ZeroText;
        int value;
        public event EventHandler Changed;
        public int Value { get { return value; } set { this.value = Math.Max(Min, Math.Min(Max, value)); Invalidate(); } }
        void Bump(int direction)
        {
            int before = value;
            Value = value + direction * Step;
            if (value != before && Changed != null) Changed(this, EventArgs.Empty);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.X < Height) Bump(-1); else if (e.X > Width - Height) Bump(1);
            base.OnMouseDown(e);
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { OnMouseDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Fill(e.Graphics, Theme.Surface, ClientRectangle, 6);
            Theme.Center(e.Graphics, "-", Theme.Bold, Theme.Accent, new Rectangle(0, 0, Height, Height));
            Theme.Center(e.Graphics, "+", Theme.Bold, Theme.Accent, new Rectangle(Width - Height, 0, Height, Height));
            Theme.Center(e.Graphics, value == 0 && ZeroText != null ? ZeroText : value + Suffix, Theme.Normal,
                Theme.Fore, ClientRectangle);
        }
    }

    class Segmented : Widget
    {
        public string[] Items = new string[0];
        public Color[] Swatches;
        int index;
        public event EventHandler Changed;
        public int Index { get { return index; } set { index = value; Invalidate(); } }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Index = Math.Max(0, Math.Min(Items.Length - 1, e.X * Items.Length / Math.Max(1, Width)));
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnMouseDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Fill(e.Graphics, Theme.Surface, ClientRectangle, 6);
            int w = Width / Items.Length;
            for (int i = 0; i < Items.Length; i++)
            {
                Rectangle r = new Rectangle(i * w, 0, w, Height);
                if (i == index) Theme.Fill(e.Graphics, Swatches != null ? Swatches[i] : Theme.Accent,
                    Rectangle.Inflate(r, -3, -3), 5);
                Theme.Center(e.Graphics, Items[i], i == index ? Theme.Bold : Theme.Normal,
                    i == index ? Theme.Dark : Theme.Muted, r);
            }
        }
    }

    // The fictional mouse: a click-through arrow whose tip marks the locked spot.
    class Ghost : Form
    {
        public Ghost(Point at)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = TransparencyKey = Color.Magenta;
            Bounds = new Rectangle(at.X - 18, at.Y - 18, 36, 36);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x20 | 0x8; // no focus, layered, tool, click-through, topmost
                return p;
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush back = new SolidBrush(Theme.Back))
            using (SolidBrush fill = new SolidBrush(Theme.Accent))
            using (Pen ring = new Pen(Theme.Accent, 3))
            using (Pen square = new Pen(Theme.Accent, 2))
            {
                g.FillEllipse(back, 1, 1, 33, 33);
                g.DrawEllipse(ring, 2, 2, 31, 31);
                g.DrawRectangle(square, 9, 9, 17, 17);
                g.FillRectangle(fill, 14, 14, 8, 8);
            }
        }
    }

    class MainForm : Form
    {
        static readonly Size[] Sizes = { new Size(960, 540), new Size(1280, 720), new Size(1600, 900), new Size(1920, 1080) };

        readonly Settings cfg = Settings.Load();
        readonly Panel[] pages = new Panel[4];
        readonly NavItem[] nav = new NavItem[4];
        readonly Btn startButton = new Btn();
        readonly Btn testButton = new Btn();
        readonly Btn openButton = new Btn();
        readonly Btn keyButton = new Btn();
        readonly Label state = new Label();
        readonly Label countdown = new Label();
        readonly ListBox log = new ListBox();
        readonly Panel titleBar = new Panel();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly bool inside = SystemInformation.TerminalServerSession;
        DateTime nextPress, stopAt;
        bool running, capturing, pressing, held;
        readonly System.Windows.Forms.Timer keyWatch = new System.Windows.Forms.Timer();
        readonly Btn lockButton = new Btn();
        Viewer viewer;
        Ghost ghost;
        Point? locked;
        Label mouseState;

        const string InsideName = @"Global\AfkDesktopInside", LockName = @"Global\AfkDesktopLock";
        const string RunOnce = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        Mutex insideMark;
        EventWaitHandle lockSignal;
        int lastToggle;

        public MainForm()
        {
            if (inside)
            {
                insideMark = new Mutex(false, InsideName);
                lockSignal = new EventWaitHandle(false, EventResetMode.AutoReset, LockName);
            }
            Theme.Accent = Theme.Accents[cfg.Accent];
            Text = "AFK Desktop";
            Icon = Program.AppIcon;
            Font = Theme.Normal;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 450);
            BackColor = Theme.Back;
            ForeColor = Theme.Fore;
            TopMost = cfg.OnTop;

            BuildChrome();
            BuildAfkPage(NewPage(0, "anti-afk"));
            BuildDesktopPage(NewPage(1, "desktop"));
            BuildSettingsPage(NewPage(2, "settings"));
            BuildLogPage(NewPage(3, "log"));
            ShowPage(0);

            float dpi;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX / 96f;
            if (dpi > 1f) Scale(new SizeF(dpi, dpi));

            tray.Icon = Program.AppIcon;
            tray.Text = "AFK Desktop";
            tray.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; tray.Visible = false; };

            keyWatch.Interval = 10;
            keyWatch.Tick += delegate { PollHotkey(); HoldMouse(); };
            keyWatch.Start();
            timer.Interval = 500;
            timer.Tick += delegate { Tick(); };
            FormClosing += OnClosingMain;
            FormClosed += delegate { if (inside) Cursor.Clip = Rectangle.Empty; tray.Dispose(); if (ghost != null) ghost.Close(); };
            Log(inside ? "running inside the second desktop" : "ready");
            Log("ctrl+alt+shift+C locks / unlocks the virtual mouse");
            Shown += delegate { if (inside && cfg.AutoStart && !running) ToggleRun(); };
        }

        Label Add(Control parent, string text, int x, int y, int w, int h, Color color, Font font)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, h);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.Font = font;
            l.TextAlign = ContentAlignment.MiddleLeft;
            parent.Controls.Add(l);
            return l;
        }

        static void Place(Control parent, Control c, int x, int y, int w, int h)
        {
            c.SetBounds(x, y, w, h);
            parent.Controls.Add(c);
        }

        void BuildChrome()
        {
            titleBar.SetBounds(0, 0, 640, 36);
            titleBar.BackColor = Theme.Dark;
            string title = Environment.UserName.ToLowerInvariant() + "@afk-desktop: ~";
            Label l = Add(titleBar, title, 14, 0, 460, 36, Theme.Muted, Theme.Bold);
            MouseEventHandler drag = delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
            };
            titleBar.MouseDown += drag;
            l.MouseDown += drag;
            Dot(574, Color.FromArgb(249, 226, 175), "-", delegate { Minimise(); });
            Dot(604, Theme.Red, "x", delegate { Close(); });
            Controls.Add(titleBar);

            Panel side = new Panel();
            side.SetBounds(0, 36, 140, 370);
            side.BackColor = Theme.Dark;
            string[] names = { "anti-afk", "desktop", "settings", "log" };
            for (int i = 0; i < names.Length; i++)
            {
                int page = i;
                nav[i] = new NavItem();
                nav[i].Text = names[i];
                nav[i].Click += delegate { ShowPage(page); };
                Place(side, nav[i], 8, 12 + i * 38, 124, 32);
            }
            mouseState = Add(side, "mouse: free", 14, 308, 126, 24, Theme.Muted, Theme.Normal);
            lockButton.Text = "lock in 3s";
            lockButton.Click += delegate
            {
                if (locked.HasValue) { ToggleLock(); return; }
                int left = 3;
                lockButton.Enabled = false;
                lockButton.Text = "aim... 3";
                System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer();
                wait.Interval = 1000;
                wait.Tick += delegate
                {
                    if (--left > 0) { lockButton.Text = "aim... " + left; return; }
                    wait.Dispose();
                    lockButton.Enabled = true;
                    if (!locked.HasValue) ToggleLock();
                };
                wait.Start();
            };
            Place(side, lockButton, 8, 270, 124, 30);
            Add(side, "v1.6", 14, 336, 100, 24, Theme.Muted, Theme.Normal);
            Controls.Add(side);

            Panel bar = new Panel();
            bar.SetBounds(0, 406, 640, 44);
            bar.BackColor = Theme.Dark;
            state.SetBounds(14, 0, 120, 44);
            state.TextAlign = ContentAlignment.MiddleLeft;
            state.Font = Theme.Bold;
            countdown.SetBounds(140, 0, 486, 44);
            countdown.TextAlign = ContentAlignment.MiddleRight;
            countdown.ForeColor = Theme.Muted;
            bar.Controls.Add(state);
            bar.Controls.Add(countdown);
            Controls.Add(bar);
            UpdateState();
        }

        void Dot(int x, Color color, string symbol, EventHandler click)
        {
            Widget dot = new Widget();
            dot.Paint += delegate(object s, PaintEventArgs e)
            {
                Theme.Fill(e.Graphics, color, dot.ClientRectangle, dot.Width / 2 - 1);
                Theme.Center(e.Graphics, symbol, Theme.Bold, Theme.Dark, dot.ClientRectangle);
            };
            dot.Click += click;
            Place(titleBar, dot, x, 8, 20, 20);
        }

        Panel NewPage(int index, string name)
        {
            Panel p = new Panel();
            p.SetBounds(140, 36, 500, 370);
            p.BackColor = Theme.Back;
            Add(p, "$ " + name, 24, 10, 450, 34, Theme.Accent, Theme.Big);
            pages[index] = p;
            Controls.Add(p);
            return p;
        }

        void Row(Panel p, int y, string text, Control c, int width)
        {
            Add(p, text, 24, y, 170, 30, Theme.Fore, Theme.Normal);
            Place(p, c, 476 - width, y + 1, width, 28);
        }

        Stepper Number(Panel p, int y, string text, int min, int max, int step, int value, string suffix, Action<int> store)
        {
            Stepper s = new Stepper();
            s.Min = min; s.Max = max; s.Step = step; s.Suffix = suffix; s.Value = value;
            s.Changed += delegate { store(s.Value); Changed(); };
            Row(p, y, text, s, 160);
            return s;
        }

        void Switch(Panel p, int y, string text, bool value, Action<bool> store)
        {
            Toggle t = new Toggle();
            t.Checked = value;
            t.Changed += delegate { store(t.Checked); Changed(); };
            Add(p, text, 24, y, 380, 30, Theme.Fore, Theme.Normal);
            Place(p, t, 428, y + 4, 48, 24);
        }

        void BuildAfkPage(Panel p)
        {
            Segmented action = new Segmented();
            action.Items = new string[] { "jump", "walk", "camera", "zoom", "key" };
            action.Index = cfg.Action;
            action.Changed += delegate { cfg.Action = action.Index; keyButton.Enabled = cfg.Action == 4; Changed(); };
            Add(p, "action", 24, 54, 170, 28, Theme.Fore, Theme.Normal);
            Place(p, action, 24, 84, 452, 32);

            keyButton.Text = KeyText();
            keyButton.Enabled = cfg.Action == 4;
            keyButton.Click += delegate { capturing = true; keyButton.Text = "press a key..."; };
            Row(p, 124, "custom key", keyButton, 160);
            Number(p, 160, "every", 1, 18, 1, cfg.Minutes, " min", delegate(int v)
            {
                cfg.Minutes = v;
                if (running) Schedule();
            });
            Number(p, 196, "hold key for", 50, 1000, 50, cfg.HoldMs, " ms", delegate(int v) { cfg.HoldMs = v; });
            Number(p, 232, "repeat", 1, 5, 1, cfg.Repeats, "x", delegate(int v) { cfg.Repeats = v; });
            Stepper stop = Number(p, 268, "stop after", 0, 48, 1, cfg.StopHours, " h", delegate(int v)
            {
                cfg.StopHours = v;
                if (running) stopAt = DateTime.UtcNow.AddHours(v);
            });
            stop.ZeroText = "never";

            startButton.Text = "start";
            startButton.Primary = true;
            startButton.Click += delegate { ToggleRun(); };
            Place(p, startButton, 24, 318, 220, 36);
            testButton.Text = "test now";
            testButton.Click += delegate { Press(); };
            Place(p, testButton, 256, 318, 220, 36);
        }

        void BuildDesktopPage(Panel p)
        {
            bool home = IsHomeEdition();
            string info = inside ? "You are inside the second desktop.\nOpen Roblox here, then start anti-afk."
                : home ? "Windows Home does not support this.\nAnti-afk still works on this desktop."
                : "Opens another desktop in a window.\nRun this app and Roblox inside it.";
            Add(p, info, 24, 50, 452, 48, Theme.Muted, Theme.Normal);

            Segmented size = new Segmented();
            size.Items = new string[] { "540p", "720p", "900p", "1080p" };
            size.Index = cfg.Resolution;
            size.Changed += delegate { cfg.Resolution = size.Index; Changed(); };
            Add(p, "resolution (next time you open it)", 24, 108, 452, 28, Theme.Fore, Theme.Normal);
            Place(p, size, 24, 138, 452, 32);

            Switch(p, 186, "mute second desktop (next open)", cfg.Mute, delegate(bool v) { cfg.Mute = v; });

            Switch(p, 222, "game mouse (next open)", cfg.GameMouse, delegate(bool v) { cfg.GameMouse = v; });

            openButton.Text = "open second desktop";
            openButton.Primary = true;
            openButton.Enabled = !inside && !home;
            openButton.Click += delegate { OpenDesktop(); };
            Place(p, openButton, 24, 318, 452, 36);
        }

        void BuildSettingsPage(Panel p)
        {
            Switch(p, 54, "switch back to my window", cfg.SwitchBack, delegate(bool v) { cfg.SwitchBack = v; });
            Switch(p, 90, "auto start inside second desktop", cfg.AutoStart, delegate(bool v) { cfg.AutoStart = v; });
            Switch(p, 126, "keep PC awake", cfg.KeepAwake, delegate(bool v) { cfg.KeepAwake = v; });
            Switch(p, 162, "minimise to tray", cfg.Tray, delegate(bool v) { cfg.Tray = v; });
            Switch(p, 198, "always on top", cfg.OnTop, delegate(bool v) { cfg.OnTop = v; TopMost = v; });

            Segmented accent = new Segmented();
            accent.Items = new string[] { "green", "blue", "peach", "mauve" };
            accent.Swatches = Theme.Accents;
            accent.Index = cfg.Accent;
            accent.Changed += delegate
            {
                cfg.Accent = accent.Index;
                Theme.Accent = Theme.Accents[cfg.Accent];
                foreach (Panel page in pages) page.Controls[0].ForeColor = Theme.Accent;
                UpdateState();
                Changed();
                Invalidate(true);
            };
            Add(p, "accent color", 24, 240, 452, 28, Theme.Fore, Theme.Normal);
            Place(p, accent, 24, 270, 452, 32);
        }

        void BuildLogPage(Panel p)
        {
            log.BackColor = Theme.Dark;
            log.ForeColor = Theme.Fore;
            log.BorderStyle = BorderStyle.None;
            log.IntegralHeight = false;
            Place(p, log, 24, 54, 452, 300);
        }

        void ShowPage(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == index;
                nav[i].Selected = i == index;
                nav[i].Invalidate();
            }
        }

        void Changed() { cfg.Save(); UpdateAwake(); }

        void Log(string text)
        {
            log.Items.Insert(0, "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + text);
            while (log.Items.Count > 200) log.Items.RemoveAt(log.Items.Count - 1);
        }

        string KeyText() { return ((Keys)cfg.CustomKey).ToString(); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!capturing) return base.ProcessCmdKey(ref msg, keyData);
            capturing = false;
            Keys key = keyData & Keys.KeyCode;
            if (key != Keys.Escape) cfg.CustomKey = (int)key;
            keyButton.Text = KeyText();
            Changed();
            return true;
        }

        // Ctrl+Alt+Shift+C, read from the key state so another program's hotkey cannot block it.
        void PollHotkey()
        {
            bool down = Native.Down(Keys.ControlKey) && Native.Down(Keys.Menu) &&
                        Native.Down(Keys.ShiftKey) && Native.Down(Keys.C);
            bool pressedNow = down && !held;
            held = down;
            if (pressedNow)
            {
                if (viewer != null && !viewer.IsDisposed && Native.GetForegroundWindow() == viewer.Handle) LockInside();
                else LockHere();
            }
            if (lockSignal != null && lockSignal.WaitOne(0)) LockHere();
            // Inside the second desktop, hold its mouse on the dot. Re-applied because Windows drops the clip on focus changes.
            if (inside && locked.HasValue) Cursor.Clip = new Rectangle(locked.Value, new Size(1, 1));
            if (ghost != null) Native.SetWindowPos(ghost.Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); // stay on top
        }

        // While the right button is held, keep the real mouse inside the second desktop window.
        bool rightWas, clipped;
        void HoldMouse()
        {
            bool right = Native.Down(Keys.RButton);
            bool front = viewer != null && !viewer.IsDisposed && Native.GetForegroundWindow() == viewer.Handle;
            if (clipped && (!right || !front))
            {
                Cursor.Clip = Rectangle.Empty;
                clipped = false;
            }
            else if (right && front)
            {
                Rectangle area = viewer.RectangleToScreen(viewer.ClientRectangle);
                // Only start when the button goes down inside the window, not on its title bar.
                if (!clipped) clipped = !rightWas && area.Contains(Cursor.Position);
                if (clipped) Cursor.Clip = area;
            }
            rightWas = right;
        }

        // The keys and the relayed signal can both arrive, so count them once.
        void LockHere()
        {
            if (unchecked(Environment.TickCount - lastToggle) < 700) return;
            lastToggle = Environment.TickCount;
            ToggleLock();
        }

        void LockInside()
        {
            Mutex mark;
            if (Mutex.TryOpenExisting(InsideName, out mark))
            {
                mark.Dispose();
                using (EventWaitHandle e = EventWaitHandle.OpenExisting(LockName)) e.Set();
                Log("lock sent to the second desktop");
            }
            else MessageBox.Show(this, "Open AFK Desktop inside the second desktop first, then press the shortcut again.", Text);
        }

        void ToggleLock()
        {
            if (locked.HasValue)
            {
                locked = null;
                if (inside) Cursor.Clip = Rectangle.Empty;
                ghost.Close();
                ghost = null;
                Log("virtual mouse unlocked");
            }
            else
            {
                locked = Cursor.Position;
                ghost = new Ghost(locked.Value);
                ghost.Show();
                Log("virtual mouse locked at " + locked.Value.X + "," + locked.Value.Y);
            }
            lockButton.Text = locked.HasValue ? "unlock" : "lock in 3s";
            System.Media.SystemSounds.Asterisk.Play();
            mouseState.Text = locked.HasValue ? "mouse: locked" : "mouse: free";
        }

        void UpdateState()
        {
            state.Text = running ? "[ active ]" : "[ idle ]";
            state.ForeColor = running ? Theme.Accent : Theme.Muted;
        }

        void ToggleRun()
        {
            running = !running;
            startButton.Text = running ? "stop" : "start";
            if (running)
            {
                stopAt = DateTime.UtcNow.AddHours(cfg.StopHours);
                Log("started, every " + cfg.Minutes + " min");
                timer.Start();
                Schedule();
                Press();
            }
            else
            {
                timer.Stop();
                countdown.Text = "";
                Log("stopped");
            }
            UpdateState();
            UpdateAwake();
        }

        void Schedule() { nextPress = DateTime.UtcNow.AddMinutes(cfg.Minutes); }

        void Tick()
        {
            if (cfg.StopHours > 0 && DateTime.UtcNow >= stopAt) { ToggleRun(); return; }
            if (DateTime.UtcNow >= nextPress)
            {
                // On the normal desktop, wait for a 3 second pause, but at most 90 seconds (Roblox kicks at 20 minutes).
                if (!inside && Native.IdleMs() < 3000 && DateTime.UtcNow < nextPress.AddSeconds(90))
                {
                    countdown.Text = "waiting for you to pause...";
                    return;
                }
                Schedule(); Press();
            }
            TimeSpan left = nextPress - DateTime.UtcNow;
            countdown.Text = "next in " + (int)left.TotalMinutes + ":" + left.Seconds.ToString("00");
        }

        void Press()
        {
            if (pressing) return;
            pressing = true;
            Keys[] keys = ActionKeys(cfg.Action, (Keys)cfg.CustomKey);
            int hold = cfg.HoldMs, repeats = cfg.Repeats;
            bool back = cfg.SwitchBack;
            Point? click = locked;
            new Thread(delegate()
            {
                string result;
                try { result = Roblox.Send(keys, hold, repeats, back, click); }
                catch (Exception ex) { result = "error: " + ex.Message; }
                if (IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke(new MethodInvoker(delegate { pressing = false; Log(result); })); }
                catch (InvalidOperationException) { }
            }).Start();
        }

        static Keys[] ActionKeys(int action, Keys custom)
        {
            switch (action)
            {
                case 1: return new Keys[] { Keys.W, Keys.S };
                case 2: return new Keys[] { Keys.Left, Keys.Right };
                case 3: return new Keys[] { Keys.I, Keys.O };
                case 4: return new Keys[] { custom };
                default: return new Keys[] { Keys.Space };
            }
        }

        void UpdateAwake()
        {
            bool needed = cfg.KeepAwake && (running || (viewer != null && !viewer.IsDisposed));
            try { Native.SetThreadExecutionState(needed ? 0x80000003u : 0x80000000u); }
            catch (Exception) { }
        }

        static bool IsHomeEdition()
        {
            object id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", "");
            return id != null && id.ToString().StartsWith("Core", StringComparison.OrdinalIgnoreCase);
        }

        static bool ChildSessionsEnabled()
        {
            bool enabled;
            return Native.WTSIsChildSessionsEnabled(out enabled) && enabled;
        }

        void OpenDesktop()
        {
            if (viewer != null && !viewer.IsDisposed) { viewer.Activate(); return; }
            try
            {
                if (!ChildSessionsEnabled())
                {
                    ProcessStartInfo info = new ProcessStartInfo(Application.ExecutablePath, "--enable");
                    info.UseShellExecute = true;
                    info.Verb = "runas";
                    using (Process p = Process.Start(info)) p.WaitForExit();
                    if (!ChildSessionsEnabled())
                    {
                        MessageBox.Show(this, "Windows could not turn on child sessions.", Text);
                        return;
                    }
                }
                Registry.SetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Terminal Server Client",
                    "RemoteDesktop_SuppressWhenMinimized", 2, RegistryValueKind.DWord);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunOnce))
                    k.SetValue("AfkDesktop", "\"" + Application.ExecutablePath + "\"");
                viewer = new Viewer(Sizes[cfg.Resolution], cfg.Mute, cfg.GameMouse);
                viewer.FormClosed += delegate { Log("second desktop window closed"); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunOnce)) k.DeleteValue("AfkDesktop", false); UpdateAwake(); };
                viewer.Show();
                Log("opening second desktop");
                UpdateAwake();
            }
            catch (Win32Exception ex)
            {
                Log("not started: " + ex.Message);
                MessageBox.Show(this, "Not started: " + ex.Message, Text);
            }
        }

        void Minimise()
        {
            if (cfg.Tray) { tray.Visible = true; Hide(); }
            else WindowState = FormWindowState.Minimized;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.Style |= 0x20000;
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.Dwm(Handle, 33, 2);
        }

        void OnClosingMain(object sender, FormClosingEventArgs e)
        {
            if (viewer != null && !viewer.IsDisposed)
            {
                viewer.Close();
                if (!viewer.IsDisposed) e.Cancel = true;
            }
        }
    }

    static class Roblox
    {
        public static string Send(Keys[] keys, int holdMs, int repeats, bool switchBack, Point? click)
        {
            int session = Process.GetCurrentProcess().SessionId;
            int found = 0, pressed = 0, clicked = 0;
            foreach (Process p in Process.GetProcessesByName("RobloxPlayerBeta"))
            {
                if (p.SessionId != session || p.MainWindowHandle == IntPtr.Zero) continue;
                found++;
                IntPtr roblox = p.MainWindowHandle;
                IntPtr previous = Native.GetForegroundWindow();
                bool minimised = Native.IsIconic(roblox);
                if (minimised) Native.ShowWindow(roblox, 9);
                Focus(roblox);
                Thread.Sleep(300);
                bool sent = false;
                for (int r = 0; r < repeats; r++)
                {
                    foreach (Keys key in keys)
                    {
                        if (Native.GetForegroundWindow() != roblox) continue;
                        Native.Press(key, false);
                        Thread.Sleep(holdMs);
                        Native.Press(key, true);
                        Thread.Sleep(150);
                        sent = true;
                    }
                }
                // Click the locked spot only if Roblox is really what is under it.
                if (click.HasValue && Native.GetForegroundWindow() == roblox &&
                    Native.GetAncestor(Native.WindowFromPoint(click.Value), 2) == roblox)
                {
                    Point before = Cursor.Position;
                    Cursor.Position = click.Value;
                    Native.Mouse(0x0001, 1); Native.Mouse(0x0001, -1); // a nudge, so the game sees the move
                    Thread.Sleep(50);
                    Native.Mouse(0x0002, 0);
                    Thread.Sleep(holdMs);
                    Native.Mouse(0x0004, 0);
                    Thread.Sleep(50);
                    Cursor.Position = before;
                    clicked++;
                }
                if (sent) pressed++;
                if (minimised) Native.ShowWindow(roblox, 6);
                if (switchBack && previous != IntPtr.Zero && previous != roblox) Focus(previous);
            }
            if (found == 0) return "roblox is not open on this desktop";
            if (pressed == 0) return "could not focus roblox";
            return "sent " + string.Join("+", Array.ConvertAll(keys, delegate(Keys k) { return k.ToString(); })) +
                   " to " + pressed + " window(s)" +
                   (click.HasValue ? (clicked > 0 ? " + click" : " (locked spot is not over roblox)") : "");
        }

        static void Focus(IntPtr window)
        {
            Native.Key(0x38, false, false);
            Native.SetForegroundWindow(window);
            Native.Key(0x38, true, false);
        }
    }

    class RdpControl : AxHost
    {
        public RdpControl() : base("8b918b82-7985-4c24-89df-c33ad2bbfbcd") { }
        public object Client { get { return GetOcx(); } }
    }

    [ComImport, Guid("302D8188-0052-4807-806A-362B628F9AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMsRdpExtendedSettings
    {
        void SetProperty([MarshalAs(UnmanagedType.BStr)] string name, [In, MarshalAs(UnmanagedType.Struct)] ref object value);
        [return: MarshalAs(UnmanagedType.Struct)]
        object GetProperty([MarshalAs(UnmanagedType.BStr)] string name);
    }

    class Viewer : Form
    {
        readonly RdpControl rdp = new RdpControl();
        readonly Size desktop;
        readonly bool mute, gameMouse;

        public Viewer(Size desktop, bool mute, bool gameMouse)
        {
            this.gameMouse = gameMouse;
            this.desktop = desktop;
            this.mute = mute;
            Text = "Second desktop";
            Icon = Program.AppIcon;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            double fit = Math.Min(1.0, Math.Min(screen.Width * 0.8 / desktop.Width, screen.Height * 0.8 / desktop.Height));
            ClientSize = new Size((int)(desktop.Width * fit), (int)(desktop.Height * fit));
            StartPosition = FormStartPosition.CenterScreen;
            ((ISupportInitialize)rdp).BeginInit();
            rdp.Dock = DockStyle.Fill;
            Controls.Add(rdp);
            ((ISupportInitialize)rdp).EndInit();
            Shown += delegate { Connect(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) return;
                DialogResult answer = MessageBox.Show(this,
                    "Closing disconnects the second desktop and games in it may crash. Close?\n\n" +
                    "(To end it fully: Start > your name > Sign out, inside the second desktop.)",
                    "AFK Desktop", MessageBoxButtons.YesNo);
                if (answer != DialogResult.Yes) e.Cancel = true;
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.Dwm(Handle, 20, 1);
        }

        static void Set(object target, string name, object value)
        {
            target.GetType().InvokeMember(name, BindingFlags.SetProperty, null, target, new object[] { value });
        }

        static object Get(object target, string name)
        {
            return target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, null);
        }

        void Connect()
        {
            try
            {
                object client = rdp.Client;
                Set(client, "Server", "localhost");
                Set(client, "UserName", Environment.UserName);
                Set(client, "Domain", Environment.UserDomainName);
                Set(client, "DesktopWidth", desktop.Width);
                Set(client, "DesktopHeight", desktop.Height);
                Set(client, "ColorDepth", 32);
                object advanced = Get(client, "AdvancedSettings9");
                Set(advanced, "EnableCredSspSupport", true);
                Set(advanced, "SmartSizing", true);
                if (gameMouse) try { Set(advanced, "RelativeMouseMode", true); } catch (Exception) { }
                if (mute) Set(advanced, "AudioRedirectionMode", 2);
                object yes = true;
                ((IMsRdpExtendedSettings)client).SetProperty("ConnectToChildSession", ref yes);
                client.GetType().InvokeMember("Connect", BindingFlags.InvokeMethod, null, client, null);
            }
            catch (Exception ex)
            {
                Exception real = ex.InnerException ?? ex;
                MessageBox.Show(this, "Could not connect: " + real.Message, "AFK Desktop");
            }
        }
    }

    static class Native
    {
        [DllImport("wtsapi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WTSEnableChildSessions([MarshalAs(UnmanagedType.Bool)] bool enable);

        [DllImport("wtsapi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WTSIsChildSessionsEnabled([MarshalAs(UnmanagedType.Bool)] out bool enabled);

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window, int msg, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint size, time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        public static uint IdleMs()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.size = 8;
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.time) : uint.MaxValue;
        }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        public static bool Down(Keys key) { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        public static void Dwm(IntPtr window, int attribute, int value)
        {
            try { DwmSetWindowAttribute(window, attribute, ref value, 4); }
            catch (Exception) { }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }

        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mouse;
            [FieldOffset(0)] public KEYBDINPUT keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public InputUnion u; }

        public static void Press(Keys key, bool up)
        {
            bool extended = (key >= Keys.PageUp && key <= Keys.Down) || key == Keys.Insert || key == Keys.Delete;
            Key((ushort)MapVirtualKey((uint)key, 0), up, extended);
        }

        public static void Key(ushort scanCode, bool up, bool extended)
        {
            INPUT[] input = new INPUT[1];
            input[0].type = 1;
            input[0].u.keyboard.scan = scanCode;
            input[0].u.keyboard.flags = 0x0008u | (up ? 0x0002u : 0u) | (extended ? 0x0001u : 0u);
            SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void Mouse(uint flags, int dx)
        {
            INPUT[] input = new INPUT[1];
            input[0].u.mouse.flags = flags;
            input[0].u.mouse.dx = dx;
            SendInput(1, input, Marshal.SizeOf(typeof(INPUT)));
        }
    }
}
