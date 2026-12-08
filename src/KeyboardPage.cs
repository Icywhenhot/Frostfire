using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Frostfire
{
    partial class MainForm
    {
        static readonly string[] BarNames = { "red", "green", "blue", "yellow", "purple", "cyan", "white" };

        Label kbStatus, kbMultiNote, kbBarNote;
        Toggle kbMulti;
        Segments kbBar;
        Swatches kbBarColors;
        LocalUi kbLocal;

        void BuildKeyboard(Panel page)
        {
            Title(page, "F99 Keyboard", out kbStatus);
            var all = KbFx.All;
            kbLocal = BuildLocal(page, 110, prefs.K, all.Select(f => f.Name).ToArray(),
                () => Math.Max(0, Array.FindIndex(all, f => f.Id == prefs.KHw)),
                i => prefs.KHw = all[i].Id,
                () => KbFx.Find(prefs.KHw).Speed,
                true, KbFx.ColorGroup);

            var side = Put(page, new Panel { BackColor = Theme.Side }, 410, 96, 360, PageH - 96);

            Text2(side, "Keys", Theme.Head, Theme.Text, 26, 24);
            Text2(side, "Rainbow colors", Theme.Body, Theme.Text, 26, 62);
            kbMulti = Put(side, new Toggle(), 286, 60, 42, 24);
            kbMulti.On = prefs.KMulti;
            kbMulti.Changed += delegate
            {
                prefs.KMulti = kbMulti.On;
                LightingChanged(true);
            };
            kbMultiNote = Text2(side, "", Theme.Small, Theme.Muted, 26, 94);
            kbMultiNote.MaximumSize = new Size(P(304), 0);

            Text2(side, "Light bar", Theme.Head, Theme.Text, 26, 160);
            kbBar = Put(side, new Segments("Match keys", "Color", "Battery", "Off"), 28, 194, 304, 34);
            kbBar.Selected = (int)prefs.KBar;
            kbBar.Changed += delegate
            {
                prefs.KBar = (BarMode)kbBar.Selected;
                LightingChanged(true);
            };
            kbBarColors = Put(side, new Swatches(), 28, 242, 304, 34);
            kbBarColors.Colors = F99.BarColors.ToList();
            kbBarColors.Shown = F99.BarColors.Length;
            kbBarColors.Picked += (idx, anchor) =>
            {
                prefs.KBarColor = idx;
                LightingChanged(true);
            };
            kbBarNote = Text2(side, "", Theme.Small, Theme.Muted, 26, 248);
            kbBarNote.MaximumSize = new Size(P(304), 0);

            Text2(side, "About this keyboard", Theme.Head, Theme.Text, 26, 316);
            var note = Text2(side, "Effects run on the keyboard itself, including the ones that react to key presses, so they keep working when Frostfire is closed.\n\nEach change is saved into the keyboard's memory and takes about a second and a half to reach it.\n\nKey remapping and macros still live in AULA's software for now.", Theme.Body, Theme.Muted, 26, 350);
            note.MaximumSize = new Size(P(304), 0);
        }

        void KeyboardStyle()
        {
            var fx = KbFx.Find(prefs.KHw);
            if (prefs.K.OwnEffect) LocalStyle(kbLocal, fx.Name, fx.Tinted && !prefs.KMulti);
            else LocalStyle(kbLocal);
            bool usable = prefs.K.OwnEffect && fx.Tinted;
            kbMulti.Enabled = usable;
            kbMultiNote.Text = usable ? "Color effects like " + fx.Name + " light up in a rainbow of colors instead of your color."
                : prefs.K.OwnEffect && fx.Id != 0 ? fx.Name + " is an RGB effect, so it's always multicolor."
                : "Lets color effects use a rainbow of colors instead of your color. Turn on the keyboard's own effect to use it.";

            kbBar.Selected = (int)prefs.KBar;
            kbBarColors.Visible = prefs.KBar == BarMode.Color;
            kbBarColors.Mark = prefs.KBarColor;
            kbBarColors.Invalidate();
            kbBarNote.Visible = prefs.KBar != BarMode.Color;
            int pct = sync.KbBattery;
            switch (prefs.KBar)
            {
                case BarMode.Match:
                    kbBarNote.Text = "Shows the bar color closest to the keys, " + BarNames[F99.Nearest(prefs.ColorOf(prefs.K))] + " right now.";
                    break;
                case BarMode.Battery:
                    kbBarNote.Text = pct < 0 ? "Waiting for the keyboard to report its battery."
                        : "Battery " + pct + "%, so the bar is " + BarNames[Sync.Level(pct)] + ". Green above 50%, yellow down to 20%, red below that.";
                    break;
                default:
                    kbBarNote.Text = "The light bar is off.";
                    break;
            }
        }

        void KeyboardStatus()
        {
            bool present = F99.Present;
            int pct = sync.KbBattery;
            kbStatus.Text = !present ? "Receiver not found. Plug in the F99's wireless receiver."
                : sync.KeyboardBusy ? "Connected, saving lighting to the keyboard..."
                : sync.KeyboardWaiting ? "Press any key to wake the keyboard. Your change is waiting and will be sent."
                : pct >= 0 ? "Connected, " + pct + "% battery"
                : "Connected";
            if (kbBar != null) KeyboardStyle();
        }
    }
}
