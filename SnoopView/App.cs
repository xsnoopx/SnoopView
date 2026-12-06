using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SnoopMon
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var app = new TrayApp()) Application.Run(app);
        }
    }

    public static class PdhDebug
    {
        public static string Value = "";
    }

    public class Metrics
    {
        public double CpuTotal;
        public double[] Cores = new double[0];
        public double MemPercent, MemUsed, MemTotal;
        public double GpuPercent = -1;
        public string GpuName = "";
        public double NetDown, NetUp;
        public string NetIface = "-";
        public double DiskUsed, DiskTotal, DiskRead, DiskWrite;
        public List<DiskStat> Disks = new List<DiskStat>();
        public double CpuMhz;
        public string DiskName = "-";
        public double Uptime;
        public int GpuItems;
        public string GpuTop = "";
        public double GpuTopValue;
        public double SampleMs;
        public double CpuTemp = -1, GpuTemp = -1, GpuHot = -1, CpuPower = -1, GpuPower = -1;
        public int GpuFan = -1;
        public string TempSrc = "";
        public List<string[]> Top = new List<string[]>();
    }

    public class DiskStat
    {
        public string Id = "";
        public string Label = "";
        public string Kind = "fixo";   // fixo | usb
        public long Total, Free;
        public double Read, Write;
        public double Temp = -1;
        public string Model = "";
    }

    // Enumeracao dos discos (fixos e removiveis) + temperatura por disco via LHM.
    public static class Disks
    {
        static IntPtr q = IntPtr.Zero, cr = IntPtr.Zero, cw = IntPtr.Zero;
        static bool pdhTried;
        static readonly Dictionary<string, string> modelToId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static DateTime mapStamp = DateTime.MinValue;

        [DllImport("pdh.dll")] static extern uint PdhOpenQuery(string src, IntPtr userData, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);

        [StructLayout(LayoutKind.Sequential)] struct Fmt { public uint status; public double value; }
        [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr name; public Fmt fmt; }

        static void InitPdh()
        {
            if (pdhTried) return;
            pdhTried = true;
            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out q) != 0) return;
                if (PdhAddEnglishCounter(q, "\\LogicalDisk(*)\\Disk Read Bytes/sec", IntPtr.Zero, out cr) != 0) cr = IntPtr.Zero;
                if (PdhAddEnglishCounter(q, "\\LogicalDisk(*)\\Disk Write Bytes/sec", IntPtr.Zero, out cw) != 0) cw = IntPtr.Zero;
                PdhCollectQueryData(q);
            }
            catch { }
        }

        static void ReadArr(IntPtr counter, Dictionary<string, double> into)
        {
            if (counter == IntPtr.Zero) return;
            try
            {
                uint size = 0, count = 0;
                PdhGetFormattedCounterArray(counter, 0x200, ref size, out count, IntPtr.Zero);
                if (size == 0) return;
                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out count, buf) != 0) return;
                    int stride = Marshal.SizeOf(typeof(Item));
                    for (int i = 0; i < (int)count; i++)
                    {
                        var it = (Item)Marshal.PtrToStructure(new IntPtr(buf.ToInt64() + i * stride), typeof(Item));
                        string name = Marshal.PtrToStringUni(it.name);
                        if (!string.IsNullOrEmpty(name)) into[name] = it.fmt.value;
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { }
        }

        static void MapModels()
        {
            if (modelToId.Count > 0 && (DateTime.UtcNow - mapStamp).TotalSeconds < 300) return;
            mapStamp = DateTime.UtcNow;
            try
            {
                modelToId.Clear();
                using (var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive"))
                {
                    foreach (ManagementObject drive in searcher.Get())
                    {
                        string model = Convert.ToString(drive["Model"]);
                        string letter = "";
                        try
                        {
                            foreach (ManagementObject part in drive.GetRelated("Win32_DiskPartition"))
                            {
                                foreach (ManagementObject log in part.GetRelated("Win32_LogicalDisk"))
                                {
                                    string id = Convert.ToString(log["DeviceID"]);
                                    if (!string.IsNullOrEmpty(id)) { letter = id; break; }
                                }
                                if (letter.Length > 0) break;
                            }
                        }
                        catch { }
                        if (!string.IsNullOrEmpty(model) && letter.Length > 0) modelToId[model.Trim()] = letter;
                    }
                }
            }
            catch { }
        }

        static void FillTemps(List<DiskStat> list)
        {
            try
            {
                if (Temps.DiskTemps.Count == 0) { foreach (var st in list) st.Temp = -1; return; }
                foreach (var st in list)
                {
                    st.Temp = -1;
                    foreach (var kv in modelToId)
                    {
                        if (!string.Equals(kv.Value, st.Id, StringComparison.OrdinalIgnoreCase)) continue;
                        double t;
                        if (Temps.DiskTemps.TryGetValue(kv.Key, out t) && t > 0) { st.Temp = t; st.Model = kv.Key; break; }
                    }
                }
            }
            catch { }
        }

        static readonly Dictionary<string, string> labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static DateTime labelStamp = DateTime.MinValue;

        // nome do volume (exFAT nao expoe volume label pelo DriveInfo)
        static string DiskLabel(string id)
        {
            // consulta WMI so quando o disco e novo ou de 2 em 2 minutos (a consulta custa ~200 ms)
            double age = (DateTime.UtcNow - labelStamp).TotalSeconds;
            bool unknown = !labels.ContainsKey(id);
            if (age > 120 || (unknown && age > 5))
            {
                labelStamp = DateTime.UtcNow;
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT DeviceID, VolumeName FROM Win32_LogicalDisk"))
                    {
                        labels.Clear();
                        foreach (ManagementObject o in s.Get())
                        {
                            string k = Convert.ToString(o["DeviceID"]);
                            string v = Convert.ToString(o["VolumeName"]);
                            if (!string.IsNullOrEmpty(k)) labels[k] = v == null ? "" : v.Trim();
                        }
                    }
                }
                catch { }
            }
            string name;
            return labels.TryGetValue(id, out name) ? name : "";
        }

        public static List<DiskStat> Read()
        {
            InitPdh();
            if (q != IntPtr.Zero) { try { PdhCollectQueryData(q); } catch { } }
            var rd = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var wr = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            ReadArr(cr, rd);
            ReadArr(cw, wr);
            var list = new List<DiskStat>();
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!d.IsReady) continue;
                        var t = d.DriveType;
                        if (t != DriveType.Fixed && t != DriveType.Removable) continue;
                        string id = d.Name.TrimEnd('\\');
                        string label = "";
                        try { label = DiskLabel(id); } catch { }
                        if (string.IsNullOrEmpty(label))
                        {
                            try { label = d.VolumeLabel; } catch { }
                            if (string.Equals(label, "Disco local", StringComparison.OrdinalIgnoreCase)) label = "";
                        }
                        bool usb = t == DriveType.Removable;
                        var st = new DiskStat();
                        st.Id = id;
                        st.Kind = usb ? "usb" : "fixo";
                        st.Label = string.IsNullOrEmpty(label) ? (usb ? "Removível" : "Disco local") : label;
                        st.Total = d.TotalSize;
                        st.Free = d.TotalFreeSpace;
                        double v;
                        if (rd.TryGetValue(id, out v)) st.Read = v;
                        if (wr.TryGetValue(id, out v)) st.Write = v;
                        list.Add(st);
                    }
                    catch { }
                }
            }
            catch { }
            MapModels();
            FillTemps(list);
            return list;
        }
    }

    public class PdhCounter
    {
        [DllImport("pdh.dll")] static extern uint PdhOpenQuery(string src, IntPtr userData, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Sequential)] struct FmtValue { public uint status; public double value; }
        [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr name; public FmtValue fmt; }

        public int GpuItemCount;
        public string GpuTopName = "";
        public double GpuTopValue = 0;
        public string Debug = "";
        IntPtr query = IntPtr.Zero;
        IntPtr cpuCounter = IntPtr.Zero, gpuCounter = IntPtr.Zero;
        IntPtr freqCounter = IntPtr.Zero, readCounter = IntPtr.Zero, writeCounter = IntPtr.Zero;
        public double BaseMhz = 3000;
        public bool Ready;
        bool hasCpu, hasGpu;

        public PdhCounter()
        {
            try
            {
                if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return;
                hasCpu = PdhAddEnglishCounter(query, "\\Processor(*)\\% Processor Time", IntPtr.Zero, out cpuCounter) == 0;
                hasGpu = PdhAddEnglishCounter(query, "\\GPU Engine(*)\\Utilization Percentage", IntPtr.Zero, out gpuCounter) == 0;
                PdhAddEnglishCounter(query, "\\Processor Information(_Total)\\% Processor Performance", IntPtr.Zero, out freqCounter);
                PdhAddEnglishCounter(query, "\\PhysicalDisk(_Total)\\Disk Read Bytes/sec", IntPtr.Zero, out readCounter);
                PdhAddEnglishCounter(query, "\\PhysicalDisk(_Total)\\Disk Write Bytes/sec", IntPtr.Zero, out writeCounter);
                try
                {
                    object mhz = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", null);
                    if (mhz != null) BaseMhz = Convert.ToDouble(mhz);
                }
                catch { }
                PdhCollectQueryData(query);
                Ready = hasCpu;
            }
            catch { Ready = false; }
        }

        public double[] ReadCpu(out double total)
        {
            total = 0;
            if (!hasCpu) return new double[0];
            var values = new List<double>();
            foreach (var kv in Read(cpuCounter))
            {
                int idx;
                if (!int.TryParse(kv.Key, out idx)) continue;
                values.Add(kv.Value);
            }
            if (values.Count > 0) total = values.Average();
            return values.ToArray();
        }

        public double ReadMhz()
        {
            foreach (var kv in Read(freqCounter))
                if (kv.Key == "_Total") return BaseMhz * Math.Max(0, kv.Value) / 100.0;
            return 0;
        }

        public void ReadDiskIo(out double read, out double write)
        {
            read = 0; write = 0;
            foreach (var kv in Read(readCounter)) if (kv.Key == "_Total") read = Math.Max(0, kv.Value);
            foreach (var kv in Read(writeCounter)) if (kv.Key == "_Total") write = Math.Max(0, kv.Value);
        }

        public double ReadGpu()
        {
            if (!hasGpu) return -1;
            double sum = 0;
            int n = 0;
            var byPid = new Dictionary<int, double>();
            foreach (var kv in Read(gpuCounter))
                if (kv.Key.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    sum += kv.Value; n++;
                    int pid = ParsePid(kv.Key);
                    if (pid > 0) byPid[pid] = (byPid.ContainsKey(pid) ? byPid[pid] : 0) + kv.Value;
                }
            GpuItemCount = n;
            GpuTopName = ""; GpuTopValue = 0;
            foreach (var kv in byPid.OrderByDescending(k => k.Value).Take(1))
            {
                try { GpuTopName = Process.GetProcessById(kv.Key).ProcessName; } catch { GpuTopName = "pid " + kv.Key; }
                GpuTopValue = kv.Value;
            }
            return Math.Min(100, sum);
        }

        static int ParsePid(string name)
        {
            try
            {
                int i = name.IndexOf("pid_");
                if (i < 0) return 0;
                int j = name.IndexOf('_', i + 4);
                int pid;
                return int.TryParse(name.Substring(i + 4, j - i - 4), out pid) ? pid : 0;
            }
            catch { return 0; }
        }

        public void Collect() { try { PdhCollectQueryData(query); } catch { } }

        List<KeyValuePair<string, double>> Read(IntPtr counter)
        {
            var list = new List<KeyValuePair<string, double>>();
            uint size = 0, count = 0;
            uint rc = PdhGetFormattedCounterArray(counter, 0x00000200, ref size, out count, IntPtr.Zero);
            int guard = 0;
            string log = string.Format("rc1={0:X} size={1} count={2}", rc, size, count);
            while (rc == 0x800007D2 && guard++ < 6)
            {
                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    uint got = size;
                    rc = PdhGetFormattedCounterArray(counter, 0x00000200, ref got, out count, buf);
                    log += string.Format(" | try{0} rc={1:X} got={2} count={3}", guard, rc, got, count);
                    if (rc == 0)
                    {
                        int itemSize = Marshal.SizeOf(typeof(Item));
                        for (int i = 0; i < count; i++)
                        {
                            var item = (Item)Marshal.PtrToStructure(IntPtr.Add(buf, i * itemSize), typeof(Item));
                            string name = item.name == IntPtr.Zero ? "" : Marshal.PtrToStringUni(item.name);
                            list.Add(new KeyValuePair<string, double>(name, item.fmt.value));
                        }
                        log += " | n0=" + (list.Count > 0 ? list[0].Key : "?") + " n1=" + (list.Count > 1 ? list[1].Key : "?");
                        break;
                    }
                    size = Math.Max(got, size + 2048);
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            Debug = log;
            return list;
        }
    }

    public static class MemInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength; public uint dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
            public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

        public static void Read(out ulong total, out ulong avail)
        {
            var m = new MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            GlobalMemoryStatusEx(ref m);
            total = m.ullTotalPhys; avail = m.ullAvailPhys;
        }
    }

    public static class UpTime
    {
        public static readonly TimeSpan Elapsed = TimeSpan.FromMilliseconds(Environment.TickCount);
    }

    // Sensores de temperatura: MSI Afterburner (MAHMSharedMemory) e/ou LibreHardwareMonitor.
    public static class Temps
    {
        // ---------- MSI Afterburner / RivaTuner shared memory ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct MAHM_SHARED_MEMORY_ENTRY
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szSrcName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szSrcUnits;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szLocalizedSrcName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szLocalizedSrcUnits;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szRecommendedFormat;
            public float data;
            public uint dwNumMinLimit;
            public float[] flMinLimit; // 4
            public uint dwNumMaxLimit;
            public float[] flMaxLimit; // 4
            public uint dwFlags;
            public uint dwGpu;
            public uint dwSrcId;
        }

        const int ENTRY_STRIDE = 1324;

        public static readonly Dictionary<string, double> DiskTemps = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        static MemoryMappedFile mahm;
        static bool mahmTried;
        static DateTime mahmRetry = DateTime.MinValue;
        static bool mahmOk;

        static bool abAlive;
        static DateTime abCheck = DateTime.MinValue;

        // O MAHM ativo morre junto com o Afterburner; sem ele a memoria fica congelada.
        static bool AbRunning()
        {
            if ((DateTime.UtcNow - abCheck).TotalSeconds < 3) return abAlive;
            abCheck = DateTime.UtcNow;
            try { abAlive = Process.GetProcessesByName("MSIAfterburner").Length > 0; }
            catch { abAlive = false; }
            return abAlive;
        }

        static void ReadMahm(Metrics m)
        {
            mahmOk = false;
            if (!AbRunning())
            {
                if (mahm != null) { try { mahm.Dispose(); } catch { } mahm = null; }
                return;
            }
            if (mahm == null)
            {
                if (mahmTried && (DateTime.UtcNow - mahmRetry).TotalSeconds < 2) return;
                mahmTried = true; mahmRetry = DateTime.UtcNow;
                try { mahm = MemoryMappedFile.OpenExisting("MAHMSharedMemory"); }
                catch { return; }
            }
            try
            {
                using (var acc = mahm.CreateViewAccessor())
                {
                    int hdr = acc.ReadInt32(8), count = acc.ReadInt32(12), esz = acc.ReadInt32(16);
                    if (esz < 1000 || count <= 0 || count > 512) throw new InvalidOperationException("mahm invalido");
                    var map = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
                    var buf = new byte[260];
                    for (int i = 0; i < count; i++)
                    {
                        int off = hdr + i * esz;
                        acc.ReadArray(off, buf, 0, 260);
                        string name = CStr(buf);
                        float v = acc.ReadSingle(off + 1300);
                        if (name.Length > 0) map[name] = v;
                    }
                    float v2;
                    float abCpu = map.TryGetValue("CPU temperature", out v2) ? v2 : 0;
                    float abGpu = map.TryGetValue("GPU temperature", out v2) ? v2 : 0;
                    float abHot = map.TryGetValue("GPU temperature 2", out v2) ? v2 : 0;
                    // o LHM manda; o Afterburner so completa o que faltar (e da potencia e ventoinha)
                    if (m.CpuTemp <= 0 && abCpu > 0) m.CpuTemp = abCpu;
                    if (m.GpuTemp <= 0 && abGpu > 0) m.GpuTemp = abGpu;
                    if (m.GpuHot <= 0 && abHot > 0) m.GpuHot = abHot;
                    if (map.TryGetValue("CPU power", out v2) && v2 > 0) m.CpuPower = v2;
                    if (map.TryGetValue("Power", out v2) && v2 > 0) m.GpuPower = v2;
                    if (map.TryGetValue("Fan speed", out v2) && v2 >= 0) m.GpuFan = (int)Math.Round(v2);
                    mahmOk = abCpu > 0 || abGpu > 0;
                }
            }
            catch
            {
                if (mahm != null) { try { mahm.Dispose(); } catch { } mahm = null; }
                mahmRetry = DateTime.UtcNow;
            }
        }

        public static bool Afterburner() { return AbRunning(); }

        static string CStr(byte[] b)
        {
            int e = 0; while (e < b.Length && b[e] != 0) e++;
            return Encoding.ASCII.GetString(b, 0, e);
        }

        // ---------- LibreHardwareMonitor (opcional, se o DLL estiver na pasta) ----------
        static bool lhmTried;
        static System.Reflection.Assembly lhmAsm;
        static object lhmComputer;
        static Type lhmSensorType;
        static bool lhmOk;
        static int storageTick;

        static bool resolverOn;

        static void InitLhm()
        {
            lhmTried = true;
            try
            {
                string dll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LibreHardwareMonitorLib.dll");
                if (!File.Exists(dll)) return;
                // o LHM 0.9.6 vem com dependencias (System.Memory etc.) que o runtime nao conhece
                if (!resolverOn)
                {
                    resolverOn = true;
                    AppDomain.CurrentDomain.AssemblyResolve += (o, a) =>
                    {
                        try
                        {
                            var n = new System.Reflection.AssemblyName(a.Name).Name;
                            var p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, n + ".dll");
                            if (File.Exists(p)) return System.Reflection.Assembly.LoadFrom(p);
                        }
                        catch { }
                        return null;
                    };
                }
                // O DLL pode depender de outros arquivos na pasta (ex.: HidSharp); carrega os que estiverem la.
                string folder = Path.GetDirectoryName(dll);
                foreach (var dep in Directory.GetFiles(folder, "*.dll"))
                {
                    if (string.Equals(dep, dll, StringComparison.OrdinalIgnoreCase)) continue;
                    try { System.Reflection.Assembly.LoadFrom(dep); } catch { }
                }
                lhmAsm = System.Reflection.Assembly.LoadFrom(dll);
                Type comp = lhmAsm.GetType("LibreHardwareMonitor.Hardware.Computer", true);
                lhmSensorType = lhmAsm.GetType("LibreHardwareMonitor.Hardware.SensorType", true);
                object c = Activator.CreateInstance(comp);
                Set(comp, c, "IsCpuEnabled", true);
                Set(comp, c, "IsGpuEnabled", true);
                Set(comp, c, "IsStorageEnabled", true);
                comp.GetMethod("Open").Invoke(c, null);
                lhmComputer = c;
            }
            catch { lhmComputer = null; }
        }

        static void CloseLhm()
        {
            try
            {
                if (lhmComputer != null)
                    lhmComputer.GetType().GetMethod("Close").Invoke(lhmComputer, null);
            }
            catch { }
            lhmComputer = null;
        }

        static void Set(Type t, object o, string prop, object v)
        {
            var p = t.GetProperty(prop);
            if (p != null && p.CanWrite) p.SetValue(o, v, null);
        }

        static void ReadLhm(Metrics m)
        {
            if (!lhmTried) InitLhm();
            if (lhmComputer == null) return;
            try
            {
                Type comp = lhmComputer.GetType();
                bool readStorage = (storageTick++ % 30) == 0;
                var fresh = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                double cpuBest = 0; int cpuRank = 0;
                var hardware = (System.Collections.IEnumerable)comp.GetProperty("Hardware").GetValue(lhmComputer, null);
                object tempType = Enum.Parse(lhmSensorType, "Temperature");
                foreach (object hw in hardware)
                {
                    Type ht = hw.GetType();
                    string kind = hw.GetType().GetProperty("HardwareType").GetValue(hw, null).ToString();
                    bool isStorage = kind == "Storage";
                    // SMART nos discos custa caro: atualiza junto com a leitura de 10 em 10 s
                    if (!isStorage || readStorage) ht.GetMethod("Update").Invoke(hw, null);
                    string hwName = Convert.ToString(ht.GetProperty("Name").GetValue(hw, null)).Trim();
                    var sensors = (System.Collections.IEnumerable)ht.GetProperty("Sensors").GetValue(hw, null);
                    foreach (object s in sensors)
                    {
                        Type st = s.GetType();
                        if (!tempType.Equals(st.GetProperty("SensorType").GetValue(s, null))) continue;
                        object val = st.GetProperty("Value").GetValue(s, null);
                        if (val == null) continue;
                        double v = Convert.ToDouble(val);
                        if (double.IsNaN(v) || v <= 0 || v > 150) continue;
                        string name = Convert.ToString(st.GetProperty("Name").GetValue(s, null));
                        if (kind == "Cpu")
                        {
                            // Tctl/Tdie e a leitura real do Ryzen; Package e CCD ficam como reserva
                            int rank = 0;
                            if (name.IndexOf("Tctl", StringComparison.OrdinalIgnoreCase) >= 0) rank = 4;
                            else if (name.IndexOf("Tdie", StringComparison.OrdinalIgnoreCase) >= 0) rank = 3;
                            else if (name.IndexOf("Core Max", StringComparison.OrdinalIgnoreCase) >= 0) rank = 2;
                            else if (name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0) rank = 1;
                            if (rank > cpuRank) { cpuRank = rank; cpuBest = v; }
                        }
                        else if (kind == "Storage")
                        {
                            if (readStorage && !string.IsNullOrEmpty(hwName))
                            {
                                double cur;
                                if (!fresh.TryGetValue(hwName, out cur) || v > cur) fresh[hwName] = v;
                            }
                        }
                        else if (kind.StartsWith("Gpu"))
                        {
                            bool hot = name.IndexOf("Hot", StringComparison.OrdinalIgnoreCase) >= 0;
                            if (hot) { if (v > m.GpuHot) m.GpuHot = v; }
                            else if (name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                            { if (m.GpuTemp <= 0 || v < m.GpuTemp) m.GpuTemp = v; }
                        }
                    }
                }
                if (readStorage)
                {
                    DiskTemps.Clear();
                    foreach (var kv in fresh) DiskTemps[kv.Key] = kv.Value;
                }
                if (cpuBest > 0) m.CpuTemp = Math.Round(cpuBest, 1);
                lhmOk = cpuBest > 0 || m.GpuTemp > 0 || DiskTemps.Count > 0;
            }
            catch
            {
                // driver indisponivel: libera e tenta de novo de vez em quando
                CloseLhm(); lhmTried = false;
                lhmRetry = DateTime.UtcNow;
            }
        }

        static DateTime lhmRetry = DateTime.MinValue;

        public static void Read(Metrics m)
        {
            m.CpuTemp = m.GpuTemp = m.GpuHot = m.CpuPower = m.GpuPower = -1;
            m.GpuFan = -1;
            m.TempSrc = "";
            lhmOk = false;
            if (!(lhmTried && lhmComputer == null && (DateTime.UtcNow - lhmRetry).TotalSeconds < 120)) ReadLhm(m);
            ReadMahm(m);
            // driver instalado mas parado (ex.: depois de reiniciar): tenta subir sozinho
            if (m.CpuTemp <= 0 && PawnIo.Installed && PawnIo.EnsureRunning())
            {
                CloseLhm(); lhmTried = false;
            }
            if (lhmOk) m.TempSrc = mahmOk ? "lhm+afterburner" : "lhm";
            else if (mahmOk) m.TempSrc = "afterburner";
        }

        public static void Reset()
        {
            abCheck = DateTime.MinValue; abAlive = false;
            CloseLhm();
            lhmTried = false;
            if (mahm != null) { try { mahm.Dispose(); } catch { } mahm = null; }
            mahmTried = false;
        }
    }

    public class Sampler
    {
        public Metrics Last = new Metrics();
        public List<double> MemHist = new List<double>();
        public List<double> GpuHist = new List<double>();
        public List<double> NetHist = new List<double>();
        public List<double> CpuHist = new List<double>();
        public List<double> CpuTempHist = new List<double>();
        public List<double> GpuTempHist = new List<double>();
        readonly PdhCounter pdh = new PdhCounter();
        Dictionary<int, TimeSpan> prevProc = new Dictionary<int, TimeSpan>();
        int samples;
        ulong prevRx, prevTx;
        DateTime prevNet = DateTime.UtcNow;
        string gpuName = "";

        public void Sample()
        {
            var sw = Stopwatch.StartNew();
            var m = new Metrics();
            try
            {
                pdh.Collect();
                double total;
                m.Cores = pdh.ReadCpu(out total);
                m.CpuTotal = total;
                m.GpuPercent = pdh.ReadGpu();
                m.CpuMhz = pdh.ReadMhz();
                pdh.ReadDiskIo(out m.DiskRead, out m.DiskWrite);

                ulong totalRam, availRam;
                MemInfo.Read(out totalRam, out availRam);
                m.MemTotal = totalRam; m.MemUsed = totalRam - availRam;
                m.MemPercent = totalRam > 0 ? m.MemUsed * 100.0 / m.MemTotal : 0;

                var ni = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                                x.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .OrderByDescending(x => SafeSpeed(x))
                    .FirstOrDefault();
                if (ni != null)
                {
                    m.NetIface = ni.Name;
                    var st = ni.GetIPStatistics();
                    var now = DateTime.UtcNow;
                    double secs = Math.Max(0.2, (now - prevNet).TotalSeconds);
                    ulong rx = (ulong)st.BytesReceived, tx = (ulong)st.BytesSent;
                    if (prevRx > 0)
                    {
                        m.NetDown = (rx >= prevRx ? rx - prevRx : 0) / secs;
                        m.NetUp = (tx >= prevTx ? tx - prevTx : 0) / secs;
                    }
                    prevRx = rx; prevTx = tx; prevNet = now;
                }

                Temps.Read(m);
                m.Disks = Disks.Read();
                var sys = m.Disks.FirstOrDefault(x => string.Equals(x.Id, SysInfo.SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? m.Disks.FirstOrDefault();
                if (sys != null)
                {
                    m.DiskName = sys.Id + " " + sys.Label;
                    m.DiskTotal = sys.Total; m.DiskUsed = sys.Total - sys.Free;
                }

                m.Uptime = UpTime.Elapsed.TotalSeconds;

                if (string.IsNullOrEmpty(gpuName)) gpuName = QueryGpuName();
                m.GpuName = gpuName;

                m.Top = TopProcesses();
                m.GpuItems = pdh.GpuItemCount;
                m.GpuTop = pdh.GpuTopName; m.GpuTopValue = pdh.GpuTopValue;
                PdhDebug.Value = pdh.Debug;
            }
            catch { }

            m.SampleMs = sw.Elapsed.TotalMilliseconds;
            Last = m;
            if (samples++ > 0)
            {
                Push(CpuHist, m.CpuTotal); Push(MemHist, m.MemPercent);
                Push(GpuHist, m.GpuPercent < 0 ? 0 : m.GpuPercent);
                Push(NetHist, m.NetDown + m.NetUp);
                if (m.CpuTemp > 0) Push(CpuTempHist, m.CpuTemp);
                if (m.GpuTemp > 0) Push(GpuTempHist, m.GpuTemp);
            }
        }

        static long SafeSpeed(NetworkInterface ni) { try { return ni.Speed; } catch { return 0; } }

        static void Push(List<double> list, double v)
        {
            list.Add(v);
            while (list.Count > 90) list.RemoveAt(0);
        }

        static string QueryGpuName()
        {
            try
            {
                foreach (var key in new[] {
                    @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000" })
                {
                    var name = Microsoft.Win32.Registry.GetValue(key, "DriverDesc", null) as string;
                    if (!string.IsNullOrEmpty(name)) return name;
                }
            }
            catch { }
            return "GPU";
        }

        List<string[]> TopProcesses()
        {
            var list = new List<string[]>();
            try
            {
                int cores = Math.Max(1, Environment.ProcessorCount);
                var now = new Dictionary<int, TimeSpan>();
                var scored = new List<KeyValuePair<string, double>>();
                var memOf = new Dictionary<string, long>();
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        TimeSpan t = p.TotalProcessorTime;
                        now[p.Id] = t;
                        if (prevProc.ContainsKey(p.Id))
                        {
                            double ms = (t - prevProc[p.Id]).TotalMilliseconds;
                            scored.Add(new KeyValuePair<string, double>(p.ProcessName, ms > 0 ? ms / cores / 10.0 : 0));
                            memOf[p.ProcessName] = p.WorkingSet64;
                        }
                    }
                    catch { }
                }
                prevProc = now;
                list = scored.OrderByDescending(k => k.Value).Take(8)
                    .Select(k => new string[] {
                        k.Key,
                        Math.Min(100, k.Value).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                        (memOf.ContainsKey(k.Key) ? memOf[k.Key] : 0).ToString(System.Globalization.CultureInfo.InvariantCulture)
                    })
                    .ToList();
            }
            catch { }
            return list;
        }
    }

    public class HttpServer
    {
        readonly Sampler sampler;
        readonly int port;
        HttpListener listener;
        public string LastError = "";
        public HttpServer(Sampler s, int p) { sampler = s; port = p; }

        string boundMode = "";
        List<string> boundIps = new List<string>();

        public bool Start()
        {
            Stop();
            // com admin (ou urlacl) o curinga atende em qualquer IP; sem isso, localhost + IP da rede
            if (TryStart(new[] { "http://+:" + port + "/" }, "+")) return true;
            boundIps = LanIps();
            var list = new List<string> { "http://127.0.0.1:" + port + "/" };
            foreach (var ip in boundIps) list.Add("http://" + ip + ":" + port + "/");
            return TryStart(list.ToArray(), "ips");
        }

        bool TryStart(string[] prefixes, string mode)
        {
            try
            {
                var l = new HttpListener();
                foreach (var p in prefixes) l.Prefixes.Add(p);
                l.Start();
                listener = l;
                boundMode = mode;
                LastError = "";
                var t = new Thread(() => Loop(l)) { IsBackground = true };
                t.Start();
                return true;
            }
            catch (Exception ex) { LastError = ex.Message; listener = null; return false; }
        }

        public void Stop()
        {
            var l = listener;
            listener = null;
            if (l != null) { try { l.Stop(); } catch { } }
        }

        static List<string> LanIps()
        {
            var list = new List<string>();
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up) continue;
                    if (n.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                        n.NetworkInterfaceType != NetworkInterfaceType.Wireless80211) continue;
                    foreach (var a in n.GetIPProperties().UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        var s = a.Address.ToString();
                        if (s.StartsWith("169.254")) continue;
                        list.Add(s);
                    }
                }
            }
            catch { }
            return list;
        }

        // a rede trocou de IP: reabre para o tablet nao perder o endereco
        public void Ensure()
        {
            if (listener == null) { Start(); return; }
            if (boundMode != "ips") return;
            var now = LanIps();
            if (now.Count == boundIps.Count)
            {
                bool same = true;
                foreach (var ip in now) if (!boundIps.Contains(ip)) { same = false; break; }
                if (same) return;
            }
            Start();
        }

        void Loop(HttpListener l)
        {
            var root = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "www");
            while (true)
            {
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); } catch { return; }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var path = ctx.Request.Url.AbsolutePath;
                        if (path == "/api/live")
                        {
                            byte[] data = Encoding.UTF8.GetBytes(Snapshot.ToJson(sampler));
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            ctx.Response.OutputStream.Write(data, 0, data.Length);
                        }
                        else if (path == "/api/action")
                        {
                            string body;
                            using (var rd = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                                body = rd.ReadToEnd();
                            var m = System.Text.RegularExpressions.Regex.Match(body ?? "", "\"cmd\"\\s*:\\s*\"([a-z]+)\"");
                            bool ok = m.Success && Deck.Run(m.Groups[1].Value);
                            byte[] res = Encoding.UTF8.GetBytes(ok ? "{\"ok\":true}" : "{\"ok\":false}");
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            ctx.Response.OutputStream.Write(res, 0, res.Length);
                        }
                        else if (path == "/api/config")
                        {
                            var cfgFile = Path.Combine(root, "config.json");
                            if (ctx.Request.HttpMethod == "POST")
                            {
                                string body;
                                using (var rd = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                                    body = rd.ReadToEnd();
                                if (body.Length > 65536) body = body.Substring(0, 65536);
                                File.WriteAllText(cfgFile, body, Encoding.UTF8);
                                byte[] ok = Encoding.UTF8.GetBytes("{\"ok\":true}");
                                ctx.Response.ContentType = "application/json; charset=utf-8";
                                ctx.Response.Headers["Cache-Control"] = "no-store";
                                ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                            }
                            else
                            {
                                string body = File.Exists(cfgFile) ? File.ReadAllText(cfgFile, Encoding.UTF8) : "{}";
                                byte[] data = Encoding.UTF8.GetBytes(body);
                                ctx.Response.ContentType = "application/json; charset=utf-8";
                                ctx.Response.Headers["Cache-Control"] = "no-store";
                                ctx.Response.OutputStream.Write(data, 0, data.Length);
                            }
                        }
                        else
                        {
                            var rel = path == "/" ? "index.html" : path.TrimStart('/');
                            var file = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
                            if (!File.Exists(file)) { ctx.Response.StatusCode = 404; }
                            else
                            {
                                byte[] data = File.ReadAllBytes(file);
                                ctx.Response.ContentType = rel.EndsWith(".html") ? "text/html; charset=utf-8" : "application/octet-stream";
                                ctx.Response.Headers["Cache-Control"] = "no-store";
                                ctx.Response.OutputStream.Write(data, 0, data.Length);
                            }
                        }
                        ctx.Response.OutputStream.Close();
                    }
                    catch { }
                });
            }
        }
    }

    public static class Deck
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        static void Key(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 2, UIntPtr.Zero);
        }

        static bool Shot()
        {
            var b = Screen.PrimaryScreen.Bounds;
            using (var bmp = new Bitmap(b.Width, b.Height))
            {
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size);
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Snoop View");
                Directory.CreateDirectory(dir);
                bmp.Save(Path.Combine(dir, "snoop-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            return true;
        }

        // Ações que o painel do tablet pode disparar. Lista fechada: nada de comando livre vindo da rede.
        public static bool Run(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return false;
            try
            {
                switch (cmd)
                {
                    case "volup": Key(0xAF); return true;
                    case "voldown": Key(0xAE); return true;
                    case "mute": Key(0xAD); return true;
                    case "play": Key(0xB3); return true;
                    case "next": Key(0xB0); return true;
                    case "prev": Key(0xB1); return true;
                    case "lock": return LockWorkStation();
                    case "monitoroff": SendMessage((IntPtr)0xFFFF, 0x0112, (IntPtr)0xF170, (IntPtr)2); return true;
                    case "shot": return Shot();
                }
            }
            catch { return false; }
            return false;
        }
    }

    public static class SysInfo
    {
        public static readonly string Cpu, Gpu, Os, Disk, Ip, Mac;
        public static readonly string SystemDrive = (Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").TrimEnd('\\');

        static string Q(string cls, string prop, string where)
        {
            try
            {
                string q = "SELECT " + prop + " FROM " + cls + (where == null ? "" : " WHERE " + where);
                using (var s = new ManagementObjectSearcher(q))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        object v = o[prop];
                        if (v != null && v.ToString().Trim().Length > 0) return v.ToString().Trim();
                    }
                }
            }
            catch { }
            return "";
        }

        static SysInfo()
        {
            Cpu = Q("Win32_Processor", "Name", null);
            Gpu = Q("Win32_VideoController", "Name", "AdapterRAM > 536870912");
            if (Gpu.Length == 0) Gpu = Q("Win32_VideoController", "Name", null);
            Os = Q("Win32_OperatingSystem", "Caption", null);
            Disk = Q("Win32_DiskDrive", "Model", null);
            Mac = Q("Win32_NetworkAdapterConfiguration", "MACAddress", "IPEnabled = True");
            Ip = "";
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172.")) { Ip = ip; break; }
                    }
                    if (Ip.Length > 0) break;
                }
            }
            catch { }
        }
    }

    public static class Snapshot
    {
        static string E(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') { }
                else if (c < 32) { }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static string N(double v) { return v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture); }

        static string Arr(List<double> l)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < l.Count; i++) { if (i > 0) sb.Append(','); sb.Append(N(l[i])); }
            return sb.Append(']').ToString();
        }

        public static string ToJson(Sampler s)
        {
            var m = s.Last;
            var sb = new StringBuilder();
            sb.Append("{\"host\":\"").Append(E(Environment.MachineName)).Append("\",\"uptime\":").Append(N(m.Uptime));
            sb.Append(",\"cpu\":{\"total\":").Append(N(m.CpuTotal)).Append(",\"mhz\":").Append(N(m.CpuMhz)).Append(",\"cores\":[");
            for (int i = 0; i < m.Cores.Length; i++) { if (i > 0) sb.Append(','); sb.Append(N(m.Cores[i])); }
            sb.Append("]}");
            sb.Append(",\"mem\":{\"percent\":").Append(N(m.MemPercent)).Append(",\"used\":").Append(N(m.MemUsed)).Append(",\"total\":").Append(N(m.MemTotal)).Append("}");
            sb.Append(",\"info\":{\"cpu\":\"").Append(E(SysInfo.Cpu)).Append("\",\"gpu\":\"").Append(E(SysInfo.Gpu))
              .Append("\",\"os\":\"").Append(E(SysInfo.Os)).Append("\",\"disk\":\"").Append(E(SysInfo.Disk))
              .Append("\",\"ip\":\"").Append(E(SysInfo.Ip)).Append("\",\"mac\":\"").Append(E(SysInfo.Mac)).Append("\"}");
            sb.Append(",\"gpu\":{\"percent\":").Append(N(m.GpuPercent)).Append(",\"items\":").Append(m.GpuItems).Append(",\"top\":\"").Append(E(m.GpuTop)).Append("\",\"topval\":").Append(N(m.GpuTopValue)).Append(",\"ms\":").Append(N(m.SampleMs)).Append(",\"name\":\"").Append(E(m.GpuName)).Append("\"}");
            sb.Append(",\"temp\":{\"cpu\":").Append(N(m.CpuTemp)).Append(",\"gpu\":").Append(N(m.GpuTemp))
              .Append(",\"hot\":").Append(N(m.GpuHot)).Append(",\"cpupw\":").Append(N(m.CpuPower))
              .Append(",\"gpupw\":").Append(N(m.GpuPower)).Append(",\"fan\":").Append(m.GpuFan)
              .Append(",\"src\":\"").Append(E(m.TempSrc)).Append("\"}");
            sb.Append(",\"net\":{\"down\":").Append(N(m.NetDown)).Append(",\"up\":").Append(N(m.NetUp)).Append(",\"iface\":\"").Append(E(m.NetIface)).Append("\"}");
            sb.Append(",\"disk\":{\"read\":").Append(N(m.DiskRead)).Append(",\"write\":").Append(N(m.DiskWrite)).Append(",\"used\":").Append(N(m.DiskUsed)).Append(",\"total\":").Append(N(m.DiskTotal)).Append(",\"name\":\"").Append(E(m.DiskName)).Append("\"}");
            sb.Append(",\"disks\":[");
            for (int i = 0; i < m.Disks.Count; i++)
            {
                var d = m.Disks[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":\"").Append(E(d.Id)).Append("\",\"label\":\"").Append(E(d.Label)).Append("\",\"kind\":\"").Append(E(d.Kind))
                  .Append("\",\"total\":").Append(d.Total).Append(",\"free\":").Append(d.Free)
                  .Append(",\"r\":").Append(N(d.Read)).Append(",\"w\":").Append(N(d.Write)).Append(",\"temp\":").Append(N(d.Temp)).Append("}");
            }
            sb.Append("]");
            sb.Append(",\"top\":[");
            for (int i = 0; i < m.Top.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"").Append(E(m.Top[i][0])).Append("\",\"cpu\":").Append(m.Top[i][1]).Append(",\"mem\":").Append(m.Top[i][2]).Append("}");
            }
            sb.Append("]");
            sb.Append(",\"history\":{\"cpu\":").Append(Arr(s.CpuHist)).Append(",\"mem\":").Append(Arr(s.MemHist))
              .Append(",\"gpu\":").Append(Arr(s.GpuHist)).Append(",\"net\":").Append(Arr(s.NetHist))
              .Append(",\"tcp\":").Append(Arr(s.CpuTempHist)).Append(",\"tgp\":").Append(Arr(s.GpuTempHist)).Append("}");
            sb.Append('}');
            return sb.ToString();
        }
    }

    public class TrayApp : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly Sampler sampler = new Sampler();
        HttpServer server;
        System.Windows.Forms.Timer timer;
        readonly int port = 8090;
        int ticks;

        public TrayApp()
        {
            sampler.Sample();
            Thread.Sleep(300);
            sampler.Sample();

            server = new HttpServer(sampler, port);
            bool ok = server.Start();

            timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += (s, e) =>
            {
                try { sampler.Sample(); } catch { }
                if (++ticks % 20 == 0) { try { server.Ensure(); } catch { } }
            };
            timer.Start();

            var menu = new ContextMenuStrip();
            menu.Items.Add("Snoop View — abrir painel", null, (s, e) => OpenPanel());
            menu.Items.Add(new ToolStripSeparator());
            var addr = menu.Items.Add("Endereço do tablet: " + TabletUrl());
            ((ToolStripMenuItem)addr).Click += (s, e) => Clipboard.SetText(TabletUrl());
            menu.Items.Add("Copiar endereço para o tablet", null, (s, e) => Clipboard.SetText(TabletUrl()));
            menu.Items.Add(new ToolStripSeparator());
            var autostart = new ToolStripMenuItem(Portable.On ? "Iniciar com o Windows (só na versão instalada)" : "Iniciar com o Windows") { CheckOnClick = true };
            autostart.Checked = Autostart.Enabled;
            autostart.Enabled = !Portable.On;
            autostart.Click += (s, e) => Autostart.Set(autostart.Checked);
            menu.Items.Add(autostart);
            var pawnSetup = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "extras", "PawnIO_setup.exe");
            if (!PawnIo.Installed && File.Exists(pawnSetup))
                menu.Items.Add("Instalar driver de sensores (PawnIO)", null, (s, e) => PawnIo.Install(pawnSetup));
            menu.Items.Add("Sair", null, (s, e) => ExitApp());

            Icon appIcon;
            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { appIcon = TrayIcon.Build(); }
            if (appIcon == null) appIcon = TrayIcon.Build();

            tray = new NotifyIcon
            {
                Icon = appIcon,
                Text = "Snoop View" + (ok ? "" : " (porta ocupada)"),
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += (s, e) => OpenPanel();
        }

        string TabletUrl()
        {
            try
            {
                var ip = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211))
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString())
                    .FirstOrDefault();
                return "http://" + (ip ?? "127.0.0.1") + ":" + port + "/";
            }
            catch { return "http://127.0.0.1:" + port + "/"; }
        }

        void OpenPanel()
        {
            try { Process.Start(new ProcessStartInfo(TabletUrl()) { UseShellExecute = true }); } catch { }
        }

        void ExitApp()
        {
            timer.Stop();
            if (server != null) server.Stop();
            tray.Visible = false;
            Application.Exit();
        }
    }

    public static class TrayIcon
    {
        public static Icon Build()
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new Rectangle(0, 0, 32, 32), Color.FromArgb(34, 211, 238), Color.FromArgb(139, 92, 246), 45f))
                    {
                        g.FillEllipse(brush, 2, 2, 28, 28);
                    }
                    using (var pen = new Pen(Color.FromArgb(30, 10, 30), 3))
                    {
                        g.DrawArc(pen, 9, 9, 14, 14, -90, 250);
                    }
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }

    // modo portatil: roda de qualquer pasta/USB, sem gravar inicio automatico no registro
    public static class Portable
    {
        public static bool On
        {
            get
            {
                try { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portatil.flag")); }
                catch { return false; }
            }
        }
    }

    public static class PawnIo
    {
        public static bool Installed
        {
            get
            {
                try
                {
                    var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PawnIO");
                    return File.Exists(Path.Combine(dir, "PawnIOLib.dll"));
                }
                catch { return false; }
            }
        }

        static DateTime startTry = DateTime.MinValue;

        /// <summary>So funciona com o app elevado; devolve true só quando o driver acabou de subir.</summary>
        public static bool EnsureRunning()
        {
            if ((DateTime.UtcNow - startTry).TotalSeconds < 60) return false;
            startTry = DateTime.UtcNow;
            try
            {
                var psi = new ProcessStartInfo("sc.exe", "start PawnIO") { UseShellExecute = false, CreateNoWindow = true };
                var pr = Process.Start(psi);
                if (pr == null) return false;
                pr.WaitForExit(4000);
                int code = pr.HasExited ? pr.ExitCode : -1;
                try { pr.Dispose(); } catch { }
                return code == 0;
            }
            catch { return false; }
        }

        static void Run(string file, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true };
                var pr = Process.Start(psi);
                if (pr != null) { pr.WaitForExit(8000); try { pr.Dispose(); } catch { } }
            }
            catch { }
        }

        public static void Install(string setup)
        {
            var t = new Thread(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(setup) { Arguments = "-install -silent", UseShellExecute = true, Verb = "runas" };
                    var pr = Process.Start(psi);
                    if (pr != null) pr.WaitForExit();
                    // deixa o driver no automatico: sem isso a CPU some depois de reiniciar
                    Run("sc.exe", "config PawnIO start= auto");
                    Run("sc.exe", "start PawnIO");
                    Temps.Reset();
                    Thread.Sleep(600);
                    MessageBox.Show("Driver PawnIO instalado.\n\nA temperatura da CPU aparece no painel em alguns segundos.",
                        "Snoop View", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Não consegui instalar o driver:\n" + ex.Message,
                        "Snoop View", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    public static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "SnoopView";

        public static bool Enabled
        {
            get
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                        return key != null && key.GetValue(Name) != null;
                }
                catch { return false; }
            }
        }

        public static void Set(bool on)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key == null) return;
                    if (on) key.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue(Name, false);
                }
            }
            catch { }
        }
    }
}
