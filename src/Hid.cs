using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Frostfire
{
    static class Hid
    {
        [StructLayout(LayoutKind.Sequential)]
        struct IfData
        {
            public int Size;
            public Guid Cls;
            public int Flags;
            public IntPtr Res;
        }

        [DllImport("hid.dll")]
        static extern void HidD_GetHidGuid(out Guid g);

        [DllImport("hid.dll")]
        public static extern bool HidD_GetInputReport(SafeFileHandle h, byte[] buf, int len);

        [DllImport("hid.dll")]
        public static extern bool HidD_SetFeature(SafeFileHandle h, byte[] buf, int len);

        [DllImport("hid.dll")]
        public static extern bool HidD_GetFeature(SafeFileHandle h, byte[] buf, int len);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr parent, int flags);

        [DllImport("setupapi.dll")]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, int idx, ref IfData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfData data, IntPtr detail, int size, out int req, IntPtr info);

        [DllImport("setupapi.dll")]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, out int written, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, out int read, IntPtr overlapped);

        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr data);

        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr data);

        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr data, ushort[] caps);

        public static int InputLength(SafeFileHandle h)
        {
            IntPtr pp;
            if (!HidD_GetPreparsedData(h, out pp)) return 0;
            var caps = new ushort[32];
            HidP_GetCaps(pp, caps);
            HidD_FreePreparsedData(pp);
            return caps[2];
        }

        public static string Find(string tag)
        {
            Guid g;
            HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return null;
            try
            {
                var d = new IfData();
                d.Size = Marshal.SizeOf(d);
                for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d); i++)
                {
                    int req;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        string p = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                        if (p.ToLowerInvariant().Contains(tag)) return p;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return null;
        }

        public static SafeFileHandle Open(string tag)
        {
            string path = Find(tag);
            if (path == null) return null;
            var h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid)
            {
                h.Dispose();
                return null;
            }
            return h;
        }
    }
}
