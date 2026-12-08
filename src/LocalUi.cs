using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Frostfire
{
    class LocalUi
    {
        public Local L;
        public string[] Labels;
        public Func<int> Get;
        public Action<int> Set;
        public Func<bool> Timed;
        public bool HasSpeed;
        public Toggle Power, OwnColor, OwnFx;
        public Slider Bright;
        public Label BrightTxt;
        public Swatches Swatch;
        public Chips Fx, Fx2;
        public Label Fx2Label;
        public int Split;
        public Slider Speed;
        public Label SpeedLabel, SpeedTxt, Summary;
        public int Top, ChipsEnd;
    }

    partial class MainForm
    {
        readonly List<LocalUi> locals = new List<LocalUi>();

        LocalUi BuildLocal(Control parent, int y, Local l, Effect[] options, string[] labels, bool hasSpeed)
        {
            return BuildLocal(parent, y, l, labels,
                () => Math.Max(0, Array.IndexOf(options, l.Fx)),
                i => l.Fx = options[i],
                () => l.Fx == Effect.Breathing || l.Fx == Effect.Rainbow,
                hasSpeed, 0);
        }

        LocalUi BuildLocal(Control parent, int y, Local l, string[] labels, Func<int> get, Action<int> set, Func<bool> timed, bool hasSpeed, int split)
        {
            var u = new LocalUi { L = l, Labels = labels, Get = get, Set = set, Timed = timed, HasSpeed = hasSpeed, Split = split };

            Text2(parent, "Lights", Theme.Head, Theme.Text, 30, y);
            u.Power = Put(parent, new Toggle(), 336, y, 42, 24);
            u.Power.On = l.On;
            u.Power.Changed += delegate
            {
                l.On = u.Power.On;
                LightingChanged(true);
            };
            Text2(parent, "Brightness", Theme.Body, Theme.Muted, 30, y + 39);
            u.Bright = Put(parent, new Slider(0, 100), 120, y + 36, 210, 24);
            u.Bright.Value = l.Bright;
            u.BrightTxt = Text2(parent, l.Bright + "%", Theme.Num, Theme.Text, 340, y + 39);
            u.Bright.Changed += delegate
            {
                l.Bright = u.Bright.Value;
                u.BrightTxt.Text = l.Bright + "%";
                LightingChanged(true);
            };
            y += 80;
            u.Top = y;

            Text2(parent, "Color", Theme.Head, Theme.Text, 30, y);
            Text2(parent, "Use its own color", Theme.Body, Theme.Text, 30, y + 36);
            u.Swatch = Put(parent, new Swatches(), 286, y + 30, 40, 34);
            u.Swatch.Colors = new List<int> { l.Color };
            u.Swatch.Picked += (idx, anchor) => OpenPicker(l.Color, anchor, rgb =>
            {
                l.Color = rgb;
                u.Swatch.Colors[0] = rgb;
                LightingChanged(true);
            });
            u.OwnColor = Put(parent, new Toggle(), 336, y + 34, 42, 24);
            u.OwnColor.On = l.OwnColor;
            u.OwnColor.Changed += delegate
            {
                l.OwnColor = u.OwnColor.On;
                LightingChanged(true);
            };

            Text2(parent, "Effect", Theme.Head, Theme.Text, 30, y + 84);
            Text2(parent, "Use its own effect", Theme.Body, Theme.Text, 30, y + 120);
            u.OwnFx = Put(parent, new Toggle(), 336, y + 118, 42, 24);
            u.OwnFx.On = l.OwnEffect;
            u.OwnFx.Changed += delegate
            {
                l.OwnEffect = u.OwnFx.On;
                LightingChanged(true);
            };

            int first = split > 0 ? split : labels.Length;
            int at = y + 158;
            u.Fx = Put(parent, new Chips(), 32, at, 346, 40);
            u.Fx.Items = labels.Take(first).ToArray();
            int chipsH = (int)Math.Ceiling(u.Fx.HeightFor(P(346)) / Theme.K);
            u.Fx.Height = P(chipsH);
            u.Fx.Changed += delegate
            {
                set(u.Fx.Selected);
                LightingChanged(true);
            };
            at += chipsH + 16;
            if (split > 0)
            {
                u.Fx2Label = Text2(parent, "RGB effects", Theme.Small, Theme.Muted, 30, at);
                u.Fx2 = Put(parent, new Chips(), 32, at + 22, 346, 40);
                u.Fx2.Items = labels.Skip(first).ToArray();
                int h2 = (int)Math.Ceiling(u.Fx2.HeightFor(P(346)) / Theme.K);
                u.Fx2.Height = P(h2);
                u.Fx2.Changed += delegate
                {
                    set(first + u.Fx2.Selected);
                    LightingChanged(true);
                };
                at += 22 + h2 + 16;
            }
            u.ChipsEnd = at;

            u.SpeedLabel = Text2(parent, "Speed", Theme.Body, Theme.Muted, 30, u.ChipsEnd + 3);
            u.Speed = Put(parent, new Slider(1, 10), 120, u.ChipsEnd, 210, 24);
            u.Speed.Value = l.Speed;
            u.SpeedTxt = Text2(parent, l.Speed.ToString(), Theme.Num, Theme.Text, 346, u.ChipsEnd + 3);
            u.Speed.Changed += delegate
            {
                l.Speed = u.Speed.Value;
                u.SpeedTxt.Text = l.Speed.ToString();
                LightingChanged(true);
            };

            u.Summary = Text2(parent, "", Theme.Small, Theme.Muted, 30, y + 160);
            u.Summary.MaximumSize = new Size(P(350), 0);

            locals.Add(u);
            return u;
        }

        string ColorName(int rgb)
        {
            int i = Array.IndexOf(Palette, rgb);
            string[] names = { "red", "orange", "yellow", "green", "cyan", "blue", "purple", "magenta", "pink", "white" };
            return i >= 0 ? names[i] : "#" + rgb.ToString("X6");
        }

        void LocalStyle(LocalUi u, string effect, bool tinted)
        {
            var l = u.L;
            u.Swatch.Visible = l.OwnColor;
            u.Swatch.Colors[0] = l.Color;
            u.Fx.Visible = l.OwnEffect;
            int sel = u.Get();
            int first = u.Split > 0 ? u.Split : u.Labels.Length;
            u.Fx.Selected = sel < first ? sel : -1;
            if (u.Fx2 != null)
            {
                u.Fx2.Visible = u.Fx2Label.Visible = l.OwnEffect;
                u.Fx2.Selected = sel >= first ? sel - first : -1;
                u.Fx2.Invalidate();
            }
            bool speed = l.OwnEffect && u.HasSpeed && u.Timed();
            u.Speed.Visible = u.SpeedLabel.Visible = u.SpeedTxt.Visible = speed;
            u.Summary.Top = P(!l.OwnEffect ? u.Top + 160 : speed ? u.ChipsEnd + 40 : u.ChipsEnd);

            u.Power.On = l.On;
            u.Bright.Enabled = l.On;
            if (!prefs.GOn) u.Summary.Text = "All lighting is switched off on the Lighting page.";
            else if (!l.On) u.Summary.Text = "This device's lights are switched off. Other devices are not affected.";
            else if (effect == "Off") u.Summary.Text = "Lights off on this device.";
            else if (!tinted)
                u.Summary.Text = (l.OwnEffect ? "Its own " : "The global ") + effect + " effect, which sets its own colors.";
            else
                u.Summary.Text = (l.OwnColor ? "Its own " + ColorName(l.Color) : "Global " + ColorName(prefs.GColor))
                    + " with " + (l.OwnEffect ? "its own " : "the global ") + effect + " effect.";
            u.Swatch.Invalidate();
        }

        void LocalStyle(LocalUi u)
        {
            var fx = prefs.FxOf(u.L);
            string name = u.L.OwnEffect ? u.Labels[u.Get()] : fx.ToString();
            LocalStyle(u, name, fx == Effect.Static || fx == Effect.Breathing || fx == Effect.Audio);
        }

        string CardMode(Local l)
        {
            if (l.OwnColor && l.OwnEffect) return "Own color and effect";
            if (l.OwnColor) return "Own color, global effect";
            if (l.OwnEffect) return "Global color, own effect";
            return "Follows global";
        }
    }
}
