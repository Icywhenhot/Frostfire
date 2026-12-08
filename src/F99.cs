using System;
using System.Collections.Concurrent;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Frostfire
{
    class KbFx
    {
        public int Id;
        public string Name;
        public bool Speed, Tinted;

        public KbFx(int id, string name, bool speed, bool tinted)
        {
            Id = id;
            Name = name;
            Speed = speed;
            Tinted = tinted;
        }

        public static readonly KbFx[] All =
        {
            new KbFx(1, "Static", false, true),
            new KbFx(2, "Breathing", true, true),
            new KbFx(13, "Sine wave", true, true),
            new KbFx(10, "Retro snake", true, true),
            new KbFx(4, "Flash away", true, true),
            new KbFx(5, "Raindrops", true, true),
            new KbFx(8, "Stars", true, true),
            new KbFx(12, "Reaction", true, true),
            new KbFx(7, "Ripples", true, true),
            new KbFx(0, "Off", false, false),
            new KbFx(3, "Rainbow", true, false),
            new KbFx(11, "Neon stream", true, false),
            new KbFx(16, "Waterfall", true, false),
            new KbFx(15, "Windmill", true, false),
            new KbFx(17, "Blossoming", true, false),
        };

        public const int ColorGroup = 10;

        public static KbFx Find(int id)
        {
            foreach (var fx in All)
                if (fx.Id == id) return fx;
            return All[0];
        }
    }

    static class F99
    {
        const string Tag = "vid_3554&pid_fa09&mi_01&col01";
        const string BaseEffects = "000303010000040407000D200100010000000100020100FF0A00000003060100000000000000000000000000000000000000000000000000FFFF04400210044704470447044704470447044704470440044704400447044704470437043704370437074707470744074407440744074407440744040404040404040404045AA5";
        const string BaseColors = "0000000000000000000000000000000000000000000000FF00FF000000FFFFFF00FF00FF00FFFFFFFFFF00FF0000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFFFF0000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFFFF000000FF000000FFFFFF00FF00FF00FFFFFFFFFF00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000005AA500000000";

        static readonly object gate = new object();
        static byte[] effects = Unhex(BaseEffects);
        static byte[] colors = Unhex(BaseColors);

        public static bool Present
        {
            get { return Hid.Find(Tag) != null; }
        }

        static byte[] Unhex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }

        public static void Load(string fx, string cols)
        {
            if (fx != null && fx.Length == BaseEffects.Length) effects = Unhex(fx);
            if (cols != null && cols.Length == BaseColors.Length) colors = Unhex(cols);
        }

        public static string Effects
        {
            get { return BitConverter.ToString(effects).Replace("-", ""); }
        }

        public static string Colors
        {
            get { return BitConverter.ToString(colors).Replace("-", ""); }
        }

        static byte[] Packet(byte cmd, byte total, byte idx, byte[] src, int at, int len)
        {
            var buf = new byte[20];
            buf[0] = 0x13;
            buf[1] = cmd;
            buf[2] = total;
            buf[3] = idx;
            buf[4] = (byte)len;
            if (src != null) Array.Copy(src, at, buf, 5, len);
            int sum = 0;
            for (int i = 0; i < 19; i++) sum += buf[i];
            buf[19] = (byte)sum;
            return buf;
        }

        static readonly BlockingCollection<byte[]> inbox = new BlockingCollection<byte[]>();
        static volatile bool collecting, listening;
        static byte[] effectsSent, colorsSent;

        public static bool Asleep { get; private set; }

        public static void Listen(Action<int> battery)
        {
            while (true)
            {
                using (var h = Hid.Open(Tag))
                {
                    if (h != null)
                    {
                        listening = true;
                        var buf = new byte[20];
                        int n;
                        while (Hid.ReadFile(h, buf, 20, out n, IntPtr.Zero))
                        {
                            if (n < 20 || buf[0] != 0x13) continue;
                            if (buf[1] == 0x0A && buf[5] == 0x05 && buf[6] > 0 && buf[6] <= 100) battery(buf[6]);
                            if (collecting) inbox.Add((byte[])buf.Clone());
                        }
                        listening = false;
                    }
                }
                Thread.Sleep(3000);
            }
        }

        static void Drain()
        {
            byte[] junk;
            while (inbox.TryTake(out junk)) { }
        }

        static byte[] Await(Func<byte[], bool> match, int ms)
        {
            var until = DateTime.UtcNow.AddMilliseconds(ms);
            while (true)
            {
                int left = (int)(until - DateTime.UtcNow).TotalMilliseconds;
                byte[] r;
                if (left <= 0 || !inbox.TryTake(out r, left)) return null;
                if (match(r)) return r;
            }
        }

        static bool Same(byte[] a, byte[] b)
        {
            for (int i = 0; i < 20; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        static bool Write(SafeFileHandle h, byte[] pkt)
        {
            for (int tries = 0; tries < 3; tries++)
            {
                int n;
                if (!Hid.WriteFile(h, pkt, 20, out n, IntPtr.Zero)) return false;
                var echo = Await(r => r[1] == pkt[1] && r[3] == pkt[3], 250);
                if (echo != null && Same(echo, pkt)) return true;
            }
            return false;
        }

        static byte[] ReadBlock(SafeFileHandle h, byte cmd, int size)
        {
            Drain();
            var ask = new byte[20];
            ask[0] = 0x13;
            ask[1] = cmd;
            ask[2] = 0x01;
            ask[19] = (byte)(0x14 + cmd);
            int n;
            if (!Hid.WriteFile(h, ask, 20, out n, IntPtr.Zero)) return null;
            var block = new byte[size];
            int got = 0, chunks = -1, filled = 0;
            while (chunks < 0 || got < chunks)
            {
                var r = Await(x => x[1] == cmd, 400);
                if (r == null) return null;
                chunks = r[2];
                int at = r[3] * 14, len = Math.Min(r[4], size - at);
                if (at < size && len > 0)
                {
                    Array.Copy(r, 5, block, at, len);
                    filled = Math.Max(filled, at + len);
                }
                got++;
            }
            if (filled < size) Array.Resize(ref block, filled);
            return block;
        }

        static bool Matches(byte[] back, byte[] want)
        {
            if (back == null) return false;
            for (int i = 0; i < back.Length; i++)
                if (back[i] != want[i]) return false;
            return true;
        }

        static bool Push(SafeFileHandle h, byte cmd, byte[] src, byte[] sent, bool kick, ref bool first)
        {
            int chunks = (src.Length + 13) / 14;
            for (int i = 0; i < chunks; i++)
            {
                int at = i * 14, len = Math.Min(14, src.Length - at);
                if (sent != null && !(kick && i == 0))
                {
                    bool same = true;
                    for (int j = at; j < at + len; j++)
                        if (src[j] != sent[j]) same = false;
                    if (same) continue;
                }
                bool ok = Write(h, Packet(cmd, (byte)chunks, (byte)i, src, at, len));
                if (!ok && first) Asleep = true;
                first = false;
                if (!ok) return false;
            }
            return true;
        }

        static bool Upload()
        {
            if (!listening) return false;
            using (var h = Hid.Open(Tag))
            {
                if (h == null) return false;
                collecting = true;
                saving = true;
                Drain();
                try
                {
                    Asleep = false;
                    bool fx = effectsSent == null || !Equal(effects, effectsSent);
                    bool cols = colorsSent == null || !Equal(colors, colorsSent);
                    if (!fx && !cols) return true;
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        bool first = true;
                        byte[] fxBase = attempt == 0 ? effectsSent : null;
                        byte[] colBase = attempt == 0 ? colorsSent : null;
                        if (cols && !Push(h, 0x09, colors, colBase, false, ref first))
                        {
                            if (Asleep) return false;
                            continue;
                        }
                        if (!Push(h, 0x04, effects, fxBase, !fx, ref first))
                        {
                            if (Asleep) return false;
                            continue;
                        }
                        if (fx && !Matches(ReadBlock(h, 0x44, effects.Length), effects)) continue;
                        if (cols && colBase != null && !Matches(ReadBlock(h, 0x49, colors.Length), colors)) continue;
                        effectsSent = (byte[])effects.Clone();
                        colorsSent = (byte[])colors.Clone();
                        return true;
                    }
                    effectsSent = null;
                    colorsSent = null;
                    return false;
                }
                finally
                {
                    collecting = false;
                    saving = false;
                }
            }
        }

        static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        public static bool Refresh()
        {
            if (!listening) return false;
            lock (gate)
            {
                using (var h = Hid.Open(Tag))
                {
                    if (h == null) return false;
                    collecting = true;
                    try
                    {
                        var back = ReadBlock(h, 0x44, effects.Length);
                        if (back == null || back.Length != effects.Length || back[back.Length - 2] != 0x5A || back[back.Length - 1] != 0xA5) return false;
                        effects = back;
                        return true;
                    }
                    finally
                    {
                        collecting = false;
                    }
                }
            }
        }

        public static int Peek(int at)
        {
            return effects[at];
        }

        public static readonly int[] BarColors = { 0xFF0000, 0x00FF00, 0x0000FF, 0xFFFF00, 0xFF00FF, 0x00FFFF, 0xFFFFFF };
        public const int BarOff = 7;

        public static int Nearest(int rgb)
        {
            int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
            int max = Math.Max(r, Math.Max(g, b));
            if (max == 0) return BarOff;
            double nr = r / (double)max, ng = g / (double)max, nb = b / (double)max;
            int best = 0;
            double gap = double.MaxValue;
            for (int i = 0; i < BarColors.Length; i++)
            {
                int c = BarColors[i];
                double dr = nr - ((c >> 16) & 255) / 255.0, dg = ng - ((c >> 8) & 255) / 255.0, db = nb - (c & 255) / 255.0;
                double d = dr * dr + dg * dg + db * db;
                if (d < gap) { gap = d; best = i; }
            }
            return best;
        }

        static SafeFileHandle live;
        static volatile bool saving;

        public static bool Solid(int rgb)
        {
            if (saving) return true;
            if (live == null || live.IsInvalid)
            {
                live = Hid.Open(Tag);
                if (live == null) return false;
            }
            var buf = new byte[20];
            buf[0] = 0x13;
            buf[1] = 0x88;
            buf[2] = 0x01;
            buf[4] = 0x23;
            buf[5] = (byte)(rgb >> 16);
            buf[6] = (byte)(rgb >> 8);
            buf[7] = (byte)rgb;
            int sum = 0;
            for (int i = 0; i < 19; i++) sum += buf[i];
            buf[19] = (byte)sum;
            int n;
            if (Hid.WriteFile(live, buf, 20, out n, IntPtr.Zero)) return true;
            live.Dispose();
            live = null;
            return false;
        }

        public static void AskStatus()
        {
            using (var h = Hid.Open(Tag))
            {
                if (h == null) return;
                var buf = new byte[20];
                buf[0] = 0x13;
                buf[1] = 0x05;
                buf[2] = 0x01;
                buf[19] = 0x19;
                int n;
                Hid.WriteFile(h, buf, 20, out n, IntPtr.Zero);
            }
        }

        public static bool Apply(int k, int brightness, int speed, int rgb, bool colourful, int bar)
        {
            lock (gate)
            {
                effects[10] = (byte)k;
                effects[29] = (byte)bar;
                if (k != 0)
                {
                    effects[56 + k * 2] = (byte)Math.Max(0, Math.Min(4, brightness));
                    effects[57 + k * 2] = (byte)((Math.Max(0, Math.Min(4, speed)) << 4) | (colourful ? 7 : 0));
                    colors[21 * k] = (byte)(rgb >> 16);
                    colors[21 * k + 1] = (byte)(rgb >> 8);
                    colors[21 * k + 2] = (byte)rgb;
                }
                return Upload();
            }
        }
    }
}
