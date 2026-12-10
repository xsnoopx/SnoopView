using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SnoopMon
{
    static class Program
    {
        public const string AppVersion = "3.4.8";
        public const string AppStage = "33";
        public static DateTime StartedAt = DateTime.Now;
        public static Action SettingsChanged;

        [STAThread]
        static void Main(string[] args)
        {
            // Modo elevado usado pelo item "Acesso pelo tablet" da bandeja.
            // Não cria janela, bandeja nem servidor: só aplica a regra e sai.
            if (args != null && args.Length >= 2 && args[0] == "--tablet-access")
            {
                TabletAccess.Apply(string.Equals(args[1], "add", StringComparison.OrdinalIgnoreCase));
                return;
            }
            // ETAPA 24: modo elevado que cria a reserva de URL da porta 8090.
            if (args != null && args.Length >= 1 && args[0] == "--port-access")
            {
                PortAccess.Apply();
                return;
            }
            StartedAt = DateTime.Now;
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
        public double[] CoreMhz = new double[0];
        public double CpuMhz, CpuMhzMin, CpuMhzMax, CpuBaseMhz;
        public bool CpuMhzEst;
        public int CpuPhys, CpuThreads;
        public double MemPercent, MemUsed, MemTotal;
        public double MemFree, MemCached = -1, MemCommitted = -1, MemCommitLimit = -1;
        public string MemType = "", MemSpeed = "";
        public int MemSlots = -1, MemUsedSlots = -1;
        public List<RamModule> MemModules = new List<RamModule>();
        public double GpuPercent = -1;
        public string GpuName = "";
        public double NetDown, NetUp, NetMaxDown, NetMaxUp, NetPing = -1, NetLoss = -1, NetLink;
        public string NetIface = "-", NetType = "", NetIp = "", NetMac = "", NetGateway = "";
        public ulong NetTotalRx, NetTotalTx;
        public double DiskUsed, DiskTotal, DiskRead, DiskWrite;
        public List<DiskStat> Disks = new List<DiskStat>();
        public List<DriveStat> Drives = new List<DriveStat>();
        public string DiskName = "-";
        public double Uptime;
        public int GpuItems;
        public string GpuTop = "";
        public double GpuTopValue;
        public double SampleMs;
        public double CpuTemp = -1, GpuTemp = -1, GpuHot = -1, CpuPower = -1, GpuPower = -1;
        public double CpuTempMax = -1, GpuTempMax = -1;
        public double CpuVolt = -1, GpuVolt = -1, GpuMemTemp = -1;
        public double GpuCoreMhz = -1, GpuMemMhz = -1;
        public double GpuMemUsed = -1, GpuMemFree = -1, GpuMemTotal = -1;
        public double GpuFanRpm = -1, GpuFanPct = -1;
        public int GpuFan = -1;
        public string TempSrc = "";
        public List<string[]> Top = new List<string[]>();
        public List<ProcSample> Processes = new List<ProcSample>();
    }

    public class ProcSample
    {
        public string Name = "";
        public int Pid;
        public double Cpu = -1, Mem = -1, MemPct = -1, Runtime = -1;
        public int Session = -1;
    }

    public class DiskStat
    {
        public string Id = "";
        public string Label = "";
        public string Kind = "fixo";   // fixo | usb
        public long Total, Free;
        public double Read, Write;
        public double Temp = -1;
        public string Model = "";        // nome usado pelo LHM
        public string Vendor = "", Serial = "", Media = "", Bus = "", Health = "";
        public double Life = -1, Wear = -1, PowerOn = -1, DataRead = -1, DataWritten = -1;
        public double SmartTemp = -1, ReadErrors = -1, WriteErrors = -1;
        public int Phys = -1;
    }

    public class DriveStat
    {
        public int Index = -1;
        public string Model = "", Vendor = "", Serial = "", Media = "", Bus = "", Health = "", Letters = "";
        public long Size;
        public double Temp = -1, Wear = -1, Life = -1, PowerOn = -1, ReadErrors = -1, WriteErrors = -1;
    }

    public class RamModule
    {
        public string Slot = "", Vendor = "", Part = "", Type = "";
        public double SizeGB, Speed;
    }

    public class StorageLhm
    {
        public double Temp = -1, Life = -1, UsedPct = -1;
        public double DataRead = -1, DataWritten = -1;
        public double PowerOn = -1, PowerOnCount = -1;
        public double FreeGB = -1, TotalGB = -1;
        public double ReadActivity = -1, WriteActivity = -1;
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
                DiskSmart.RefreshIfDue();
                var drives = DiskSmart.Snapshot();
                foreach (var st in list)
                {
                    st.Temp = -1;
                    DriveStat drive = null;
                    foreach (var d in drives)
                    {
                        if (HasLetter(d.Letters, st.Id)) { drive = d; break; }
                    }
                    if (drive != null)
                    {
                        st.Phys = drive.Index;
                        st.Vendor = CleanVendor(drive.Vendor);
                        st.Model = drive.Model;
                        st.Serial = drive.Serial;
                        st.Media = drive.Media;
                        st.Bus = drive.Bus;
                        st.Health = drive.Health;
                        st.Wear = drive.Wear;
                        st.Life = drive.Life;
                        st.PowerOn = drive.PowerOn;
                        st.ReadErrors = drive.ReadErrors;
                        st.WriteErrors = drive.WriteErrors;
                        st.SmartTemp = drive.Temp;
                        if (drive.Temp > 0) st.Temp = drive.Temp;
                    }
                    string key = FindStorageKey(drive != null ? drive.Model : "");
                    if (key == null)
                    {
                        foreach (var kv in modelToId)
                        {
                            if (!string.Equals(kv.Value, st.Id, StringComparison.OrdinalIgnoreCase)) continue;
                            key = FindStorageKey(kv.Key);
                            if (key != null) break;
                        }
                    }
                    StorageLhm sd;
                    if (key != null && Temps.StorageData.TryGetValue(key, out sd))
                    {
                        st.Model = key;
                        if (sd.Temp > 0) st.Temp = sd.Temp;
                        if (sd.Life >= 0) st.Life = sd.Life;
                        if (st.Media == "SSD" && st.Life >= 0) st.Wear = Math.Max(0, 100 - st.Life);
                        if (sd.DataRead >= 0) st.DataRead = sd.DataRead;
                        if (sd.DataWritten >= 0) st.DataWritten = sd.DataWritten;
                        if (sd.PowerOn > 0) st.PowerOn = sd.PowerOn;
                    }
                    if (st.Temp <= 0)
                    {
                        double t;
                        if (Temps.DiskTemps.TryGetValue(st.Model, out t) && t > 0) st.Temp = t;
                    }
                    if (st.Health.Length == 0 && st.Life >= 0 && st.Life <= 10) st.Health = "atenção";
                }
            }
            catch { }
        }

        public static void FillDrives(List<DriveStat> list)
        {
            try
            {
                foreach (var d in list)
                {
                    d.Vendor = CleanVendor(d.Vendor);
                    string key = FindStorageKey(d.Model);
                    StorageLhm sd;
                    if (key != null && Temps.StorageData.TryGetValue(key, out sd))
                    {
                        if (sd.Temp > 0) d.Temp = sd.Temp;
                        if (sd.Life >= 0) d.Life = sd.Life;
                        if (sd.PowerOn > 0) d.PowerOn = sd.PowerOn;
                    }
                    if (d.Media == "SSD" && d.Life >= 0) d.Wear = Math.Max(0, 100 - d.Life);
                    if (d.Health.Length == 0 && d.Life >= 0 && d.Life <= 10) d.Health = "atenção";
                }
            }
            catch { }
        }

        static string FindStorageKey(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (Temps.StorageData.ContainsKey(model)) return model;
            foreach (var kv in Temps.StorageData)
            {
                if (kv.Key.IndexOf(model, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    model.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) return kv.Key;
            }
            return null;
        }

        static string CleanVendor(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.StartsWith("(") || s.IndexOf("padrão", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            if (s.Equals("Standard Disk Drives", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("(Standard disk drives)", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Unknown", StringComparison.OrdinalIgnoreCase)) return "";
            return s;
        }

        static bool HasLetter(string letters, string id)
        {
            if (string.IsNullOrEmpty(letters) || string.IsNullOrEmpty(id)) return false;
            return ("," + letters + ",").IndexOf("," + id + ",", StringComparison.OrdinalIgnoreCase) >= 0;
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
        [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out FmtValue value);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Sequential)] struct FmtValue { public uint status; public double value; }
        [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr name; public FmtValue fmt; }

        public int GpuItemCount;
        public string GpuTopName = "";
        public double GpuTopValue = 0;
        public string Debug = "";
        IntPtr query = IntPtr.Zero;
        IntPtr cpuCounter = IntPtr.Zero, gpuCounter = IntPtr.Zero;
        IntPtr freqCounter = IntPtr.Zero, coreFreqCounter = IntPtr.Zero;
        IntPtr readCounter = IntPtr.Zero, writeCounter = IntPtr.Zero;
        IntPtr cacheCounter = IntPtr.Zero, commitCounter = IntPtr.Zero, commitLimitCounter = IntPtr.Zero;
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
                PdhAddEnglishCounter(query, "\\Processor Information(*)\\% Processor Performance", IntPtr.Zero, out coreFreqCounter);
                PdhAddEnglishCounter(query, "\\PhysicalDisk(_Total)\\Disk Read Bytes/sec", IntPtr.Zero, out readCounter);
                PdhAddEnglishCounter(query, "\\PhysicalDisk(_Total)\\Disk Write Bytes/sec", IntPtr.Zero, out writeCounter);
                PdhAddEnglishCounter(query, "\\Memory\\Cache Bytes", IntPtr.Zero, out cacheCounter);
                PdhAddEnglishCounter(query, "\\Memory\\Committed Bytes", IntPtr.Zero, out commitCounter);
                PdhAddEnglishCounter(query, "\\Memory\\Commit Limit", IntPtr.Zero, out commitLimitCounter);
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

        // Frequencia por nucleo: o contador de performance reflete o boost, diferente do clock fixo do LHM.
        public double[] ReadCoreMhz(out double avg)
        {
            avg = 0;
            var values = new List<KeyValuePair<int, double>>();
            foreach (var kv in Read(coreFreqCounter))
            {
                if (kv.Key == "_Total") continue;
                int order = CoreOrder(kv.Key);
                if (order < 0) continue;
                double mhz = BaseMhz * Math.Max(0, kv.Value) / 100.0;
                if (mhz > 0) values.Add(new KeyValuePair<int, double>(order, mhz));
            }
            if (values.Count == 0) return new double[0];
            var ordered = values.OrderBy(v => v.Key).Select(v => v.Value).ToArray();
            avg = ordered.Average();
            return ordered;
        }

        static int CoreOrder(string name)
        {
            // nomes no formato "0,0", "0,1", ... (grupo, nucleo)
            if (string.IsNullOrEmpty(name)) return -1;
            int comma = name.IndexOf(',');
            if (comma <= 0) return -1;
            int group, core;
            if (!int.TryParse(name.Substring(0, comma), out group)) return -1;
            if (!int.TryParse(name.Substring(comma + 1), out core)) return -1;
            return group * 1024 + core;
        }

        public void ReadMemory(out double cached, out double committed, out double limit)
        {
            cached = ReadOne(cacheCounter);
            committed = ReadOne(commitCounter);
            limit = ReadOne(commitLimitCounter);
        }

        double ReadOne(IntPtr counter)
        {
            if (counter == IntPtr.Zero) return -1;
            try
            {
                uint type;
                FmtValue v;
                if (PdhGetFormattedCounterValue(counter, 0x00000200, out type, out v) != 0) return -1;
                if ((v.status & 0xC0000000) != 0) return -1;
                return v.value;
            }
            catch { return -1; }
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
        [DllImport("kernel32.dll")]
        static extern ulong GetTickCount64();

        public static TimeSpan Elapsed
        {
            get { return TimeSpan.FromMilliseconds(GetTickCount64()); }
        }
    }

    // Dados estaticos da RAM (tipo, velocidade, slots e modulos). Cache de 10 min.
    public static class RamInfo
    {
        static readonly object gate = new object();
        static DateTime stamp = DateTime.MinValue;
        static bool tried;
        public static string Type = "", Speed = "";
        public static int Slots = -1, UsedSlots = -1;
        public static List<RamModule> Modules = new List<RamModule>();

        public static void RefreshIfDue()
        {
            if (tried && (DateTime.UtcNow - stamp).TotalSeconds < 600) return;
            lock (gate)
            {
                if (tried && (DateTime.UtcNow - stamp).TotalSeconds < 600) return;
                tried = true; stamp = DateTime.UtcNow;
                Refresh();
            }
        }

        static void Refresh()
        {
            var mods = new List<RamModule>();
            var types = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int slots = -1;
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT BankLabel,DeviceLocator,Manufacturer,PartNumber,Capacity,Speed,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        var mod = new RamModule();
                        string bank = Convert.ToString(o["BankLabel"]).Trim();
                        string loc = Convert.ToString(o["DeviceLocator"]).Trim();
                        mod.Slot = loc.Length > 0 ? loc : bank;
                        if (bank.Length > 0 && loc.Length > 0 && bank != loc) mod.Slot = loc + " · " + bank;
                        mod.Vendor = Clean(Convert.ToString(o["Manufacturer"]));
                        mod.Part = Clean(Convert.ToString(o["PartNumber"]));
                        object cap = o["Capacity"];
                        if (cap != null) mod.SizeGB = Math.Round(Convert.ToDouble(cap) / 1073741824.0, 1);
                        double sp = 0;
                        object cs = o["ConfiguredClockSpeed"], ss = o["Speed"];
                        if (cs != null) sp = SafeDouble(cs);
                        if (sp <= 0 && ss != null) sp = SafeDouble(ss);
                        mod.Speed = sp;
                        int code = 0;
                        try { code = Convert.ToInt32(o["SMBIOSMemoryType"]); } catch { }
                        mod.Type = TypeName(code);
                        if (mods.Count == 0 || mod.Speed > 0) Speed = sp > 0 ? sp.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) : Speed;
                        if (mod.Type.Length > 0) Type = mod.Type;
                        mods.Add(mod);
                    }
                }
                using (var s = new ManagementObjectSearcher("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        if (o["MemoryDevices"] != null) { slots = Convert.ToInt32(o["MemoryDevices"]); break; }
                    }
                }
            }
            catch { }
            Modules = mods;
            UsedSlots = mods.Count;
            Slots = slots;
            if (Type.Length == 0) Type = "";
            if (Speed.Length == 0)
            {
                double best = 0;
                foreach (var mod in mods) if (mod.Speed > best) best = mod.Speed;
                if (best > 0) Speed = best.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("To Be Filled By O.E.M.", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Not Specified", StringComparison.OrdinalIgnoreCase)) return "";
            return s;
        }

        static double SafeDouble(object o) { try { return Convert.ToDouble(o); } catch { return 0; } }

        static string TypeName(int code)
        {
            switch (code)
            {
                case 18: return "DDR";
                case 19: return "DDR2";
                case 20: return "DDR2 FB-DIMM";
                case 21: return "DDR3";
                case 22: return "FBD2";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 27: return "LPDDR";
                case 28: return "LPDDR2";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
                default: return "";
            }
        }
    }

    // Discos fisicos + SMART basico via Storage Management (sem depender de ferramenta externa).
    public static class DiskSmart
    {
        static readonly object gate = new object();
        static DateTime stamp = DateTime.MinValue;
        static bool tried;
        static List<DriveStat> drives = new List<DriveStat>();

        public static void RefreshIfDue()
        {
            if (tried && (DateTime.UtcNow - stamp).TotalSeconds < 300) return;
            lock (gate)
            {
                if (tried && (DateTime.UtcNow - stamp).TotalSeconds < 300) return;
                tried = true; stamp = DateTime.UtcNow;
                Refresh();
            }
        }

        public static List<DriveStat> Snapshot() { return drives; }

        static void Refresh()
        {
            var next = new List<DriveStat>();
            try
            {
                var letters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DiskNumber,DriveLetter FROM MSFT_Partition"))
                    {
                        foreach (ManagementObject o in s.Get())
                        {
                            try
                            {
                                int disk = Convert.ToInt32(o["DiskNumber"]);
                                object dl = o["DriveLetter"];
                                if (dl == null) continue;
                                int code = Convert.ToInt32(dl);
                                if (code <= 0) continue;
                                string id = ((char)code) + ":";
                                string key = disk.ToString();
                                letters[key] = letters.ContainsKey(key) ? letters[key] + "," + id : id;
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                var win = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Index,Model,Manufacturer,SerialNumber,Size,InterfaceType,MediaType FROM Win32_DiskDrive"))
                    {
                        foreach (ManagementObject o in s.Get())
                        {
                            var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                            foreach (var p in o.Properties) d[p.Name] = p.Value;
                            string idx = Convert.ToString(d.ContainsKey("Index") ? d["Index"] : "");
                            if (idx.Length > 0) win[idx] = d;
                        }
                    }
                }
                catch { }

                using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId,FriendlyName,Manufacturer,Model,SerialNumber,Size,MediaType,BusType,HealthStatus FROM MSFT_PhysicalDisk"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        var d = new DriveStat();
                        d.Index = SafeInt(o["DeviceId"], -1);
                        d.Model = Convert.ToString(o["Model"]).Trim();
                        string friendly = Convert.ToString(o["FriendlyName"]).Trim();
                        if (d.Model.Length == 0) d.Model = friendly;
                        d.Vendor = Convert.ToString(o["Manufacturer"]).Trim();
                        d.Serial = Convert.ToString(o["SerialNumber"]).Trim();
                        d.Size = SafeLong(o["Size"]);
                        d.Media = MediaName(SafeInt(o["MediaType"], -1));
                        d.Bus = BusName(SafeInt(o["BusType"], -1));
                        d.Health = HealthName(SafeInt(o["HealthStatus"], -1));
                        string key = d.Index.ToString();
                        if (letters.ContainsKey(key)) d.Letters = letters[key];
                        if (win.ContainsKey(key))
                        {
                            var w = win[key];
                            string wm = Convert.ToString(w.ContainsKey("Model") ? w["Model"] : "").Trim();
                            string wv = Convert.ToString(w.ContainsKey("Manufacturer") ? w["Manufacturer"] : "").Trim();
                            string ws = Convert.ToString(w.ContainsKey("SerialNumber") ? w["SerialNumber"] : "").Trim();
                            if (wm.Length > 0 && d.Model.Length == 0) d.Model = wm;
                            if (wv.Length > 0) d.Vendor = wv;
                            if (ws.Length > 0 && d.Serial.Length == 0) d.Serial = ws;
                            if (d.Size <= 0) d.Size = SafeLong(w.ContainsKey("Size") ? w["Size"] : null);
                            if (d.Media.Length == 0) d.Media = MediaNameWin(Convert.ToString(w.ContainsKey("MediaType") ? w["MediaType"] : ""));
                        }
                        next.Add(d);
                    }
                }
            }
            catch { }
            drives = next;
        }

        static void ReadReliability(ManagementObject disk, DriveStat d)
        {
            if (d.Index < 0) return;
            try
            {
                foreach (ManagementObject o in disk.GetRelated("MSFT_StorageReliabilityCounter"))
                {
                    d.Temp = SafeDouble(o["Temperature"], -1);
                    d.Wear = SafeDouble(o["Wear"], -1);
                    d.PowerOn = SafeDouble(o["PowerOnHours"], -1);
                    d.ReadErrors = SafeDouble(o["ReadErrorsTotal"], -1);
                    d.WriteErrors = SafeDouble(o["WriteErrorsTotal"], -1);
                    if (d.ReadErrors < 0) d.ReadErrors = SafeDouble(o["ReadErrorsUncorrected"], -1);
                    if (d.WriteErrors < 0) d.WriteErrors = SafeDouble(o["WriteErrorsUncorrected"], -1);
                    break;
                }
            }
            catch { }
            if (d.Media == "SSD" && d.Wear >= 0) d.Life = Math.Max(0, 100 - d.Wear);
        }

        static int SafeInt(object o, int fallback) { try { return o == null ? fallback : Convert.ToInt32(o); } catch { return fallback; } }
        static long SafeLong(object o) { try { return o == null ? 0 : Convert.ToInt64(o); } catch { return 0; } }
        static double SafeDouble(object o, double fallback) { try { return o == null ? fallback : Convert.ToDouble(o); } catch { return fallback; } }

        static string MediaName(int code)
        {
            switch (code)
            {
                case 0: return "HDD";
                case 3: return "SSD";
                case 4: return "SSD";
                case 5: return "SSD";
                default: return "";
            }
        }

        static string MediaNameWin(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.IndexOf("SSD", StringComparison.OrdinalIgnoreCase) >= 0) return "SSD";
            if (s.IndexOf("Fixed", StringComparison.OrdinalIgnoreCase) >= 0) return "HDD";
            return "";
        }

        static string BusName(int code)
        {
            switch (code)
            {
                case 3: return "ATA";
                case 7: return "USB";
                case 8: return "RAID";
                case 10: return "SAS";
                case 11: return "SATA";
                case 12: return "SD";
                case 13: return "eMMC";
                case 14: return "Virtual";
                case 16: return "Storage Spaces";
                case 17: return "NVMe";
                case 18: return "SCM";
                default: return "";
            }
        }

        static string HealthName(int code)
        {
            switch (code)
            {
                case 0: return "saudável";
                case 1: return "atenção";
                case 2: return "falha";
                default: return "";
            }
        }
    }

    // Latencia e perda para o gateway local (ICMP). Nunca faz teste de velocidade externo.
    public static class PingMon
    {
        static readonly object gate = new object();
        static Thread worker;
        static string gateway = "";
        static double lastMs = -1, loss = -1;
        static readonly Queue<int> window = new Queue<int>();

        public static void Start()
        {
            if (worker != null) return;
            worker = new Thread(Loop) { IsBackground = true, Name = "snoop-ping" };
            worker.Start();
        }

        static void Loop()
        {
            Thread.Sleep(2000);
            while (true)
            {
                try
                {
                    string gw = Gateway();
                    if (gw != gateway)
                    {
                        lock (gate) { gateway = gw; window.Clear(); lastMs = -1; loss = -1; }
                    }
                    if (!string.IsNullOrEmpty(gw))
                    {
                        int rtt = -1;
                        try
                        {
                            using (var p = new Ping())
                            {
                                var r = p.Send(gw, 180);
                                if (r != null && r.Status == IPStatus.Success) rtt = (int)r.RoundtripTime;
                            }
                        }
                        catch { }
                        lock (gate)
                        {
                            window.Enqueue(rtt);
                            while (window.Count > 15) window.Dequeue();
                            if (rtt >= 0) lastMs = rtt;
                            int ok = 0;
                            foreach (int v in window) if (v >= 0) ok++;
                            loss = window.Count >= 3 ? Math.Round((window.Count - ok) * 100.0 / window.Count, 0) : -1;
                        }
                    }
                }
                catch { }
                Thread.Sleep(4000);
            }
        }

        static string Gateway()
        {
            try
            {
                NetworkInterface best = null;
                long bestSpeed = -1;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string gw = FirstGateway(ni);
                    if (gw.Length == 0) continue;
                    long sp = 0;
                    try { sp = ni.Speed; } catch { }
                    if (best == null || sp > bestSpeed) { best = ni; bestSpeed = sp; }
                }
                return best == null ? "" : FirstGateway(best);
            }
            catch { return ""; }
        }

        static string FirstGateway(NetworkInterface ni)
        {
            try
            {
                foreach (var g in ni.GetIPProperties().GatewayAddresses)
                {
                    if (g == null || g.Address == null) continue;
                    if (g.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    string s = g.Address.ToString();
                    if (s == "0.0.0.0") continue;
                    return s;
                }
            }
            catch { }
            return "";
        }

        public static void Read(out double ms, out double lossPct, out string gw)
        {
            lock (gate) { ms = lastMs; lossPct = loss; gw = gateway; }
        }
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
        public static readonly Dictionary<string, StorageLhm> StorageData = new Dictionary<string, StorageLhm>(StringComparer.OrdinalIgnoreCase);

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
                    if (map.TryGetValue("GPU clock", out v2) && v2 > 0 && m.GpuCoreMhz < 0) m.GpuCoreMhz = v2;
                    if (map.TryGetValue("Memory clock", out v2) && v2 > 0 && m.GpuMemMhz < 0) m.GpuMemMhz = v2;
                    if (map.TryGetValue("Fan speed", out v2) && v2 >= 0)
                    {
                        m.GpuFan = (int)Math.Round(v2);
                        if (m.GpuFanPct < 0) m.GpuFanPct = v2;
                    }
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
                var freshStorage = new Dictionary<string, StorageLhm>(StringComparer.OrdinalIgnoreCase);
                var coreClocks = new Dictionary<int, double>();
                double cpuBest = 0; int cpuRank = 0;
                var hardware = (System.Collections.IEnumerable)comp.GetProperty("Hardware").GetValue(lhmComputer, null);
                object tempType = Enum.Parse(lhmSensorType, "Temperature");
                foreach (object hw in hardware)
                {
                    Type ht = hw.GetType();
                    string kind = hw.GetType().GetProperty("HardwareType").GetValue(hw, null).ToString();
                    bool isStorage = kind == "Storage";
                    // SMART nos discos custa caro: atualiza a cada 30 s
                    if (!isStorage || readStorage) ht.GetMethod("Update").Invoke(hw, null);
                    string hwName = Convert.ToString(ht.GetProperty("Name").GetValue(hw, null)).Trim();
                    StorageLhm sd = null;
                    if (isStorage && readStorage && hwName.Length > 0)
                    {
                        sd = new StorageLhm();
                        freshStorage[hwName] = sd;
                    }
                    var sensors = (System.Collections.IEnumerable)ht.GetProperty("Sensors").GetValue(hw, null);
                    foreach (object s in sensors)
                    {
                        Type st = s.GetType();
                        string stype = Convert.ToString(st.GetProperty("SensorType").GetValue(s, null));
                        object val = st.GetProperty("Value").GetValue(s, null);
                        if (val == null) continue;
                        double v;
                        try { v = Convert.ToDouble(val); } catch { continue; }
                        if (double.IsNaN(v) || double.IsInfinity(v)) continue;
                        string name = Convert.ToString(st.GetProperty("Name").GetValue(s, null));

                        if (stype == "Temperature")
                        {
                            if (v <= 0 || v > 150) continue;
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
                            else if (isStorage)
                            {
                                if (sd != null) { if (v > sd.Temp) sd.Temp = v; }
                            }
                            else if (kind.StartsWith("Gpu"))
                            {
                                bool hot = name.IndexOf("Hot", StringComparison.OrdinalIgnoreCase) >= 0;
                                bool mem = name.IndexOf("Memory", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           name.IndexOf("VRAM", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (hot) { if (v > m.GpuHot) m.GpuHot = v; }
                                else if (mem) { if (v > m.GpuMemTemp) m.GpuMemTemp = v; }
                                else if (name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (m.GpuTemp <= 0 || v < m.GpuTemp) m.GpuTemp = v; }
                            }
                            continue;
                        }

                        if (isStorage)
                        {
                            if (sd == null) continue;
                            if (stype == "Level" && name.IndexOf("Life", StringComparison.OrdinalIgnoreCase) >= 0) sd.Life = v;
                            else if (stype == "Data" && name.IndexOf("Data Read", StringComparison.OrdinalIgnoreCase) >= 0) sd.DataRead = v;
                            else if (stype == "Data" && name.IndexOf("Data Written", StringComparison.OrdinalIgnoreCase) >= 0) sd.DataWritten = v;
                            else if (stype == "Factor" && name.IndexOf("Power On Hours", StringComparison.OrdinalIgnoreCase) >= 0) sd.PowerOn = v;
                            else if (stype == "Factor" && name.IndexOf("Power On Count", StringComparison.OrdinalIgnoreCase) >= 0) sd.PowerOnCount = v;
                            else if (stype == "Load" && name.IndexOf("Used Space", StringComparison.OrdinalIgnoreCase) >= 0) sd.UsedPct = v;
                            else if (stype == "Data" && name.IndexOf("Free Space", StringComparison.OrdinalIgnoreCase) >= 0) sd.FreeGB = v;
                            else if (stype == "Data" && name.IndexOf("Total Space", StringComparison.OrdinalIgnoreCase) >= 0) sd.TotalGB = v;
                            else if (stype == "Load" && name.IndexOf("Read Activity", StringComparison.OrdinalIgnoreCase) >= 0) sd.ReadActivity = v;
                            else if (stype == "Load" && name.IndexOf("Write Activity", StringComparison.OrdinalIgnoreCase) >= 0) sd.WriteActivity = v;
                            continue;
                        }

                        if (kind == "Cpu")
                        {
                            if (stype == "Clock")
                            {
                                int idx = CoreIndex(name);
                                if (idx >= 0 && v > 0) coreClocks[idx] = v;
                                else if (name.IndexOf("Average", StringComparison.OrdinalIgnoreCase) >= 0 && v > 0 && m.CpuMhz <= 0) m.CpuMhz = v;
                            }
                            else if (stype == "Power" && name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0) m.CpuPower = v;
                            else if (stype == "Voltage")
                            {
                                if (name.IndexOf("SVI2", StringComparison.OrdinalIgnoreCase) >= 0) m.CpuVolt = v;
                                else if (m.CpuVolt < 0 && name.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0) m.CpuVolt = v;
                            }
                            continue;
                        }

                        if (kind.StartsWith("Gpu"))
                        {
                            if (stype == "Load" && name.IndexOf("GPU Core", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                if (m.GpuPercent < 0) m.GpuPercent = Math.Min(100, v);
                            }
                            else if (stype == "Clock" && name.IndexOf("GPU Core", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuCoreMhz = v;
                            else if (stype == "Clock" && name.IndexOf("GPU Memory", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuMemMhz = v;
                            else if (stype == "Power" && name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuPower = v;
                            else if (stype == "Power" && m.GpuPower < 0 && name.IndexOf("GPU Core", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuPower = v;
                            else if (stype == "Voltage" && name.IndexOf("GPU Core", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuVolt = v;
                            else if (stype == "Fan" && name.IndexOf("GPU Fan", StringComparison.OrdinalIgnoreCase) >= 0) { m.GpuFanRpm = v; if (v >= 0) m.GpuFan = (int)Math.Round(v); }
                            else if (stype == "Control" && name.IndexOf("GPU Fan", StringComparison.OrdinalIgnoreCase) >= 0) m.GpuFanPct = v;
                            else if (stype == "SmallData" || stype == "Data")
                            {
                                if (name.IndexOf("GPU Memory Total", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (v > 0) m.GpuMemTotal = v; }
                                else if (name.IndexOf("GPU Memory Used", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (v >= 0) m.GpuMemUsed = v; }
                                else if (name.IndexOf("GPU Memory Free", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (v >= 0) m.GpuMemFree = v; }
                                else if (name.IndexOf("D3D Dedicated Memory Total", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (m.GpuMemTotal <= 0 && v > 0) m.GpuMemTotal = v; }
                                else if (name.IndexOf("D3D Dedicated Memory Used", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (m.GpuMemUsed < 0 && v >= 0) m.GpuMemUsed = v; }
                                else if (name.IndexOf("D3D Dedicated Memory Free", StringComparison.OrdinalIgnoreCase) >= 0)
                                { if (m.GpuMemFree < 0 && v >= 0) m.GpuMemFree = v; }
                            }
                        }
                    }
                }
                if (readStorage)
                {
                    DiskTemps.Clear();
                    foreach (var kv in freshStorage)
                    {
                        if (kv.Value.Temp > 0) DiskTemps[kv.Key] = kv.Value.Temp;
                    }
                    StorageData.Clear();
                    foreach (var kv in freshStorage) StorageData[kv.Key] = kv.Value;
                }
                if (coreClocks.Count > 0 && (m.CoreMhz == null || m.CoreMhz.Length == 0))
                {
                    int max = 0;
                    foreach (var kv in coreClocks) if (kv.Key > max) max = kv.Key;
                    var arr = new double[max + 1];
                    for (int i = 0; i < arr.Length; i++) { double c; arr[i] = coreClocks.TryGetValue(i, out c) ? c : 0; }
                    m.CoreMhz = arr;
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

        static int CoreIndex(string name)
        {
            try
            {
                int i = name.IndexOf("Core #", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return -1;
                int n = 0;
                for (int j = i + 6; j < name.Length && char.IsDigit(name[j]); j++) n = n * 10 + (name[j] - '0');
                return n > 0 ? n - 1 : -1;
            }
            catch { return -1; }
        }

        static DateTime lhmRetry = DateTime.MinValue;

        public static void Read(Metrics m)
        {
            m.CpuTemp = m.GpuTemp = m.GpuHot = m.CpuPower = m.GpuPower = -1;
            m.CpuVolt = m.GpuVolt = m.GpuMemTemp = -1;
            m.GpuCoreMhz = m.GpuMemMhz = m.GpuMemUsed = m.GpuMemFree = m.GpuMemTotal = -1;
            m.GpuFanRpm = m.GpuFanPct = -1;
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

    // ETAPA 13: vigia simples da thread da interface. O timer da bandeja bate a
    // cada 2 s; se uma coleta bloqueasse a UI, o atraso apareceria aqui.
    public static class UiHealth
    {
        static long last = Stopwatch.GetTimestamp();
        static int lastLag;
        static int maxLag;
        public static int LastLag { get { return lastLag; } }
        public static int MaxLag { get { return maxLag; } }
        public static void Beat(int expectedMs)
        {
            long now = Stopwatch.GetTimestamp();
            double elapsed = (now - last) * 1000.0 / Stopwatch.Frequency;
            last = now;
            int lag = (int)Math.Max(0, elapsed - expectedMs);
            lastLag = lag;
            if (lag > maxLag) maxLag = lag;
        }
    }

    public class HistPoint
    {
        public long T;
        public double CpuPct, CpuMhz, CpuTemp, CpuPower, CpuVolt;
        public double GpuPct, GpuTemp, GpuHot, GpuMemTemp, GpuCore, GpuMemClk, GpuPower, GpuVolt, GpuFanPct, GpuFanRpm, GpuVram;
        public double MemPct, MemUsedMb, MemFreeMb, MemCacheMb, MemCommitMb;
        public double DiskRead, DiskWrite, DiskFill, DiskTemp;
        public double NetDown, NetUp, NetPing, NetLoss;
    }

    // Histórico bruto de 24 h, em memória, uma amostra por segundo.
    // ETAPA 13: limite duplo (tempo e quantidade) com cabeça móvel, sem RemoveAt(0)
    // por amostra. A memória fica limitada mesmo se o relógio do sistema recuar.
    public class HistoryStore
    {
        public const int KeepMs = 86400000;
        public const int MaxPoints = 86400;
        readonly object sync = new object();
        readonly List<HistPoint> pts = new List<HistPoint>();
        int head;

        public void Add(Metrics m, long t)
        {
            var p = new HistPoint();
            p.T = t;
            p.CpuPct = m.CpuTotal;
            p.CpuMhz = m.CpuMhz;
            p.CpuTemp = m.CpuTemp;
            p.CpuPower = m.CpuPower;
            p.CpuVolt = m.CpuVolt;
            p.GpuPct = m.GpuPercent;
            p.GpuTemp = m.GpuTemp;
            p.GpuHot = m.GpuHot;
            p.GpuMemTemp = m.GpuMemTemp;
            p.GpuCore = m.GpuCoreMhz;
            p.GpuMemClk = m.GpuMemMhz;
            p.GpuPower = m.GpuPower;
            p.GpuVolt = m.GpuVolt;
            p.GpuFanPct = m.GpuFanPct;
            p.GpuFanRpm = m.GpuFanRpm;
            p.GpuVram = m.GpuMemUsed;
            p.MemPct = m.MemPercent;
            p.MemUsedMb = m.MemUsed / 1048576.0;
            p.MemFreeMb = m.MemFree / 1048576.0;
            p.MemCacheMb = m.MemCached / 1048576.0;
            p.MemCommitMb = m.MemCommitted / 1048576.0;
            p.DiskRead = m.DiskRead;
            p.DiskWrite = m.DiskWrite;
            p.NetDown = m.NetDown;
            p.NetUp = m.NetUp;
            p.NetPing = m.NetPing;
            p.NetLoss = m.NetLoss;
            double fill = 0, temp = 0;
            if (m.Disks != null)
            {
                foreach (var d in m.Disks)
                {
                    if (d.Total > 0)
                    {
                        double f = (1.0 - (double)d.Free / d.Total) * 100.0;
                        if (f > fill) fill = f;
                    }
                    if (d.Temp > temp) temp = d.Temp;
                }
            }
            p.DiskFill = fill;
            p.DiskTemp = temp > 0 ? temp : -1;

            lock (sync)
            {
                if (pts.Count > 0 && p.T <= pts[pts.Count - 1].T) p.T = pts[pts.Count - 1].T + 1;
                pts.Add(p);
                long cut = p.T - KeepMs;
                while (head < pts.Count && pts[head].T < cut) head++;
                int live = pts.Count - head;
                if (live > MaxPoints) head += live - MaxPoints;
                // compacta raramente, em bloco, para não pagar O(n) a cada segundo
                if (head >= 2048)
                {
                    pts.RemoveRange(0, head);
                    head = 0;
                }
            }
        }

        public HistPoint[] Snapshot()
        {
            lock (sync)
            {
                int n = pts.Count - head;
                var arr = new HistPoint[n];
                if (n > 0) pts.CopyTo(head, arr, 0, n);
                return arr;
            }
        }

        public int Count { get { lock (sync) return pts.Count - head; } }
        public int Capacity { get { return MaxPoints; } }
    }

    public class Sampler
    {
        public Metrics Last = new Metrics();
        public long LastAt;
        public readonly HistoryStore History = new HistoryStore();
        public readonly LocalHistory Local = new LocalHistory();
        public List<double> MemHist = new List<double>();
        public List<double> GpuHist = new List<double>();
        public List<double> NetHist = new List<double>();
        public List<double> CpuHist = new List<double>();
        public List<double> CpuTempHist = new List<double>();
        public List<double> GpuTempHist = new List<double>();
        // ETAPA 13: leitura consistente de Last + listas sem bloquear a UI
        public readonly object Sync = new object();
        readonly PdhCounter pdh = new PdhCounter();
        Dictionary<int, TimeSpan> prevProc = new Dictionary<int, TimeSpan>();
        Dictionary<int, ProcMeta> procMeta = new Dictionary<int, ProcMeta>();
        DateTime prevProcAt = DateTime.MinValue;
        long sampleCount;
        int lastDurationMs;
        int stageFailures;
        readonly Dictionary<string, int> stageErrorCount = new Dictionary<string, int>();
        string lastStageError = "";
        Thread worker;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        volatile bool stopping;
        volatile int intervalMs = 1000;
        int workerAlive;
        ulong prevRx, prevTx;
        DateTime prevNet = DateTime.UtcNow;
        string gpuName = "";
        double peakDown, peakUp;
        double cpuTempMax = -1, gpuTempMax = -1;
        double cpuMhzMin = double.MaxValue, cpuMhzMax;
        int cpuPhys, cpuThreads;

        public Sampler()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed FROM Win32_Processor"))
                {
                    foreach (ManagementObject o in s.Get())
                    {
                        if (o["NumberOfCores"] != null) cpuPhys += Convert.ToInt32(o["NumberOfCores"]);
                        if (o["NumberOfLogicalProcessors"] != null) cpuThreads += Convert.ToInt32(o["NumberOfLogicalProcessors"]);
                    }
                }
            }
            catch { }
            if (cpuThreads <= 0) cpuThreads = Environment.ProcessorCount;
            if (cpuPhys <= 0) cpuPhys = cpuThreads;
            RamInfo.RefreshIfDue();
            DiskSmart.RefreshIfDue();
            PingMon.Start();
        }

        public bool WorkerAlive { get { return Thread.VolatileRead(ref workerAlive) == 1; } }
        public int IntervalMs { get { return intervalMs; } }
        public int LastDurationMs { get { return Interlocked.CompareExchange(ref lastDurationMs, 0, 0); } }
        public long SampleCount { get { return Interlocked.Read(ref sampleCount); } }
        public int StageFailures { get { return Interlocked.CompareExchange(ref stageFailures, 0, 0); } }

        // ETAPA 13: a coleta sai da thread da interface. Um único worker é criado
        // sob demanda e encerrado no exit; o intervalo pode mudar sem reiniciar.
        public void Start()
        {
            if (worker != null)
            {
                if (!stopping) return;
                worker = null;
            }
            stopping = false;
            int ms = AppSettings.CollectMs;
            if (ms < 250) ms = 250;
            if (ms > 60000) ms = 60000;
            intervalMs = ms;
            Interlocked.Exchange(ref workerAlive, 1);
            worker = new Thread(Loop);
            worker.IsBackground = true;
            worker.Name = "snoop-sample";
            worker.Priority = ThreadPriority.BelowNormal;
            try { worker.Start(); }
            catch { Interlocked.Exchange(ref workerAlive, 0); worker = null; throw; }
        }

        public void SetInterval(int ms)
        {
            if (ms < 250) ms = 250;
            if (ms > 60000) ms = 60000;
            bool changed = Math.Abs(ms - intervalMs) >= 50;
            intervalMs = ms;
            if (changed) wake.Set();
        }

        public void Stop()
        {
            stopping = true;
            wake.Set();
            var t = worker;
            if (t != null)
            {
                try { if (!t.Join(2500)) t.Join(1000); }
                catch { }
                worker = null;
            }
            Interlocked.Exchange(ref workerAlive, 0);
        }

        void Loop()
        {
            try
            {
                while (!stopping)
                {
                    // espera em fatias curtas: Stop e SetInterval reagem rápido
                    int wait = intervalMs;
                    int slept = 0;
                    while (!stopping && slept < wait)
                    {
                        int chunk = Math.Min(250, wait - slept);
                        wake.WaitOne(chunk);
                        if (intervalMs != wait) break;
                        slept += chunk;
                    }
                    if (stopping) break;
                    try { Sample(); }
                    catch (Exception ex)
                    {
                        // uma falha inesperada não encerra o monitoramento
                        RecordStage("amostra", ex);
                        Thread.Sleep(500);
                    }
                }
            }
            finally
            {
                Interlocked.Exchange(ref workerAlive, 0);
            }
        }

        void RecordStage(string name, Exception ex)
        {
            lock (stageErrorCount)
            {
                int n = 0;
                stageErrorCount.TryGetValue(name, out n);
                stageErrorCount[name] = n + 1;
                lastStageError = name + ": " + ex.Message;
            }
            Interlocked.Increment(ref stageFailures);
        }

        void Stage(string name, Action body)
        {
            try { body(); }
            catch (Exception ex) { RecordStage(name, ex); }
        }

        public string PerfJson()
        {
            long at = Interlocked.Read(ref LastAt);
            long age = at > 0 ? Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - at) : -1;
            var sb = new StringBuilder();
            sb.Append("{\"worker\":").Append(WorkerAlive ? "true" : "false");
            sb.Append(",\"intervalMs\":").Append(intervalMs);
            sb.Append(",\"samples\":").Append(SampleCount);
            sb.Append(",\"lastMs\":").Append(LastDurationMs);
            sb.Append(",\"ageMs\":").Append(age);
            sb.Append(",\"failures\":").Append(StageFailures);
            sb.Append(",\"history\":{\"points\":").Append(History.Count);
            sb.Append(",\"capacity\":").Append(History.Capacity).Append("}");
            sb.Append(",\"ui\":{\"lagMs\":").Append(UiHealth.LastLag).Append(",\"maxMs\":").Append(UiHealth.MaxLag).Append("}");
            sb.Append(",\"gc\":").Append(GC.GetTotalMemory(false));
            try
            {
                using (var p = Process.GetCurrentProcess())
                {
                    p.Refresh();
                    sb.Append(",\"workingSet\":").Append(p.WorkingSet64);
                    sb.Append(",\"privateBytes\":").Append(p.PrivateMemorySize64);
                    sb.Append(",\"threads\":").Append(p.Threads.Count);
                    sb.Append(",\"handles\":").Append(p.HandleCount);
                }
            }
            catch { }
            lock (stageErrorCount)
            {
                sb.Append(",\"lastError\":\"").Append(JsonEsc(lastStageError)).Append("\"");
                sb.Append(",\"stageErrors\":{");
                bool first = true;
                foreach (var kv in stageErrorCount)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('"').Append(JsonEsc(kv.Key)).Append("\":").Append(kv.Value);
                }
                sb.Append("}");
            }
            sb.Append('}');
            return sb.ToString();
        }

        static string JsonEsc(string s)
        {
            if (String.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        public void Sample()
        {
            var sw = Stopwatch.StartNew();
            var m = new Metrics();
            m.Uptime = UpTime.Elapsed.TotalSeconds;
            m.CpuPhys = cpuPhys; m.CpuThreads = cpuThreads;

            // ETAPA 13: cada família de sensores tem seu próprio try/catch.
            // Um disco, uma placa ou uma consulta WMI que falhe não apaga as demais.
            Stage("cpu", delegate
            {
                pdh.Collect();
                double total;
                m.Cores = pdh.ReadCpu(out total);
                m.CpuTotal = total;
                m.GpuPercent = pdh.ReadGpu();
                m.CpuMhz = pdh.ReadMhz();
                m.CpuBaseMhz = pdh.BaseMhz;
                double coreAvg;
                var cm = pdh.ReadCoreMhz(out coreAvg);
                if (cm.Length > 0) m.CoreMhz = cm;
                if (m.CpuMhz <= 0 && coreAvg > 0) { m.CpuMhz = coreAvg; m.CpuMhzEst = true; }
                double min = double.MaxValue, max = 0;
                if (m.CpuMhz > 0) { min = m.CpuMhz; max = m.CpuMhz; }
                if (m.CoreMhz != null) foreach (var v in m.CoreMhz) if (v > 0) { if (v < min) min = v; if (v > max) max = v; }
                if (min != double.MaxValue && min > 0)
                {
                    if (min < cpuMhzMin) cpuMhzMin = min;
                    if (max > cpuMhzMax) cpuMhzMax = max;
                }
                m.CpuMhzMin = cpuMhzMin == double.MaxValue ? 0 : cpuMhzMin;
                m.CpuMhzMax = cpuMhzMax;
            });

            Stage("memoria", delegate
            {
                ulong totalRam, availRam;
                MemInfo.Read(out totalRam, out availRam);
                m.MemTotal = totalRam; m.MemUsed = totalRam - availRam; m.MemFree = availRam;
                m.MemPercent = totalRam > 0 ? m.MemUsed * 100.0 / m.MemTotal : 0;
                pdh.ReadMemory(out m.MemCached, out m.MemCommitted, out m.MemCommitLimit);
                RamInfo.RefreshIfDue();
                m.MemType = RamInfo.Type; m.MemSpeed = RamInfo.Speed;
                m.MemSlots = RamInfo.Slots; m.MemUsedSlots = RamInfo.UsedSlots;
                m.MemModules = RamInfo.Modules;
            });

            Stage("rede", delegate
            {
                var ni = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                                x.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .OrderByDescending(x => SafeSpeed(x))
                    .FirstOrDefault();
                if (ni != null)
                {
                    m.NetIface = ni.Name;
                    m.NetType = IfaceType(ni.NetworkInterfaceType);
                    m.NetIp = FirstIpv4(ni);
                    m.NetMac = MacText(ni.GetPhysicalAddress());
                    m.NetLink = SafeSpeed(ni) / 1000000.0;
                    var st = ni.GetIPStatistics();
                    var now = DateTime.UtcNow;
                    double secs = Math.Max(0.2, (now - prevNet).TotalSeconds);
                    ulong rx = (ulong)st.BytesReceived, tx = (ulong)st.BytesSent;
                    m.NetTotalRx = rx; m.NetTotalTx = tx;
                    if (prevRx > 0)
                    {
                        m.NetDown = (rx >= prevRx ? rx - prevRx : 0) / secs;
                        m.NetUp = (tx >= prevTx ? tx - prevTx : 0) / secs;
                    }
                    if (m.NetDown > peakDown) peakDown = m.NetDown;
                    if (m.NetUp > peakUp) peakUp = m.NetUp;
                    prevRx = rx; prevTx = tx; prevNet = now;
                }
                m.NetMaxDown = peakDown; m.NetMaxUp = peakUp;
                double pingMs, pingLoss;
                string gateway;
                PingMon.Read(out pingMs, out pingLoss, out gateway);
                m.NetPing = pingMs; m.NetLoss = pingLoss; m.NetGateway = gateway;
            });

            Stage("temperaturas", delegate
            {
                Temps.Read(m);
                if (m.CpuTemp > cpuTempMax) cpuTempMax = m.CpuTemp;
                if (m.GpuTemp > gpuTempMax) gpuTempMax = m.GpuTemp;
                m.CpuTempMax = cpuTempMax; m.GpuTempMax = gpuTempMax;
            });

            Stage("discos", delegate
            {
                pdh.ReadDiskIo(out m.DiskRead, out m.DiskWrite);
                m.Disks = Disks.Read();
                m.Drives = DiskSmart.Snapshot();
                Disks.FillDrives(m.Drives);
                var sys = m.Disks.FirstOrDefault(x => string.Equals(x.Id, SysInfo.SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? m.Disks.FirstOrDefault();
                if (sys != null)
                {
                    m.DiskName = sys.Id + " " + sys.Label;
                    m.DiskTotal = sys.Total; m.DiskUsed = sys.Total - sys.Free;
                }
            });

            Stage("gpu", delegate
            {
                if (string.IsNullOrEmpty(gpuName)) gpuName = QueryGpuName();
                m.GpuName = gpuName;
                m.GpuItems = pdh.GpuItemCount;
                m.GpuTop = pdh.GpuTopName; m.GpuTopValue = pdh.GpuTopValue;
            });

            Stage("processos", delegate
            {
                m.Processes = CaptureProcesses(m.MemTotal);
                m.Top = TopFromProcesses(m.Processes);
                PdhDebug.Value = pdh.Debug;
            });

            m.SampleMs = sw.Elapsed.TotalMilliseconds;
            long at = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long seq = Interlocked.Increment(ref sampleCount);
            bool first = seq == 1;
            Interlocked.Exchange(ref lastDurationMs, m.SampleMs > int.MaxValue ? int.MaxValue : (int)m.SampleMs);
            lock (Sync)
            {
                Last = m;
                LastAt = at;
                if (!first)
                {
                    Push(CpuHist, m.CpuTotal); Push(MemHist, m.MemPercent);
                    Push(GpuHist, m.GpuPercent < 0 ? 0 : m.GpuPercent);
                    Push(NetHist, m.NetDown + m.NetUp);
                    if (m.CpuTemp > 0) Push(CpuTempHist, m.CpuTemp);
                    if (m.GpuTemp > 0) Push(GpuTempHist, m.GpuTemp);
                }
            }

            try { SensorHub.Publish(m, at, AppSettings.CollectMs, first); }
            catch (Exception ex) { RecordStage("sensores", ex); }
            try { History.Add(m, at); }
            catch (Exception ex) { RecordStage("historico", ex); }
            try { Local.Add(m, at); }
            catch (Exception ex) { RecordStage("historico-local", ex); }
        }

        static long SafeSpeed(NetworkInterface ni) { try { return ni.Speed; } catch { return 0; } }

        static string IfaceType(NetworkInterfaceType t)
        {
            switch (t)
            {
                case NetworkInterfaceType.Ethernet:
                case NetworkInterfaceType.GigabitEthernet:
                case NetworkInterfaceType.FastEthernetT:
                    return "Ethernet";
                case NetworkInterfaceType.Wireless80211:
                    return "Wi-Fi";
                default:
                    return t.ToString();
            }
        }

        static string FirstIpv4(NetworkInterface ni)
        {
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        return ua.Address.ToString();
            }
            catch { }
            return "";
        }

        static string MacText(PhysicalAddress a)
        {
            try
            {
                if (a == null) return "";
                var b = a.GetAddressBytes();
                if (b == null || b.Length == 0) return "";
                var sb = new StringBuilder();
                for (int i = 0; i < b.Length; i++) { if (i > 0) sb.Append(':'); sb.Append(b[i].ToString("X2")); }
                return sb.ToString();
            }
            catch { return ""; }
        }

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

        class ProcMeta
        {
            public string Name = "";
            public DateTime Start = DateTime.MinValue;
        }

        class TopAgg
        {
            public string Name = "";
            public double Cpu;
            public long Mem;
        }

        // Le uma vez por amostra, calcula CPU pelo intervalo real e devolve a lista
        // completa por PID. Nada e encerrado: a leitura e somente diagnostica.
        List<ProcSample> CaptureProcesses(double totalRam)
        {
            var list = new List<ProcSample>();
            var nextPrev = new Dictionary<int, TimeSpan>();
            var nextMeta = new Dictionary<int, ProcMeta>();
            DateTime nowAt = DateTime.UtcNow;
            double elapsed = prevProcAt == DateTime.MinValue ? 0 : Math.Max(0.2, (nowAt - prevProcAt).TotalSeconds);
            int cores = Math.Max(1, Environment.ProcessorCount);
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    int pid = -1;
                    string name = "";
                    try
                    {
                        pid = p.Id;
                        try { name = p.ProcessName; } catch { }
                        if (string.IsNullOrEmpty(name)) name = "processo " + pid;

                        var item = new ProcSample();
                        item.Pid = pid;
                        item.Name = name;

                        try
                        {
                            TimeSpan t = p.TotalProcessorTime;
                            nextPrev[pid] = t;
                            TimeSpan before;
                            if (prevProc.TryGetValue(pid, out before) && elapsed > 0)
                            {
                                double ms = (t - before).TotalMilliseconds;
                                item.Cpu = Math.Max(0, Math.Min(100, ms / (elapsed * 1000.0 * cores) * 100.0));
                            }
                        }
                        catch { }

                        try
                        {
                            long ws = p.WorkingSet64;
                            item.Mem = ws;
                            item.MemPct = totalRam > 0 ? ws * 100.0 / totalRam : -1;
                        }
                        catch { }

                        ProcMeta meta;
                        if (!procMeta.TryGetValue(pid, out meta) || !string.Equals(meta.Name, name, StringComparison.OrdinalIgnoreCase))
                        {
                            meta = new ProcMeta();
                            meta.Name = name;
                            try { meta.Start = p.StartTime; } catch { }
                        }
                        nextMeta[pid] = meta;
                        if (meta.Start != DateTime.MinValue)
                        {
                            double sec = (DateTime.Now - meta.Start).TotalSeconds;
                            if (sec >= 0) item.Runtime = sec;
                        }

                        try { item.Session = p.SessionId; } catch { }
                        list.Add(item);
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
            }
            catch { }
            prevProc = nextPrev;
            procMeta = nextMeta;
            prevProcAt = nowAt;
            return list.OrderByDescending(x => x.Cpu).ThenByDescending(x => x.Mem).ToList();
        }

        List<string[]> TopFromProcesses(List<ProcSample> procs)
        {
            var groups = new Dictionary<string, TopAgg>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in procs)
            {
                TopAgg g;
                if (!groups.TryGetValue(p.Name, out g)) { g = new TopAgg(); g.Name = p.Name; groups[p.Name] = g; }
                if (p.Cpu > 0) g.Cpu += p.Cpu;
                if (p.Mem > g.Mem) g.Mem = (long)p.Mem;
            }
            return groups.Values.Where(g => g.Cpu > 0)
                .OrderByDescending(g => g.Cpu).Take(8)
                .Select(g => new string[] {
                    g.Name,
                    Math.Min(100, g.Cpu).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                    g.Mem.ToString(System.Globalization.CultureInfo.InvariantCulture)
                })
                .ToList();
        }
    }

    public class HttpServer
    {
        // ETAPA 12: o painel so carrega recursos deste PC. Nada de CDN, fonte
        // externa, script remoto ou iframe. A politica vale para toda resposta.
        public const string Csp = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; connect-src 'self'; media-src 'self'; font-src 'self' data:; object-src 'none'; frame-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        readonly Sampler sampler;
        readonly int port;
        HttpListener listener;
        public string LastError = "";
        public int LastErrorCode = 0;
        public HttpServer(Sampler s, int p) { sampler = s; port = p; try { ExportStore.Init(s.Local.Dir); } catch { } }

        string boundMode = "";
        List<string> boundIps = new List<string>();
        volatile bool loopAlive;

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
                LastErrorCode = 0;
                loopAlive = true;
                var t = new Thread(() => Loop(l)) { IsBackground = true };
                t.Start();
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                var he = ex as HttpListenerException;
                LastErrorCode = he != null ? he.ErrorCode : 0;
                listener = null;
                try { AppSettings.Log("escuta: falha ao abrir (" + mode + "): " + ex.Message); } catch { }
                return false;
            }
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
            if (listener == null || !loopAlive)
            {
                AppSettings.Log("escuta: reiniciada (porta sem resposta)");
                Start();
                return;
            }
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

        static void SendJson(HttpListenerContext ctx, string json) { SendJson(ctx, json, 200); }

        static void SendJson(HttpListenerContext ctx, string json, int status)
        {
            ctx.Response.StatusCode = status;
            byte[] data = Encoding.UTF8.GetBytes(json ?? "{}");
            ctx.Response.ContentType = "application/json; charset=utf-8";
            ctx.Response.Headers["Cache-Control"] = "no-store";
            Secure(ctx);
            ctx.Response.OutputStream.Write(data, 0, data.Length);
        }

        // cabecalhos de seguranca: o painel roda isolado nesta rede, sem
        // permissao de abrir nada externo.
        static void Secure(HttpListenerContext ctx)
        {
            try { ctx.Response.Headers["Content-Security-Policy"] = Csp; } catch { }
            try { ctx.Response.Headers["X-Content-Type-Options"] = "nosniff"; } catch { }
            try { ctx.Response.Headers["Referrer-Policy"] = "no-referrer"; } catch { }
            try { ctx.Response.Headers["Permissions-Policy"] = "geolocation=(), camera=(), microphone=()"; } catch { }
        }

        static Dictionary<string, string> ParseForm(string body)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(body)) return d;
            foreach (string part in body.Split('&'))
            {
                if (part.Length == 0) continue;
                int p = part.IndexOf('=');
                string k = p >= 0 ? part.Substring(0, p) : part;
                string v = p >= 0 ? part.Substring(p + 1) : "";
                try
                {
                    k = Uri.UnescapeDataString(k.Replace("+", " "));
                    v = Uri.UnescapeDataString(v.Replace("+", " "));
                }
                catch { }
                d[k] = v;
            }
            return d;
        }

        static string ReadBody(HttpListenerContext ctx, int max)
        {
            using (var rd = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
            {
                string body = rd.ReadToEnd();
                if (body.Length > max) body = body.Substring(0, max);
                return body;
            }
        }
        // os endpoints de exportacao so respondem para este PC e para a rede local
        static bool LocalOnly(HttpListenerContext ctx)
        {
            try
            {
                if (ctx.Request.IsLocal) return true;
                var ep = ctx.Request.RemoteEndPoint;
                if (ep == null) return false;
                IPAddress ip = ep.Address;
                if (ip == null) return false;
                if (IPAddress.IsLoopback(ip)) return true;
                if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                {
                    byte[] b = ip.GetAddressBytes();
                    if (b[0] == 10) return true;
                    if (b[0] == 192 && b[1] == 168) return true;
                    if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
                }
                if (ip.IsIPv6LinkLocal) return true;
            }
            catch { }
            return false;
        }

        static byte[] Utf8Bom(string s)
        {
            byte[] body = Encoding.UTF8.GetBytes(s ?? "");
            byte[] pre = Encoding.UTF8.GetPreamble();
            byte[] all = new byte[pre.Length + body.Length];
            Buffer.BlockCopy(pre, 0, all, 0, pre.Length);
            Buffer.BlockCopy(body, 0, all, pre.Length, body.Length);
            return all;
        }

        string RawExport(string what, long from, long to, string baseName)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            int retention = 7;
            try { retention = sampler.Local.RetentionDays; } catch { }
            if (retention < 1) retention = 1;
            if (to <= 0 || to > now) to = now;
            long earliest = now - retention * 86400000L;
            if (from <= 0) from = earliest;
            if (from < earliest) from = earliest;
            if (from >= to) from = Math.Max(earliest, to - 3600000L);
            if (what.Length == 0) what = "sensores";
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"from\":").Append(from).Append(",\"to\":").Append(to).Append(",\"files\":[");
            bool first = true;
            if (what.IndexOf("sensores", StringComparison.Ordinal) >= 0)
            {
                int rows = 0;
                string csv = "";
                try { csv = sampler.Local.MetricsCsv(from, to, out rows); } catch { }
                string res = ExportStore.SaveJson(baseName + "-sensores", "csv", Utf8Bom(csv));
                sb.Append(first ? "" : ",").Append(WithRows(res, rows));
                first = false;
            }
            if (what.IndexOf("alertas", StringComparison.Ordinal) >= 0)
            {
                int rows = 0;
                string csv = "";
                try { csv = sampler.Local.AlertsCsv(from, to, out rows); } catch { }
                string res = ExportStore.SaveJson(baseName + "-alertas", "csv", Utf8Bom(csv));
                sb.Append(first ? "" : ",").Append(WithRows(res, rows));
                first = false;
            }
            sb.Append("]}");
            return sb.ToString();
        }

        // injeta a contagem de linhas no retorno do SaveJson
        static string WithRows(string json, int rows)
        {
            if (json == null) json = "{\"ok\":false}";
            if (rows <= 0) return json;
            int p = json.LastIndexOf('}');
            if (p < 0) return json;
            return json.Substring(0, p) + ",\"rows\":" + rows.ToString(CultureInfo.InvariantCulture) + "}";
        }

        void Loop(HttpListener l)
        {
            var root = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "www");
            while (true)
            {
                HttpListenerContext ctx;
                try { ctx = l.GetContext(); }
                catch (Exception ex)
                {
                    loopAlive = false;
                    try { AppSettings.Log("escuta parou: " + ex.GetType().Name + " · " + ex.Message); } catch { }
                    return;
                }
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
                            Secure(ctx);
                            ctx.Response.OutputStream.Write(data, 0, data.Length);
                        }
                        else if (path == "/api/system")
                        {
                            byte[] data = Encoding.UTF8.GetBytes(SystemApi.ToJson(sampler));
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            Secure(ctx);
                            ctx.Response.OutputStream.Write(data, 0, data.Length);
                        }
                        else if (path == "/api/sensors")
                        {
                            SendJson(ctx, SensorHub.ToJson());
                        }
                        else if (path == "/api/integrity")
                        {
                            SendJson(ctx, Integrity.CheckJson());
                        }
                        else if (path == "/api/perf")
                        {
                            SendJson(ctx, sampler.PerfJson());
                        }
                        else if (path == "/api/processes")
                        {
                            byte[] data = Encoding.UTF8.GetBytes(ProcessApi.ToJson(sampler));
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            Secure(ctx);
                            ctx.Response.OutputStream.Write(data, 0, data.Length);
                        }
                        else if (path == "/api/history")
                        {
                            int range = 60;
                            int.TryParse(ctx.Request.QueryString["range"] ?? "", out range);
                            range = HistoryApi.ClampRange(range);
                            string series = ctx.Request.QueryString["series"] ?? "";
                            byte[] data = Encoding.UTF8.GetBytes(HistoryApi.ToJson(sampler.History, range, series));
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.Headers["Cache-Control"] = "no-store";
                            Secure(ctx);
                            ctx.Response.OutputStream.Write(data, 0, data.Length);
                        }
                        else if (path == "/api/local/status")
                        {
                            SendJson(ctx, sampler.Local.StatusJson());
                        }
                        else if (path == "/api/local/history")
                        {
                            int days = 7;
                            int.TryParse(ctx.Request.QueryString["days"] ?? "", out days);
                            long from = 0, to = 0;
                            long.TryParse(ctx.Request.QueryString["from"] ?? "", out from);
                            long.TryParse(ctx.Request.QueryString["to"] ?? "", out to);
                            string cmp = (ctx.Request.QueryString["compare"] ?? "").ToLowerInvariant();
                            bool compare = cmp == "1" || cmp == "true";
                            SendJson(ctx, sampler.Local.QueryJson(from, to, days, compare));
                        }
                        else if (path == "/api/local/retention")
                        {
                            if (ctx.Request.HttpMethod == "POST")
                            {
                                string body = ReadBody(ctx, 4096);
                                var form = ParseForm(body);
                                int days;
                                if (!form.ContainsKey("days") || !int.TryParse(form["days"], out days))
                                    SendJson(ctx, sampler.Local.ErrorJson("retenção inválida"), 400);
                                else
                                    SendJson(ctx, sampler.Local.SetRetentionJson(days));
                            }
                            else SendJson(ctx, sampler.Local.StatusJson());
                        }
                        else if (path == "/api/local/sample")
                        {
                            // ETAPA 11: intervalo do historico local (10 s a 5 min)
                            if (ctx.Request.HttpMethod == "POST")
                            {
                                if (!LocalOnly(ctx)) { SendJson(ctx, "{\"ok\":false,\"error\":\"apenas na rede local\"}", 403); }
                                else
                                {
                                    var form = ParseForm(ReadBody(ctx, 1024));
                                    int sec;
                                    if (!form.ContainsKey("seconds") || !int.TryParse(form["seconds"], out sec))
                                        SendJson(ctx, sampler.Local.ErrorJson("intervalo inválido"), 400);
                                    else
                                        SendJson(ctx, sampler.Local.SetSampleJson(sec));
                                }
                            }
                            else SendJson(ctx, sampler.Local.StatusJson());
                        }
                        else if (path == "/api/app/settings")
                        {
                            // ETAPA 11: coleta, bandeja, inicializacao e formato padrao da exportacao
                            if (ctx.Request.HttpMethod == "POST")
                            {
                                if (!LocalOnly(ctx)) { SendJson(ctx, "{\"ok\":false,\"error\":\"apenas na rede local\"}", 403); }
                                else
                                {
                                    var form = ParseForm(ReadBody(ctx, 2048));
                                    string err;
                                    string json = AppSettings.Apply(form, out err);
                                    if (err == null) AppSettings.Log("preferencia aplicada: " + string.Join(", ", new System.Collections.Generic.List<string>(form.Keys).ToArray()));
                                    try { var cb = Program.SettingsChanged; if (cb != null) cb(); } catch { }
                                    if (err != null)
                                        SendJson(ctx, json.Substring(0, json.Length - 1) + ",\"error\":\"" + err.Replace("\"", "'") + "\"}", 400);
                                    else
                                        SendJson(ctx, json);
                                }
                            }
                            else SendJson(ctx, AppSettings.Json());
                        }
                        else if (path == "/api/app/log")
                        {
                            // ETAPA 11: ultimos eventos automaticos do aplicativo (somente leitura)
                            SendJson(ctx, AppSettings.LogJson());
                        }
                        else if (path == "/api/local/alert")
                        {
                            if (ctx.Request.HttpMethod != "POST") SendJson(ctx, "{\"ok\":false}", 405);
                            else
                            {
                                var form = ParseForm(ReadBody(ctx, 8192));
                                bool ok = sampler.Local.RecordAlert(form);
                                SendJson(ctx, ok ? "{\"ok\":true}" : "{\"ok\":false}", ok ? 200 : 400);
                            }
                        }
                        else if (path == "/api/export/status")
                        {
                            SendJson(ctx, ExportStore.StatusJson());
                        }
                        else if (path == "/api/export/folder")
                        {
                            if (ctx.Request.HttpMethod != "POST") SendJson(ctx, "{\"ok\":false,\"error\":\"use POST\"}", 405);
                            else if (!LocalOnly(ctx)) SendJson(ctx, "{\"ok\":false,\"error\":\"somente a rede local pode exportar\"}", 403);
                            else
                            {
                                var form = ParseForm(ReadBody(ctx, 4096));
                                string dir = form.ContainsKey("path") ? form["path"] : null;
                                SendJson(ctx, string.IsNullOrEmpty(dir) ? ExportStore.PickFolderJson() : ExportStore.SetFolderJson(dir));
                            }
                        }
                        else if (path == "/api/export/save")
                        {
                            if (ctx.Request.HttpMethod != "POST") SendJson(ctx, "{\"ok\":false,\"error\":\"use POST\"}", 405);
                            else if (!LocalOnly(ctx)) SendJson(ctx, "{\"ok\":false,\"error\":\"somente a rede local pode exportar\"}", 403);
                            else
                            {
                                string nm = ctx.Request.QueryString["name"] ?? "";
                                string ex = ctx.Request.QueryString["ext"] ?? "";
                                byte[] data = new byte[0];
                                try
                                {
                                    using (var ms = new MemoryStream())
                                    {
                                        var buf = new byte[65536];
                                        int n;
                                        while ((n = ctx.Request.InputStream.Read(buf, 0, buf.Length)) > 0)
                                        {
                                            ms.Write(buf, 0, n);
                                            if (ms.Length > 33554432L) break;
                                        }
                                        data = ms.ToArray();
                                    }
                                }
                                catch { }
                                SendJson(ctx, ExportStore.SaveJson(nm, ex, data));
                            }
                        }
                        else if (path == "/api/export/raw")
                        {
                            if (ctx.Request.HttpMethod != "POST") SendJson(ctx, "{\"ok\":false,\"error\":\"use POST\"}", 405);
                            else if (!LocalOnly(ctx)) SendJson(ctx, "{\"ok\":false,\"error\":\"somente a rede local pode exportar\"}", 403);
                            else
                            {
                                string what = (ctx.Request.QueryString["what"] ?? "").ToLowerInvariant();
                                long from = 0, to = 0;
                                long.TryParse(ctx.Request.QueryString["from"] ?? "", out from);
                                long.TryParse(ctx.Request.QueryString["to"] ?? "", out to);
                                string baseName = ctx.Request.QueryString["name"] ?? "snoopview";
                                SendJson(ctx, RawExport(what, from, to, baseName));
                            }
                        }
                        else if (path == "/api/export/open")
                        {
                            if (ctx.Request.HttpMethod != "POST") SendJson(ctx, "{\"ok\":false,\"error\":\"use POST\"}", 405);
                            else if (!LocalOnly(ctx)) SendJson(ctx, "{\"ok\":false,\"error\":\"somente a rede local pode abrir\"}", 403);
                            else SendJson(ctx, ExportStore.OpenJson(ctx.Request.QueryString["what"] ?? "folder", ctx.Request.QueryString["name"] ?? ""));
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
                            Secure(ctx);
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
                                if (!Integrity.JsonObjectOk(body))
                                {
                                    SendJson(ctx, "{\"ok\":false,\"error\":\"configuracao invalida: envie um objeto JSON\"}", 400);
                                }
                                else
                                {
                                    string err;
                                    if (!Integrity.WriteConfig(cfgFile, body, out err))
                                    {
                                        SendJson(ctx, "{\"ok\":false,\"error\":\"nao foi possivel gravar a configuracao\"}", 500);
                                    }
                                    else
                                    {
                                        SendJson(ctx, "{\"ok\":true}");
                                    }
                                }
                            }
                            else
                            {
                                string body = File.Exists(cfgFile) ? File.ReadAllText(cfgFile, Encoding.UTF8) : "{}";
                                byte[] data = Encoding.UTF8.GetBytes(body);
                                ctx.Response.ContentType = "application/json; charset=utf-8";
                                ctx.Response.Headers["Cache-Control"] = "no-store";
                                Secure(ctx);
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
                                ctx.Response.ContentType = rel.EndsWith(".html") ? "text/html; charset=utf-8" : (rel.EndsWith(".wav") ? "audio/wav" : "application/octet-stream");
                                ctx.Response.Headers["Cache-Control"] = rel.EndsWith(".wav") ? "public, max-age=86400" : "no-store";
                                if (rel.EndsWith(".html")) Secure(ctx);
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
                    case "panel": Process.Start(new ProcessStartInfo("http://127.0.0.1:8090/") { UseShellExecute = true }); return true;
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
            lock (s.Sync) return ToJsonLocked(s);
        }

        static string ToJsonLocked(Sampler s)
        {
            var m = s.Last;
            var sb = new StringBuilder();
            sb.Append("{\"host\":\"").Append(E(Environment.MachineName)).Append("\",\"uptime\":").Append(N(m.Uptime))
              .Append(",\"ts\":").Append(s.LastAt);
            sb.Append(",\"cpu\":{\"total\":").Append(N(m.CpuTotal)).Append(",\"mhz\":").Append(N(m.CpuMhz)).Append(",\"mhzEst\":").Append(m.CpuMhzEst ? "true" : "false").Append(",\"cores\":[");
            for (int i = 0; i < m.Cores.Length; i++) { if (i > 0) sb.Append(','); sb.Append(N(m.Cores[i])); }
            sb.Append("],\"cmhz\":[");
            for (int i = 0; i < m.CoreMhz.Length; i++) { if (i > 0) sb.Append(','); sb.Append(N(m.CoreMhz[i])); }
            sb.Append("],\"min\":").Append(N(m.CpuMhzMin)).Append(",\"max\":").Append(N(m.CpuMhzMax))
              .Append(",\"base\":").Append(N(m.CpuBaseMhz)).Append(",\"phys\":").Append(m.CpuPhys)
              .Append(",\"threads\":").Append(m.CpuThreads).Append(",\"voltage\":").Append(N(m.CpuVolt))
              .Append(",\"power\":").Append(N(m.CpuPower)).Append(",\"maxtemp\":").Append(N(m.CpuTempMax)).Append("}");
            sb.Append(",\"mem\":{\"percent\":").Append(N(m.MemPercent)).Append(",\"used\":").Append(N(m.MemUsed)).Append(",\"total\":").Append(N(m.MemTotal))
              .Append(",\"free\":").Append(N(m.MemFree)).Append(",\"cached\":").Append(N(m.MemCached))
              .Append(",\"committed\":").Append(N(m.MemCommitted)).Append(",\"limit\":").Append(N(m.MemCommitLimit))
              .Append(",\"type\":\"").Append(E(m.MemType)).Append("\",\"speed\":\"").Append(E(m.MemSpeed))
              .Append("\",\"slots\":").Append(m.MemSlots).Append(",\"usedSlots\":").Append(m.MemUsedSlots)
              .Append(",\"modules\":[");
            for (int i = 0; i < m.MemModules.Count; i++)
            {
                var mod = m.MemModules[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"slot\":\"").Append(E(mod.Slot)).Append("\",\"size\":").Append(N(mod.SizeGB))
                  .Append(",\"speed\":").Append(N(mod.Speed)).Append(",\"type\":\"").Append(E(mod.Type))
                  .Append("\",\"vendor\":\"").Append(E(mod.Vendor)).Append("\",\"part\":\"").Append(E(mod.Part)).Append("\"}");
            }
            sb.Append("]}");
            sb.Append(",\"info\":{\"cpu\":\"").Append(E(SysInfo.Cpu)).Append("\",\"gpu\":\"").Append(E(SysInfo.Gpu))
              .Append("\",\"os\":\"").Append(E(SysInfo.Os)).Append("\",\"disk\":\"").Append(E(SysInfo.Disk))
              .Append("\",\"ip\":\"").Append(E(SysInfo.Ip)).Append("\",\"mac\":\"").Append(E(SysInfo.Mac)).Append("\"}");
            sb.Append(",\"gpu\":{\"percent\":").Append(N(m.GpuPercent)).Append(",\"items\":").Append(m.GpuItems).Append(",\"top\":\"").Append(E(m.GpuTop)).Append("\",\"topval\":").Append(N(m.GpuTopValue)).Append(",\"ms\":").Append(N(m.SampleMs)).Append(",\"name\":\"").Append(E(m.GpuName)).Append("\"")
              .Append(",\"vram\":{\"used\":").Append(N(m.GpuMemUsed)).Append(",\"free\":").Append(N(m.GpuMemFree)).Append(",\"total\":").Append(N(m.GpuMemTotal)).Append("}")
              .Append(",\"clock\":{\"core\":").Append(N(m.GpuCoreMhz)).Append(",\"mem\":").Append(N(m.GpuMemMhz)).Append("}")
              .Append(",\"power\":").Append(N(m.GpuPower)).Append(",\"voltage\":").Append(N(m.GpuVolt))
              .Append(",\"fan\":").Append(m.GpuFan).Append(",\"fanPct\":").Append(N(m.GpuFanPct)).Append(",\"fanRpm\":").Append(N(m.GpuFanRpm))
              .Append(",\"memtemp\":").Append(N(m.GpuMemTemp)).Append("}");
            sb.Append(",\"temp\":{\"cpu\":").Append(N(m.CpuTemp)).Append(",\"gpu\":").Append(N(m.GpuTemp))
              .Append(",\"hot\":").Append(N(m.GpuHot)).Append(",\"cpupw\":").Append(N(m.CpuPower))
              .Append(",\"gpupw\":").Append(N(m.GpuPower)).Append(",\"fan\":").Append(m.GpuFan)
              .Append(",\"maxcpu\":").Append(N(m.CpuTempMax)).Append(",\"maxgpu\":").Append(N(m.GpuTempMax))
              .Append(",\"gpumem\":").Append(N(m.GpuMemTemp)).Append(",\"volt\":").Append(N(m.CpuVolt))
              .Append(",\"gpuvolt\":").Append(N(m.GpuVolt)).Append(",\"gpufanpct\":").Append(N(m.GpuFanPct))
              .Append(",\"gpufanrpm\":").Append(N(m.GpuFanRpm)).Append(",\"gpucore\":").Append(N(m.GpuCoreMhz))
              .Append(",\"gpumemclk\":").Append(N(m.GpuMemMhz))
              .Append(",\"src\":\"").Append(E(m.TempSrc)).Append("\"}");
            sb.Append(",\"net\":{\"down\":").Append(N(m.NetDown)).Append(",\"up\":").Append(N(m.NetUp))
              .Append(",\"maxDown\":").Append(N(m.NetMaxDown)).Append(",\"maxUp\":").Append(N(m.NetMaxUp))
              .Append(",\"ping\":").Append(N(m.NetPing)).Append(",\"loss\":").Append(N(m.NetLoss))
              .Append(",\"gateway\":\"").Append(E(m.NetGateway)).Append("\",\"iface\":\"").Append(E(m.NetIface))
              .Append("\",\"type\":\"").Append(E(m.NetType)).Append("\",\"speed\":").Append(N(m.NetLink))
              .Append(",\"ip\":\"").Append(E(m.NetIp)).Append("\",\"mac\":\"").Append(E(m.NetMac))
              .Append("\",\"totalRx\":").Append(N(m.NetTotalRx)).Append(",\"totalTx\":").Append(N(m.NetTotalTx)).Append("}");
            sb.Append(",\"disk\":{\"read\":").Append(N(m.DiskRead)).Append(",\"write\":").Append(N(m.DiskWrite)).Append(",\"used\":").Append(N(m.DiskUsed)).Append(",\"total\":").Append(N(m.DiskTotal)).Append(",\"name\":\"").Append(E(m.DiskName)).Append("\"}");
            sb.Append(",\"disks\":[");
            for (int i = 0; i < m.Disks.Count; i++)
            {
                var d = m.Disks[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":\"").Append(E(d.Id)).Append("\",\"label\":\"").Append(E(d.Label)).Append("\",\"kind\":\"").Append(E(d.Kind))
                  .Append("\",\"total\":").Append(d.Total).Append(",\"free\":").Append(d.Free)
                  .Append(",\"r\":").Append(N(d.Read)).Append(",\"w\":").Append(N(d.Write)).Append(",\"temp\":").Append(N(d.Temp))
                  .Append(",\"model\":\"").Append(E(d.Model)).Append("\",\"vendor\":\"").Append(E(d.Vendor))
                  .Append("\",\"serial\":\"").Append(E(d.Serial)).Append("\",\"media\":\"").Append(E(d.Media))
                  .Append("\",\"bus\":\"").Append(E(d.Bus)).Append("\",\"health\":\"").Append(E(d.Health))
                  .Append("\",\"life\":").Append(N(d.Life)).Append(",\"wear\":").Append(N(d.Wear))
                  .Append(",\"poweron\":").Append(N(d.PowerOn)).Append(",\"dataRead\":").Append(N(d.DataRead))
                  .Append(",\"dataWritten\":").Append(N(d.DataWritten)).Append(",\"smarttemp\":").Append(N(d.SmartTemp))
                  .Append(",\"rerr\":").Append(N(d.ReadErrors)).Append(",\"werr\":").Append(N(d.WriteErrors))
                  .Append(",\"phys\":").Append(d.Phys).Append("}");
            }
            sb.Append("]");
            sb.Append(",\"drives\":[");
            for (int i = 0; i < m.Drives.Count; i++)
            {
                var d = m.Drives[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"index\":").Append(d.Index).Append(",\"model\":\"").Append(E(d.Model))
                  .Append("\",\"vendor\":\"").Append(E(d.Vendor)).Append("\",\"serial\":\"").Append(E(d.Serial))
                  .Append("\",\"size\":").Append(d.Size).Append(",\"media\":\"").Append(E(d.Media))
                  .Append("\",\"bus\":\"").Append(E(d.Bus)).Append("\",\"health\":\"").Append(E(d.Health))
                  .Append("\",\"letters\":\"").Append(E(d.Letters)).Append("\",\"temp\":").Append(N(d.Temp))
                  .Append(",\"wear\":").Append(N(d.Wear)).Append(",\"life\":").Append(N(d.Life))
                  .Append(",\"poweron\":").Append(N(d.PowerOn)).Append(",\"rerr\":").Append(N(d.ReadErrors))
                  .Append(",\"werr\":").Append(N(d.WriteErrors)).Append("}");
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
            sb.Append(",\"sensor\":").Append(SensorHub.SummaryJson());
            sb.Append('}');
            return sb.ToString();
        }
    }

    public static class HistoryApi
    {
        class SeriesDef
        {
            public string Id, Name, Unit, Sensor;
            public Func<HistPoint, double> Get;
            public SeriesDef(string id, string name, string unit, string sensor, Func<HistPoint, double> get)
            { Id = id; Name = name; Unit = unit; Sensor = sensor; Get = get; }
        }

        static readonly SeriesDef[] Defs = new SeriesDef[]
        {
            new SeriesDef("cpu.total", "CPU total", "%", "PDH · Processor Information", p => p.CpuPct),
            new SeriesDef("cpu.clock", "Clock da CPU", "MHz", "PDH · % Processor Performance", p => p.CpuMhz),
            new SeriesDef("cpu.temp", "Temperatura da CPU", "°C", "LHM/PawnIO · CPU Package", p => p.CpuTemp),
            new SeriesDef("cpu.power", "Potência da CPU", "W", "LHM/Afterburner · CPU Package", p => p.CpuPower),
            new SeriesDef("cpu.volt", "Voltagem da CPU", "V", "LHM · CPU Core", p => p.CpuVolt),
            new SeriesDef("gpu.use", "Uso da GPU", "%", "PDH · GPU Engine", p => p.GpuPct),
            new SeriesDef("gpu.temp", "Temperatura da GPU", "°C", "LHM · GPU Core", p => p.GpuTemp),
            new SeriesDef("gpu.hot", "Hotspot da GPU", "°C", "LHM · GPU Hot Spot", p => p.GpuHot),
            new SeriesDef("gpu.memtemp", "Temperatura da VRAM", "°C", "LHM · GPU Memory Junction", p => p.GpuMemTemp),
            new SeriesDef("gpu.core", "Clock do núcleo", "MHz", "LHM · GPU Core Clock", p => p.GpuCore),
            new SeriesDef("gpu.memclk", "Clock da memória", "MHz", "LHM · GPU Memory Clock", p => p.GpuMemClk),
            new SeriesDef("gpu.power", "Potência da GPU", "W", "LHM/Afterburner · GPU Package", p => p.GpuPower),
            new SeriesDef("gpu.volt", "Voltagem da GPU", "V", "LHM · GPU Core Voltage", p => p.GpuVolt),
            new SeriesDef("gpu.fan", "Ventoinha da GPU", "%", "LHM · GPU Fan", p => p.GpuFanPct),
            new SeriesDef("gpu.fanrpm", "Ventoinha da GPU", "rpm", "LHM · GPU Fan", p => p.GpuFanRpm),
            new SeriesDef("gpu.vram", "VRAM usada", "MB", "LHM · GPU Memory Used", p => p.GpuVram),
            new SeriesDef("mem.pct", "Uso da RAM", "%", "GlobalMemoryStatusEx", p => p.MemPct),
            new SeriesDef("mem.used", "RAM usada", "MB", "GlobalMemoryStatusEx", p => p.MemUsedMb),
            new SeriesDef("mem.free", "RAM livre", "MB", "GlobalMemoryStatusEx", p => p.MemFreeMb),
            new SeriesDef("mem.cache", "Cache", "MB", "PDH · Memory Cache Bytes", p => p.MemCacheMb),
            new SeriesDef("mem.commit", "Commit", "MB", "PDH · Memory Committed Bytes", p => p.MemCommitMb),
            new SeriesDef("disk.read", "Leitura dos discos", "B/s", "PDH · LogicalDisk", p => p.DiskRead),
            new SeriesDef("disk.write", "Escrita dos discos", "B/s", "PDH · LogicalDisk", p => p.DiskWrite),
            new SeriesDef("disk.fill", "Ocupação máxima", "%", "WMI · Win32_LogicalDisk", p => p.DiskFill),
            new SeriesDef("disk.temp", "Temperatura máxima", "°C", "LHM · Storage", p => p.DiskTemp),
            new SeriesDef("net.down", "Download", "B/s", "NetworkInterface · IPv4", p => p.NetDown),
            new SeriesDef("net.up", "Upload", "B/s", "NetworkInterface · IPv4", p => p.NetUp),
            new SeriesDef("net.ping", "Ping do gateway", "ms", "ICMP · gateway local", p => p.NetPing),
            new SeriesDef("net.loss", "Perda de pacotes", "%", "ICMP · gateway local", p => p.NetLoss)
        };

        static string Esc(string s)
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

        static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static int ClampRange(int r)
        {
            if (r == 300 || r == 900 || r == 3600 || r == 86400) return r;
            return 60;
        }

        static bool Wanted(string id, List<string> only)
        {
            if (only == null || only.Count == 0) return true;
            for (int i = 0; i < only.Count; i++) if (only[i] == id) return true;
            return false;
        }

        public static string ToJson(HistoryStore history, int rangeSec, string seriesCsv)
        {
            var only = new List<string>();
            if (!string.IsNullOrEmpty(seriesCsv))
                foreach (var s in seriesCsv.Split(',')) if (s.Trim().Length > 0) only.Add(s.Trim());

            var all = history.Snapshot();
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long to = all.Length > 0 ? all[all.Length - 1].T : now;
            long from = to - rangeSec * 1000L;
            long oldest = all.Length > 0 ? all[0].T : to;
            long coverage = all.Length > 1 ? (to - oldest) / 1000 : 0;
            int samples = 0;
            for (int i = 0; i < all.Length; i++) if (all[i].T >= from && all[i].T <= to) samples++;

            int maxPoints = rangeSec <= 300 ? 300 : rangeSec <= 900 ? 450 : rangeSec <= 3600 ? 600 : 1440;
            long bucket = Math.Max(1000L, (long)rangeSec * 1000L / maxPoints);
            int buckets = (int)((rangeSec * 1000L + bucket - 1) / bucket) + 1;

            var sb = new StringBuilder();
            sb.Append("{\"range\":").Append(rangeSec).Append(",\"from\":").Append(from)
              .Append(",\"to\":").Append(to).Append(",\"now\":").Append(now)
              .Append(",\"coverage\":").Append(coverage).Append(",\"samples\":").Append(samples)
              .Append(",\"bucket\":").Append(bucket).Append(",\"series\":{");
            bool firstSeries = true;
            for (int d = 0; d < Defs.Length; d++)
            {
                var def = Defs[d];
                if (!Wanted(def.Id, only)) continue;
                double[] sum = new double[buckets];
                long[] tsum = new long[buckets];
                int[] cnt = new int[buckets];
                double min = double.MaxValue, max = double.MinValue, total = 0, last = -1;
                int n = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    var p = all[i];
                    if (p.T < from || p.T > to) continue;
                    double v = def.Get(p);
                    if (v < 0) continue;
                    if (v < min) min = v;
                    if (v > max) max = v;
                    total += v; n++; last = v;
                    int b = (int)((p.T - from) / bucket);
                    if (b < 0) b = 0;
                    if (b >= buckets) b = buckets - 1;
                    sum[b] += v; tsum[b] += p.T; cnt[b]++;
                }
                if (!firstSeries) sb.Append(',');
                firstSeries = false;
                sb.Append('"').Append(def.Id).Append("\":{\"name\":\"").Append(Esc(def.Name))
                  .Append("\",\"unit\":\"").Append(Esc(def.Unit)).Append("\",\"sensor\":\"").Append(Esc(def.Sensor))
                  .Append("\",\"count\":").Append(n).Append(",\"min\":");
                if (n == 0) sb.Append("null"); else sb.Append(N(min));
                sb.Append(",\"max\":");
                if (n == 0) sb.Append("null"); else sb.Append(N(max));
                sb.Append(",\"avg\":");
                if (n == 0) sb.Append("null"); else sb.Append(N(total / n));
                sb.Append(",\"last\":");
                if (n == 0) sb.Append("null"); else sb.Append(N(last));
                sb.Append(",\"points\":[");
                bool firstPoint = true;
                for (int b = 0; b < buckets; b++)
                {
                    if (cnt[b] <= 0) continue;
                    if (!firstPoint) sb.Append(',');
                    firstPoint = false;
                    sb.Append('[').Append(tsum[b] / cnt[b]).Append(',').Append(N(sum[b] / cnt[b])).Append(']');
                }
                sb.Append("]}");
            }
            sb.Append("}}");
            return sb.ToString();
        }
    }

    public static class ProcessApi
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

        static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }

        public static string ToJson(Sampler s)
        {
            lock (s.Sync) return ToJsonLocked(s);
        }

        static string ToJsonLocked(Sampler s)
        {
            var list = s.Last.Processes ?? new List<ProcSample>();
            var sb = new StringBuilder();
            sb.Append("{\"ts\":").Append(s.LastAt).Append(",\"total\":").Append(list.Count).Append(",\"readonly\":true,\"items\":[");
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"pid\":").Append(p.Pid)
                  .Append(",\"name\":\"").Append(E(p.Name))
                  .Append("\",\"cpu\":").Append(N(p.Cpu))
                  .Append(",\"mem\":").Append(N(p.Mem))
                  .Append(",\"memPct\":").Append(N(p.MemPct))
                  .Append(",\"runtime\":").Append(N(p.Runtime))
                  .Append(",\"session\":").Append(p.Session).Append('}');
            }
            return sb.Append("]}").ToString();
        }
    }

    // Inventario estatico do computador + dados ao vivo dos discos/rede.
    // WMI e consultado uma vez, sob demanda, e fica em cache. Nenhuma acao administrativa.
    public static class SystemApi
    {
        [DllImport("kernel32.dll")]
        static extern bool GetFirmwareType(out uint type);

        class GpuRow
        {
            public string Name = "", Vendor = "", Driver = "", Status = "";
            public long Vram;
        }

        class DeviceRow
        {
            public string Name = "", Vendor = "", Class = "", Status = "";
        }

        class IfaceRow
        {
            public string Name = "", Description = "", Type = "", Status = "", Ip = "", Mac = "", Gateway = "";
            public long Speed;
            public bool Up;
        }

        static readonly object gate = new object();
        static bool loaded;
        static string osCaption = "", osDisplay = "", osVersion = "", osBuild = "", osArch = "";
        static string installIso = "", bootIso = "", systemDrive = "", bootDevice = "", bootState = "", domain = "";
        static string machineVendor = "", machineModel = "", machineType = "", firmware = "", secureBoot = "";
        static string cpuName = "", cpuVendor = "", cpuSocket = "", cpuArch = "";
        static int cpuCores, cpuThreads;
        static double cpuBase, cpuL2, cpuL3;
        static string boardVendor = "", boardModel = "", boardVersion = "", boardSerial = "";
        static string biosVendor = "", biosVersion = "", biosDate = "";
        static DateTime bootAt = DateTime.MinValue;
        static List<GpuRow> gpus = new List<GpuRow>();
        static List<DeviceRow> devices = new List<DeviceRow>();
        static int deviceTotal;

        static string S(object o)
        {
            try { return o == null ? "" : Convert.ToString(o).Trim(); } catch { return ""; }
        }

        static double V(object o)
        {
            try { return o == null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        static string D(DateTime d)
        {
            if (d == DateTime.MinValue) return "";
            return d.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        }

        static DateTime WmiDate(object o)
        {
            try
            {
                if (o is DateTime) return (DateTime)o;
                string s = S(o);
                if (s.Length > 0) return ManagementDateTimeConverter.ToDateTime(s);
            }
            catch { }
            return DateTime.MinValue;
        }

        static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }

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

        static string BootFirmware()
        {
            try
            {
                uint t;
                if (GetFirmwareType(out t))
                {
                    if (t == 1) return "BIOS legado";
                    if (t == 2) return "UEFI";
                }
            }
            catch { }
            return "—";
        }

        static string SecureBootState()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("UEFISecureBootEnabled");
                        if (v != null) return Convert.ToInt32(v) == 1 ? "ativo" : "inativo";
                    }
                }
            }
            catch { }
            return "—";
        }

        static void Load()
        {
            if (loaded) return;
            lock (gate)
            {
                if (loaded) return;
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Caption,Version,BuildNumber,OSArchitecture,LastBootUpTime,InstallDate,SystemDrive,BootDevice FROM Win32_OperatingSystem"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            osCaption = S(o["Caption"]);
                            osVersion = S(o["Version"]);
                            osBuild = S(o["BuildNumber"]);
                            osArch = S(o["OSArchitecture"]);
                            bootAt = WmiDate(o["LastBootUpTime"]);
                            installIso = D(WmiDate(o["InstallDate"]));
                            bootIso = D(bootAt);
                            systemDrive = S(o["SystemDrive"]);
                            bootDevice = S(o["BootDevice"]);
                            break;
                        }
                    }
                }
                catch { }
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null)
                        {
                            object ubr = k.GetValue("UBR");
                            int u = 0;
                            try { if (ubr != null) u = Convert.ToInt32(ubr); } catch { }
                            if (u > 0 && osBuild.Length > 0 && osBuild.IndexOf('.') < 0) osBuild += "." + u;
                            osDisplay = S(k.GetValue("DisplayVersion"));
                            if (osDisplay.Length == 0) osDisplay = S(k.GetValue("ReleaseId"));
                            string product = S(k.GetValue("ProductName"));
                            if (osCaption.Length == 0 && product.Length > 0) osCaption = product;
                        }
                    }
                }
                catch { }
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer,Model,SystemType,Domain,Workgroup,BootupState FROM Win32_ComputerSystem"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            machineVendor = S(o["Manufacturer"]);
                            machineModel = S(o["Model"]);
                            machineType = S(o["SystemType"]);
                            domain = S(o["Domain"]);
                            if (domain.Length == 0) domain = S(o["Workgroup"]);
                            bootState = S(o["BootupState"]);
                            break;
                        }
                    }
                }
                catch { }
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Name,Manufacturer,SocketDesignation,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed,L2CacheSize,L3CacheSize FROM Win32_Processor"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            if (cpuName.Length == 0) cpuName = S(o["Name"]);
                            if (cpuVendor.Length == 0) cpuVendor = S(o["Manufacturer"]);
                            if (cpuSocket.Length == 0) cpuSocket = S(o["SocketDesignation"]);
                            try { cpuCores += Convert.ToInt32(o["NumberOfCores"]); } catch { }
                            try { cpuThreads += Convert.ToInt32(o["NumberOfLogicalProcessors"]); } catch { }
                            cpuBase = Math.Max(cpuBase, V(o["MaxClockSpeed"]));
                            cpuL2 = Math.Max(cpuL2, V(o["L2CacheSize"]));
                            cpuL3 = Math.Max(cpuL3, V(o["L3CacheSize"]));
                        }
                    }
                }
                catch { }
                if (cpuCores <= 0) cpuCores = Environment.ProcessorCount;
                if (cpuThreads <= 0) cpuThreads = Environment.ProcessorCount;
                cpuArch = Environment.Is64BitOperatingSystem ? "x64" : "x86";
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer,Product,Version,SerialNumber FROM Win32_BaseBoard"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            boardVendor = S(o["Manufacturer"]); boardModel = S(o["Product"]);
                            boardVersion = S(o["Version"]); boardSerial = S(o["SerialNumber"]);
                            break;
                        }
                    }
                }
                catch { }
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer,SMBIOSBIOSVersion,Version,ReleaseDate FROM Win32_BIOS"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            biosVendor = S(o["Manufacturer"]);
                            biosVersion = S(o["SMBIOSBIOSVersion"]);
                            if (biosVersion.Length == 0) biosVersion = S(o["Version"]);
                            DateTime rd = WmiDate(o["ReleaseDate"]);
                            biosDate = rd == DateTime.MinValue ? "" : rd.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                            break;
                        }
                    }
                }
                catch { }
                try
                {
                    using (var searcher = new ManagementObjectSearcher("SELECT Name,AdapterCompatibility,DriverVersion,AdapterRAM,Status FROM Win32_VideoController"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            var g = new GpuRow();
                            g.Name = S(o["Name"]);
                            g.Vendor = S(o["AdapterCompatibility"]);
                            g.Driver = S(o["DriverVersion"]);
                            g.Status = S(o["Status"]);
                            try { g.Vram = Convert.ToInt64(o["AdapterRAM"]); } catch { }
                            if (g.Name.Length > 0) gpus.Add(g);
                        }
                    }
                }
                catch { }
                try
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (var searcher = new ManagementObjectSearcher("SELECT Name,Manufacturer,PNPClass,Status FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%'"))
                    {
                        foreach (ManagementObject o in searcher.Get())
                        {
                            string nm = S(o["Name"]);
                            if (nm.Length == 0) continue;
                            deviceTotal++;
                            if (devices.Count >= 18) continue;
                            string key = nm + "|" + S(o["Manufacturer"]);
                            if (!seen.Add(key)) continue;
                            var d = new DeviceRow();
                            d.Name = nm; d.Vendor = S(o["Manufacturer"]);
                            d.Class = S(o["PNPClass"]); d.Status = S(o["Status"]);
                            devices.Add(d);
                        }
                    }
                }
                catch { }
                firmware = BootFirmware();
                secureBoot = SecureBootState();
                if (bootAt == DateTime.MinValue)
                    bootAt = DateTime.Now - UpTime.Elapsed;
                if (bootIso.Length == 0) bootIso = D(bootAt);
                if (osArch.Length == 0) osArch = Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits";
                loaded = true;
            }
        }

        static string IfaceType(NetworkInterfaceType t)
        {
            if (t == NetworkInterfaceType.Ethernet || t == NetworkInterfaceType.GigabitEthernet || t == NetworkInterfaceType.FastEthernetT)
                return "Ethernet";
            if (t == NetworkInterfaceType.Wireless80211) return "Wi-Fi";
            if (t == NetworkInterfaceType.Loopback) return "loopback";
            if (t == NetworkInterfaceType.Tunnel) return "túnel";
            return t.ToString();
        }

        static List<IfaceRow> ReadInterfaces(int max)
        {
            var list = new List<IfaceRow>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var r = new IfaceRow();
                    r.Name = ni.Name;
                    r.Description = ni.Description;
                    r.Type = IfaceType(ni.NetworkInterfaceType);
                    r.Status = ni.OperationalStatus.ToString();
                    r.Up = ni.OperationalStatus == OperationalStatus.Up;
                    try { r.Speed = ni.Speed; } catch { }
                    try
                    {
                        r.Mac = ni.GetPhysicalAddress().ToString();
                        var props = ni.GetIPProperties();
                        foreach (var a in props.UnicastAddresses)
                        {
                            if (a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            { r.Ip = a.Address.ToString(); break; }
                        }
                        foreach (var g in props.GatewayAddresses)
                        {
                            if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                                !g.Address.ToString().StartsWith("0."))
                            { r.Gateway = g.Address.ToString(); break; }
                        }
                    }
                    catch { }
                    list.Add(r);
                }
            }
            catch { }
            return list.OrderByDescending(x => x.Up).ThenByDescending(x => x.Speed).ThenBy(x => x.Name).Take(max).ToList();
        }

        public static string ToJson(Sampler s)
        {
            lock (s.Sync) return ToJsonLocked(s);
        }

        static string ToJsonLocked(Sampler s)
        {
            Load();
            var m = s.Last;
            var sb = new StringBuilder();
            double up = bootAt == DateTime.MinValue ? m.Uptime : Math.Max(0, (DateTime.Now - bootAt).TotalSeconds);
            sb.Append("{\"host\":\"").Append(E(Environment.MachineName)).Append("\"");
            sb.Append(",\"os\":{\"caption\":\"").Append(E(osCaption)).Append("\",\"display\":\"").Append(E(osDisplay))
              .Append("\",\"version\":\"").Append(E(osVersion)).Append("\",\"build\":\"").Append(E(osBuild))
              .Append("\",\"arch\":\"").Append(E(osArch)).Append("\",\"install\":\"").Append(E(installIso))
              .Append("\",\"boot\":\"").Append(E(bootIso)).Append("\",\"uptime\":").Append(N(up))
              .Append(",\"systemDrive\":\"").Append(E(systemDrive)).Append("\",\"bootDevice\":\"").Append(E(bootDevice))
              .Append("\",\"bootState\":\"").Append(E(bootState)).Append("\",\"domain\":\"").Append(E(domain)).Append("\"}");
            sb.Append(",\"app\":{\"version\":\"").Append(E(Program.AppVersion)).Append("\",\"stage\":\"").Append(E(Program.AppStage))
              .Append("\",\"started\":\"").Append(D(Program.StartedAt)).Append("\",\"uptime\":").Append(N(Math.Max(0, (DateTime.Now - Program.StartedAt).TotalSeconds)))
              .Append(",\"update\":").Append(Updater.Json()).Append('}');
            sb.Append(",\"machine\":{\"vendor\":\"").Append(E(machineVendor)).Append("\",\"model\":\"").Append(E(machineModel))
              .Append("\",\"type\":\"").Append(E(machineType)).Append("\",\"firmware\":\"").Append(E(firmware))
              .Append("\",\"secureBoot\":\"").Append(E(secureBoot)).Append("\"}");
            sb.Append(",\"cpu\":{\"name\":\"").Append(E(cpuName)).Append("\",\"vendor\":\"").Append(E(cpuVendor))
              .Append("\",\"cores\":").Append(cpuCores).Append(",\"threads\":").Append(cpuThreads)
              .Append(",\"socket\":\"").Append(E(cpuSocket)).Append("\",\"base\":").Append(N(cpuBase))
              .Append(",\"arch\":\"").Append(E(cpuArch)).Append("\",\"l2\":").Append(N(cpuL2)).Append(",\"l3\":").Append(N(cpuL3)).Append('}');
            sb.Append(",\"board\":{\"vendor\":\"").Append(E(boardVendor)).Append("\",\"model\":\"").Append(E(boardModel))
              .Append("\",\"version\":\"").Append(E(boardVersion)).Append("\",\"serial\":\"").Append(E(boardSerial)).Append("\"}");
            sb.Append(",\"bios\":{\"vendor\":\"").Append(E(biosVendor)).Append("\",\"version\":\"").Append(E(biosVersion))
              .Append("\",\"date\":\"").Append(E(biosDate)).Append("\"}");
            sb.Append(",\"ram\":{\"total\":").Append(N(m.MemTotal)).Append(",\"type\":\"").Append(E(m.MemType))
              .Append("\",\"speed\":").Append(N(m.MemSpeed.Length > 0 ? V(m.MemSpeed) : 0))
              .Append(",\"slots\":").Append(m.MemSlots).Append(",\"usedSlots\":").Append(m.MemUsedSlots).Append(",\"modules\":[");
            for (int i = 0; i < m.MemModules.Count; i++)
            {
                var mod = m.MemModules[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"slot\":\"").Append(E(mod.Slot)).Append("\",\"size\":").Append(N(mod.SizeGB))
                  .Append(",\"speed\":").Append(N(mod.Speed)).Append(",\"type\":\"").Append(E(mod.Type))
                  .Append("\",\"vendor\":\"").Append(E(mod.Vendor)).Append("\",\"part\":\"").Append(E(mod.Part)).Append("\"}");
            }
            sb.Append("]}");
            sb.Append(",\"gpus\":[");
            for (int i = 0; i < gpus.Count; i++)
            {
                var g = gpus[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"").Append(E(g.Name)).Append("\",\"vendor\":\"").Append(E(g.Vendor))
                  .Append("\",\"driver\":\"").Append(E(g.Driver)).Append("\",\"vram\":").Append(g.Vram)
                  .Append(",\"status\":\"").Append(E(g.Status)).Append("\"}");
            }
            sb.Append("],\"gpuNow\":{\"name\":\"").Append(E(m.GpuName)).Append("\",\"percent\":").Append(N(m.GpuPercent))
              .Append(",\"temp\":").Append(N(m.GpuTemp)).Append(",\"hot\":").Append(N(m.GpuHot)).Append(",\"power\":").Append(N(m.GpuPower))
              .Append(",\"core\":").Append(N(m.GpuCoreMhz)).Append(",\"mem\":").Append(N(m.GpuMemMhz))
              .Append(",\"vramUsed\":").Append(N(m.GpuMemUsed)).Append(",\"vramTotal\":").Append(N(m.GpuMemTotal)).Append('}');
            sb.Append(",\"drives\":[");
            var drives = m.Drives ?? new List<DriveStat>();
            for (int i = 0; i < drives.Count; i++)
            {
                var d = drives[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"index\":").Append(d.Index).Append(",\"model\":\"").Append(E(d.Model))
                  .Append("\",\"vendor\":\"").Append(E(d.Vendor)).Append("\",\"serial\":\"").Append(E(d.Serial))
                  .Append("\",\"media\":\"").Append(E(d.Media)).Append("\",\"bus\":\"").Append(E(d.Bus))
                  .Append("\",\"health\":\"").Append(E(d.Health)).Append("\",\"letters\":\"").Append(E(d.Letters))
                  .Append("\",\"size\":").Append(d.Size).Append(",\"temp\":").Append(N(d.Temp))
                  .Append(",\"wear\":").Append(N(d.Wear)).Append(",\"life\":").Append(N(d.Life))
                  .Append(",\"powerOn\":").Append(N(d.PowerOn)).Append('}');
            }
            sb.Append("],\"volumes\":[");
            var vols = m.Disks ?? new List<DiskStat>();
            for (int i = 0; i < vols.Count; i++)
            {
                var d = vols[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":\"").Append(E(d.Id)).Append("\",\"label\":\"").Append(E(d.Label))
                  .Append("\",\"kind\":\"").Append(E(d.Kind)).Append("\",\"total\":").Append(d.Total)
                  .Append(",\"free\":").Append(d.Free).Append(",\"temp\":").Append(N(d.Temp))
                  .Append(",\"health\":\"").Append(E(d.Health)).Append("\",\"model\":\"").Append(E(d.Model)).Append("\"}");
            }
            sb.Append("],\"interfaces\":[");
            var ifaces = ReadInterfaces(12);
            for (int i = 0; i < ifaces.Count; i++)
            {
                var r = ifaces[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"").Append(E(r.Name)).Append("\",\"description\":\"").Append(E(r.Description))
                  .Append("\",\"type\":\"").Append(E(r.Type)).Append("\",\"status\":\"").Append(E(r.Status))
                  .Append("\",\"up\":").Append(r.Up ? "true" : "false").Append(",\"speed\":").Append(r.Speed)
                  .Append(",\"ip\":\"").Append(E(r.Ip)).Append("\",\"mac\":\"").Append(E(r.Mac))
                  .Append("\",\"gateway\":\"").Append(E(r.Gateway)).Append("\"}");
            }
            sb.Append("],\"activeIface\":\"").Append(E(m.NetIface)).Append("\",\"devices\":[");
            for (int i = 0; i < devices.Count; i++)
            {
                var d = devices[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":\"").Append(E(d.Name)).Append("\",\"vendor\":\"").Append(E(d.Vendor))
                  .Append("\",\"class\":\"").Append(E(d.Class)).Append("\",\"status\":\"").Append(E(d.Status)).Append("\"}");
            }
            sb.Append("],\"deviceTotal\":").Append(deviceTotal).Append('}');
            return sb.ToString();
        }
    }

    // ETAPA 15: liberar/remover a regra de entrada do firewall sem obrigar
    // o usuário a abrir o painel do Windows. A leitura usa a API do firewall;
    // a escrita roda em uma instância elevada do próprio app (um único UAC).
    public static class TabletAccess
    {
        public const string RuleName = "Snoop View 8090";
        const int RulePort = 8090;

        public class State
        {
            public bool Exists;
            public bool Enabled;
        }

        public static bool IsAdmin()
        {
            try
            {
                var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        public static State Query()
        {
            var st = new State();
            object policy = null;
            try
            {
                var type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (type != null)
                {
                    policy = Activator.CreateInstance(type);
                    object rules = type.InvokeMember("Rules", BindingFlags.GetProperty, null, policy, null);
                    var list = rules as IEnumerable;
                    if (list != null)
                    {
                        foreach (object rule in list)
                        {
                            try
                            {
                                if (!string.Equals(Str(rule, "Name"), RuleName, StringComparison.OrdinalIgnoreCase)) continue;
                                st.Exists = true;
                                if (!Bool(rule, "Enabled")) continue;
                                if (Int(rule, "Direction") != 1) continue;
                                if (Int(rule, "Action") != 1) continue;
                                if (Int(rule, "Protocol") != 6) continue;
                                if (!Covers(Str(rule, "LocalPorts"), RulePort)) continue;
                                st.Enabled = true;
                                break;
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (policy != null) { try { Marshal.FinalReleaseComObject(policy); } catch { } }
            }
            // Reserva para uma API de firewall indisponível: o netsh só é
            // consultado quando a leitura por COM não encontrou a regra.
            if (!st.Exists && RunNetsh("advfirewall firewall show rule name=\"" + RuleName + "\"") == 0)
            {
                st.Exists = true;
                st.Enabled = true;
            }
            return st;
        }

        public static bool Apply(bool add)
        {
            if (add)
            {
                // ETAPA 24: junto com a regra do firewall, cria a reserva de URL do
                // HTTP.sys - assim a porta abre mesmo quando o app inicia sem admin.
                try { if (!PortAccess.Has()) PortAccess.Apply(); } catch { }
                RunNetsh("advfirewall firewall delete rule name=\"" + RuleName + "\"");
                RunNetsh("advfirewall firewall add rule name=\"" + RuleName +
                    "\" dir=in action=allow protocol=TCP localport=" + RulePort +
                    " profile=private,domain description=\"Acesso ao painel Snoop View pela rede\"");
            }
            else
            {
                RunNetsh("advfirewall firewall delete rule name=\"" + RuleName + "\"");
            }
            Thread.Sleep(350);
            var st = Query();
            if (add && !st.Enabled)
            {
                // Alguns Windows recusam a lista de perfis; o curinga mantém o
                // tablet funcionando e pode ser removido pelo mesmo menu.
                RunNetsh("advfirewall firewall delete rule name=\"" + RuleName + "\"");
                RunNetsh("advfirewall firewall add rule name=\"" + RuleName +
                    "\" dir=in action=allow protocol=TCP localport=" + RulePort +
                    " profile=any description=\"Acesso ao painel Snoop View pela rede\"");
                Thread.Sleep(350);
                st = Query();
            }
            return add ? st.Enabled : !st.Exists;
        }

        // Devolve true quando a regra ficou no estado pedido. Em um app sem
        // administrador, abre o próprio Snoop View com UAC e espera terminar.
        public static bool ApplyElevated(bool add)
        {
            if (IsAdmin()) return Apply(add);
            var psi = new ProcessStartInfo(Application.ExecutablePath,
                "--tablet-access " + (add ? "add" : "remove"));
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            try
            {
                using (var p = Process.Start(psi))
                {
                    if (p == null || !p.WaitForExit(30000)) return false;
                }
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) throw new OperationCanceledException();
                return false;
            }
            Thread.Sleep(300);
            var st = Query();
            return add ? st.Enabled : !st.Exists;
        }

        static int RunNetsh(string args)
        {
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return -1; }
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }

        static object Get(object rule, string name)
        {
            return rule.GetType().InvokeMember(name, BindingFlags.GetProperty, null, rule, null);
        }

        static string Str(object rule, string name)
        {
            try
            {
                object v = Get(rule, name);
                return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture);
            }
            catch { return ""; }
        }

        static bool Bool(object rule, string name)
        {
            try { return Convert.ToBoolean(Get(rule, name), CultureInfo.InvariantCulture); }
            catch { return false; }
        }

        static int Int(object rule, string name)
        {
            try { return Convert.ToInt32(Get(rule, name), CultureInfo.InvariantCulture); }
            catch { return -1; }
        }

        static bool Covers(string ports, int port)
        {
            if (string.IsNullOrEmpty(ports)) return false;
            string[] chunks = ports.Split(',');
            for (int i = 0; i < chunks.Length; i++)
            {
                string part = chunks[i].Trim();
                if (part == "*") return true;
                int dash = part.IndexOf('-');
                if (dash > 0)
                {
                    int a, b;
                    if (int.TryParse(part.Substring(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out a) &&
                        int.TryParse(part.Substring(dash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out b) &&
                        port >= a && port <= b) return true;
                }
                else
                {
                    int v;
                    if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v == port) return true;
                }
            }
            return false;
        }
    }

    // ETAPA 24: sem administrador o HTTP.sys recusa a porta 8090 com "Acesso
    // negado", mesmo com a porta livre (nada escutando nela). Uma reserva de
    // URL criada uma vez, com um único UAC, deixa o painel abrir em qualquer
    // arranque - inclusive pelo item "Iniciar com o Windows", que roda sem
    // elevação. Sem a reserva, só rodando como administrador a porta abria.
    public static class PortAccess
    {
        public const string Url = "http://+:8090/";

        public static bool Has()
        {
            string saida = Run("http show urlacl");
            return saida != null && saida.IndexOf(":8090/", StringComparison.Ordinal) >= 0;
        }

        // Precisa de administrador: quem guarda a reserva é o serviço HTTP.sys.
        public static bool Apply()
        {
            string user = "";
            try { user = WindowsIdentity.GetCurrent().Name; } catch { }
            if (!string.IsNullOrEmpty(user))
                Run("http add urlacl url=" + Url + " user=\"" + user + "\" listen=yes");
            if (Has()) return true;
            Run("http add urlacl url=" + Url + " user=Everyone listen=yes");
            return Has();
        }

        // Fora do administrador, abre o próprio Snoop View com UAC e espera.
        public static bool ApplyElevated()
        {
            if (TabletAccess.IsAdmin()) return Apply();
            var psi = new ProcessStartInfo(Application.ExecutablePath, "--port-access");
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;
            try
            {
                using (var p = Process.Start(psi))
                {
                    if (p == null || !p.WaitForExit(30000)) return false;
                }
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) throw new OperationCanceledException();
                return false;
            }
            Thread.Sleep(300);
            return Has();
        }

        static string Run(string args)
        {
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (var p = Process.Start(psi))
                {
                    string saida = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return null; }
                    return saida;
                }
            }
            catch { return null; }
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
        ToolStripMenuItem menuAuto;
        ToolStripMenuItem menuUpdate;      // ETAPA 29: verificar agora / instalar
        ToolStripMenuItem menuUpdateAuto;  // atualizacao automatica
        ToolStripMenuItem menuUpdateLast;  // estado da ultima verificacao
        ToolStripMenuItem menuUpdateInstall; // instalar a versao baixada
        bool updateBalloonShown;
        ToolStripMenuItem menuTablet, menuTabletRemove, menuRestart;

        public TrayApp()
        {
            sampler.Sample();
            Thread.Sleep(300);
            sampler.Sample();

            try { AppSettings.Init(sampler.Local.Dir); } catch { }
            try { Integrity.Init(sampler.Local.Dir); } catch { }

            // ETAPA 24: quando o Windows nega a porta (código 5 / 10013) com a
            // porta livre, falta a reserva de URL do HTTP.sys - caso clássico de
            // quem inicia pelo Windows, sem administrador. Uma vez criada, a
            // porta abre em qualquer arranque.
            bool reservaFeita = false;
            try
            {
                if (PortAccess.Has()) reservaFeita = true;
                else if (TabletAccess.IsAdmin()) reservaFeita = PortAccess.Apply();
            }
            catch { }

            server = new HttpServer(sampler, port);
            bool ok = server.Start();
            if (!ok && IsAccessDenied(server.LastErrorCode) && !PortAccess.Has())
            {
                try
                {
                    AppSettings.Log("porta: negada pelo Windows - criando a reserva de URL");
                    if (PortAccess.ApplyElevated())
                    {
                        reservaFeita = true;
                        ok = server.Start();
                        AppSettings.Log(ok ? "porta: aberta depois da reserva de URL" : "porta: reserva criada, escuta ainda falhou");
                    }
                    else AppSettings.Log("porta: reserva de URL nao foi criada");
                }
                catch (OperationCanceledException) { AppSettings.Log("porta: reserva de URL cancelada"); }
                catch (Exception ex) { try { AppSettings.Log("porta: falha ao reservar a URL: " + ex.Message); } catch { } }
            }


            // ETAPA 13: a coleta roda em thread própria (Sampler), fora da thread
            // da interface. O timer da bandeja só vigia a porta, a cada 2 s.
            try { sampler.Start(); } catch { }
            timer = new System.Windows.Forms.Timer { Interval = 2000 };
            timer.Tick += (s, e) =>
            {
                UiHealth.Beat(2000);
                if (++ticks % 5 == 0) { try { server.Ensure(); } catch { } }
            };
            timer.Start();

            var menu = new ContextMenuStrip();
            menu.Items.Add("Snoop View — abrir painel", null, (s, e) => OpenPanel());
            menu.Items.Add(new ToolStripSeparator());
            var addr = menu.Items.Add("Endereço do dispositivo: " + TabletUrl());
            ((ToolStripMenuItem)addr).Click += (s, e) => Clipboard.SetText(TabletUrl());
            menu.Items.Add("Copiar endereço para o dispositivo", null, (s, e) => Clipboard.SetText(TabletUrl()));
            menuTablet = new ToolStripMenuItem("Acesso pelo dispositivo: verificando…");
            menuTablet.Click += (s, e) => TabletAccessClicked();
            menu.Items.Add(menuTablet);
            menuTabletRemove = new ToolStripMenuItem("Remover liberação do dispositivo…");
            menuTabletRemove.Click += (s, e) => RemoveTabletAccess();
            menu.Items.Add(menuTabletRemove);
            // ETAPA 20: a porta pode ficar presa por uma escuta morta ou por outro programa.
            // Este item fecha e reabre a escuta sem precisar sair e abrir o app de novo.
            menuRestart = new ToolStripMenuItem("Reiniciar servidor (porta ocupada)…");
            menuRestart.ToolTipText = "fecha e reabre a escuta da porta " + port + " e mostra o resultado";
            menuRestart.Click += (s, e) => RestartServer();
            menu.Items.Add(menuRestart);
            menu.Items.Add("Configurações do painel…", null, (s, e) => Process.Start(new ProcessStartInfo(TabletUrl() + "?abrir=config") { UseShellExecute = true }));
            menu.Items.Add(new ToolStripSeparator());
            var autostart = new ToolStripMenuItem("Iniciar com o Windows") { CheckOnClick = true };
            autostart.Checked = Autostart.Enabled;
            autostart.Click += (s, e) => Autostart.Set(autostart.Checked);
            menuAuto = autostart;
            menu.Items.Add(autostart);
            var pawnSetup = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "extras", "PawnIO_setup.exe");
            if (!PawnIo.Installed && File.Exists(pawnSetup))
                menu.Items.Add("Instalar driver de sensores (PawnIO)", null, (s, e) => PawnIo.Install(pawnSetup));
            // ETAPA 29: atualizacao automatica
            menu.Items.Add(new ToolStripSeparator());
            menuUpdate = new ToolStripMenuItem("Verificar atualização agora");
            menuUpdate.Click += (s, e) => Updater.CheckInBackground(true);
            menu.Items.Add(menuUpdate);
            menuUpdateInstall = new ToolStripMenuItem("Instalar e reiniciar…") { Visible = false };
            menuUpdateInstall.Click += (s, e) => InstallUpdate();
            menu.Items.Add(menuUpdateInstall);
            menuUpdateLast = new ToolStripMenuItem("Atualizações: verificando…") { Enabled = false };
            menu.Items.Add(menuUpdateLast);
            menuUpdateAuto = new ToolStripMenuItem("Atualizar automaticamente") { CheckOnClick = true, Checked = AppSettings.AutoUpdate };
            menuUpdateAuto.Click += (s, e) => AppSettings.SetAutoUpdate(menuUpdateAuto.Checked);
            menu.Items.Add(menuUpdateAuto);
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
            menu.Opening += (s, e) => { RefreshTabletAccess(); RefreshUpdateMenu(); };
            Updater.Changed += () => { try { if (tray != null) tray.ContextMenuStrip.BeginInvoke(new Action(RefreshUpdateMenu)); } catch { } };
            try { Updater.Start(); } catch { }
            Program.SettingsChanged = ApplySettings;
            ApplySettings();
            RefreshTabletAccess();
            if (AppSettings.TrayBalloon) ShowBalloon("Painel pronto em " + TabletUrl());
            // ETAPA 20: se a porta já estiver presa no arranque, avisa em vez de ficar mudo.
            if (!ok) ShowBalloon("A porta " + port + " não abriu" + (string.IsNullOrEmpty(server.LastError) ? "." : ": " + server.LastError) + " Use “Reiniciar servidor (porta ocupada)…” no menu.");
        }

        void RefreshUpdateMenu()
        {
            try
            {
                if (menuUpdateAuto != null) menuUpdateAuto.Checked = AppSettings.AutoUpdate;
                if (menuUpdateLast == null) return;
                bool ready = Updater.HasReady;
                if (menuUpdateInstall != null)
                {
                    menuUpdateInstall.Visible = ready;
                    menuUpdateInstall.Enabled = ready;
                    if (ready) menuUpdateInstall.Text = "Instalar " + Updater.Latest + " e reiniciar…";
                }
                if (menuUpdate != null) menuUpdate.Enabled = !Updater.IsBusy;
                if (menuUpdate != null) menuUpdate.Text = Updater.IsBusy ? "Verificando atualização…" : "Verificar atualização agora";
                string st = Updater.State;
                string txt;
                if (st == "downloading") txt = "Atualizações: baixando " + Updater.Latest + "…";
                else if (st == "ready") txt = "Atualizações: " + Updater.Latest + " pronta para instalar";
                else if (st == "installing") txt = "Atualizações: instalando…";
                else if (st == "checking") txt = "Atualizações: verificando…";
                else if (st == "current") txt = "Atualizações: tudo em dia (v" + Program.AppVersion + ")";
                else if (st == "error") txt = "Atualizações: " + (string.IsNullOrEmpty(Updater.LastError) ? "falhou" : Updater.LastError);
                else txt = "Atualizações: automáticas" + (AppSettings.AutoUpdate ? "" : " (desligadas)");
                menuUpdateLast.Text = txt + (AppSettings.AutoUpdate ? "" : " · modo manual");
                menuUpdateLast.ToolTipText = string.IsNullOrEmpty(AppSettings.LastCheck) ? "verificação automática a cada 6 horas" : "última verificação: " + AppSettings.LastCheck;
                if (ready && !updateBalloonShown)
                {
                    updateBalloonShown = true;
                    ShowBalloon("Atualização " + Updater.Latest + " baixada. No menu da bandeja, escolha “Instalar " + Updater.Latest + " e reiniciar…”.");
                }
            }
            catch { }
        }

        void InstallUpdate()
        {
            try
            {
                if (!Updater.HasReady) { RefreshUpdateMenu(); return; }
                if (MessageBox.Show("Instalar a versão " + Updater.Latest + " agora? O painel fecha por alguns segundos e volta sozinho.", "Snoop View", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                if (Updater.ApplyAndRestart()) ExitApp();
                else MessageBox.Show("Não foi possível instalar agora. Tente de novo pelo menu.", "Snoop View", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
        }

        // ETAPA 11: o que muda na bandeja sem reiniciar o aplicativo
        public void ApplySettings()
        {
            try { sampler.SetInterval(AppSettings.CollectMs); } catch { }
            try
            {
                if (tray != null) tray.Text = "Snoop View" + (server != null && server.LastError.Length > 0 ? " (porta ocupada)" : "");
                if (menuAuto != null) menuAuto.Checked = Autostart.Enabled;
                RefreshUpdateMenu();
            }
            catch { }
        }

        void RefreshTabletAccess()
        {
            try
            {
                var st = TabletAccess.Query();
                if (menuTablet != null)
                {
                    menuTablet.Text = st.Enabled ? "Acesso pelo dispositivo: liberado" : "Acesso pelo dispositivo: liberar…";
                    menuTablet.ToolTipText = st.Enabled
                        ? "Regra de entrada TCP 8090 ativa. Use o item abaixo para remover."
                        : "Cria a regra de entrada TCP 8090 no firewall (pede administrador uma vez).";
                }
                if (menuTabletRemove != null)
                {
                    menuTabletRemove.Visible = st.Exists;
                    menuTabletRemove.Enabled = st.Exists;
                }
            }
            catch { }
        }

        void TabletAccessClicked()
        {
            try
            {
                var st = TabletAccess.Query();
                if (st.Enabled)
                {
                    ShowBalloon("O acesso pelo dispositivo já está liberado. Para bloquear, use “Remover liberação do dispositivo…” no menu.");
                    return;
                }
                SetTabletAccess(true);
            }
            catch (Exception ex) { ShowBalloon("Não foi possível consultar o firewall: " + ex.Message); }
        }

        void RemoveTabletAccess()
        {
            if (MessageBox.Show("Remover a liberação do firewall para outros dispositivos?\n\nO painel continua aberto neste PC, mas o dispositivo deixa de acessar o endereço até você liberar de novo.",
                "Snoop View", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            SetTabletAccess(false);
        }

        void SetTabletAccess(bool add)
        {
            try
            {
                bool ok = TabletAccess.ApplyElevated(add);
                RefreshTabletAccess();
                if (!ok)
                {
                    ShowBalloon(add
                        ? "Não foi possível liberar o acesso. A regra não foi criada; o painel continua só neste PC."
                        : "Não foi possível remover a liberação. A regra continua como estava.");
                    return;
                }
                ShowBalloon(add
                    ? "Acesso liberado para a rede. Abra " + TabletUrl()
                    : "Liberação removida. Outros dispositivos não acessam mais o painel até liberar de novo.");
            }
            catch (OperationCanceledException)
            {
                RefreshTabletAccess();
                ShowBalloon("Liberação cancelada. O painel continua acessível só neste PC.");
            }
            catch (Exception ex)
            {
                RefreshTabletAccess();
                ShowBalloon("Não foi possível alterar o firewall: " + ex.Message);
            }
        }
        public void ShowBalloon(string text)
        {
            try { if (tray != null) tray.ShowBalloonTip(5000, "Snoop View", text, ToolTipIcon.Info); }
            catch { }
        }

        // ETAPA 20: fecha a escuta e tenta de novo na mesma porta. Serve para porta presa
        // por uma escuta morta ou por outro programa que liberou o lugar nesse meio-tempo.
        void RestartServer()
        {
            try
            {
                server.Stop();
                Thread.Sleep(350);
                bool ok = server.Start();
                // ETAPA 24: porta livre e ainda assim negada = falta a reserva de
                // URL do HTTP.sys. Uma vez criada, o painel abre sem administrador.
                if (!ok && IsAccessDenied(server.LastErrorCode))
                {
                    if (MessageBox.Show("A porta " + port + " está negada pelo Windows.\n\n" + server.LastError +
                            "\n\nNada está escutando nessa porta: o HTTP.sys recusou a escuta porque o aplicativo abriu sem administrador e a reserva da porta ainda não existe.\n\nCriar a reserva agora? (pede administrador uma única vez)",
                            "Snoop View", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        try
                        {
                            if (PortAccess.ApplyElevated())
                            {
                                server.Stop();
                                Thread.Sleep(300);
                                ok = server.Start();
                                try { AppSettings.Log(ok ? "bandeja: porta liberada pela reserva de URL" : "bandeja: reserva de URL criada, escuta ainda falhou"); } catch { }
                            }
                        }
                        catch (OperationCanceledException) { }
                    }
                }
                string state = ok ? ("escutando em " + TabletUrl()) : ("porta " + port + " sem resposta" + (string.IsNullOrEmpty(server.LastError) ? "" : ": " + server.LastError));
                try { AppSettings.Log("bandeja: servidor reiniciado (" + state + ")"); } catch { }
                if (ok) { ShowBalloon("Servidor reiniciado. Painel em " + TabletUrl()); return; }
                ShowBalloon("A porta " + port + " não abriu. " + server.LastError);
                bool acesso = IsAccessDenied(server.LastErrorCode);
                if (MessageBox.Show("A porta " + port + " continua sem abrir.\n\n" + server.LastError +
                        (acesso
                            ? "\n\nO Windows negou a permissão de escuta. Rode o Snoop View como administrador uma vez (ou crie a reserva da porta pelo menu) para liberar."
                            : "\n\nO caso comum é outro programa escutando nessa porta. Quer ver quais processos estão nela?"),
                        "Snoop View", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes && !acesso)
                    ShowPortOwners();
            }
            catch (Exception ex) { ShowBalloon("Não foi possível reiniciar o servidor: " + ex.Message); }
        }

        // ETAPA 24: 5 = ERROR_ACCESS_DENIED do HTTP.sys; 10013 = WSAEACCES.
        static bool IsAccessDenied(int codigo) { return codigo == 5 || codigo == 10013; }

        void ShowPortOwners()
        {
            try
            {
                var psi = new ProcessStartInfo("netstat", "-ano") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    string txt = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    var sb = new StringBuilder();
                    foreach (var line in txt.Split('\n'))
                    {
                        if (line.IndexOf(":" + port + " ", StringComparison.Ordinal) < 0) continue;
                        if (line.IndexOf("LISTENING", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        sb.AppendLine(line.Trim());
                    }
                    MessageBox.Show(sb.Length > 0 ? sb.ToString() : "Nada escutando na porta " + port + " neste instante.",
                        "Porta " + port, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex) { MessageBox.Show("Não foi possível listar a porta: " + ex.Message, "Snoop View"); }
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
            try { sampler.Stop(); } catch { }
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
