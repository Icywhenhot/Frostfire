using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Frostfire
{
    partial class MainForm
    {
        Logo hero;
        Toggle masterOn;
        Segments gFx;
        Swatches gPalette;
        Slider gBright, gSpeed;
        Label gBrightTxt, gSpeedTxt, gHint;
        DeviceCard[] cards;
        Toggle wpOn;
        Label wpNote;
        Link wpAgain;
        string wpId, wpTitle;

        static readonly string[] FxHints =
        {
            "A steady glow in each device's color.",
            "Devices slowly fade in and out together.",
            "Colors flow across your devices.",
        };

        void BuildHome(Panel page)
        {
            hero = Put(page, new Logo { Alive = true }, 36, 30, 200, 200);

            Text2(page, "Lighting", Theme.Title, Theme.Text, 268, 28);
            masterOn = Put(page, new Toggle(), 696, 34, 42, 24);
            masterOn.On = prefs.GOn;
            masterOn.Changed += delegate { SetMaster(masterOn.On); };
            Text2(page, "Every device uses these unless you give it its own color or effect.", Theme.Small, Theme.Muted, 270, 64);

            Text2(page, "Color", Theme.Head, Theme.Text, 268, 100);
            Text2(page, "Match wallpaper", Theme.Body, Theme.Muted, 572, 102);
            wpOn = Put(page, new Toggle(), 696, 98, 42, 24);
            wpOn.On = prefs.WpOn;
            wpOn.Changed += delegate
            {
                prefs.WpOn = wpOn.On;
                wpId = null;
                prefs.Save();
                if (prefs.WpOn) MatchWallpaper(true);
                HomeStyle();
            };
            gPalette = Put(page, new Swatches(), 270, 132, 468, 34);
            gPalette.Picked += (idx, anchor) =>
            {
                if (idx < Palette.Length)
                {
                    StopMatching();
                    prefs.GColor = Palette[idx];
                    LightingChanged(true);
                    return;
                }
                OpenPicker(prefs.GColor, anchor, rgb =>
                {
                    StopMatching();
                    prefs.GColor = rgb;
                    LightingChanged(true);
                });
            };
            var colorStrip = Put(page, new Panel { BackColor = Theme.Bg }, 244, 176, 520, 34);
            gBright = Level(colorStrip, "Brightness", 4, 0, 100, v => v + "%", out gBrightTxt);
            gBright.Value = prefs.GBright;
            gBrightTxt.Text = prefs.GBright + "%";
            gBright.Changed += delegate { prefs.GBright = gBright.Value; LightingChanged(true); };
            wpNote = Text2(page, "", Theme.Small, Theme.Muted, 270, 218);
            wpAgain = Put(page, new Link("Pick again"), 650, 212, 0, 0);
            wpAgain.Size = new Link(wpAgain.Text).Size;
            wpAgain.Click += delegate { MatchWallpaper(true); };

            Text2(page, "Effect", Theme.Head, Theme.Text, 268, 252);
            gFx = Put(page, new Segments("Static", "Breathing", "Rainbow"), 270, 284, 468, 38);
            gFx.Selected = (int)prefs.GFx;
            gFx.Changed += delegate
            {
                prefs.GFx = (Effect)gFx.Selected;
                LightingChanged(true);
            };
            gHint = Text2(page, "", Theme.Small, Theme.Muted, 270, 330);
            var fxStrip = Put(page, new Panel { BackColor = Theme.Bg }, 244, 354, 520, 34);
            gSpeed = Level(fxStrip, "Speed", 4, 1, 10, v => v.ToString(), out gSpeedTxt);
            gSpeed.Value = prefs.GSpeed;
            gSpeedTxt.Text = prefs.GSpeed.ToString();
            gSpeed.Changed += delegate { prefs.GSpeed = gSpeed.Value; LightingChanged(true); };

            Text2(page, "Devices", Theme.Head, Theme.Text, 36, 410);
            string[] names = { "Mindframe Prime", "X11 Mouse", "F99 Keyboard", "PC lighting" };
            cards = new DeviceCard[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i + 1;
                var card = Put(page, new DeviceCard(names[i]), 36 + i * 178, 444, 164, 132);
                card.Click += delegate { Go(idx); };
                cards[i] = card;
            }
            Text2(page, "Mouse and keyboard keep their lighting in memory, so a change reaches them a second or two later.", Theme.Small, Theme.Muted, 36, 594);
        }

        void HomeStyle()
        {
            gHint.Text = prefs.GOn ? FxHints[(int)prefs.GFx] : "All device lighting is off.";
            var cols = new List<int>(Palette);
            bool custom = Array.IndexOf(Palette, prefs.GColor) < 0;
            if (custom) cols.Add(prefs.GColor);
            gPalette.Colors = cols;
            gPalette.Shown = cols.Count;
            gPalette.CanAdd = true;
            gPalette.Mark = custom ? cols.Count - 1 : Array.IndexOf(Palette, prefs.GColor);
            gSpeed.Enabled = prefs.GFx != Effect.Static;
            wpOn.On = prefs.WpOn;
            wpAgain.Visible = prefs.WpOn && wpId != null;
            if (!prefs.WpOn) wpNote.Text = "";
            foreach (Control c in pages[0].Controls)
                if (c != masterOn && c != hero && !(c is DeviceCard)) c.Enabled = prefs.GOn || c is Label;
            HomeCards();
        }

        void StopMatching()
        {
            if (!prefs.WpOn) return;
            prefs.WpOn = false;
            wpId = null;
        }

        void PollWallpaper()
        {
            if (!prefs.WpOn || !IsHandleCreated) return;
            var b = Wallpaper.Current();
            if (b != null && b.Id != wpId) MatchWallpaper(false);
        }

        void MatchWallpaper(bool fresh)
        {
            var b = Wallpaper.Current();
            if (b == null)
            {
                wpNote.Text = "Couldn't find your wallpaper.";
                return;
            }
            wpId = b.Id;
            wpTitle = b.Title;
            int known;
            if (!fresh && prefs.WpColors.TryGetValue(b.Id, out known))
            {
                UseWallpaperColor(known);
                return;
            }
            wpNote.Text = "Reading " + b.Title + "...";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                int c = Wallpaper.Pick(b.Image);
                BeginInvoke((Action)delegate
                {
                    if (!prefs.WpOn || wpId != b.Id) return;
                    if (c < 0)
                    {
                        wpNote.Text = "Couldn't read " + b.Title + ", so the color stays as it was.";
                        return;
                    }
                    prefs.WpColors[b.Id] = c;
                    UseWallpaperColor(c);
                });
            });
        }

        void UseWallpaperColor(int c)
        {
            string name = c == 0xFFFFFF ? "White" : "#" + c.ToString("X6");
            wpNote.Text = name + " picked from " + wpTitle;
            if (prefs.GColor == c)
            {
                HomeStyle();
                return;
            }
            prefs.GColor = c;
            LightingChanged(true);
        }

        Color CardSwatch(Local l)
        {
            var fx = prefs.FxOf(l);
            if (prefs.BrightOf(l) <= 0 || fx == Effect.Off) return Theme.Line;
            return Theme.Hex(prefs.ColorOf(l));
        }

        void HomeCards()
        {
            if (cards == null) return;

            cards[0].Online = headsetHere;
            cards[0].Status = headsetHere ? "Connected" : "Not plugged in";

            bool mouse = X11.Present;
            cards[1].Online = mouse;
            cards[1].Status = !mouse ? "Receiver not found" : sync.Battery >= 0 ? sync.Battery + "% battery" : "Connected";

            bool kb = F99.Present;
            cards[2].Online = kb;
            cards[2].Status = !kb ? "Receiver not found" : sync.KeyboardBusy ? "Saving lighting..." : sync.KeyboardWaiting ? "Press a key to wake it" : sync.KbBattery >= 0 ? sync.KbBattery + "% battery" : "Connected";

            int count = lights.Targets.FindAll(x => x.Leds > 0).Count;
            cards[3].Online = lights.Connected;
            cards[3].Status = lights.Connected ? count + " lights" : "OpenRGB not running";

            var locs = new[] { prefs.H, prefs.M, prefs.K, prefs.Pc };
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Mode = locs[i].On ? CardMode(locs[i]) : "Lights off";
                cards[i].Swatch = CardSwatch(locs[i]);
                cards[i].Invalidate();
                nav[i + 1].Sub = cards[i].Status;
                nav[i + 1].Dot = cards[i].Online ? Good : Warn;
            }
        }
    }
}
