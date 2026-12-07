using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SnoopMon
{
    // ETAPA 06: histórico persistente em arquivos locais, fora de www.
    // Nada é carregado inteiro em RAM: a consulta percorre os arquivos por streaming.
    public class LocalHistory
    {
        public const int SampleSeconds = AppSettings.DefaultHistorySec; // padrao da ETAPA 11 (ajustavel)
        public const int DefaultRetentionDays = 7;
        public const int MaxRetentionDays = 365;
        const long MaxBytes = 268435456L; // 256 MB

        readonly object sync = new object();
        readonly string dir;
        int retentionDays = DefaultRetentionDays;
        int sampleSeconds = AppSettings.DefaultHistorySec;
        long nextSampleAt;
        long lastCleanupAt;
        long lastSampleAt;

        class SeriesDef
        {
            public string Id, Name, Unit, Sensor, Group;
            public int Index;
            public SeriesDef(string id, string name, string unit, string sensor, string group, int index)
            { Id = id; Name = name; Unit = unit; Sensor = sensor; Group = group; Index = index; }
        }

        static readonly SeriesDef[] Series = new SeriesDef[]
        {
            new SeriesDef("cpu.total", "CPU total", "%", "PDH · Processor Information", "CPU", 1),
            new SeriesDef("cpu.clock", "Clock da CPU", "MHz", "PDH · % Processor Performance", "CPU", 2),
            new SeriesDef("cpu.temp", "Temperatura da CPU", "°C", "LHM/PawnIO · CPU Package", "CPU", 3),
            new SeriesDef("cpu.power", "Potência da CPU", "W", "LHM/Afterburner · CPU Package", "CPU", 4),
            new SeriesDef("gpu.use", "Uso da GPU", "%", "PDH · GPU Engine", "GPU", 5),
            new SeriesDef("gpu.temp", "Temperatura da GPU", "°C", "LHM · GPU Core", "GPU", 6),
            new SeriesDef("gpu.hot", "Hotspot da GPU", "°C", "LHM · GPU Hot Spot", "GPU", 7),
            new SeriesDef("gpu.memtemp", "Temperatura da VRAM", "°C", "LHM · GPU Memory Junction", "GPU", 8),
            new SeriesDef("gpu.vram", "VRAM usada", "MB", "LHM · GPU Memory Used", "GPU", 9),
            new SeriesDef("mem.pct", "Uso da RAM", "%", "GlobalMemoryStatusEx", "RAM", 10),
            new SeriesDef("mem.used", "RAM usada", "MB", "GlobalMemoryStatusEx", "RAM", 11),
            new SeriesDef("mem.cache", "Cache", "MB", "PDH · Memory Cache Bytes", "RAM", 12),
            new SeriesDef("mem.commit", "Commit", "MB", "PDH · Memory Committed Bytes", "RAM", 13),
            new SeriesDef("net.down", "Download", "B/s", "NetworkInterface · IPv4", "Rede", 14),
            new SeriesDef("net.up", "Upload", "B/s", "NetworkInterface · IPv4", "Rede", 15),
            new SeriesDef("net.ping", "Ping do gateway", "ms", "ICMP · gateway local", "Rede", 16),
            new SeriesDef("net.loss", "Perda de pacotes", "%", "ICMP · gateway local", "Rede", 17),
            new SeriesDef("disk.fill", "Ocupação máxima", "%", "WMI · Win32_LogicalDisk", "Discos", 18),
            new SeriesDef("disk.temp", "Temperatura máxima", "°C", "LHM · Storage", "Discos", 19),
            new SeriesDef("disk.read", "Leitura dos discos", "B/s", "PDH · LogicalDisk", "Discos", 20),
            new SeriesDef("disk.write", "Escrita dos discos", "B/s", "PDH · LogicalDisk", "Discos", 21)
        };

        class Agg
        {
            public long From, To, Bucket;
            public int Buckets;
            public double Min = double.MaxValue, Max = double.MinValue, Sum, Last;
            public long Count, MinAt, MaxAt, LastAt;
            public double[] BSum;
            public long[] BT;
            public int[] BN;
            public Agg(long from, long to, long bucket, int buckets)
            {
                From = from; To = to; Bucket = bucket; Buckets = buckets;
                BSum = new double[buckets]; BT = new long[buckets]; BN = new int[buckets];
            }
            public void Add(double v, long t)
            {
                if (v < 0) return;
                if (v < Min) { Min = v; MinAt = t; }
                if (v > Max) { Max = v; MaxAt = t; }
                Sum += v; Count++; Last = v; LastAt = t;
                int b = Bucket > 0 ? (int)((t - From) / Bucket) : 0;
                if (b < 0) b = 0;
                if (b >= Buckets) b = Buckets - 1;
                BSum[b] += v; BT[b] += t; BN[b]++;
            }
        }

        class AlertRec
        {
            public string Id = "", RuleId = "", Name = "", Category = "", Sensor = "", Severity = "", Unit = "", State = "", Detail = "", Note = "";
            public long Start, End, Updated;
            public double Threshold = -1, Value = -1, Peak = -1;
            public int Repeat;
            public bool Muted;
        }

        public LocalHistory()
        {
            string preferred = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "history");
            string chosen = CanUse(preferred) ? preferred : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnoopView", "history");
            try { Directory.CreateDirectory(chosen); } catch { }
            dir = chosen;
            LoadSettings();
            Cleanup();
        }

        static bool CanUse(string d)
        {
            try
            {
                Directory.CreateDirectory(d);
                string probe = Path.Combine(d, ".write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        void LoadSettings()
        {
            try
            {
                string f = Path.Combine(dir, "settings.txt");
                if (!File.Exists(f)) return;
                foreach (string raw in File.ReadAllLines(f))
                {
                    string line = raw.Trim();
                    int p = line.IndexOf('=');
                    if (p <= 0) continue;
                    if (line.Substring(0, p).Trim() == "retention")
                    {
                        int d;
                        if (int.TryParse(line.Substring(p + 1).Trim(), out d)) retentionDays = ClampDays(d);
                    }
                    else if (line.Substring(0, p).Trim() == "sample")
                    {
                        int s;
                        if (int.TryParse(line.Substring(p + 1).Trim(), out s)) sampleSeconds = ClampSample(s, sampleSeconds);
                    }
                }
            }
            catch { }
        }

        void SaveSettings()
        {
            try
            {
                string f = Path.Combine(dir, "settings.txt");
                string text = "retention=" + retentionDays.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                    "sample=" + sampleSeconds.ToString(CultureInfo.InvariantCulture) + "\r\n";
                string err;
                if (!Integrity.AtomicText(f, text, out err)) File.WriteAllText(f, text, new UTF8Encoding(false));
            }
            catch { }
        }

        static int ClampDays(int d)
        {
            if (d < 1) return 1;
            if (d > MaxRetentionDays) return MaxRetentionDays;
            return d;
        }

        // o gravador le os mesmos passos que a coleta, para nao encher o disco
        static int ClampSample(int s, int fallback)
        {
            if (s < AppSettings.MinHistorySec || s > AppSettings.MaxHistorySec) return fallback;
            return s;
        }

        public void Add(Metrics m, long t)
        {
            if (m == null) return;
            bool clean = false;
            lock (sync)
            {
                if (nextSampleAt > 0 && t < nextSampleAt) return;
                nextSampleAt = t + sampleSeconds * 1000L;
                lastSampleAt = t;
                try
                {
                    string path = Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
                    WriteLine(path, BuildLine(m, t));
                }
                catch { }
                if (lastCleanupAt == 0) lastCleanupAt = t;
                if (t - lastCleanupAt >= 3600000L) { lastCleanupAt = t; clean = true; }
            }
            if (clean) Cleanup();
        }

        static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "-1";
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }

        static string BuildLine(Metrics m, long t)
        {
            double fill = -1, temp = -1;
            if (m.Disks != null)
            {
                foreach (DiskStat d in m.Disks)
                {
                    if (d.Total > 0) { double f = (1.0 - (double)d.Free / d.Total) * 100.0; if (f > fill) fill = f; }
                    if (d.Temp > temp) temp = d.Temp;
                }
            }
            string[] v = new string[22];
            v[0] = t.ToString(CultureInfo.InvariantCulture);
            v[1] = Num(m.CpuTotal);
            v[2] = Num(m.CpuMhz);
            v[3] = Num(m.CpuTemp);
            v[4] = Num(m.CpuPower);
            v[5] = Num(m.GpuPercent);
            v[6] = Num(m.GpuTemp);
            v[7] = Num(m.GpuHot);
            v[8] = Num(m.GpuMemTemp);
            v[9] = Num(m.GpuMemUsed);
            v[10] = Num(m.MemPercent);
            v[11] = Num(m.MemUsed / 1048576.0);
            v[12] = Num(m.MemCached / 1048576.0);
            v[13] = Num(m.MemCommitted / 1048576.0);
            v[14] = Num(m.NetDown);
            v[15] = Num(m.NetUp);
            v[16] = Num(m.NetPing);
            v[17] = Num(m.NetLoss);
            v[18] = Num(fill);
            v[19] = Num(temp);
            v[20] = Num(m.DiskRead);
            v[21] = Num(m.DiskWrite);
            return string.Join(",", v);
        }

        static void WriteLine(string path, string line)
        {
            using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
            using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
            { sw.WriteLine(line); }
        }

        static string[] MetricFiles(string dir)
        {
            try
            {
                string[] all = Directory.GetFiles(dir, "*.csv");
                var list = new List<string>();
                foreach (string f in all) if (!Path.GetFileName(f).StartsWith("alerts-", StringComparison.OrdinalIgnoreCase)) list.Add(f);
                list.Sort(StringComparer.Ordinal);
                return list.ToArray();
            }
            catch { return new string[0]; }
        }

        static string[] AlertFiles(string dir)
        {
            try
            {
                string[] all = Directory.GetFiles(dir, "alerts-*.csv");
                Array.Sort(all, StringComparer.Ordinal);
                return all;
            }
            catch { return new string[0]; }
        }

        static DateTime FileDate(string path, bool alert)
        {
            try
            {
                string n = Path.GetFileNameWithoutExtension(path);
                if (alert && n.StartsWith("alerts-", StringComparison.OrdinalIgnoreCase)) n = n.Substring(7);
                DateTime d;
                if (DateTime.TryParseExact(n, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            }
            catch { }
            return DateTime.MinValue;
        }

        static long ParseLong(string s)
        {
            long v;
            if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            return 0;
        }

        static double ParseDouble(string s)
        {
            double v;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return -1;
        }

        static string Csv(string s)
        {
            if (s == null) s = "";
            bool q = s.IndexOf(',') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0;
            if (!q) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        static List<string> CsvFields(string line)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    }
                    else sb.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { list.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(c);
            }
            list.Add(sb.ToString());
            return list;
        }

        static string Safe(string s, int max)
        {
            if (s == null) return "";
            s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (s.Length > max) s = s.Substring(0, max);
            return s;
        }

        public bool RecordAlert(Dictionary<string, string> f)
        {
            if (f == null) return false;
            string id = Safe(Get(f, "id"), 160);
            if (id.Length == 0) return false;
            long start = ParseLong(Get(f, "start"));
            if (start <= 0) start = Now();
            long end = ParseLong(Get(f, "end"));
            string state = Safe(Get(f, "state"), 20);
            if (state.Length == 0) state = "ativo";
            if (end <= 0 && state != "ativo") end = Now();
            string[] v = new string[18];
            v[0] = Csv(id);
            v[1] = start.ToString(CultureInfo.InvariantCulture);
            v[2] = end.ToString(CultureInfo.InvariantCulture);
            v[3] = Now().ToString(CultureInfo.InvariantCulture);
            v[4] = Csv(Safe(Get(f, "ruleId"), 60));
            v[5] = Csv(Safe(Get(f, "name"), 140));
            v[6] = Csv(Safe(Get(f, "category"), 40));
            v[7] = Csv(Safe(Get(f, "sensor"), 100));
            v[8] = Csv(Safe(Get(f, "severity"), 10));
            v[9] = Num(ParseDouble(Get(f, "threshold")));
            v[10] = Num(ParseDouble(Get(f, "value")));
            v[11] = Num(ParseDouble(Get(f, "peak")));
            v[12] = Csv(Safe(Get(f, "unit"), 12));
            v[13] = Csv(state);
            v[14] = Csv(Safe(Get(f, "detail"), 360));
            v[15] = Csv(Safe(Get(f, "note"), 260));
            v[16] = Safe(Get(f, "repeat"), 12);
            v[17] = Get(f, "muted") == "1" || Get(f, "muted") == "true" ? "1" : "0";
            try
            {
                lock (sync)
                {
                    string path = Path.Combine(dir, "alerts-" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv");
                    WriteLine(path, string.Join(",", v));
                }
                return true;
            }
            catch { return false; }
        }

        static string Get(Dictionary<string, string> f, string k)
        {
            string v;
            return f.TryGetValue(k, out v) && v != null ? v : "";
        }

        static long Now() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        static DateTime LocalDate(long t)
        {
            try { return DateTimeOffset.FromUnixTimeMilliseconds(t).LocalDateTime; }
            catch { return DateTime.Now; }
        }

        void Cleanup()
        {
            int days;
            lock (sync) days = retentionDays;
            long cutoff = Now() - days * 86400000L;
            DateTime cutLocal = LocalDate(cutoff).Date;
            lock (sync)
            {
                foreach (string f in MetricFiles(dir))
                {
                    DateTime fd = FileDate(f, false);
                    if (fd != DateTime.MinValue && fd < cutLocal) { TryDelete(f); continue; }
                    if (fd != DateTime.MinValue && fd == cutLocal) TrimMetric(f, cutoff);
                }
                foreach (string f in AlertFiles(dir))
                {
                    DateTime fd = FileDate(f, true);
                    if (fd != DateTime.MinValue && fd < cutLocal) { TryDelete(f); continue; }
                    if (fd != DateTime.MinValue && fd == cutLocal) TrimAlert(f, cutoff);
                }
                EnforceSize();
                lastCleanupAt = Now();
            }
        }

        static void TryDelete(string f) { try { File.Delete(f); } catch { } }

        static void ReplaceLines(string path, List<string> keep)
        {
            try
            {
                if (keep.Count == 0) { File.Delete(path); return; }
                string tmp = path + ".tmp";
                File.WriteAllLines(tmp, keep.ToArray(), new UTF8Encoding(false));
                File.Delete(path);
                File.Move(tmp, path);
            }
            catch { try { File.Delete(path + ".tmp"); } catch { } }
        }

        static void TrimMetric(string path, long cutoff)
        {
            try
            {
                var keep = new List<string>();
                foreach (string line in File.ReadAllLines(path))
                {
                    int p = line.IndexOf(','); if (p <= 0) continue;
                    long t = ParseLong(line.Substring(0, p));
                    if (t >= cutoff) keep.Add(line);
                }
                ReplaceLines(path, keep);
            }
            catch { }
        }

        static void TrimAlert(string path, long cutoff)
        {
            try
            {
                var keep = new List<string>();
                foreach (string line in File.ReadAllLines(path))
                {
                    var f = CsvFields(line);
                    if (f.Count < 4) continue;
                    if (ParseLong(f[3]) >= cutoff) keep.Add(line);
                }
                ReplaceLines(path, keep);
            }
            catch { }
        }

        void EnforceSize()
        {
            try
            {
                var files = new List<string>();
                files.AddRange(MetricFiles(dir));
                files.AddRange(AlertFiles(dir));
                files.Sort(delegate (string a, string b)
                {
                    DateTime da = FileDate(a, Path.GetFileName(a).StartsWith("alerts-", StringComparison.OrdinalIgnoreCase));
                    DateTime db = FileDate(b, Path.GetFileName(b).StartsWith("alerts-", StringComparison.OrdinalIgnoreCase));
                    return da.CompareTo(db);
                });
                long total = 0;
                foreach (string f in files) { try { total += new FileInfo(f).Length; } catch { } }
                int removed = 0;
                while (total > MaxBytes && files.Count > 1)
                {
                    string oldest = files[0];
                    long len = 0; try { len = new FileInfo(oldest).Length; } catch { }
                    TryDelete(oldest);
                    files.RemoveAt(0);
                    total -= len;
                    removed++;
                }
                if (removed > 0) AppSettings.Log("historico: " + removed.ToString() + " arquivo(s) removido(s) acima de 256 MB");
            }
            catch { }
        }

        public string StatusJson()
        {
            int days, sample; lock (sync) { days = retentionDays; sample = sampleSeconds; }
            long bytes = 0; int files = 0; long samples = 0;
            long from = 0, to = 0;
            foreach (string f in MetricFiles(dir))
            {
                files++;
                try { bytes += new FileInfo(f).Length; } catch { }
                try
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length == 0) continue;
                            samples++;
                            int p = line.IndexOf(','); if (p <= 0) continue;
                            long t = ParseLong(line.Substring(0, p));
                            if (t <= 0) continue;
                            if (from == 0 || t < from) from = t;
                            if (t > to) to = t;
                        }
                    }
                }
                catch { }
            }
            foreach (string f in AlertFiles(dir)) { files++; try { bytes += new FileInfo(f).Length; } catch { } }
            int alertTotal; ReadAlerts(0, long.MaxValue, 0, out alertTotal);
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"retentionDays\":").Append(days)
              .Append(",\"defaultRetentionDays\":").Append(DefaultRetentionDays)
              .Append(",\"maxRetentionDays\":").Append(MaxRetentionDays)
              .Append(",\"sampleSeconds\":").Append(sample)
              .Append(",\"sampleChoices\":[10,15,30,60,120,300]")
              .Append(",\"defaultSampleSeconds\":").Append(AppSettings.DefaultHistorySec)
              .Append(",\"maxBytes\":").Append(MaxBytes)
              .Append(",\"bytes\":").Append(bytes)
              .Append(",\"files\":").Append(files)
              .Append(",\"samples\":").Append(samples)
              .Append(",\"alerts\":").Append(alertTotal)
              .Append(",\"dataFrom\":").Append(from == 0 ? "null" : from.ToString(CultureInfo.InvariantCulture))
              .Append(",\"dataTo\":").Append(to == 0 ? "null" : to.ToString(CultureInfo.InvariantCulture))
              .Append(",\"lastSample\":").Append(lastSampleAt > 0 ? lastSampleAt.ToString(CultureInfo.InvariantCulture) : (to > 0 ? to.ToString(CultureInfo.InvariantCulture) : "null"))
              .Append(",\"lastCleanup\":").Append(lastCleanupAt > 0 ? lastCleanupAt.ToString(CultureInfo.InvariantCulture) : "null")
              .Append(",\"storage\":\"local\",\"dir\":\"history\"}");
            return sb.ToString();
        }

        public string SetRetentionJson(int days)
        {
            days = ClampDays(days);
            lock (sync) { retentionDays = days; SaveSettings(); }
            Cleanup();
            return StatusJson();
        }

        // ETAPA 11: intervalo do historico local (10 s a 5 min)
        public string SetSampleJson(int seconds)
        {
            lock (sync)
            {
                int fallback = sampleSeconds;
                sampleSeconds = ClampSample(seconds, fallback);
                // a proxima gravacao respeita o novo intervalo a partir de agora
                if (sampleSeconds > fallback) nextSampleAt = Math.Max(nextSampleAt, lastSampleAt + sampleSeconds * 1000L);
                SaveSettings();
                AppSettings.Log("historico: gravando a cada " + sampleSeconds.ToString() + " s");
            }
            return StatusJson();
        }

        public string ErrorJson(string msg)
        {
            return "{\"ok\":false,\"error\":\"" + Esc(msg) + "\"}";
        }

        public string QueryJson(long from, long to, int days, bool compare)
        {
            int retention; lock (sync) retention = retentionDays;
            long now = Now();
            if (days < 1) days = 1;
            if (days > MaxRetentionDays) days = MaxRetentionDays;
            if (to <= 0) to = now;
            if (to > now) to = now;
            if (from <= 0) from = to - days * 86400000L;
            if (from >= to) from = to - 86400000L;
            long maxBack = retention * 86400000L;
            long earliest = now - maxBack;
            if (from < earliest) from = earliest;
            long span = to - from;
            if (span < 1000) span = 1000;
            int buckets = 360;
            long bucket = Math.Max(30000L, span / buckets);
            buckets = (int)(span / bucket) + 1;
            if (buckets < 2) buckets = 2;
            var cur = new Agg[Series.Length];
            for (int i = 0; i < Series.Length; i++) cur[i] = new Agg(from, to, bucket, buckets);
            long prevFrom = from - span;
            if (prevFrom < earliest) prevFrom = earliest;
            long prevTo = from;
            bool hasPrev = compare && prevTo > prevFrom;
            Agg[] prev = null;
            if (hasPrev)
            {
                prev = new Agg[Series.Length];
                for (int i = 0; i < Series.Length; i++) prev[i] = new Agg(prevFrom, prevTo, bucket, buckets);
            }
            int samples = 0, prevSamples = 0;
            long covFrom = 0, covTo = 0;
            foreach (string f in MetricFiles(dir))
            {
                DateTime fd = FileDate(f, false);
                DateTime localFrom = LocalDate(hasPrev ? prevFrom : from).Date.AddDays(-1);
                DateTime localTo = LocalDate(to).Date.AddDays(1);
                if (fd != DateTime.MinValue && (fd < localFrom || fd > localTo)) continue;
                try
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length == 0) continue;
                            string[] p = line.Split(',');
                            if (p.Length < 22) continue;
                            long t = ParseLong(p[0]);
                            if (t <= 0) continue;
                            if (t >= from && t <= to)
                            {
                                samples++;
                                if (covFrom == 0 || t < covFrom) covFrom = t;
                                if (t > covTo) covTo = t;
                                for (int i = 0; i < Series.Length; i++) cur[i].Add(ParseDouble(p[Series[i].Index]), t);
                            }
                            else if (hasPrev && t >= prevFrom && t < prevTo)
                            {
                                prevSamples++;
                                for (int i = 0; i < Series.Length; i++) prev[i].Add(ParseDouble(p[Series[i].Index]), t);
                            }
                        }
                    }
                }
                catch { }
            }
            int alertTotal;
            List<AlertRec> alerts = ReadAlerts(from, to, 300, out alertTotal);
            int prevAlertTotal = 0;
            if (hasPrev) ReadAlerts(prevFrom, prevTo, 0, out prevAlertTotal);
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"from\":").Append(from).Append(",\"to\":").Append(to)
              .Append(",\"prevFrom\":").Append(hasPrev ? prevFrom : 0)
              .Append(",\"prevTo\":").Append(hasPrev ? prevTo : 0)
              .Append(",\"now\":").Append(now).Append(",\"days\":").Append(days)
              .Append(",\"compare\":").Append(hasPrev ? "true" : "false")
              .Append(",\"bucket\":").Append(bucket)
              .Append(",\"samples\":").Append(samples)
              .Append(",\"prevSamples\":").Append(prevSamples)
              .Append(",\"retentionDays\":").Append(retention)
              .Append(",\"sampleSeconds\":").Append(SampleSeconds)
              .Append(",\"coverageFrom\":").Append(covFrom == 0 ? "null" : covFrom.ToString(CultureInfo.InvariantCulture))
              .Append(",\"coverageTo\":").Append(covTo == 0 ? "null" : covTo.ToString(CultureInfo.InvariantCulture))
              .Append(",\"alertTotal\":").Append(alertTotal)
              .Append(",\"prevAlertTotal\":").Append(prevAlertTotal)
              .Append(",\"alerts\":[");
            for (int i = 0; i < alerts.Count; i++)
            {
                if (i > 0) sb.Append(',');
                AlertRec a = alerts[i];
                sb.Append("{\"id\":\"").Append(Esc(a.Id)).Append("\",\"ruleId\":\"").Append(Esc(a.RuleId))
                  .Append("\",\"name\":\"").Append(Esc(a.Name)).Append("\",\"category\":\"").Append(Esc(a.Category))
                  .Append("\",\"sensor\":\"").Append(Esc(a.Sensor)).Append("\",\"severity\":\"").Append(Esc(a.Severity))
                  .Append("\",\"unit\":\"").Append(Esc(a.Unit)).Append("\",\"state\":\"").Append(Esc(a.State))
                  .Append("\",\"detail\":\"").Append(Esc(a.Detail)).Append("\",\"note\":\"").Append(Esc(a.Note))
                  .Append("\",\"start\":").Append(a.Start).Append(",\"end\":").Append(a.End)
                  .Append(",\"threshold\":").Append(N(a.Threshold)).Append(",\"value\":").Append(N(a.Value))
                  .Append(",\"peak\":").Append(N(a.Peak)).Append(",\"repeat\":").Append(a.Repeat)
                  .Append(",\"muted\":").Append(a.Muted ? "true" : "false").Append("}");
            }
            sb.Append("],\"series\":{");
            for (int i = 0; i < Series.Length; i++)
            {
                if (i > 0) sb.Append(',');
                SeriesDef d = Series[i];
                sb.Append('"').Append(d.Id).Append("\":{\"name\":\"").Append(Esc(d.Name))
                  .Append("\",\"unit\":\"").Append(Esc(d.Unit)).Append("\",\"sensor\":\"").Append(Esc(d.Sensor))
                  .Append("\",\"group\":\"").Append(Esc(d.Group)).Append("\",");
                AppendStats(sb, cur[i], true);
                if (hasPrev) { sb.Append(",\"prev\":{"); AppendStats(sb, prev[i], true); sb.Append('}'); }
                sb.Append('}');
            }
            sb.Append("}}");
            return sb.ToString();
        }

        static void AppendStats(StringBuilder sb, Agg a, bool points)
        {
            sb.Append("\"count\":").Append(a.Count);
            sb.Append(",\"min\":").Append(a.Count == 0 ? "null" : N(a.Min));
            sb.Append(",\"max\":").Append(a.Count == 0 ? "null" : N(a.Max));
            sb.Append(",\"avg\":").Append(a.Count == 0 ? "null" : N(a.Sum / a.Count));
            sb.Append(",\"last\":").Append(a.Count == 0 ? "null" : N(a.Last));
            sb.Append(",\"minAt\":").Append(a.Count == 0 ? "null" : a.MinAt.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"maxAt\":").Append(a.Count == 0 ? "null" : a.MaxAt.ToString(CultureInfo.InvariantCulture));
            if (!points) return;
            sb.Append(",\"points\":[");
            bool first = true;
            for (int i = 0; i < a.Buckets; i++)
            {
                if (a.BN[i] <= 0) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('[').Append(a.BT[i] / a.BN[i]).Append(',').Append(N(a.BSum[i] / a.BN[i])).Append(']');
            }
            sb.Append(']');
        }

        static string N(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }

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

        List<AlertRec> ReadAlerts(long from, long to, int limit, out int total)
        {
            var map = new Dictionary<string, AlertRec>();
            foreach (string f in AlertFiles(dir))
            {
                try
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            List<string> p = CsvFields(line);
                            if (p.Count < 18) continue;
                            AlertRec a = new AlertRec();
                            a.Id = p[0]; a.Start = ParseLong(p[1]); a.End = ParseLong(p[2]); a.Updated = ParseLong(p[3]);
                            a.RuleId = p[4]; a.Name = p[5]; a.Category = p[6]; a.Sensor = p[7]; a.Severity = p[8];
                            a.Threshold = ParseDouble(p[9]); a.Value = ParseDouble(p[10]); a.Peak = ParseDouble(p[11]); a.Unit = p[12];
                            a.State = p[13]; a.Detail = p[14]; a.Note = p[15]; a.Repeat = (int)ParseLong(p[16]);
                            a.Muted = p[17] == "1" || p[17] == "true";
                            if (a.Id.Length == 0) continue;
                            AlertRec old;
                            if (!map.TryGetValue(a.Id, out old) || a.Updated >= old.Updated) map[a.Id] = a;
                        }
                    }
                }
                catch { }
            }
            var list = new List<AlertRec>();
            foreach (AlertRec a in map.Values)
            {
                if (a.Start > to) continue;
                if (a.End > 0 && a.End < from) continue;
                list.Add(a);
            }
            list.Sort(delegate (AlertRec a, AlertRec b) { return b.Start.CompareTo(a.Start); });
            total = list.Count;
            if (limit > 0 && list.Count > limit) list.RemoveRange(limit, list.Count - limit);
            return list;
        }

        // ---- exportacao (etapa 10) ------------------------------------------
        public string Dir { get { return dir; } }
        public int RetentionDays { get { lock (sync) { return retentionDays; } } }

        // CSV das amostras gravadas, com cabecalho legivel; -1 vira celula vazia
        public string MetricsCsv(long from, long to, out int rows)
        {
            var sb = new StringBuilder();
            rows = 0;
            DateTime localFrom = LocalDate(from).Date.AddDays(-1), localTo = LocalDate(to).Date.AddDays(1);
            sb.Append("timestamp_ms,data_hora_local,");
            for (int i = 0; i < Series.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Series[i].Id);
            }
            sb.Append("\r\n");
            foreach (string f in MetricFiles(dir))
            {
                DateTime fd = FileDate(f, false);
                if (fd != DateTime.MinValue && (fd < localFrom || fd > localTo)) continue;
                try
                {
                    using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs))
                    {
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length == 0) continue;
                            string[] p = line.Split(',');
                            if (p.Length < 22) continue;
                            long t = ParseLong(p[0]);
                            if (t < from || t > to) continue;
                            sb.Append(t).Append(',').Append(When(t));
                            for (int i = 0; i < Series.Length; i++)
                            {
                                sb.Append(',');
                                double v = ParseDouble(p[Series[i].Index]);
                                if (v >= 0) sb.Append(Num(v));
                            }
                            sb.Append("\r\n");
                            rows++;
                        }
                    }
                }
                catch { }
            }
            return sb.ToString();
        }

        // CSV dos alertas do historico local (mesmo conteudo do arquivo, com cabecalho)
        public string AlertsCsv(long from, long to, out int rows)
        {
            var sb = new StringBuilder();
            sb.Append("id,inicio,fim,atualizado,regra,nome,categoria,sensor,severidade,limite,valor,pico,unidade,estado,detalhe,observacao,repeticao,silenciado\r\n");
            int total;
            List<AlertRec> list = ReadAlerts(from, to, 0, out total);
            for (int i = 0; i < list.Count; i++)
            {
                AlertRec a = list[i];
                sb.Append(Csv(a.Id)).Append(',').Append(a.Start > 0 ? When(a.Start) : "").Append(',')
                  .Append(a.End > 0 ? When(a.End) : "").Append(',').Append(a.Updated > 0 ? When(a.Updated) : "").Append(',')
                  .Append(Csv(a.RuleId)).Append(',').Append(Csv(a.Name)).Append(',').Append(Csv(a.Category)).Append(',')
                  .Append(Csv(a.Sensor)).Append(',').Append(Csv(a.Severity)).Append(',')
                  .Append(a.Threshold >= 0 ? Num(a.Threshold) : "").Append(',')
                  .Append(a.Value >= 0 ? Num(a.Value) : "").Append(',')
                  .Append(a.Peak >= 0 ? Num(a.Peak) : "").Append(',')
                  .Append(Csv(a.Unit)).Append(',').Append(Csv(a.State)).Append(',')
                  .Append(Csv(a.Detail)).Append(',').Append(Csv(a.Note)).Append(',')
                  .Append(a.Repeat).Append(',').Append(a.Muted ? "1" : "0").Append("\r\n");
            }
            rows = list.Count;
            return sb.ToString();
        }

        static string When(long t)
        {
            try { return DateTimeOffset.FromUnixTimeMilliseconds(t).LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
            catch { return ""; }
        }
    }
}