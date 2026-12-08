using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Frostfire
{
    partial class MainForm
    {
        Label pcStatus;
        Panel pcRows;
        Link pcStart;
        LocalUi pcLocal;

        void BuildPc(Panel page)
        {
            Title(page, "PC lighting", out pcStatus);

            pcLocal = BuildLocal(page, 110, prefs.Pc, new[] { Effect.Static, Effect.Breathing, Effect.Rainbow, Effect.Headset, Effect.Off }, new[] { "Static", "Breathing", "Rainbow", "Headset", "Off" }, true);

            pcStart = Put(page, new Link("Start OpenRGB"), 26, 420, 0, 0);
            pcStart.Size = new Link(pcStart.Text).Size;
            pcStart.Click += delegate { lights.Launch(); PcStyle(); };

            var side = Put(page, new Panel { BackColor = Theme.Side }, 410, 96, 360, PageH - 96);
            Text2(side, "Lights", Theme.Head, Theme.Text, 26, 24);
            Text2(side, "Double-click a name or LED count to change it.", Theme.Small, Theme.Muted, 26, 50);
            pcRows = Put(side, new Panel { BackColor = Theme.Side }, 0, 84, 360, 480);
        }

        void PollPc()
        {
            if (lights.Stale()) lights.Drop();
            if (!lights.Connected && lights.Connect(prefs)) RebuildPc();
            PcStyle();
        }

        void RebuildPc()
        {
            pcRows.SuspendLayout();
            foreach (Control c in pcRows.Controls) c.Dispose();
            pcRows.Controls.Clear();
            int y = 0;
            foreach (var target in lights.Targets)
            {
                var t = target;
                var dot = Put(pcRows, new Swatches(), 26, y, 40, 34);
                int col;
                if (!prefs.RgbColor.TryGetValue(t.Key, out col)) col = prefs.Pc.Color;
                dot.Colors = new List<int> { col };
                dot.Tag = t.Key;
                dot.Picked += (idx, anchor) => OpenPicker(dot.Colors[0], anchor, rgb =>
                {
                    prefs.RgbColor[t.Key] = rgb;
                    dot.Colors[0] = rgb;
                    dot.Invalidate();
                    prefs.Save();
                });

                var name = Text2(pcRows, t.Name, Theme.Body, Theme.Text, 74, y + 7);
                name.Cursor = Cursors.IBeam;
                name.DoubleClick += delegate
                {
                    Inline(name, t.Name, 140, v =>
                    {
                        t.Name = v;
                        prefs.RgbNames[t.Key] = v;
                        prefs.Save();
                        name.Text = v;
                    });
                };

                string count = t.Leds == 0 ? "Empty" : t.Leds + (t.Leds == 1 ? " LED" : " LEDs");
                var leds = Text2(pcRows, count, Theme.Small, Theme.Muted, 214, y + 9);
                if (t.Sizable)
                {
                    leds.Cursor = Cursors.IBeam;
                    leds.DoubleClick += delegate
                    {
                        Inline(leds, t.Leds.ToString(), 56, v =>
                        {
                            int n;
                            if (!int.TryParse(v, out n) || n < 0 || n > 500) return;
                            prefs.RgbSizes[t.Key] = n;
                            prefs.Save();
                            BeginInvoke((Action)delegate
                            {
                                lights.Drop();
                                PollPc();
                            });
                        });
                    };
                }

                var tog = Put(pcRows, new Toggle(), 286, y + 5, 42, 24);
                tog.On = !prefs.RgbOff.Contains(t.Key);
                tog.Changed += delegate
                {
                    if (tog.On) prefs.RgbOff.Remove(t.Key);
                    else prefs.RgbOff.Add(t.Key);
                    prefs.Save();
                };
                y += 46;
            }
            pcRows.ResumeLayout();
            PcStyle();
        }

        void PcStyle()
        {
            if (pcRows == null) return;
            LocalStyle(pcLocal);
            bool own = prefs.Pc.OwnColor;
            var fx = prefs.FxOf(prefs.Pc);
            bool colored = own && (fx == Effect.Static || fx == Effect.Breathing);
            foreach (Control c in pcRows.Controls)
            {
                var dot = c as Swatches;
                if (dot == null) continue;
                int col;
                if (!own) col = prefs.GColor;
                else if (!prefs.RgbColor.TryGetValue((string)dot.Tag, out col)) col = prefs.Pc.Color;
                dot.Colors[0] = col;
                dot.Enabled = colored;
                dot.Invalidate();
            }

            int count = lights.Targets.FindAll(x => x.Leds > 0).Count;
            pcStatus.Text = lights.Connected ? count + " lights connected through OpenRGB" : lights.Status;
            pcStatus.ForeColor = lights.Connected ? Theme.Muted : Warn;
            pcStart.Visible = !lights.Connected && System.Diagnostics.Process.GetProcessesByName("OpenRGB").Length == 0;
        }
    }
}
