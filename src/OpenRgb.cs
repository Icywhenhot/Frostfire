using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace Frostfire
{
    class RgbZone
    {
        public string Name;
        public int Type;
        public int Leds;
        public int Min;
        public int Max;
    }

    class RgbDevice
    {
        public int Index;
        public int Type;
        public string Name;
        public string Vendor;
        public string Location;
        public List<string> Modes = new List<string>();
        public List<RgbZone> Zones = new List<RgbZone>();
        public int Leds;

        public bool Resizable(int zone)
        {
            var z = Zones[zone];
            return z.Min != z.Max;
        }
    }

    class OpenRgb : IDisposable
    {
        const int Proto = 3;
        const uint CountReq = 0;
        const uint DataReq = 1;
        const uint VersionReq = 40;
        const uint ClientName = 50;
        const uint ResizeZone = 1000;
        const uint UpdateLeds = 1050;
        const uint UpdateZone = 1051;
        const uint CustomMode = 1100;

        TcpClient tcp;
        NetworkStream net;
        int proto = Proto;

        public static OpenRgb Connect(string host, int port)
        {
            var c = new OpenRgb();
            c.tcp = new TcpClient();
            var ar = c.tcp.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(1500) || !c.tcp.Connected)
            {
                c.tcp.Close();
                return null;
            }
            c.tcp.EndConnect(ar);
            c.tcp.NoDelay = true;
            c.net = c.tcp.GetStream();
            c.net.ReadTimeout = 5000;

            c.Send(0, VersionReq, BitConverter.GetBytes((uint)Proto));
            var v = c.Expect(VersionReq);
            c.proto = Math.Min(Proto, (int)BitConverter.ToUInt32(v, 0));
            c.Send(0, ClientName, Encoding.ASCII.GetBytes("Frostfire\0"));
            return c;
        }

        void Send(uint dev, uint id, byte[] body)
        {
            body = body ?? new byte[0];
            var buf = new byte[16 + body.Length];
            buf[0] = (byte)'O'; buf[1] = (byte)'R'; buf[2] = (byte)'G'; buf[3] = (byte)'B';
            BitConverter.GetBytes(dev).CopyTo(buf, 4);
            BitConverter.GetBytes(id).CopyTo(buf, 8);
            BitConverter.GetBytes((uint)body.Length).CopyTo(buf, 12);
            body.CopyTo(buf, 16);
            net.Write(buf, 0, buf.Length);
        }

        byte[] ReadExact(int n)
        {
            var buf = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = net.Read(buf, got, n - got);
                if (r <= 0) throw new IOException("openrgb closed the connection");
                got += r;
            }
            return buf;
        }

        byte[] Expect(uint id)
        {
            while (true)
            {
                var head = ReadExact(16);
                if (head[0] != 'O' || head[1] != 'R' || head[2] != 'G' || head[3] != 'B') throw new IOException("bad packet from openrgb");
                uint pid = BitConverter.ToUInt32(head, 8);
                int size = (int)BitConverter.ToUInt32(head, 12);
                var body = ReadExact(size);
                if (pid == id) return body;
            }
        }

        public int Count()
        {
            Send(0, CountReq, null);
            return (int)BitConverter.ToUInt32(Expect(CountReq), 0);
        }

        public List<RgbDevice> Devices()
        {
            var list = new List<RgbDevice>();
            int n = Count();
            for (int i = 0; i < n; i++)
            {
                Send((uint)i, DataReq, BitConverter.GetBytes((uint)proto));
                var d = Parse(Expect(DataReq));
                d.Index = i;
                list.Add(d);
            }
            return list;
        }

        RgbDevice Parse(byte[] raw)
        {
            var r = new BinaryReader(new MemoryStream(raw));
            var d = new RgbDevice();
            r.ReadUInt32();
            d.Type = r.ReadInt32();
            d.Name = Str(r);
            if (proto >= 1) d.Vendor = Str(r);
            Str(r);
            Str(r);
            Str(r);
            d.Location = Str(r);

            int modes = r.ReadUInt16();
            r.ReadInt32();
            for (int m = 0; m < modes; m++)
            {
                d.Modes.Add(Str(r));
                r.ReadInt32();
                r.ReadUInt32();
                r.ReadUInt32();
                r.ReadUInt32();
                if (proto >= 3) { r.ReadUInt32(); r.ReadUInt32(); }
                r.ReadUInt32();
                r.ReadUInt32();
                r.ReadUInt32();
                if (proto >= 3) r.ReadUInt32();
                r.ReadUInt32();
                r.ReadUInt32();
                int cols = r.ReadUInt16();
                r.ReadBytes(cols * 4);
            }

            int zones = r.ReadUInt16();
            for (int z = 0; z < zones; z++)
            {
                var zone = new RgbZone();
                zone.Name = Str(r);
                zone.Type = r.ReadInt32();
                zone.Min = (int)r.ReadUInt32();
                zone.Max = (int)r.ReadUInt32();
                zone.Leds = (int)r.ReadUInt32();
                int matrix = r.ReadUInt16();
                if (matrix > 0) r.ReadBytes(matrix);
                d.Zones.Add(zone);
            }

            d.Leds = r.ReadUInt16();
            return d;
        }

        static string Str(BinaryReader r)
        {
            int len = r.ReadUInt16();
            var bytes = r.ReadBytes(len);
            int end = Array.IndexOf(bytes, (byte)0);
            return Encoding.UTF8.GetString(bytes, 0, end < 0 ? bytes.Length : end);
        }

        public void Direct(int dev)
        {
            Send((uint)dev, CustomMode, null);
        }

        public void Resize(int dev, int zone, int leds)
        {
            var body = new byte[8];
            BitConverter.GetBytes(zone).CopyTo(body, 0);
            BitConverter.GetBytes(leds).CopyTo(body, 4);
            Send((uint)dev, ResizeZone, body);
        }

        static void PutColors(byte[] body, int at, IList<int> colors)
        {
            BitConverter.GetBytes((ushort)colors.Count).CopyTo(body, at);
            at += 2;
            foreach (var c in colors)
            {
                body[at++] = (byte)(c >> 16);
                body[at++] = (byte)(c >> 8);
                body[at++] = (byte)c;
                body[at++] = 0;
            }
        }

        public void SetLeds(int dev, IList<int> colors)
        {
            var body = new byte[4 + 2 + colors.Count * 4];
            BitConverter.GetBytes((uint)body.Length).CopyTo(body, 0);
            PutColors(body, 4, colors);
            Send((uint)dev, UpdateLeds, body);
        }

        public void SetZone(int dev, int zone, IList<int> colors)
        {
            var body = new byte[4 + 4 + 2 + colors.Count * 4];
            BitConverter.GetBytes((uint)body.Length).CopyTo(body, 0);
            BitConverter.GetBytes((uint)zone).CopyTo(body, 4);
            PutColors(body, 8, colors);
            Send((uint)dev, UpdateZone, body);
        }

        public void Fill(RgbDevice d, int rgb)
        {
            var cols = new int[d.Leds];
            for (int i = 0; i < cols.Length; i++) cols[i] = rgb;
            SetLeds(d.Index, cols);
        }

        public void Dispose()
        {
            if (tcp != null) tcp.Close();
        }
    }
}
