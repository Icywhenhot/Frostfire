using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Frostfire
{
    partial class MainForm : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string AppName = "Frostfire";
        const int PageW = 770, PageH = 680;

        static readonly int[] Palette = { 0xFF0000, 0xFF5000, 0xFFC000, 0x00FF00, 0x00FFFF, 0x0000FF, 0x7A00FF, 0xFF00FF, 0xFF0060, 0xFFFFFF };
        static readonly Color Good = Theme.Hex(0x4ADE80);
        static readonly Color Warn = Theme.Hex(0xF5A524);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr h);

        Prefs prefs;
        Sync sync;
        Lights lights = new Lights();
        bool startHidden;
        bool quitting;
        IntPtr iconHandle;
        int iconColor = -1;

        NotifyIcon tray;
        ToolStripMenuItem trayLights;
        Logo mark;
        NavItem[] nav;
        Panel[] pages;
        Toggle autostart;
        Timer watch, frame;

        public MainForm(bool hidden)
        {
            startHidden = hidden;
            prefs = Prefs.Load();
            sync = new Sync(prefs);
            sync.Changed += delegate
            {
                if (IsHandleCreated) BeginInvoke((Action)PeripheralsChanged);
            };

            Text = "Frostfire";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(P(230 + PageW), P(PageH));
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;

            BuildRail();
            pages = new Panel[5];
            for (int i = 0; i < pages.Length; i++)
                pages[i] = Put(this, new Panel { BackColor = Theme.Bg, Visible = false }, 230, 0, PageW, PageH);
            BuildHome(pages[0]);
            BuildHeadset(pages[1]);
            BuildMouse(pages[2]);
            BuildKeyboard(pages[3]);
            BuildPc(pages[4]);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Open", null, delegate { Reveal(); });
            trayLights = new ToolStripMenuItem("Lights on", null, delegate { SetMaster(!prefs.GOn); });
            menu.Items.Add(trayLights);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { quitting = true; Close(); });
            menu.Opening += delegate { trayLights.Checked = prefs.GOn; };
            tray = new NotifyIcon { Text = "Frostfire", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Reveal(); };

            watch = new Timer { Interval = 2000 };
            watch.Tick += delegate { Poll(); };
            frame = new Timer { Interval = 33 };
            frame.Tick += delegate { lights.Frame(prefs, sync.Look()); };

            Go(0);
            LightingChanged(false);
            Poll();
            watch.Start();
            frame.Start();
        }

        static int P(float v)
        {
            return Theme.P(v);
        }

        Label Text2(Control parent, string text, Font f, Color c, int x, int y)
        {
            var l = new Label { Text = text, Font = f, ForeColor = c, BackColor = Color.Transparent, AutoSize = true, Location = new Point(P(x), P(y)) };
            parent.Controls.Add(l);
            return l;
        }

        T Put<T>(Control parent, T c, int x, int y, int w, int h) where T : Control
        {
            c.Location = new Point(P(x), P(y));
            c.Size = new Size(P(w), P(h));
            parent.Controls.Add(c);
            return c;
        }

        static int Wide(Control parent)
        {
            return (int)Math.Round(parent.Width / Theme.K);
        }

        Toggle Row(Control parent, string text, int y)
        {
            Text2(parent, text, Theme.Body, Theme.Text, 26, y + 2);
            return Put(parent, new Toggle(), Wide(parent) - 74, y, 42, 24);
        }

        Slider Level(Control parent, string name, int y, int lo, int hi, Func<int, string> show, out Label txt)
        {
            int w = Wide(parent);
            Text2(parent, name, Theme.Body, Theme.Muted, 26, y + 2);
            var s = Put(parent, new Slider(lo, hi), 120, y, w - 210, 24);
            var label = Text2(parent, "", Theme.Num, Theme.Text, w - 82, y + 3);
            s.Changed += delegate { label.Text = show(s.Value); };
            s.EnabledChanged += delegate { label.ForeColor = s.Enabled ? Theme.Text : Theme.Muted; };
            txt = label;
            return s;
        }

        Label Title(Control page, string text, out Label status)
        {
            var t = Text2(page, text, Theme.Title, Theme.Text, 32, 22);
            status = Text2(page, "", Theme.Small, Theme.Muted, 34, 60);
            return t;
        }

        void OpenPicker(int cur, Point anchor, Action<int> picked)
        {
            var pop = new ColorPop(cur, false, picked);
            var area = Screen.FromPoint(anchor).WorkingArea;
            pop.Location = new Point(Math.Min(anchor.X, area.Right - pop.Width), Math.Min(anchor.Y, area.Bottom - pop.Height));
            pop.Show(this);
        }

        void Inline(Label label, string init, int width, Action<string> commit)
        {
            var box = new TextBox
            {
                Text = init,
                Font = Theme.Body,
                BackColor = Theme.Raised,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(label.Left - P(2), label.Top - P(3)),
                Width = P(width),
            };
            bool done = false;
            Action finish = delegate
            {
                if (done) return;
                done = true;
                string v = box.Text.Trim();
                box.Dispose();
                if (v.Length > 0) commit(v);
            };
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; finish(); }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; box.Text = ""; finish(); }
            };
            box.LostFocus += delegate { finish(); };
            label.Parent.Controls.Add(box);
            box.BringToFront();
            box.Focus();
            box.SelectAll();
        }

        void BuildRail()
        {
            var rail = Put(this, new Panel { BackColor = Theme.Side }, 0, 0, 230, PageH);
            mark = Put(rail, new Logo(), 20, 18, 46, 46);
            Text2(rail, "Frostfire", Theme.Title, Theme.Text, 70, 26);

            string[] names = { "Lighting", "Headset", "Mouse", "Keyboard", "PC" };
            nav = new NavItem[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var item = Put(rail, new NavItem(names[i]), 0, 96 + i * 60, 230, 56);
                item.Click += delegate { Go(idx); };
                nav[i] = item;
            }
            nav[0].Sub = "All devices";

            Text2(rail, "Start with Windows", Theme.Small, Theme.Muted, 24, 636);
            autostart = Put(rail, new Toggle(), 166, 632, 42, 24);
            autostart.On = IsAutostart();
            autostart.Changed += delegate { SetAutostart(autostart.On); };
        }

        void Go(int idx)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == idx;
                nav[i].Active = i == idx;
                nav[i].Invalidate();
            }
            if (idx == 1 && soundView.Visible) LoadSound();
            if (idx == 2 && sync.Mouse == null) sync.ReloadMouse();
        }

        void SetMaster(bool on)
        {
            prefs.GOn = on;
            masterOn.On = on;
            LightingChanged(true);
        }

        void LightingChanged(bool push)
        {
            Theme.Accent = prefs.GOn ? Theme.Hex(prefs.GColor) : Theme.Muted;
            prefs.Save();
            HomeStyle();
            HeadsetStyle();
            MouseStyle();
            KeyboardStyle();
            PcStyle();
            Invalidate(true);
            RefreshIcon();
            if (!push) return;
            headsetPush.Stop();
            headsetPush.Start();
            sync.MarkAll();
        }

        void Poll()
        {
            PollHeadset();
            PollPc();
            PollWallpaper();
            PeripheralsChanged();
        }

        void PeripheralsChanged()
        {
            MouseStatus();
            KeyboardStatus();
            HomeCards();
            foreach (var n in nav) n.Invalidate();
        }

        void RefreshIcon()
        {
            int col = prefs.GOn ? prefs.GColor : 0x5A6472;
            if (col == iconColor) return;
            iconColor = col;
            IntPtr h;
            var ico = Logo.MakeIcon(Theme.Lift(Theme.Hex(col)), 32, out h);
            tray.Icon = ico;
            Icon = ico;
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            iconHandle = h;
        }

        bool IsAutostart()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(AppName) != null;
        }

        void SetAutostart(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(AppName, false);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkFrame(Handle, Theme.Bg);
        }

        void Reveal()
        {
            startHidden = false;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated)
            {
                CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            watch.Stop();
            frame.Stop();
            sync.Settle();
            prefs.Save();
            tray.Visible = false;
            base.OnFormClosing(e);
        }
    }
}
