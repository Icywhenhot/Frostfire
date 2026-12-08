using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Frostfire
{
    partial class MainForm
    {
        bool headsetHere;
        Label hsStatus;
        LocalUi hsLocal;
        Segments hsTabs;
        Panel controlsView, soundView;
        Earcup cup;
        Segments fans;
        Toggle micLed, micBeep, micFlip;
        Segments eq;
        Timer headsetPush;

        Toggle eqOn;
        Segments presets;
        Band[] bands;
        Label soundMissing;
        readonly List<Action> loaders = new List<Action>();
        readonly List<KeyValuePair<Toggle, Control[]>> links = new List<KeyValuePair<Toggle, Control[]>>();

        static readonly string[] Freqs = { "30", "60", "120", "250", "500", "1K", "2K", "4K", "8K", "16K" };

        static readonly int[][] Curves =
        {
            new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            new[] { 7, 6, 4, 2, 0, 0, 0, 0, 0, 0 },
            new[] { -2, -2, -1, 1, 3, 4, 3, 1, 0, -1 },
            new[] { 0, 0, 0, 0, 0, 1, 2, 4, 5, 6 },
            new[] { -4, -3, -2, 0, 1, 2, 4, 5, 3, 1 },
        };

        void BuildHeadset(Panel page)
        {
            Title(page, "Mindframe Prime", out hsStatus);
            hsTabs = Put(page, new Segments("Controls", "Sound"), 520, 26, 218, 34);
            controlsView = Put(page, new Panel { BackColor = Theme.Bg }, 0, 96, PageW, PageH - 96);
            soundView = Put(page, new Panel { BackColor = Theme.Bg, Visible = false }, 0, 96, PageW, PageH - 96);
            hsTabs.Changed += delegate
            {
                controlsView.Visible = hsTabs.Selected == 0;
                soundView.Visible = hsTabs.Selected == 1;
                if (soundView.Visible) LoadSound();
            };

            headsetPush = new Timer { Interval = 120 };
            headsetPush.Tick += delegate
            {
                headsetPush.Stop();
                if (headsetHere) sync.PushHeadset();
            };

            BuildHeadsetLighting(controlsView);
            BuildHeadsetSide(controlsView);
            BuildSound(soundView);
        }

        void BuildHeadsetLighting(Panel view)
        {
            cup = Put(view, new Earcup(), 110, 0, 190, 190);
            hsLocal = BuildLocal(view, 206, prefs.H, new[] { Effect.Static, Effect.Breathing, Effect.Rainbow, Effect.Audio, Effect.Off }, new[] { "Static", "Breathing", "Rainbow", "Audio", "Off" }, true);
        }

        void BuildHeadsetSide(Panel view)
        {
            var side = Put(view, new Panel { BackColor = Theme.Side }, 410, 0, 360, PageH - 96);

            Text2(side, "Cooling", Theme.Head, Theme.Text, 26, 24);
            fans = Put(side, new Segments("Off", "Low", "Medium", "High") { Fill = Theme.Ice }, 28, 58, 304, 36);
            fans.Selected = (int)prefs.Fan;
            fans.Changed += delegate
            {
                prefs.Fan = (Cooling)fans.Selected;
                prefs.Save();
                Headset.SetCooling(prefs.Fan);
            };

            Text2(side, "Microphone", Theme.Head, Theme.Text, 26, 126);
            micLed = Row(side, "Mute light on the boom", 160);
            micBeep = Row(side, "Beep when muting or unmuting", 196);
            micFlip = Row(side, "Mute when the boom is flipped up", 232);
            EventHandler mic = delegate { Headset.Mic(micLed.On, micBeep.On, micFlip.On); };
            micLed.Changed += mic;
            micBeep.Changed += mic;
            micFlip.Changed += mic;

            Text2(side, "Headset sound", Theme.Head, Theme.Text, 26, 296);
            Text2(side, "Hardware EQ", Theme.Body, Theme.Text, 26, 338);
            eq = Put(side, new Segments("Default", "Flat"), 182, 330, 150, 34);
            eq.Selected = prefs.FlatEq ? 1 : 0;
            eq.Changed += delegate
            {
                prefs.FlatEq = eq.Selected == 1;
                prefs.Save();
                Headset.Eq(prefs.FlatEq);
            };

            Put(side, new Label { BackColor = Theme.Line }, 28, 396, 304, 1);
            var reset = Put(side, new Link("Reset headset to factory settings"), 22, 412, 0, 0);
            reset.Size = new Link(reset.Text).Size;
            reset.Click += ResetClicked;
        }

        void HeadsetStyle()
        {
            LocalStyle(hsLocal);
            var look = sync.Look();
            cup.Mode = look.Mode;
            cup.Colors = look.Colors;
            cup.Interval = look.Interval;
            cup.Lit = look.Lit;
        }

        void ReadMic()
        {
            var data = Headset.Query(0x50);
            bool ok = data != null;
            if (ok)
            {
                micLed.On = data[2] != 0;
                micBeep.On = data[3] != 0;
                micFlip.On = data[4] != 0;
            }
            micLed.Enabled = micBeep.Enabled = micFlip.Enabled = ok;
        }

        void PollHeadset()
        {
            bool here = Headset.Find() != null;
            if (here && !headsetHere)
            {
                bool ok = sync.PushHeadset();
                ok &= Headset.SetCooling(prefs.Fan);
                ok &= Headset.Eq(prefs.FlatEq);
                if (!ok) here = false;
                else
                {
                    ReadMic();
                    if (soundView.Visible && pages[1].Visible) LoadSound();
                    string sn = Headset.QueryText(0x51);
                    hsStatus.Text = sn != null ? "Connected, serial " + sn : "Connected";
                }
            }
            if (!here)
            {
                hsStatus.Text = "Not plugged in. Settings apply as soon as it's connected.";
                micLed.Enabled = micBeep.Enabled = micFlip.Enabled = false;
            }
            cup.Live = here;
            headsetHere = here;
        }

        void ResetClicked(object sender, EventArgs e)
        {
            var ans = MessageBox.Show(this, "Reset the headset to its factory settings? Your lighting and cooling are reapplied next time it reconnects.", "Frostfire", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
            if (ans != DialogResult.OK) return;
            Headset.Reset();
            ReadMic();
        }

        void BuildSound(Panel view)
        {
            Text2(view, "Equalizer", Theme.Head, Theme.Text, 30, 4);
            eqOn = FxToggle(view, 336, 4, Fx.EqOn);

            presets = Put(view, new Segments("Flat", "Bass", "Vocal", "Treble", "Footsteps"), 32, 42, 346, 34);
            presets.Changed += delegate
            {
                var curve = Curves[presets.Selected];
                for (int i = 0; i < 10; i++)
                {
                    bands[i].Value = curve[i];
                    Fx.Set(Fx.Band(i), curve[i]);
                }
                if (!eqOn.On)
                {
                    eqOn.On = true;
                    Fx.Set(Fx.EqOn, true);
                }
                SyncSound();
            };

            bands = new Band[10];
            for (int i = 0; i < 10; i++)
            {
                int idx = i;
                var b = Put(view, new Band(Freqs[i]), 30 + i * 35, 94, 34, 300);
                b.Changed += delegate
                {
                    Fx.Set(Fx.Band(idx), b.Value);
                    MatchPreset();
                };
                bands[i] = b;
            }
            loaders.Add(delegate
            {
                for (int i = 0; i < 10; i++) bands[i].Value = Fx.Get(Fx.Band(i), 0);
                MatchPreset();
            });
            Text2(view, "Double-click a band to set it back to 0 dB.", Theme.Small, Theme.Muted, 30, 408);

            var side = Put(view, new Panel { BackColor = Theme.Side }, 410, 0, 360, PageH - 96);

            EffectRow(side, "Surround Max", 22, Fx.SurroundMax);
            Text2(side, "Virtual surround for games and movies", Theme.Small, Theme.Muted, 26, 50);

            var bass = EffectRow(side, "Dynamic Bass", 92, Fx.BassOn);
            Linked(bass,
                FxLevel(side, "Level", 126, 0, 10, Fx.BassLvl, 5, ""),
                FxLevel(side, "Cut-off", 158, 100, 400, Fx.BassCut, 200, " Hz"));

            var smart = EffectRow(side, "Smart Volume", 206, Fx.SmartOn);
            var content = Put(side, new Segments("Music", "Speech"), 120, 272, 150, 30);
            content.Changed += delegate { Fx.Set(Fx.SmartSpeech, content.Selected); };
            loaders.Add(delegate { content.Selected = Fx.Get(Fx.SmartSpeech, 0) == 1 ? 1 : 0; });
            Text2(side, "Tuned for", Theme.Body, Theme.Muted, 26, 277);
            Linked(smart, FxLevel(side, "Level", 240, 0, 100, Fx.SmartLvl, 70, "%"), content);

            var brill = EffectRow(side, "Audio Brilliant", 326, Fx.BrillOn);
            Linked(brill, FxLevel(side, "Level", 360, 0, 9, Fx.BrillLvl, 4, ""));

            var clarity = EffectRow(side, "Voice Clarity", 408, Fx.ClarityOn);
            Linked(clarity,
                FxLevel(side, "Level", 442, 0, 10, Fx.ClarityLvl, 5, ""),
                FxLevel(side, "Noise cut", 474, 0, 20, Fx.ClarityNoise, 0, " dB"));

            soundMissing = Text2(view, "Headset audio isn't available. Plug the Mindframe in and make sure it's enabled in Windows sound settings.", Theme.Body, Warn, 30, 460);
            soundMissing.MaximumSize = new Size(P(350), 0);
            soundMissing.Visible = false;
        }

        Toggle FxToggle(Control parent, int x, int y, FxKey key)
        {
            var t = Put(parent, new Toggle(), x, y, 42, 24);
            t.Changed += delegate
            {
                Fx.Set(key, t.On);
                SyncSound();
            };
            loaders.Insert(0, delegate { t.On = Fx.On(key); });
            return t;
        }

        Toggle EffectRow(Control parent, string name, int y, FxKey key)
        {
            Text2(parent, name, Theme.Head, Theme.Text, 26, y);
            return FxToggle(parent, Wide(parent) - 74, y, key);
        }

        Slider FxLevel(Control parent, string name, int y, int lo, int hi, FxKey key, int fallback, string unit)
        {
            Label txt;
            var s = Level(parent, name, y, lo, hi, v => v + unit, out txt);
            s.Changed += delegate { Fx.Set(key, s.Value); };
            loaders.Add(delegate
            {
                s.Value = Fx.Get(key, fallback);
                txt.Text = s.Value + unit;
            });
            return s;
        }

        void Linked(Toggle t, params Control[] deps)
        {
            links.Add(new KeyValuePair<Toggle, Control[]>(t, deps));
        }

        void SyncSound()
        {
            foreach (var link in links)
                foreach (var c in link.Value)
                    c.Enabled = link.Key.On;
            foreach (var b in bands) b.Enabled = eqOn.On;
        }

        void MatchPreset()
        {
            int hit = -1;
            for (int p = 0; p < Curves.Length && hit < 0; p++)
            {
                bool same = true;
                for (int i = 0; i < 10; i++)
                    if (bands[i].Value != Curves[p][i]) same = false;
                if (same) hit = p;
            }
            presets.Selected = hit;
        }

        void LoadSound()
        {
            bool ok = Fx.Find();
            soundMissing.Visible = !ok;
            foreach (Control c in soundView.Controls)
                if (c != soundMissing) c.Enabled = ok;
            if (!ok) return;
            foreach (var load in loaders) load();
            SyncSound();
        }
    }
}
