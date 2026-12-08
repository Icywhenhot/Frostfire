using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Frostfire
{
    struct FxKey
    {
        public Guid Set;
        public int Id;

        public FxKey(Guid set, int id)
        {
            Set = set;
            Id = id;
        }
    }

    static class Fx
    {
        static readonly Guid EqSet = new Guid("bd341ffb-9fd1-4ed4-8159-7999d546ea8a");
        static readonly Guid SurroundSet = new Guid("31af2432-4e37-47c5-9785-9d9529e07129");
        static readonly Guid ExtraSet = new Guid("5e96e4d9-ff2c-4d84-9bd6-fe10cf815009");

        public static readonly FxKey EqOn = new FxKey(EqSet, 0);
        public static readonly FxKey SurroundMax = new FxKey(SurroundSet, 0);
        public static readonly FxKey BrillOn = new FxKey(ExtraSet, 0);
        public static readonly FxKey BrillLvl = new FxKey(ExtraSet, 1);
        public static readonly FxKey ClarityOn = new FxKey(ExtraSet, 2);
        public static readonly FxKey ClarityLvl = new FxKey(ExtraSet, 3);
        public static readonly FxKey ClarityNoise = new FxKey(ExtraSet, 4);
        public static readonly FxKey BassOn = new FxKey(ExtraSet, 5);
        public static readonly FxKey BassLvl = new FxKey(ExtraSet, 7);
        public static readonly FxKey BassCut = new FxKey(ExtraSet, 8);
        public static readonly FxKey SmartOn = new FxKey(ExtraSet, 9);
        public static readonly FxKey SmartLvl = new FxKey(ExtraSet, 10);
        public static readonly FxKey SmartSpeech = new FxKey(ExtraSet, 11);

        public static FxKey Band(int i)
        {
            return new FxKey(EqSet, i + 1);
        }

        const string Root = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";

        [StructLayout(LayoutKind.Sequential)]
        struct PropKey
        {
            public Guid Fmt;
            public int Pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVar
        {
            [FieldOffset(0)] public ushort Vt;
            [FieldOffset(8)] public int Val;
        }

        [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            int GetMixFormat(string id, IntPtr fmt);
            int GetDeviceFormat(string id, int def, IntPtr fmt);
            int ResetDeviceFormat(string id);
            int SetDeviceFormat(string id, IntPtr a, IntPtr b);
            int GetProcessingPeriod(string id, int def, IntPtr a, IntPtr b);
            int SetProcessingPeriod(string id, IntPtr a);
            int GetShareMode(string id, IntPtr m);
            int SetShareMode(string id, IntPtr m);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PropKey key, out PropVar val);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PropKey key, ref PropVar val);
        }

        [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
        class PolicyConfigClient
        {
        }

        static string device;
        static IPolicyConfig policy;

        public static bool Ready
        {
            get { return device != null; }
        }

        public static bool Find()
        {
            device = null;
            using (var root = Registry.LocalMachine.OpenSubKey(Root))
            {
                if (root == null) return false;
                foreach (var name in root.GetSubKeyNames())
                {
                    using (var ep = root.OpenSubKey(name))
                    using (var props = root.OpenSubKey(name + @"\Properties"))
                    using (var fx = root.OpenSubKey(name + @"\FxProperties"))
                    {
                        if (ep == null || props == null || fx == null) continue;
                        object state = ep.GetValue("DeviceState");
                        if (!(state is int) || (int)state != 1) continue;
                        var desc = props.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6") as string;
                        if (desc == null || desc.IndexOf("Mindframe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (fx.GetValue("{" + EqSet + "},0") == null) continue;
                        device = "{0.0.0.00000000}." + name;
                        if (policy == null) policy = (IPolicyConfig)new PolicyConfigClient();
                        return true;
                    }
                }
            }
            return false;
        }

        public static int Get(FxKey key, int fallback)
        {
            if (device == null) return fallback;
            var k = new PropKey { Fmt = key.Set, Pid = key.Id };
            PropVar v;
            if (policy.GetPropertyValue(device, 1, ref k, out v) != 0 || v.Vt == 0) return fallback;
            return v.Val;
        }

        public static bool On(FxKey key)
        {
            return Get(key, 0) != 0;
        }

        public static bool Set(FxKey key, int val)
        {
            if (device == null) return false;
            var k = new PropKey { Fmt = key.Set, Pid = key.Id };
            var v = new PropVar { Vt = 19, Val = val };
            return policy.SetPropertyValue(device, 1, ref k, ref v) == 0;
        }

        public static bool Set(FxKey key, bool on)
        {
            return Set(key, on ? 1 : 0);
        }
    }
}
