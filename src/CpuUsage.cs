using System;
using System.Runtime.InteropServices;

namespace LiteOSD
{
    // Toplam CPU kullanimi: GetSystemTimes farklarindan yuzde hesaplar.
    // Not: kernel suresi bosta gecen (idle) zamani da icerir; toplam = kernel + user.
    internal sealed class CpuUsage
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

        private ulong prevIdle;
        private ulong prevTotal;
        private bool hasPrev;
        private float? last;

        public CpuUsage()
        {
            // Taban degeri al; ilk gercek olcum bir sonraki cagrida gelir.
            Sample();
        }

        public float? Percent
        {
            get { return last; }
        }

        public float? Sample()
        {
            FILETIME idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user))
            {
                return last;
            }

            ulong idleNow = ToU64(idle);
            ulong totalNow = ToU64(kernel) + ToU64(user);

            if (hasPrev)
            {
                ulong dIdle = idleNow - prevIdle;
                ulong dTotal = totalNow - prevTotal;
                if (dTotal > 0 && dIdle <= dTotal)
                {
                    double busy = 100.0 * (double)(dTotal - dIdle) / (double)dTotal;
                    last = (float)Math.Max(0.0, Math.Min(100.0, busy));
                }
            }

            prevIdle = idleNow;
            prevTotal = totalNow;
            hasPrev = true;
            return last;
        }

        private static ulong ToU64(FILETIME ft)
        {
            return ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;
        }
    }
}
