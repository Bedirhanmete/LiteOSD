using System;
using LibreHardwareMonitor.Hardware;

namespace LiteOSD
{
    // LibreHardwareMonitor sarmalayicisi. Yalnizca CPU ve GPU donanimi aciktir.
    // Tum okumalar try/catch icindedir; eksik sensor uygulamayi dusurmez (deger null olur).
    internal sealed class Sensors : IDisposable
    {
        private Computer computer;
        private IHardware cpu;
        private IHardware gpu;
        private bool disposed;

        public string CpuName { get; private set; }
        public string GpuName { get; private set; }
        public float? CpuTemp { get; private set; }
        public float? GpuTemp { get; private set; }
        public float? GpuLoad { get; private set; }
        public float? GpuVramMb { get; private set; }
        public string LastError { get; private set; }

        public void Open()
        {
            try
            {
                computer = new Computer();
                computer.IsCpuEnabled = true;
                computer.IsGpuEnabled = true;
                computer.Open();
                Discover();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }

        public void Update()
        {
            if (computer == null) return;

            if (cpu != null)
            {
                try
                {
                    cpu.Update();
                    CpuTemp = PickCpuTemp(cpu);
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    CpuTemp = null;
                }
            }

            if (gpu != null)
            {
                try
                {
                    gpu.Update();
                    GpuTemp = Exact(gpu, SensorType.Temperature, "GPU Core") ?? Contains(gpu, SensorType.Temperature, "GPU");
                    GpuLoad = Exact(gpu, SensorType.Load, "GPU Core");
                    GpuVramMb = Exact(gpu, SensorType.SmallData, "GPU Memory Used") ?? Exact(gpu, SensorType.Data, "GPU Memory Used");
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    GpuTemp = null;
                    GpuLoad = null;
                    GpuVramMb = null;
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                if (computer != null) computer.Close();
            }
            catch (Exception)
            {
            }
        }

        // CPU ve en iyi GPU'yu bulur. Tip adlari string olarak karsilastirilir (surume dayanikli).
        private void Discover()
        {
            int bestRank = 0;
            foreach (IHardware hw in computer.Hardware)
            {
                string t = hw.HardwareType.ToString();
                if (cpu == null && string.Equals(t, "CPU", StringComparison.OrdinalIgnoreCase))
                {
                    cpu = hw;
                }

                int rank = GpuRank(t);
                if (rank > bestRank)
                {
                    bestRank = rank;
                    gpu = hw;
                }
            }

            if (cpu != null) CpuName = cpu.Name;
            if (gpu != null) GpuName = gpu.Name;
        }

        // NVIDIA > AMD > diger (Intel entegre) GPU'lar.
        private static int GpuRank(string t)
        {
            if (t == "GpuNvidia") return 3;
            if (t == "GpuAmd") return 2;
            if (t.StartsWith("Gpu", StringComparison.Ordinal)) return 1;
            return 0;
        }

        private static float? PickCpuTemp(IHardware hw)
        {
            float? tdie = null;
            float? pkg = null;
            float? coreMax = null;
            float? any = null;

            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType != SensorType.Temperature || !s.Value.HasValue) continue;

                float v = s.Value.Value;
                string n = s.Name ?? string.Empty;

                if (tdie == null && (n.IndexOf("Tctl", StringComparison.Ordinal) >= 0 || n.IndexOf("Tdie", StringComparison.Ordinal) >= 0))
                {
                    tdie = v;
                }
                else if (pkg == null && n == "CPU Package")
                {
                    pkg = v;
                }
                else if (coreMax == null && n == "Core Max")
                {
                    coreMax = v;
                }

                if (any == null || v > any.Value) any = v;
            }

            if (tdie != null) return tdie;
            if (pkg != null) return pkg;
            if (coreMax != null) return coreMax;
            return any;
        }

        private static float? Exact(IHardware hw, SensorType type, string name)
        {
            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType == type && s.Value.HasValue && s.Name == name)
                {
                    return s.Value;
                }
            }
            return null;
        }

        private static float? Contains(IHardware hw, SensorType type, string part)
        {
            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType == type && s.Value.HasValue && s.Name != null && s.Name.IndexOf(part, StringComparison.Ordinal) >= 0)
                {
                    return s.Value;
                }
            }
            return null;
        }
    }
}
