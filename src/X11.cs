using System;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Frostfire
{
    enum MouseLight { Off = 0, Static = 1, Breathing = 2, Neon = 3, ColorBreathing = 4, StaticDpi = 5, BreathingDpi = 6 }

    class X11Settings
    {
        public byte[] Body = new byte[47];
        public byte[] Light = new byte[8];
        public int Polling;

        public bool AngleSnap
        {
            get { return Body[0] != 0; }
            set { Body[0] = (byte)(value ? 1 : 0); }
        }

        public bool Ripple
        {
            get { return Body[1] != 0; }
            set { Body[1] = (byte)(value ? 1 : 0); }
        }

        public int Stage
        {
            get { return Body[21]; }
            set { Body[21] = (byte)value; }
        }

        public bool HighRange(int stage)
        {
            return Body[13 + stage] != 0;
        }

        public int Dpi(int stage)
        {
            int v = Body[5 + stage];
            if (HighRange(stage)) return -1;
            for (int d = 50; d <= 10800; d += 50)
                if ((int)(d * 0.0235) == v) return d;
            return (int)Math.Round(v / 0.0235 / 50) * 50;
        }

        public void SetDpi(int stage, int dpi)
        {
            dpi = Math.Max(50, Math.Min(10800, dpi / 50 * 50));
            Body[5 + stage] = (byte)(int)(dpi * 0.0235);
            Body[13 + stage] = 0;
        }

        public MouseLight LightMode
        {
            get { return (MouseLight)(Light[0] >> 4); }
        }

        public int Brightness
        {
            get { return Light[1]; }
        }

        public int Color
        {
            get { return (Light[3] << 16) | (Light[4] << 8) | Light[5]; }
        }

        public int Debounce
        {
            get { return Light[7] * 2; }
            set { Light[7] = (byte)Math.Max(1, Math.Min(15, value / 2)); }
        }
    }

    static class X11
    {
        const string Tag = "vid_1d57&pid_fa60&mi_02&col04";
        const string Status = "vid_1d57&pid_fa60&mi_02&col03";
        static readonly object gate = new object();

        public static bool Present
        {
            get { return Hid.Find(Tag) != null; }
        }

        static byte[] Pack(byte cmd, byte len, byte[] body)
        {
            var buf = new byte[64];
            buf[0] = cmd;
            buf[1] = len;
            buf[2] = 1;
            Array.Copy(body, 0, buf, 3, body.Length);
            int sum = 0;
            foreach (var b in body) sum += b;
            buf[3 + body.Length] = (byte)(sum >> 8);
            buf[4 + body.Length] = (byte)sum;
            return buf;
        }

        static bool Send(byte[] buf)
        {
            lock (gate)
            {
                using (var h = Hid.Open(Tag))
                    return h != null && Hid.HidD_SetFeature(h, buf, 64);
            }
        }

        public static X11Settings Read()
        {
            lock (gate)
            {
                using (var h = Hid.Open(Tag))
                {
                    if (h == null) return null;
                    var req = new byte[64];
                    req[0] = 0xA0;
                    req[1] = 0x0A;
                    req[2] = 0x80;
                    req[4] = 1;
                    if (!Hid.HidD_SetFeature(h, req, 64)) return null;
                    if (!Ready(h)) return null;
                    Thread.Sleep(50);
                    var raw = new byte[128];
                    raw[0] = 0x0A;
                    if (!Hid.HidD_GetFeature(h, raw, 128) || raw[0] != 0x0A || raw[1] != 0x80) return null;
                    var s = new X11Settings();
                    s.Polling = raw[3];
                    Array.Copy(raw, 5, s.Body, 0, 47);
                    Array.Copy(raw, 55, s.Light, 0, 8);
                    return s;
                }
            }
        }

        static bool Ready(SafeFileHandle h)
        {
            Thread.Sleep(400);
            for (int i = 0; i < 8; i++)
            {
                Thread.Sleep(100);
                var st = new byte[8];
                st[0] = 0xA0;
                if (Hid.HidD_GetFeature(h, st, 8) && st[1] == 1) return true;
            }
            return false;
        }

        public static bool Save(X11Settings s)
        {
            return Send(Pack(0x04, 0x38, s.Body));
        }

        public static bool Lights(X11Settings s, MouseLight mode, int brightness, int rgb)
        {
            var body = (byte[])s.Light.Clone();
            body[0] = (byte)((int)mode << 4);
            body[1] = (byte)Math.Max(1, Math.Min(5, brightness));
            body[2] = (byte)(mode == MouseLight.Static || mode == MouseLight.StaticDpi ? 0xA5 : 0xA8);
            body[3] = (byte)(rgb >> 16);
            body[4] = (byte)(rgb >> 8);
            body[5] = (byte)rgb;
            if (!Send(Pack(0x05, 0x0F, body))) return false;
            s.Light = body;
            return true;
        }

        public static bool SaveDebounce(X11Settings s)
        {
            return Send(Pack(0x05, 0x0F, s.Light));
        }

        public static bool SetPolling(X11Settings s, int code)
        {
            var buf = new byte[64];
            buf[0] = 0x06;
            buf[1] = 0x09;
            buf[2] = 0x01;
            buf[3] = (byte)code;
            buf[4] = (byte)(0xFF - code);
            if (!Send(buf)) return false;
            s.Polling = code;
            return true;
        }

        public static int ListenBattery()
        {
            using (var h = Hid.Open(Status))
            {
                if (h == null) return -1;
                int len = Hid.InputLength(h);
                if (len < 5) return -1;
                var buf = new byte[len];
                for (int i = 0; i < 20; i++)
                {
                    int n;
                    if (!Hid.ReadFile(h, buf, len, out n, IntPtr.Zero)) return -1;
                    if (n >= 5 && buf[0] == 3 && buf[2] == 0x40) return buf[4];
                }
                return -1;
            }
        }
    }
}
