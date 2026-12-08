using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;

namespace Frostfire
{

    static class Glow
    {
        public static readonly Stopwatch Clock = Stopwatch.StartNew();

        public static double Breath(double ms, double speed)
        {
            return 0.12 + 0.88 * (0.5 - 0.5 * Math.Cos(ms / (7000 / speed) * Math.PI * 2));
        }

        public static int Mix(int a, int b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            int r = (int)(((a >> 16) & 255) + (((b >> 16) & 255) - ((a >> 16) & 255)) * t);
            int g = (int)(((a >> 8) & 255) + (((b >> 8) & 255) - ((a >> 8) & 255)) * t);
            int bl = (int)((a & 255) + ((b & 255) - (a & 255)) * t);
            return (r << 16) | (g << 8) | bl;
        }

        public static int Scale(int c, double k)
        {
            return Mix(0, c, k);
        }

        static readonly byte[] linear = BuildLinear();

        static byte[] BuildLinear()
        {
            var t = new byte[256];
            for (int i = 0; i < 256; i++)
            {
                double v = i / 255.0;
                v = v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                t[i] = (byte)Math.Round(v * 255);
            }
            return t;
        }

        public static int Led(int c)
        {
            return (linear[(c >> 16) & 255] << 16) | (linear[(c >> 8) & 255] << 8) | linear[c & 255];
        }

        public static int Hue(double h)
        {
            h = (h % 1 + 1) % 1 * 6;
            int i = (int)h;
            double f = h - i;
            int up = (int)(255 * f), down = (int)(255 * (1 - f));
            switch (i)
            {
                case 0: return (255 << 16) | (up << 8);
                case 1: return (down << 16) | (255 << 8);
                case 2: return (255 << 8) | up;
                case 3: return (down << 8) | 255;
                case 4: return (up << 16) | 255;
                default: return (255 << 16) | down;
            }
        }

        public static int At(LedMode mode, IList<int> colors, int interval, double ms)
        {
            int n = colors.Count;
            if (mode == LedMode.Static || mode == LedMode.Audio || n == 1) return colors[0];

            double span = Math.Max(50, interval);
            double step = ms / span;
            int idx = (int)step;
            double frac = step - idx;
            if (mode == LedMode.Cycle) return Mix(colors[idx % n], colors[(idx + 1) % n], frac);

            int period = Math.Max(1, (n - 1) * 2);
            int a = idx % period, b = (idx + 1) % period;
            int ia = a < n ? a : period - a;
            int ib = b < n ? b : period - b;
            return Mix(colors[ia], colors[ib], frac);
        }
    }

    class RgbTarget
    {
        public string Key;
        public string Name;
        public int Dev;
        public int Zone;
        public int Leds;
        public int Offset;
        public bool Sizable;
        public int[] Sent;
    }

    class Lights
    {
        public const int Port = 6742;

        OpenRgb rgb;
        long lastPush;
        bool launched;
        int known;

        public List<RgbTarget> Targets = new List<RgbTarget>();
        public string Status = "";

        public bool Connected
        {
            get { return rgb != null; }
        }

        public static string Engine
        {
            get
            {
                string bin = Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath);
                const string rel = @"engine\OpenRGB\OpenRGB Windows 64-bit\OpenRGB.exe";
                string installed = Path.Combine(bin, rel);
                return File.Exists(installed) ? installed : Path.GetFullPath(Path.Combine(Path.Combine(bin, ".."), rel));
            }
        }

        public bool Launch()
        {
            launched = true;
            if (!File.Exists(Engine))
            {
                Status = "OpenRGB isn't in the engine folder.";
                return false;
            }
            if (RunTask())
            {
                Status = "Starting OpenRGB...";
                return true;
            }
            try
            {
                var psi = new ProcessStartInfo(Engine, "--server --startminimized")
                {
                    WorkingDirectory = Path.GetDirectoryName(Engine),
                    UseShellExecute = true,
                    Verb = "runas",
                };
                Process.Start(psi);
                Status = "Starting OpenRGB...";
                return true;
            }
            catch (Win32Exception)
            {
                Status = "OpenRGB needs admin permission to reach your RAM. Start it to control your PC lights.";
                return false;
            }
        }

        static bool RunTask()
        {
            var psi = new ProcessStartInfo("schtasks.exe", "/run /tn \"Frostfire OpenRGB\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit(5000);
                return p.HasExited && p.ExitCode == 0;
            }
        }

        public bool Connect(Prefs prefs)
        {
            Drop();
            try
            {
                rgb = OpenRgb.Connect("127.0.0.1", Port);
                if (rgb == null)
                {
                    if (!launched && Process.GetProcessesByName("OpenRGB").Length == 0) Launch();
                    else if (Status == "") Status = "Waiting for OpenRGB...";
                    return false;
                }
                var devs = rgb.Devices();
                if (devs.Count == 0)
                {
                    Drop();
                    Status = "Waiting for OpenRGB to find your lights...";
                    return false;
                }
                bool resized = false;
                foreach (var d in devs)
                    for (int z = 0; z < d.Zones.Count; z++)
                    {
                        int want;
                        string zkey = d.Name + "|" + d.Location + "|" + d.Zones[z].Name;
                        if (!d.Resizable(z) || !prefs.RgbSizes.TryGetValue(zkey, out want) || want == d.Zones[z].Leds) continue;
                        rgb.Resize(d.Index, z, want);
                        resized = true;
                    }
                if (resized) devs = rgb.Devices();
                known = devs.Count;
                Build(prefs, devs);
                foreach (var t in Targets) t.Sent = null;
                var direct = new HashSet<int>();
                foreach (var t in Targets)
                    if (direct.Add(t.Dev)) rgb.Direct(t.Dev);
                Status = Targets.Count == 0 ? "OpenRGB is running but found no lights." : "";
                return true;
            }
            catch (IOException)
            {
                Drop();
            }
            catch (SocketException)
            {
                Drop();
            }
            return false;
        }

        public bool Stale()
        {
            if (rgb == null) return false;
            try
            {
                return rgb.Count() != known;
            }
            catch (IOException)
            {
                Drop();
                return true;
            }
        }

        public void Drop()
        {
            if (rgb != null) rgb.Dispose();
            rgb = null;
        }

        void Build(Prefs prefs, List<RgbDevice> devs)
        {
            Targets.Clear();
            int ram = 0, offset = 0;
            foreach (var d in devs)
            {
                for (int z = 0; z < d.Zones.Count; z++)
                {
                    var zone = d.Zones[z];
                    if (zone.Leds <= 0 && !d.Resizable(z)) continue;
                    string key = d.Name + "|" + d.Location + "|" + zone.Name;
                    string name;
                    if (d.Type == 1) name = "RAM " + (++ram);
                    else if (zone.Name == "Aura Mainboard") name = "Motherboard";
                    else if (zone.Name.StartsWith("Addressable RGB Header")) name = "RGB header " + zone.Name.Substring(zone.Name.Length - 1);
                    else name = zone.Name == d.Name ? d.Name : d.Name + " " + zone.Name;
                    string custom;
                    if (prefs.RgbNames.TryGetValue(key, out custom)) name = custom;
                    Targets.Add(new RgbTarget { Key = key, Name = name, Dev = d.Index, Zone = z, Leds = zone.Leds, Offset = offset, Sizable = d.Resizable(z) });
                    offset += zone.Leds;
                }
            }
        }

        public void Frame(Prefs prefs, HeadsetLook look)
        {
            if (rgb == null) return;
            double ms = Glow.Clock.Elapsed.TotalMilliseconds;
            bool keepalive = ms - lastPush > 4000;
            int total = 0;
            foreach (var t in Targets) total += t.Leds;
            var mode = prefs.FxOf(prefs.Pc);
            double bright = mode == Effect.Headset ? (prefs.BrightOf(prefs.Pc) > 0 ? 1 : 0) : prefs.BrightOf(prefs.Pc);
            double speed = prefs.SpeedOf(prefs.Pc);

            try
            {
                foreach (var t in Targets)
                {
                    if (t.Leds == 0) continue;
                    var cols = new int[t.Leds];
                    bool on = bright > 0 && mode != Effect.Off && !prefs.RgbOff.Contains(t.Key);
                    int own;
                    if (!prefs.Pc.OwnColor) own = prefs.GColor;
                    else if (!prefs.RgbColor.TryGetValue(t.Key, out own)) own = prefs.Pc.Color;
                    for (int i = 0; i < cols.Length; i++)
                    {
                        int c;
                        switch (mode)
                        {
                            case Effect.Breathing:
                                c = Glow.Scale(own, Glow.Breath(ms, speed));
                                break;
                            case Effect.Rainbow:
                                c = Glow.Hue(ms / (24000 / speed) + (t.Offset + i) / (double)Math.Max(1, total));
                                break;
                            case Effect.Headset:
                                c = look.Lit ? Glow.At(look.Mode, look.Colors, look.Interval, ms) : 0;
                                break;
                            default:
                                c = own;
                                break;
                        }
                        cols[i] = on ? Glow.Led(Glow.Scale(c, bright)) : 0;
                    }
                    if (!keepalive && t.Sent != null && Same(t.Sent, cols)) continue;
                    rgb.SetZone(t.Dev, t.Zone, cols);
                    t.Sent = cols;
                }
                if (keepalive) lastPush = (long)ms;
            }
            catch (IOException)
            {
                Drop();
                Status = "Lost the connection to OpenRGB. Reconnecting...";
            }
        }

        static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
