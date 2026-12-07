using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SnoopMon
{
    // ETAPA 12: contrato unico de leitura.
    // A interface nao conhece mais o formato de cada biblioteca: recebe sempre
    // id, categoria, nome, valor, unidade, fonte, horario, estado e dispositivo.
    // Valor ausente nunca vira zero: Has=false e o estado diz o que aconteceu.
    public class SensorReading
    {
        public string Id = "", Category = "", Name = "", Unit = "", Source = "", Device = "", State = "unavailable", Note = "";
        public double Value;
        public bool Has, Est;
        public long Ts, Seen;
        public int Ttl = 5000;
    }

    public static class SensorHub
    {
        public const string Ok = "ok";
        public const string Stale = "stale";
        public const string Off = "unavailable";
        public const string Estimate = "estimated";
        public const string Warming = "warming";

        static readonly string DQ = char.ConvertFromUtf32(34);
        static readonly string BS = char.ConvertFromUtf32(92);
        static readonly object gate = new object();
        static readonly Dictionary<string, SensorReading> map = new Dictionary<string, SensorReading>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static long cycleAt;
        static int cycleMs;
        static int failures;
        static string lastError = "";

        public static void Reset()
        {
            lock (gate)
            {
                map.Clear(); touched.Clear();
                cycleAt = 0; cycleMs = 0; failures = 0; lastError = "";
            }
        }

        public static void Begin(long ts)
        {
            lock (gate) { touched.Clear(); lastError = ""; }
        }

        static long Now() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        static string J(string s) { return DQ + Esc(s) + DQ; }

        public static string Esc(string s)
        {
            if (s == null) return "";
            s = s.Replace(BS, BS + BS);
            s = s.Replace(DQ, BS + DQ);
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s;
        }

        static SensorReading Get(string id, string cat, string name, string unit, string source, string device, int ttl)
        {
            SensorReading r;
            if (!map.TryGetValue(id, out r))
            {
                r = new SensorReading();
                r.Id = id;
                map[id] = r;
            }
            r.Category = cat; r.Name = name; r.Unit = unit; r.Source = source; r.Device = device; r.Ttl = ttl;
            touched.Add(id);
            return r;
        }

        // estado Ok/Estimate/Warming/Off. Quando o sensor nao responde, o valor
        // anterior fica guardado e o estado passa a Stale (nunca "normal").
        public static void Put(string id, string cat, string name, double value, string unit, string source, string device, string state, int ttl, string note)
        {
            try
            {
                lock (gate)
                {
                    SensorReading r = Get(id, cat, name, unit, source, device, ttl);
                    long now = Now();
                    if (state == Warming)
                    {
                        if (!r.Has) { r.Value = 0; r.State = Warming; r.Seen = now; r.Note = note ?? ""; }
                        return;
                    }
                    if (state == Off)
                    {
                        r.Seen = now; r.Note = note ?? "";
                        if (!r.Has) r.State = Off; else r.State = Stale;
                        return;
                    }
                    r.Value = value; r.Has = true; r.Est = state == Estimate;
                    r.Ts = now; r.Seen = now; r.State = state; r.Note = note ?? "";
                }
            }
            catch { }
        }

        public static void End(long ts, int ms)
        {
            lock (gate)
            {
                foreach (SensorReading r in map.Values)
                {
                    if (touched.Contains(r.Id)) continue;
                    r.Seen = ts;
                    if (r.Has) r.State = Stale; else r.State = Off;
                }
                cycleAt = ts;
                cycleMs = ms;
                touched.Clear();
            }
        }

        // chamado quando o ciclo inteiro falha: nada e apagado, tudo vira antigo
        public static void Fail(string why)
        {
            lock (gate)
            {
                failures++;
                lastError = why ?? "falha na coleta";
                foreach (SensorReading r in map.Values)
                {
                    r.Seen = Now();
                    if (r.Has) r.State = Stale; else r.State = Off;
                    r.Note = lastError;
                }
            }
        }

        static string Current(SensorReading r, long now)
        {
            if (!r.Has) return r.State == Warming ? Warming : Off;
            if (r.State == Stale) return Stale;
            if (now - r.Ts > r.Ttl) return Stale;
            if (r.State == Estimate) return Estimate;
            return Ok;
        }

        static void Count(long now, out int ok, out int est, out int stale, out int off, out int warm)
        {
            ok = est = stale = off = warm = 0;
            foreach (SensorReading r in map.Values)
            {
                string st = Current(r, now);
                if (st == Ok) ok++;
                else if (st == Estimate) est++;
                else if (st == Stale) stale++;
                else if (st == Warming) warm++;
                else off++;
            }
        }

        // resumo leve para /api/live: estados por id, idade dos antigos e lista de
        // indisponiveis/estimados. Sem nomes e sem valores, para caber em 1 s.
        public static string SummaryJson()
        {
            try
            {
                lock (gate)
                {
                    long now = Now();
                    int ok, est, stale, off, warm;
                    Count(now, out ok, out est, out stale, out off, out warm);
                    var states = new StringBuilder();
                    var ages = new StringBuilder();
                    var ests = new StringBuilder();
                    var offs = new StringBuilder();
                    bool f1 = true, f2 = true, f3 = true, f4 = true;
                    foreach (SensorReading r in map.Values)
                    {
                        string st = Current(r, now);
                        if (!f1) states.Append(","); f1 = false;
                        states.Append(J(r.Id)).Append(":").Append(J(st));
                        if (st == Stale || st == Warming)
                        {
                            long age = r.Has ? Math.Max(0, (now - r.Ts) / 1000) : 0;
                            if (!f2) ages.Append(","); f2 = false;
                            ages.Append(J(r.Id)).Append(":").Append(age.ToString(CultureInfo.InvariantCulture));
                        }
                        if (st == Estimate && r.Est)
                        {
                            if (!f3) ests.Append(","); f3 = false;
                            ests.Append(J(r.Id));
                        }
                        if (st == Off)
                        {
                            if (!f4) offs.Append(","); f4 = false;
                            offs.Append(J(r.Id));
                        }
                    }
                    var sb = new StringBuilder();
                    sb.Append("{").Append(J("ok")).Append(":true");
                    sb.Append(",").Append(J("at")).Append(":").Append(cycleAt.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("cycleMs")).Append(":").Append(cycleMs.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("failures")).Append(":").Append(failures.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("error")).Append(":").Append(J(lastError));
                    sb.Append(",").Append(J("count")).Append(":").Append(map.Count.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("counts")).Append(":{");
                    sb.Append(J("ok")).Append(":").Append(ok.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("estimated")).Append(":").Append(est.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("stale")).Append(":").Append(stale.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("unavailable")).Append(":").Append(off.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("warming")).Append(":").Append(warm.ToString(CultureInfo.InvariantCulture)).Append("}");
                    sb.Append(",").Append(J("states")).Append(":{").Append(states).Append("}");
                    sb.Append(",").Append(J("age")).Append(":{").Append(ages).Append("}");
                    sb.Append(",").Append(J("est")).Append(":[").Append(ests).Append("]");
                    sb.Append(",").Append(J("off")).Append(":[").Append(offs).Append("]");
                    sb.Append("}");
                    return sb.ToString();
                }
            }
            catch { return "{" + J("ok") + ":false}"; }
        }

        public static string ToJson()
        {
            try
            {
                lock (gate)
                {
                    long now = Now();
                    int ok, est, stale, off, warm;
                    Count(now, out ok, out est, out stale, out off, out warm);
                    var sb = new StringBuilder();
                    sb.Append("{").Append(J("ok")).Append(":true");
                    sb.Append(",").Append(J("at")).Append(":").Append(cycleAt.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("host")).Append(":").Append(J(Environment.MachineName));
                    sb.Append(",").Append(J("count")).Append(":").Append(map.Count.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("failures")).Append(":").Append(failures.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("error")).Append(":").Append(J(lastError));
                    sb.Append(",").Append(J("cycleMs")).Append(":").Append(cycleMs.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("counts")).Append(":{");
                    sb.Append(J("ok")).Append(":").Append(ok.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("estimated")).Append(":").Append(est.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("stale")).Append(":").Append(stale.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("unavailable")).Append(":").Append(off.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("warming")).Append(":").Append(warm.ToString(CultureInfo.InvariantCulture)).Append("}");
                    sb.Append(",").Append(J("items")).Append(":[");
                    bool first = true;
                    foreach (SensorReading r in map.Values)
                    {
                        if (!first) sb.Append(",");
                        first = false;
                        string st = Current(r, now);
                        sb.Append("{");
                        sb.Append(J("id")).Append(":").Append(J(r.Id));
                        sb.Append(",").Append(J("cat")).Append(":").Append(J(r.Category)).Append(",").Append(J("category")).Append(":").Append(J(r.Category));
                        sb.Append(",").Append(J("name")).Append(":").Append(J(r.Name));
                        sb.Append(",").Append(J("unit")).Append(":").Append(J(r.Unit));
                        sb.Append(",").Append(J("value")).Append(":").Append(r.Has ? Num(r.Value) : "null");
                        sb.Append(",").Append(J("ts")).Append(":").Append(r.Ts.ToString(CultureInfo.InvariantCulture));
                        sb.Append(",").Append(J("age")).Append(":").Append((r.Has ? Math.Max(0, (now - r.Ts) / 1000) : -1).ToString(CultureInfo.InvariantCulture));
                        sb.Append(",").Append(J("state")).Append(":").Append(J(st));
                        sb.Append(",").Append(J("est")).Append(":").Append(r.Est && st != Off ? "true" : "false");
                        sb.Append(",").Append(J("source")).Append(":").Append(J(r.Source));
                        sb.Append(",").Append(J("device")).Append(":").Append(J(r.Device));
                        sb.Append(",").Append(J("note")).Append(":").Append(J(r.Note));
                        sb.Append(",").Append(J("ttl")).Append(":").Append(r.Ttl.ToString(CultureInfo.InvariantCulture));
                        sb.Append("}");
                    }
                    sb.Append("]}");
                    return sb.ToString();
                }
            }
            catch { return "{" + J("ok") + ":false}"; }
        }

        static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        static string Str(string s, string fallback) { return string.IsNullOrEmpty(s) ? fallback : s; }

        static void V(string id, string cat, string name, double value, bool has, string unit, string source, string device, string state, int ttl, string note)
        {
            if (state == Warming) { Put(id, cat, name, 0, unit, source, device, Warming, ttl, note); return; }
            if (has) Put(id, cat, name, value, unit, source, device, state, ttl, note);
            else Put(id, cat, name, 0, unit, source, device, Off, ttl, note);
        }

        static string DiskKey(string id, int i)
        {
            string k = (id ?? "").Trim().ToLowerInvariant();
            k = k.Replace(":", "").Replace(BS, "").Replace("/", "").Replace(" ", "");
            if (k.Length == 0) k = "d" + i.ToString(CultureInfo.InvariantCulture);
            return k;
        }

        // uma unica passada pelos dados que o Sampler ja coletou. Nenhuma
        // biblioteca e chamada aqui: o coletor continua sendo o dono do hardware.
        public static void Publish(Metrics m, long ts, int collectMs, bool firstCycle)
        {
            if (m == null) return;
            try
            {
                Begin(ts);
                int ttl = Math.Max(2500, collectMs * 3);
                int sttl = Math.Max(45000, collectMs * 3);
                int nttl = 15000;
                string host = Environment.MachineName;
                string cpuDev = Str(SysInfo.Cpu, "processador");
                string gpuDev = Str(m.GpuName, "adaptador de video");
                bool lhm = m.TempSrc != null && m.TempSrc.IndexOf("lhm", StringComparison.OrdinalIgnoreCase) >= 0;
                bool ab = m.TempSrc != null && m.TempSrc.IndexOf("afterburner", StringComparison.OrdinalIgnoreCase) >= 0;
                string tempSrc = lhm ? (ab ? "LibreHardwareMonitor + Afterburner" : "LibreHardwareMonitor") : (ab ? "MSI Afterburner" : "nenhuma fonte de temperatura");
                string noTemp = (lhm || ab) ? "o sensor nao respondeu nesta coleta" : "nao ha sensor de temperatura disponivel neste PC";
                string netDev = Str(m.NetIface, "interface de rede") + (string.IsNullOrEmpty(m.NetMac) ? "" : " \u00b7 " + m.NetMac) + " \u00b7 " + host;
                string netGw = Str(m.NetGateway, "gateway local");

                V("cpu.usage", "cpu", "Uso total da CPU", m.CpuTotal, m.CpuTotal >= 0, "%", "PDH \u00b7 contador do Windows", cpuDev, Ok, ttl, m.CpuTotal >= 0 ? "" : "o contador de CPU nao respondeu");
                V("cpu.clock", "cpu", "Clock da CPU", m.CpuMhz, m.CpuMhz > 0, "MHz", m.CpuMhzEst ? "PDH \u00b7 media dos nucleos" : "PDH \u00b7 contador do Windows", cpuDev, m.CpuMhzEst ? Estimate : Ok, ttl, m.CpuMhzEst ? "o contador direto nao informou; valor medio dos nucleos" : "");
                V("cpu.temp", "cpu", "Temperatura da CPU", m.CpuTemp, m.CpuTemp > 0, "\u00b0C", tempSrc, cpuDev, Ok, ttl, m.CpuTemp > 0 ? "" : noTemp);
                V("cpu.power", "cpu", "Potencia da CPU", m.CpuPower, m.CpuPower > 0, "W", tempSrc, cpuDev, Ok, ttl, m.CpuPower > 0 ? "" : noTemp);
                V("cpu.voltage", "cpu", "Tensao da CPU", m.CpuVolt, m.CpuVolt > 0, "V", tempSrc, cpuDev, Ok, ttl, m.CpuVolt > 0 ? "" : "o sensor de tensao nao respondeu");

                V("mem.usage", "memoria", "Uso da memoria", m.MemPercent, m.MemTotal > 0, "%", "GlobalMemoryStatusEx \u00b7 Windows", host + " \u00b7 memoria fisica", Ok, ttl, m.MemTotal > 0 ? "" : "a leitura de memoria do Windows falhou");
                V("mem.used", "memoria", "Memoria em uso", m.MemUsed, m.MemUsed > 0, "bytes", "GlobalMemoryStatusEx \u00b7 Windows", host + " \u00b7 memoria fisica", Ok, ttl, "");
                V("mem.free", "memoria", "Memoria livre", m.MemFree, m.MemFree > 0, "bytes", "GlobalMemoryStatusEx \u00b7 Windows", host + " \u00b7 memoria fisica", Ok, ttl, "");
                V("mem.cached", "memoria", "Memoria em cache", m.MemCached, m.MemCached >= 0, "bytes", "PDH \u00b7 memoria do Windows", host + " \u00b7 memoria fisica", Ok, ttl, m.MemCached >= 0 ? "" : "o contador de cache nao respondeu");
                V("mem.committed", "memoria", "Memoria comprometida", m.MemCommitted, m.MemCommitted >= 0, "bytes", "PDH \u00b7 memoria do Windows", host + " \u00b7 memoria fisica", Ok, ttl, m.MemCommitted >= 0 ? "" : "o contador de commit nao respondeu");

                V("gpu.usage", "gpu", "Uso da GPU", m.GpuPercent, m.GpuPercent >= 0, "%", "PDH \u00b7 GPU Engine", gpuDev, Ok, ttl, m.GpuPercent >= 0 ? "" : "o contador da GPU nao respondeu");
                V("gpu.temp", "gpu", "Temperatura da GPU", m.GpuTemp, m.GpuTemp > 0, "\u00b0C", tempSrc, gpuDev, Ok, ttl, m.GpuTemp > 0 ? "" : noTemp);
                V("gpu.hotspot", "gpu", "Hotspot da GPU", m.GpuHot, m.GpuHot > 0, "\u00b0C", tempSrc, gpuDev, Ok, ttl, m.GpuHot > 0 ? "" : "este adaptador nao informa hotspot");
                V("gpu.memtemp", "gpu", "Temperatura da memoria da GPU", m.GpuMemTemp, m.GpuMemTemp > 0, "\u00b0C", tempSrc, gpuDev, Ok, ttl, m.GpuMemTemp > 0 ? "" : "este adaptador nao informa a temperatura da VRAM");
                V("gpu.vram.used", "gpu", "VRAM em uso", m.GpuMemUsed, m.GpuMemUsed >= 0, "MB", "LibreHardwareMonitor \u00b7 memoria de video", gpuDev, Ok, ttl, m.GpuMemUsed >= 0 ? "" : "o sensor de VRAM nao respondeu");
                V("gpu.vram.total", "gpu", "VRAM total", m.GpuMemTotal, m.GpuMemTotal > 0, "MB", "LibreHardwareMonitor \u00b7 memoria de video", gpuDev, Ok, ttl, m.GpuMemTotal > 0 ? "" : "o sensor de VRAM nao respondeu");
                V("gpu.clock.core", "gpu", "Clock do nucleo da GPU", m.GpuCoreMhz, m.GpuCoreMhz > 0, "MHz", "LibreHardwareMonitor \u00b7 GPU", gpuDev, Ok, ttl, m.GpuCoreMhz > 0 ? "" : "o sensor de clock da GPU nao respondeu");
                V("gpu.clock.mem", "gpu", "Clock da memoria da GPU", m.GpuMemMhz, m.GpuMemMhz > 0, "MHz", "LibreHardwareMonitor \u00b7 GPU", gpuDev, Ok, ttl, m.GpuMemMhz > 0 ? "" : "o sensor de clock da VRAM nao respondeu");
                V("gpu.power", "gpu", "Potencia da GPU", m.GpuPower, m.GpuPower > 0, "W", tempSrc, gpuDev, Ok, ttl, m.GpuPower > 0 ? "" : noTemp);
                V("gpu.voltage", "gpu", "Tensao da GPU", m.GpuVolt, m.GpuVolt > 0, "V", tempSrc, gpuDev, Ok, ttl, m.GpuVolt > 0 ? "" : "o sensor de tensao da GPU nao respondeu");
                V("gpu.fan.rpm", "gpu", "Ventoinha da GPU", m.GpuFanRpm, m.GpuFanRpm >= 0, "RPM", tempSrc, gpuDev, Ok, ttl, m.GpuFanRpm >= 0 ? "" : "a ventoinha nao informou rotacao");
                V("gpu.fan.pct", "gpu", "Ventoinha da GPU", m.GpuFanPct, m.GpuFanPct >= 0, "%", tempSrc, gpuDev, Ok, ttl, m.GpuFanPct >= 0 ? "" : "a ventoinha nao informou percentual");

                string netState = firstCycle ? Warming : Ok;
                string netNote = firstCycle ? "primeira leitura: a taxa aparece no proximo ciclo" : "";
                V("net.down", "rede", "Download", m.NetDown, !firstCycle, "B/s", ".NET NetworkInterface \u00b7 taxa por diferenca", netDev, netState, ttl, netNote);
                V("net.up", "rede", "Upload", m.NetUp, !firstCycle, "B/s", ".NET NetworkInterface \u00b7 taxa por diferenca", netDev, netState, ttl, netNote);
                V("net.ping", "rede", "Latencia do gateway", m.NetPing, m.NetPing >= 0, "ms", "ICMP \u00b7 gateway local", netGw, Ok, nttl, m.NetPing >= 0 ? "" : "sem resposta do gateway local");
                V("net.loss", "rede", "Perda de pacotes local", m.NetLoss, m.NetLoss >= 0, "%", "ICMP \u00b7 ultimas 15 respostas", netGw, Ok, nttl, m.NetLoss >= 0 ? "" : "respostas insuficientes para calcular a perda");
                V("net.link", "rede", "Velocidade do link", m.NetLink, m.NetLink > 0, "Mbps", "NetworkInterface \u00b7 velocidade do link", netDev, Ok, 3600000, m.NetLink > 0 ? "" : "o link nao informou velocidade");

                V("disk.io.read", "disco", "Leitura dos discos", m.DiskRead, m.DiskRead >= 0, "B/s", "PDH \u00b7 LogicalDisk", "todos os discos", Ok, ttl, m.DiskRead >= 0 ? "" : "o contador de disco nao respondeu");
                V("disk.io.write", "disco", "Gravacao nos discos", m.DiskWrite, m.DiskWrite >= 0, "B/s", "PDH \u00b7 LogicalDisk", "todos os discos", Ok, ttl, m.DiskWrite >= 0 ? "" : "o contador de disco nao respondeu");

                if (m.Disks != null)
                {
                    for (int i = 0; i < m.Disks.Count; i++)
                    {
                        DiskStat d = m.Disks[i];
                        if (d == null) continue;
                        string key = DiskKey(d.Id, i);
                        string dev = Str(d.Id, "disco") + (string.IsNullOrEmpty(d.Label) ? "" : " \u00b7 " + d.Label) + (string.IsNullOrEmpty(d.Model) ? "" : " \u00b7 " + d.Model) + (string.IsNullOrEmpty(d.Serial) ? "" : " \u00b7 " + d.Serial);
                        double t = d.Temp > 0 ? d.Temp : d.SmartTemp;
                        double used = d.Total > 0 ? (1.0 - (double)d.Free / d.Total) * 100.0 : -1;
                        V("disk." + key + ".temp", "disco", "Temperatura do disco " + d.Id, t, t > 0, "\u00b0C", "SMART \u00b7 LibreHardwareMonitor", dev, Ok, sttl, t > 0 ? "" : "o disco nao informou temperatura (SMART)");
                        V("disk." + key + ".used", "disco", "Ocupacao do disco " + d.Id, used, used >= 0, "%", "GetDiskFreeSpaceEx \u00b7 Windows", dev, Ok, ttl, used >= 0 ? "" : "o volume nao informou espaco");
                    }
                }

                End(ts, (int)m.SampleMs);
            }
            catch (Exception ex)
            {
                Fail("falha ao publicar as leituras: " + ex.Message);
            }
        }
    }
}
