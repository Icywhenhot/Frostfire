using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Frostfire
{
    class Backdrop
    {
        public string Id;
        public string Title;
        public string Image;
    }

    static class Wallpaper
    {
        static string engineDir;
        static DateTime stamp;
        static Backdrop last;

        static readonly Regex Selected = new Regex("\"selectedwallpapers\"\\s*:\\s*\\{\\s*\"[^\"]+\"\\s*:\\s*\\{\\s*\"file\"\\s*:\\s*\"([^\"]+)\"");
        static readonly Regex TitleRx = new Regex("\"title\"\\s*:\\s*\"([^\"]*)\"");
        static readonly Regex PreviewRx = new Regex("\"preview\"\\s*:\\s*\"([^\"]*)\"");

        public static Backdrop Current()
        {
            var we = FromEngine();
            return we ?? FromWindows();
        }

        static Backdrop FromEngine()
        {
            if (engineDir == null)
            {
                foreach (var name in new[] { "wallpaper64", "wallpaper32" })
                    foreach (var p in Process.GetProcessesByName(name))
                    {
                        try { engineDir = Path.GetDirectoryName(p.MainModule.FileName); }
                        catch (System.ComponentModel.Win32Exception) { }
                        if (engineDir != null) break;
                    }
                if (engineDir == null) return null;
            }
            if (Process.GetProcessesByName("wallpaper64").Length + Process.GetProcessesByName("wallpaper32").Length == 0) return null;

            string cfg = Path.Combine(engineDir, "config.json");
            if (!File.Exists(cfg)) return null;
            var when = File.GetLastWriteTimeUtc(cfg);
            if (last != null && when == stamp && last.Id.StartsWith("we:")) return last;

            string text;
            using (var fs = new FileStream(cfg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs))
                text = sr.ReadToEnd();
            var m = Selected.Match(text);
            if (!m.Success) return null;

            string file = m.Groups[1].Value.Replace('/', '\\');
            string folder = Directory.Exists(file) ? file : Path.GetDirectoryName(file);
            var b = new Backdrop { Id = "we:" + file.ToLowerInvariant(), Title = Path.GetFileName(folder), Image = file };
            string project = Path.Combine(folder, "project.json");
            if (File.Exists(project))
            {
                string pj = File.ReadAllText(project);
                var t = TitleRx.Match(pj);
                if (t.Success && t.Groups[1].Value.Length > 0) b.Title = Regex.Unescape(t.Groups[1].Value);
                var pv = PreviewRx.Match(pj);
                if (pv.Success && File.Exists(Path.Combine(folder, pv.Groups[1].Value))) b.Image = Path.Combine(folder, pv.Groups[1].Value);
            }
            stamp = when;
            last = b;
            return b;
        }

        static Backdrop FromWindows()
        {
            string path = null;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                if (k != null) path = k.GetValue("WallPaper") as string;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            if (!File.Exists(path)) return null;
            return new Backdrop
            {
                Id = "win:" + path.ToLowerInvariant() + "|" + File.GetLastWriteTimeUtc(path).Ticks,
                Title = Path.GetFileNameWithoutExtension(path),
                Image = path,
            };
        }

        public static int Pick(string image)
        {
            var weight = new double[36];
            var hx = new double[36];
            var hy = new double[36];
            var sat = new double[36];
            long pixels = 0;

            Image loaded;
            try
            {
                loaded = Image.FromFile(image);
            }
            catch (OutOfMemoryException)
            {
                return -1;
            }
            catch (IOException)
            {
                return -1;
            }
            using (var img = loaded)
            {
                int frames = 1;
                var dim = new FrameDimension(img.FrameDimensionsList[0]);
                try { frames = img.GetFrameCount(dim); }
                catch (ExternalException) { }
                int take = Math.Min(frames, 8);
                for (int f = 0; f < take; f++)
                {
                    if (frames > 1) img.SelectActiveFrame(dim, f * frames / take);
                    pixels += Sample(img, weight, hx, hy, sat);
                }
            }
            if (pixels == 0) return 0xFFFFFF;

            int best = 0;
            double top = -1;
            for (int i = 0; i < 36; i++)
            {
                double s = weight[i] + 0.5 * (weight[(i + 35) % 36] + weight[(i + 1) % 36]);
                if (s > top) { top = s; best = i; }
            }
            if (top / pixels < 0.004) return 0xFFFFFF;

            double x = 0, y = 0, w = 0, sw = 0;
            for (int d = -1; d <= 1; d++)
            {
                int i = (best + d + 36) % 36;
                x += hx[i];
                y += hy[i];
                w += weight[i];
                sw += sat[i];
            }
            double hue = Math.Atan2(y, x) / (2 * Math.PI);
            double s2 = Math.Max(0.85, Math.Min(1.0, sw / Math.Max(w, 1e-9) * 1.4));
            return Hsv(hue, s2, 1.0);
        }

        static long Sample(Image img, double[] weight, double[] hx, double[] hy, double[] sat)
        {
            int w = 96;
            int h = Math.Max(1, img.Height * w / Math.Max(1, img.Width));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(img, 0, 0, w, h);
                }
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var buf = new byte[data.Stride * h];
                Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                bmp.UnlockBits(data);

                for (int row = 0; row < h; row++)
                    for (int col = 0; col < w; col++)
                    {
                        int at = row * data.Stride + col * 4;
                        int b = buf[at], gg = buf[at + 1], r = buf[at + 2];
                        int max = Math.Max(r, Math.Max(gg, b)), min = Math.Min(r, Math.Min(gg, b));
                        double v = max / 255.0;
                        if (v < 0.1 || max == min) continue;
                        double s = (max - min) / (double)max;
                        double hue;
                        if (max == r) hue = (gg - b) / (double)(max - min);
                        else if (max == gg) hue = 2 + (b - r) / (double)(max - min);
                        else hue = 4 + (r - gg) / (double)(max - min);
                        hue = ((hue / 6) % 1 + 1) % 1;
                        double wt = s * s * v;
                        int bin = (int)(hue * 36) % 36;
                        weight[bin] += wt;
                        hx[bin] += Math.Cos(hue * 2 * Math.PI) * wt;
                        hy[bin] += Math.Sin(hue * 2 * Math.PI) * wt;
                        sat[bin] += s * wt;
                    }
                return (long)w * h;
            }
        }

        static int Hsv(double h, double s, double v)
        {
            h = (h % 1 + 1) % 1 * 6;
            int i = (int)h;
            double f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            double r, g, b;
            switch (i)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            return ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | (int)(b * 255);
        }
    }
}
