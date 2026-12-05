using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LiteOSD
{
    // ETW tabanli FPS sayaci. Microsoft-Windows-DXGI (Present_Start, id 42) ve
    // Microsoft-Windows-D3D9 (Present_Start, id 1) olaylarini PID bazinda sayar.
    // Oyuna dokunmaz, enjeksiyon yapmaz.
    internal sealed class FpsCounter : IDisposable
    {
        private const string SessionName = "LiteOSD_FPS";

        private const uint WNODE_FLAG_TRACED_GUID = 0x00020000;
        private const uint EVENT_TRACE_REAL_TIME_MODE = 0x00000100;
        private const uint EVENT_TRACE_CONTROL_STOP = 1;
        private const uint EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1;
        private const uint PROCESS_TRACE_MODE_REAL_TIME = 0x00000100;
        private const uint PROCESS_TRACE_MODE_EVENT_RECORD = 0x10000000;
        private const ulong INVALID_TRACE_HANDLE = 0xFFFFFFFFFFFFFFFFUL;

        // EVENT_TRACE_PROPERTIES (x64 = 120 bayt) + logger adi icin alan
        private const int PROPS_TOTAL_SIZE = 512;
        private const int PROPS_STRUCT_SIZE = 120;

        // EVENT_TRACE_LOGFILEW (x64 = 448 bayt)
        private const int LOGFILE_SIZE = 448;

        // WNODE_HEADER / EVENT_TRACE_PROPERTIES ofsetleri (x64)
        private const int WNODE_BUFFER_SIZE = 0;
        private const int WNODE_CLIENT_CONTEXT = 40;
        private const int WNODE_FLAGS = 44;
        private const int PROP_BUFFER_SIZE = 48;
        private const int PROP_MIN_BUFFERS = 52;
        private const int PROP_MAX_BUFFERS = 56;
        private const int PROP_LOGFILE_MODE = 64;
        private const int PROP_FLUSH_TIMER = 68;
        private const int PROP_LOGGER_NAME_OFFSET = 116;

        // EVENT_TRACE_LOGFILEW ofsetleri (x64)
        private const int LF_LOGGER_NAME = 8;
        private const int LF_MODE = 28;
        private const int LF_EVENT_RECORD_CALLBACK = 424;

        // EVENT_RECORD / EVENT_HEADER ofsetleri (x64)
        private const int EH_PROCESS_ID = 12;
        private const int EH_PROVIDER_ID = 24;
        private const int ER_EVENT_ID = 40;

        private const ushort DXGI_PRESENT_START = 42;
        private const ushort D3D9_PRESENT_START = 1;

        private static readonly Guid DxgiProvider = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        private static readonly Guid D3D9Provider = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void EventRecordCallbackDelegate(IntPtr eventRecord);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "StartTraceW")]
        private static extern uint StartTrace(out ulong sessionHandle, string sessionName, IntPtr properties);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "ControlTraceW")]
        private static extern uint ControlTrace(ulong sessionHandle, string sessionName, IntPtr properties, uint controlCode);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint EnableTraceEx2(ulong sessionHandle, ref Guid providerId, uint controlCode, byte level,
            ulong matchAnyKeyword, ulong matchAllKeyword, uint timeout, IntPtr enableParameters);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "OpenTraceW")]
        private static extern ulong OpenTrace(IntPtr logFile);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint ProcessTrace(ulong[] handleArray, uint handleCount, IntPtr startTime, IntPtr endTime);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern uint CloseTrace(ulong traceHandle);

        private readonly object sync = new object();
        private readonly Dictionary<int, int> counts = new Dictionary<int, int>();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly long dxgiLo, dxgiHi, d3dLo, d3dHi;

        private EventRecordCallbackDelegate callback;
        private IntPtr props = IntPtr.Zero;
        private IntPtr logFile = IntPtr.Zero;
        private IntPtr loggerName = IntPtr.Zero;
        private ulong sessionHandle;
        private ulong traceHandle = INVALID_TRACE_HANDLE;
        private Thread worker;
        private volatile bool running;
        private double lastSampleSec;
        private bool disposed;

        public FpsCounter()
        {
            byte[] d = DxgiProvider.ToByteArray();
            dxgiLo = BitConverter.ToInt64(d, 0);
            dxgiHi = BitConverter.ToInt64(d, 8);
            d = D3D9Provider.ToByteArray();
            d3dLo = BitConverter.ToInt64(d, 0);
            d3dHi = BitConverter.ToInt64(d, 8);
        }

        public string LastError { get; private set; }

        public bool IsRunning
        {
            get { return running; }
        }

        // ETW oturumunu baslatir. Basarisizsa false doner ve LastError dolar.
        public bool Start()
        {
            if (running) return true;
            try
            {
                LastError = null;
                props = Marshal.AllocHGlobal(PROPS_TOTAL_SIZE);

                // Onceki (yarim kalmis) oturumu kapat; hata yok sayilir.
                InitProperties();
                ControlTrace(0, SessionName, props, EVENT_TRACE_CONTROL_STOP);
                InitProperties();

                ulong handle;
                uint rc = StartTrace(out handle, SessionName, props);
                if (rc != 0)
                {
                    LastError = "StartTrace hata kodu " + rc;
                    Teardown();
                    return false;
                }
                sessionHandle = handle;

                int enabled = 0;
                if (EnableProvider(DxgiProvider)) enabled++;
                if (EnableProvider(D3D9Provider)) enabled++;
                if (enabled == 0)
                {
                    LastError = "Present saglayicilari etkinlestirilemedi";
                    Teardown();
                    return false;
                }

                loggerName = Marshal.StringToHGlobalUni(SessionName);
                logFile = Marshal.AllocHGlobal(LOGFILE_SIZE);
                Zero(logFile, LOGFILE_SIZE);
                Marshal.WriteIntPtr(logFile, LF_LOGGER_NAME, loggerName);
                Marshal.WriteInt32(logFile, LF_MODE, (int)(PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD));

                callback = OnEventRecord;
                Marshal.WriteIntPtr(logFile, LF_EVENT_RECORD_CALLBACK, Marshal.GetFunctionPointerForDelegate(callback));

                traceHandle = OpenTrace(logFile);
                if (traceHandle == INVALID_TRACE_HANDLE)
                {
                    LastError = "OpenTrace hata kodu " + Marshal.GetLastWin32Error();
                    Teardown();
                    return false;
                }

                clock.Restart();
                lastSampleSec = 0;
                running = true;

                worker = new Thread(ProcessLoop);
                worker.IsBackground = true;
                worker.Name = "LiteOSD-ETW";
                worker.Start();
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Teardown();
                return false;
            }
        }

        // Son cagridan beri (pid) icin saniyedeki Present sayisi.
        // Calismiyorsa -1, pid icin veri yoksa 0 doner. Her cagrida tum sayaclar sifirlanir.
        public double GetFps(int pid)
        {
            if (!running) return -1;

            double now = clock.Elapsed.TotalSeconds;
            double dt = now - lastSampleSec;
            lastSampleSec = now;

            int c = 0;
            lock (sync)
            {
                counts.TryGetValue(pid, out c);
                counts.Clear();
            }

            if (pid <= 0 || dt < 0.05) return -1;
            return c / dt;
        }

        public void Stop()
        {
            Teardown();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
        }

        private bool EnableProvider(Guid provider)
        {
            Guid g = provider;
            uint rc = EnableTraceEx2(sessionHandle, ref g, EVENT_CONTROL_CODE_ENABLE_PROVIDER, 4, 0, 0, 0, IntPtr.Zero);
            return rc == 0;
        }

        private void InitProperties()
        {
            Zero(props, PROPS_TOTAL_SIZE);
            Marshal.WriteInt32(props, WNODE_BUFFER_SIZE, PROPS_TOTAL_SIZE);
            Marshal.WriteInt32(props, WNODE_CLIENT_CONTEXT, 1); // QPC zaman damgasi
            Marshal.WriteInt32(props, WNODE_FLAGS, (int)WNODE_FLAG_TRACED_GUID);
            Marshal.WriteInt32(props, PROP_BUFFER_SIZE, 64);     // KB
            Marshal.WriteInt32(props, PROP_MIN_BUFFERS, 4);
            Marshal.WriteInt32(props, PROP_MAX_BUFFERS, 64);
            Marshal.WriteInt32(props, PROP_LOGFILE_MODE, (int)EVENT_TRACE_REAL_TIME_MODE);
            Marshal.WriteInt32(props, PROP_FLUSH_TIMER, 1);
            Marshal.WriteInt32(props, PROP_LOGGER_NAME_OFFSET, PROPS_STRUCT_SIZE);

            byte[] nameBytes = Encoding.Unicode.GetBytes(SessionName);
            Marshal.Copy(nameBytes, 0, IntPtr.Add(props, PROPS_STRUCT_SIZE), nameBytes.Length);
        }

        private void Teardown()
        {
            running = false;

            if (props != IntPtr.Zero)
            {
                InitProperties();
                if (sessionHandle != 0) ControlTrace(sessionHandle, null, props, EVENT_TRACE_CONTROL_STOP);
                InitProperties();
                ControlTrace(0, SessionName, props, EVENT_TRACE_CONTROL_STOP);
            }

            if (traceHandle != INVALID_TRACE_HANDLE)
            {
                CloseTrace(traceHandle);
                traceHandle = INVALID_TRACE_HANDLE;
            }

            bool workerDone = true;
            if (worker != null)
            {
                if (worker != Thread.CurrentThread) workerDone = worker.Join(3000);
                if (workerDone) worker = null;
            }

            sessionHandle = 0;

            if (props != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(props);
                props = IntPtr.Zero;
            }

            // Worker hala calisiyorsa callback ve bellek serbest birakilmaz (cokme olmasin diye).
            if (workerDone)
            {
                if (logFile != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(logFile);
                    logFile = IntPtr.Zero;
                }
                if (loggerName != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(loggerName);
                    loggerName = IntPtr.Zero;
                }
                callback = null;
            }
        }

        private void ProcessLoop()
        {
            try
            {
                ulong[] handles = new ulong[] { traceHandle };
                ProcessTrace(handles, 1, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception)
            {
            }
            running = false;
        }

        // ETW geri cagrisi: burada tahsis yapilmaz, yalnizca sayac artirilir.
        private void OnEventRecord(IntPtr rec)
        {
            try
            {
                long lo = Marshal.ReadInt64(rec, EH_PROVIDER_ID);
                long hi = Marshal.ReadInt64(rec, EH_PROVIDER_ID + 8);

                bool isDxgi = (lo == dxgiLo && hi == dxgiHi);
                bool isD3d = (!isDxgi && lo == d3dLo && hi == d3dHi);
                if (!isDxgi && !isD3d) return;

                ushort id = (ushort)Marshal.ReadInt16(rec, ER_EVENT_ID);
                if (isDxgi)
                {
                    if (id != DXGI_PRESENT_START) return;
                }
                else
                {
                    if (id != D3D9_PRESENT_START) return;
                }

                int pid = Marshal.ReadInt32(rec, EH_PROCESS_ID);
                lock (sync)
                {
                    int c;
                    counts.TryGetValue(pid, out c);
                    counts[pid] = c + 1;
                }
            }
            catch (Exception)
            {
            }
        }

        private static void Zero(IntPtr p, int n)
        {
            Marshal.Copy(new byte[n], 0, p, n);
        }
    }
}
