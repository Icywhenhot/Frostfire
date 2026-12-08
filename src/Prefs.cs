using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Frostfire
{
    enum Effect { Static = 0, Breathing = 1, Rainbow = 2, Audio = 3, Headset = 4, Off = 5 }

    enum BarMode { Color = 0, Battery = 1, Off = 2 }

    class Local
    {
        public bool OwnColor, OwnEffect;
        public bool On = true;
        public int Bright = 100;
        public int Color = 0xFF0000;
        public Effect Fx = Effect.Static;
        public int Speed = 5;
    }

    class Prefs
    {
        public bool GOn = true;
        public Effect GFx = Effect.Static;
        public int GColor = 0xFF0000;
        public int GBright = 100;
        public int GSpeed = 5;

        public Local H = new Local(), M = new Local(), K = new Local(), Pc = new Local();

        public Cooling Fan = Cooling.Off;
        public bool FlatEq;
        public string KEffects, KColors, KSent;
        public int KHw = 1;
        public bool WpOn;
        public BarMode KBar = BarMode.Color;
        public int KBarColor = 6;
        public Dictionary<string, int> WpColors = new Dictionary<string, int>();
        public bool KMulti;

        public Dictionary<string, int> RgbColor = new Dictionary<string, int>();
        public HashSet<string> RgbOff = new HashSet<string>();
        public Dictionary<string, string> RgbNames = new Dictionary<string, string>();
        public Dictionary<string, int> RgbSizes = new Dictionary<string, int>();

        static readonly string[] LocalFields = { "owncolor", "owneffect", "color", "fx", "speed", "on", "bright" };

        static string Dir(string app)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), app);
        }

        static string FilePath
        {
            get { return Path.Combine(Dir("Frostfire"), "settings.ini"); }
        }

        static int Hex(string v, int fallback)
        {
            int n;
            return int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n) ? n & 0xFFFFFF : fallback;
        }

        static int Int(string v, int fallback, int lo, int hi)
        {
            int n;
            return int.TryParse(v, out n) ? Math.Max(lo, Math.Min(hi, n)) : fallback;
        }

        static T Pick<T>(string v, T fallback) where T : struct
        {
            T e;
            return Enum.TryParse(v, out e) ? e : fallback;
        }

        public Local Of(string dev)
        {
            switch (dev)
            {
                case "h": return H;
                case "m": return M;
                case "k": return K;
                default: return Pc;
            }
        }

        public static Prefs Load()
        {
            var p = new Prefs();
            bool matched = false;
            string path = FilePath;
            if (!File.Exists(path)) return p;

            foreach (var line in File.ReadAllLines(path))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                int dot = key.IndexOf('.');
                string group = dot > 0 ? key.Substring(0, dot) : "";
                string field = dot > 0 ? key.Substring(dot + 1) : key;

                bool local = group == "h" || group == "m" || group == "k" || group == "pc";
                if (local && Array.IndexOf(LocalFields, field) >= 0)
                {
                    var l = p.Of(group);
                    switch (field)
                    {
                        case "owncolor": l.OwnColor = val == "1"; break;
                        case "owneffect": l.OwnEffect = val == "1"; break;
                        case "color": l.Color = Hex(val, l.Color); break;
                        case "fx": l.Fx = Pick(val, l.Fx); break;
                        case "speed": l.Speed = Int(val, l.Speed, 1, 10); break;
                        case "on": l.On = val != "0"; break;
                        case "bright": l.Bright = Int(val, l.Bright, 0, 100); break;
                    }
                    continue;
                }

                switch (key)
                {
                    case "g.on": p.GOn = val != "0"; break;
                    case "g.fx": p.GFx = Pick(val, p.GFx); break;
                    case "g.color": p.GColor = Hex(val, p.GColor); break;
                    case "g.bright": p.GBright = Int(val, p.GBright, 0, 100); break;
                    case "g.speed": p.GSpeed = Int(val, p.GSpeed, 1, 10); break;
                    case "cooling": p.Fan = Pick(val, p.Fan); break;
                    case "flateq": p.FlatEq = val == "1"; break;
                    case "k.effects": p.KEffects = val; break;
                    case "k.colors": p.KColors = val; break;
                    case "k.sent": p.KSent = val; break;
                    case "k.hw": p.KHw = Int(val, 1, 0, 21); break;
                    case "k.multi": p.KMulti = val == "1"; break;
                    case "wp.on": p.WpOn = val == "1"; break;
                    case "k.bar":
                        matched = val == "Match";
                        p.KBar = Pick(val, p.KBar);
                        break;
                    case "k.barcolor": p.KBarColor = Int(val, 6, 0, 6); break;
                    default:
                        if (key.StartsWith("rgb.color.")) p.RgbColor[key.Substring(10)] = Hex(val, p.GColor);
                        else if (key.StartsWith("rgb.off.") && val == "1") p.RgbOff.Add(key.Substring(8));
                        else if (key.StartsWith("rgb.name.") && val.Length > 0) p.RgbNames[key.Substring(9)] = val;
                        else if (key.StartsWith("rgb.size.")) p.RgbSizes[key.Substring(9)] = Int(val, 0, 0, 500);
                        else if (key.StartsWith("wp.color.")) p.WpColors[key.Substring(9)] = Hex(val, 0xFFFFFF);
                        break;
                }
            }
            if (p.GFx > Effect.Rainbow) p.GFx = Effect.Static;
            if (matched) p.KBarColor = F99.Nearest(p.ColorOf(p.K));
            return p;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var lines = new List<string>
            {
                "g.on=" + (GOn ? "1" : "0"),
                "g.fx=" + GFx,
                "g.color=" + GColor.ToString("X6"),
                "g.bright=" + GBright,
                "g.speed=" + GSpeed,
                "cooling=" + Fan,
                "flateq=" + (FlatEq ? "1" : "0"),
            };
            foreach (var dev in new[] { "h", "m", "k", "pc" })
            {
                var l = Of(dev);
                lines.Add(dev + ".owncolor=" + (l.OwnColor ? "1" : "0"));
                lines.Add(dev + ".owneffect=" + (l.OwnEffect ? "1" : "0"));
                lines.Add(dev + ".color=" + l.Color.ToString("X6"));
                lines.Add(dev + ".fx=" + l.Fx);
                lines.Add(dev + ".speed=" + l.Speed);
                lines.Add(dev + ".on=" + (l.On ? "1" : "0"));
                lines.Add(dev + ".bright=" + l.Bright);
            }
            KEffects = F99.Effects;
            KColors = F99.Colors;
            lines.Add("k.effects=" + KEffects);
            lines.Add("k.colors=" + KColors);
            if (KSent != null) lines.Add("k.sent=" + KSent);
            lines.Add("k.hw=" + KHw);
            lines.Add("k.multi=" + (KMulti ? "1" : "0"));
            lines.Add("wp.on=" + (WpOn ? "1" : "0"));
            lines.Add("k.bar=" + KBar);
            lines.Add("k.barcolor=" + KBarColor);
            foreach (var kv in WpColors) lines.Add("wp.color." + kv.Key + "=" + kv.Value.ToString("X6"));
            foreach (var kv in RgbColor) lines.Add("rgb.color." + kv.Key + "=" + kv.Value.ToString("X6"));
            foreach (var k in RgbOff) lines.Add("rgb.off." + k + "=1");
            foreach (var kv in RgbNames) lines.Add("rgb.name." + kv.Key + "=" + kv.Value);
            foreach (var kv in RgbSizes) lines.Add("rgb.size." + kv.Key + "=" + kv.Value);
            File.WriteAllLines(FilePath, lines);
        }

        public int ColorOf(Local l)
        {
            return l.OwnColor ? l.Color : GColor;
        }

        public Effect FxOf(Local l)
        {
            return l.OwnEffect ? l.Fx : GFx;
        }

        public double BrightOf(Local l)
        {
            return GOn && l.On ? GBright * l.Bright / 10000.0 : 0;
        }

        public int SpeedOf(Local l)
        {
            return l.OwnEffect ? l.Speed : GSpeed;
        }
    }
}
