using System;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace Frostfire
{
    enum LedMode { Static = 0, Cycle = 1, Bounce = 2, Audio = 3 }

    enum Cooling { Off = 0, Low = 1, Medium = 2, High = 3 }

    static class Headset
    {
        const string Tag = "vid_03f0&pid_3241";

        public static string Find()
        {
            return Hid.Find(Tag);
        }

        static SafeFileHandle Open()
        {
            return Hid.Open(Tag);
        }

        static bool Write(SafeFileHandle h, byte[] cmd)
        {
            var buf = new byte[16];
            buf[0] = 1;
            Array.Copy(cmd, 0, buf, 1, Math.Min(cmd.Length, 15));
            int n;
            return Hid.WriteFile(h, buf, buf.Length, out n, IntPtr.Zero);
        }

        static bool Send(params byte[][] cmds)
        {
            using (var h = Open())
            {
                if (h == null) return false;
                foreach (var c in cmds)
                    if (!Write(h, c)) return false;
            }
            return true;
        }

        public static bool Lights(LedMode mode, IList<int> colors, int interval)
        {
            var cmds = new List<byte[]>();
            if (mode != LedMode.Static) cmds.Add(new byte[] { 2 });

            int count = colors.Count;
            var cfg = new byte[] { 3, (byte)mode, (byte)count, (byte)(count >> 8), 0, 0 };
            if (mode == LedMode.Cycle || mode == LedMode.Bounce)
            {
                cfg[4] = (byte)interval;
                cfg[5] = (byte)(interval >> 8);
            }
            cmds.Add(cfg);

            for (int i = 0; i < count; i += 4)
            {
                var chunk = new byte[15];
                chunk[0] = 4;
                chunk[1] = (byte)i;
                chunk[2] = (byte)(i >> 8);
                int pos = 3;
                for (int j = i; j < count && j < i + 4; j++)
                {
                    chunk[pos++] = (byte)(colors[j] >> 16);
                    chunk[pos++] = (byte)(colors[j] >> 8);
                    chunk[pos++] = (byte)colors[j];
                }
                cmds.Add(chunk);
            }

            cmds.Add(new byte[] { 1 });
            return Send(cmds.ToArray());
        }

        public static bool LightsOff()
        {
            return Send(new byte[] { 2 });
        }

        public static bool SetCooling(Cooling c)
        {
            return Send(new byte[] { 5, (byte)c });
        }

        public static bool Mic(bool led, bool beep, bool flipMute)
        {
            return Send(new byte[] { 6, (byte)(led ? 1 : 0), (byte)(beep ? 1 : 0), (byte)(flipMute ? 1 : 0) });
        }

        public static bool Eq(bool flat)
        {
            return Send(new byte[] { 8, (byte)(flat ? 1 : 0) });
        }

        public static bool Reset()
        {
            return Send(new byte[] { 7, 0xFF });
        }

        public static byte[] Query(byte what)
        {
            using (var h = Open())
            {
                if (h == null || !Write(h, new byte[] { what })) return null;
                var buf = new byte[16];
                buf[0] = 1;
                if (!Hid.HidD_GetInputReport(h, buf, buf.Length) || buf[0] != what) return null;
                return buf;
            }
        }

        public static string QueryText(byte what)
        {
            var raw = Query(what);
            if (raw == null) return null;
            int end = Array.IndexOf(raw, (byte)0, 1);
            if (end < 0) end = raw.Length;
            return System.Text.Encoding.ASCII.GetString(raw, 1, end - 1);
        }
    }
}
