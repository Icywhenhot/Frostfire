using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Frostfire
{
    partial class MainForm
    {
        Label msStatus, msKeyTxt, msWait;
        Toggle msAngle, msRipple;
        Segments msPolling;
        Slider msKey;
        LocalUi msLocal;
        Panel msSide;
        Radio[] msStage = new Radio[6];
        Label[] msDpi = new Label[6];

        void BuildMouse(Panel page)
        {
            Title(page, "X11 Mouse", out msStatus);

            msLocal = BuildLocal(page, 110, prefs.M, new[] { Effect.Static, Effect.Breathing, Effect.Rainbow, Effect.Off }, new[] { "Static", "Breathing", "Neon", "Off" }, false);

            msSide = Put(page, new Panel { BackColor = Theme.Side }, 410, 96, 360, PageH - 96);
            Text2(msSide, "DPI", Theme.Head, Theme.Text, 26, 24);
            Text2(msSide, "Click a dot to switch stage. Double-click a value to change it.", Theme.Small, Theme.Muted, 26, 50);
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                int y = 82 + i * 38;
                Text2(msSide, "Stage " + (i + 1), Theme.Body, Theme.Muted, 26, y + 4);
                msDpi[i] = Text2(msSide, "", Theme.Num, Theme.Text, 120, y + 4);
                msDpi[i].Cursor = Cursors.IBeam;
                msDpi[i].DoubleClick += delegate { EditDpi(idx); };
                msStage[i] = Put(msSide, new Radio(), 296, y, 28, 28);
                msStage[i].Picked += delegate
                {
                    var s = sync.Mouse;
                    if (s == null) return;
                    s.Stage = idx + 1;
                    MouseWrite(() => X11.Save(s));
                };
            }

            Text2(msSide, "Polling rate", Theme.Body, Theme.Text, 26, 326);
            msPolling = Put(msSide, new Segments("500 Hz", "1000 Hz"), 150, 318, 182, 34);
            msPolling.Changed += delegate
            {
                var s = sync.Mouse;
                if (s == null) return;
                int code = msPolling.Selected == 0 ? 2 : 1;
                MouseWrite(() => X11.SetPolling(s, code));
            };

            msAngle = Row(msSide, "Angle snap", 372);
            msAngle.Changed += delegate { MouseFlag(s => s.AngleSnap = msAngle.On); };
            msRipple = Row(msSide, "Ripple control", 408);
            msRipple.Changed += delegate { MouseFlag(s => s.Ripple = msRipple.On); };

            msKey = Level(msSide, "Key response", 448, 1, 15, v => v * 2 + " ms", out msKeyTxt);
            msKey.Changed += delegate
            {
                var s = sync.Mouse;
                if (s == null) return;
                s.Debounce = msKey.Value * 2;
                MouseWrite(() => X11.SaveDebounce(s));
            };

            msWait = Text2(msSide, "", Theme.Body, Warn, 26, 500);
            msWait.MaximumSize = new Size(P(300), 0);
        }

        void MouseFlag(Action<X11Settings> change)
        {
            var s = sync.Mouse;
            if (s == null) return;
            change(s);
            MouseWrite(() => X11.Save(s));
        }

        void MouseWrite(Func<bool> write)
        {
            ThreadPool.QueueUserWorkItem(delegate { write(); });
            MouseStatus();
        }

        void EditDpi(int idx)
        {
            var s = sync.Mouse;
            if (s == null) return;
            int cur = s.Dpi(idx);
            Inline(msDpi[idx], cur > 0 ? cur.ToString() : "", 80, v =>
            {
                int dpi;
                if (!int.TryParse(v.Replace(",", ""), out dpi) || dpi < 50) return;
                s.SetDpi(idx, dpi);
                MouseWrite(() => X11.Save(s));
            });
        }

        void MouseStyle()
        {
            LocalStyle(msLocal);
        }

        void MouseStatus()
        {
            var s = sync.Mouse;
            bool present = X11.Present;
            if (!present) msStatus.Text = "Receiver not found. Plug in the X11's wireless receiver.";
            else if (s == null) msStatus.Text = "Connected";
            else msStatus.Text = sync.Battery >= 0 ? "Connected, " + sync.Battery + "% battery" : "Connected";

            foreach (Control c in msSide.Controls)
                if (c != msWait) c.Enabled = s != null;
            msWait.Text = present && s == null ? "Move or click the mouse to wake it, and its settings will load here." : "";
            if (s == null) return;

            for (int i = 0; i < 6; i++)
            {
                int dpi = s.Dpi(i);
                msDpi[i].Text = dpi > 0 ? dpi.ToString("N0") : "High range";
                msStage[i].On = s.Stage == i + 1;
            }
            msPolling.Selected = s.Polling == 2 ? 0 : s.Polling == 1 ? 1 : -1;
            msAngle.On = s.AngleSnap;
            msRipple.On = s.Ripple;
            msKey.Value = Math.Max(1, s.Debounce / 2);
            msKeyTxt.Text = msKey.Value * 2 + " ms";
        }
    }
}
