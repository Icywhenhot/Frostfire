using System;
using System.Collections.Generic;
using System.Threading;

namespace Frostfire
{
    class HeadsetLook
    {
        public bool Lit;
        public LedMode Mode;
        public List<int> Colors;
        public int Interval;
    }

    class Sync
    {
        readonly Prefs prefs;
        readonly object gate = new object();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        bool mouseDirty = true, kbDirty = true;
        DateTime mouseAt, kbAt, lastRead;

        public volatile X11Settings Mouse;
        public volatile int Battery = -1;
        public volatile int KbBattery = -1;
        DateTime lastAsk;
        public volatile bool KeyboardBusy, KeyboardWaiting;
        bool kbSynced;
        public event Action Changed;

        public Sync(Prefs p)
        {
            prefs = p;
            F99.Load(p.KEffects, p.KColors);
            new Thread(Run) { IsBackground = true, Name = "sync" }.Start();
            new Thread(Listen) { IsBackground = true, Name = "battery" }.Start();
            new Thread(ListenKeyboard) { IsBackground = true, Name = "kb battery" }.Start();
        }

        public static int[] Hues(int bright)
        {
            var list = new int[6];
            for (int i = 0; i < 6; i++) list[i] = Glow.Scale(Glow.Hue(i / 6.0), bright / 100.0);
            return list;
        }

        public HeadsetLook Look()
        {
            var look = new HeadsetLook();
            var fx = prefs.FxOf(prefs.H);
            int speed = prefs.SpeedOf(prefs.H);
            double level = prefs.BrightOf(prefs.H);
            int c = Glow.Scale(prefs.ColorOf(prefs.H), level);
            look.Lit = level > 0 && fx != Effect.Off;
            look.Interval = 500;
            switch (fx)
            {
                case Effect.Breathing:
                    look.Mode = LedMode.Cycle;
                    look.Colors = new List<int> { c, Glow.Scale(c, 0.05) };
                    look.Interval = Math.Min(3000, 3500 / speed);
                    break;
                case Effect.Rainbow:
                    look.Mode = LedMode.Cycle;
                    look.Colors = new List<int>(Hues((int)Math.Round(level * 100)));
                    look.Interval = Math.Min(3000, 4000 / speed);
                    break;
                case Effect.Audio:
                    look.Mode = LedMode.Audio;
                    look.Colors = new List<int> { c };
                    break;
                default:
                    look.Mode = LedMode.Static;
                    look.Colors = new List<int> { c };
                    break;
            }
            return look;
        }

        public bool PushHeadset()
        {
            var look = Look();
            if (!look.Lit) return Headset.LightsOff();
            return Headset.Lights(look.Mode, look.Colors.ConvertAll(Glow.Led), look.Interval);
        }

        public void MarkMouse()
        {
            lock (gate)
            {
                mouseDirty = true;
                mouseAt = DateTime.UtcNow;
            }
            wake.Set();
        }

        public void MarkKeyboard()
        {
            lock (gate)
            {
                kbDirty = true;
                kbAt = DateTime.UtcNow;
            }
            wake.Set();
        }

        public void MarkAll()
        {
            MarkMouse();
            MarkKeyboard();
        }

        public void ReloadMouse()
        {
            Mouse = null;
            lastRead = DateTime.MinValue;
            wake.Set();
        }

        void Fire()
        {
            var h = Changed;
            if (h != null) h();
        }

        void Run()
        {
            while (true)
            {
                wake.WaitOne(1000);
                try
                {
                    if (Mouse == null && DateTime.UtcNow - lastRead > TimeSpan.FromSeconds(4) && X11.Present)
                    {
                        lastRead = DateTime.UtcNow;
                        var s = X11.Read();
                        if (s != null)
                        {
                            Mouse = s;
                            mouseDirty = true;
                            Fire();
                        }
                    }

                    if (!kbSynced && F99.Present && F99.Refresh())
                    {
                        kbSynced = true;
                        var last = prefs.KSent == null ? null : prefs.KSent.Split('/');
                        if (last == null || last.Length < 6 || last[0] != F99.Peek(10).ToString() || last[5] != F99.Peek(29).ToString()) prefs.KSent = null;
                        MarkKeyboard();
                    }

                    if (DateTime.UtcNow - lastAsk > TimeSpan.FromSeconds(60) && F99.Present)
                    {
                        lastAsk = DateTime.UtcNow;
                        F99.AskStatus();
                    }

                    bool doMouse, doKb;
                    lock (gate)
                    {
                        doMouse = mouseDirty && Mouse != null && DateTime.UtcNow - mouseAt > TimeSpan.FromMilliseconds(250);
                        doKb = kbDirty && DateTime.UtcNow - kbAt > TimeSpan.FromMilliseconds(1200);
                        if (doMouse) mouseDirty = false;
                        if (doKb) kbDirty = false;
                    }
                    if (doMouse) PushMouse();
                    if (doKb) PushKeyboard();
                }
                catch (Exception e)
                {
                    System.Diagnostics.Debug.WriteLine("sync: " + e.Message);
                }
            }
        }

        void PushMouse()
        {
            var s = Mouse;
            double level = prefs.BrightOf(prefs.M);
            var fx = level > 0 ? prefs.FxOf(prefs.M) : Effect.Off;
            var mode = fx == Effect.Off ? MouseLight.Off : fx == Effect.Breathing ? MouseLight.Breathing : fx == Effect.Rainbow ? MouseLight.Neon : MouseLight.Static;
            int bright = Math.Max(1, Math.Min(5, (int)Math.Ceiling(level * 5)));
            int color = prefs.ColorOf(prefs.M);
            color = Glow.Led(color);
            if (s.LightMode == mode && s.Brightness == bright && s.Color == color) return;
            X11.Lights(s, mode, bright, color);
            Fire();
        }

        void PushKeyboard()
        {
            double level = prefs.BrightOf(prefs.K);
            int fx;
            if (level <= 0) fx = 0;
            else if (prefs.K.OwnEffect) fx = prefs.KHw;
            else fx = prefs.GFx == Effect.Breathing ? 2 : prefs.GFx == Effect.Rainbow ? 3 : 1;
            int bright = Math.Max(0, Math.Min(4, (int)Math.Round(level * 4)));
            int speed = Math.Max(0, Math.Min(4, (int)Math.Round((prefs.SpeedOf(prefs.K) - 1) * 4 / 9.0)));
            int color = prefs.ColorOf(prefs.K);
            bool colourful = fx != 0 && (!KbFx.Find(fx).Tinted || prefs.K.OwnEffect && prefs.KMulti);
            int bar = Bar(fx);
            color = Glow.Led(color);
            string sig = string.Format("{0}/{1}/{2}/{3:X6}/{4}/{5}", fx, bright, speed, color, colourful, bar);
            if (sig == prefs.KSent || !F99.Present) return;
            KeyboardBusy = true;
            Fire();
            bool ok = F99.Apply(fx, bright, speed, color, colourful, bar);
            KeyboardBusy = false;
            KeyboardWaiting = !ok;
            if (ok) prefs.KSent = sig;
            else
                lock (gate)
                {
                    kbDirty = true;
                    kbAt = DateTime.UtcNow.AddSeconds(F99.Asleep ? 2 : 4);
                }
            Fire();
        }

        public static int Level(int pct)
        {
            return pct < 0 ? 6 : pct >= 50 ? 1 : pct >= 20 ? 3 : 0;
        }

        int Bar(int fx)
        {
            if (prefs.BrightOf(prefs.K) <= 0) return F99.BarOff;
            switch (prefs.KBar)
            {
                case BarMode.Off: return F99.BarOff;
                case BarMode.Color: return prefs.KBarColor;
                case BarMode.Battery: return Level(KbBattery);
                default: return fx == 0 ? F99.BarOff : F99.Nearest(prefs.ColorOf(prefs.K));
            }
        }

        void ListenKeyboard()
        {
            F99.Listen(b =>
            {
                if (b == KbBattery) return;
                bool bucket = Level(b) != Level(KbBattery);
                KbBattery = b;
                if (bucket && prefs.KBar == BarMode.Battery) MarkKeyboard();
                Fire();
            });
        }

        void Listen()
        {
            while (true)
            {
                int b = X11.ListenBattery();
                if (b >= 0 && b != Battery)
                {
                    Battery = b;
                    Fire();
                }
                if (b < 0) Thread.Sleep(5000);
            }
        }
    }
}
