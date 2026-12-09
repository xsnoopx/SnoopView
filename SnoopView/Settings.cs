using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SnoopMon
{
    // ETAPA 11: preferencias do aplicativo (coleta, bandeja, exportacao).
    // Ficam em history\app.txt, ao lado do historico, e valem para o PC inteiro
    // (o tablet so recebe o resultado).
    public static class AppSettings
    {
        public const int MinCollectMs = 1000;
        public const int MaxCollectMs = 10000;
        public const int DefaultCollectMs = 1000;
        public const int MinHistorySec = 10;
        public const int MaxHistorySec = 300;
        public const int DefaultHistorySec = 30;

        static readonly object sync = new object();
        static string dir = "";
        static int collectMs = DefaultCollectMs;
        static bool trayBalloon = true;
        static string exportFormat = "csv";
        // ETAPA 29: atualizacao automatica (baixa a versao nova do GitHub e instala com um clique)
        static bool autoUpdate = true;
        static string lastCheck = "";

        public static int CollectMs { get { lock (sync) { return collectMs; } } }
        public static bool TrayBalloon { get { lock (sync) { return trayBalloon; } } }
        public static string ExportFormat { get { lock (sync) { return exportFormat; } } }
        public static bool AutoUpdate { get { lock (sync) { return autoUpdate; } } }
        public static string LastCheck { get { lock (sync) { return lastCheck; } } }

        public static void SetAutoUpdate(bool on)
        {
            lock (sync) { autoUpdate = on; Save(); }
        }

        public static void SetLastCheck(string iso)
        {
            lock (sync) { lastCheck = iso ?? ""; Save(); }
        }

        public static void Init(string historyDir)
        {
            lock (sync)
            {
                dir = historyDir ?? "";
                collectMs = DefaultCollectMs;
                trayBalloon = true;
                exportFormat = "csv";
                autoUpdate = true;
                lastCheck = "";
                Load();
            }
        }

        static string FilePath { get { return string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, "app.txt"); } }

        static void Load()
        {
            try
            {
                string f = FilePath;
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) return;
                foreach (string raw in File.ReadAllLines(f))
                {
                    string line = raw.Trim();
                    int p = line.IndexOf('=');
                    if (p <= 0) continue;
                    string k = line.Substring(0, p).Trim();
                    string v = line.Substring(p + 1).Trim();
                    int n;
                    if (k == "collect") { if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) collectMs = ClampCollect(n); }
                    else if (k == "balloon") trayBalloon = v != "0";
                    else if (k == "export") exportFormat = ClampFormat(v);
                    else if (k == "update") autoUpdate = v != "off" && v != "0";
                    else if (k == "checked") lastCheck = v;
                }
            }
            catch { }
        }

        static void Save()
        {
            try
            {
                string f = FilePath;
                if (string.IsNullOrEmpty(f)) return;
                var sb = new StringBuilder();
                sb.Append("collect=").Append(collectMs.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                sb.Append("balloon=").Append(trayBalloon ? "1" : "0").Append("\r\n");
                sb.Append("export=").Append(exportFormat).Append("\r\n");
                sb.Append("update=").Append(autoUpdate ? "auto" : "off").Append("\r\n");
                if (!string.IsNullOrEmpty(lastCheck)) sb.Append("checked=").Append(lastCheck).Append("\r\n");
                string text = sb.ToString();
                string err;
                if (!Integrity.AtomicText(f, text, out err)) File.WriteAllText(f, text, new UTF8Encoding(false));
            }
            catch { }
        }

        public static int ClampCollect(int ms)
        {
            if (ms < MinCollectMs) return MinCollectMs;
            if (ms > MaxCollectMs) return MaxCollectMs;
            return ms;
        }

        static string ClampFormat(string s)
        {
            if (s == "json" || s == "html" || s == "csv") return s;
            return "csv";
        }

        static string B(bool v) { return v ? "true" : "false"; }


        public static string Json()
        {
            int c; bool balloon; string fmt;
            lock (sync) { c = collectMs; balloon = trayBalloon; fmt = exportFormat; }
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true");
            sb.Append(",\"collectMs\":").Append(c.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"collectChoices\":[1000,2000,3000,5000,10000]");
            sb.Append(",\"minCollectMs\":").Append(MinCollectMs.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"maxCollectMs\":").Append(MaxCollectMs.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"trayBalloon\":").Append(B(balloon));
            sb.Append(",\"exportFormat\":\"").Append(fmt).Append('"');
            sb.Append(",\"autostart\":").Append(B(Autostart.Enabled));
            sb.Append(",\"portable\":").Append(B(Portable.On));
            sb.Append(",\"autoUpdate\":").Append(B(autoUpdate));
            sb.Append(",\"checked\":\"").Append(Esc(lastCheck)).Append('"');
            sb.Append('}');
            return sb.ToString();
        }

        // aplica somente o que veio no POST; devolve o estado final
        public static string Apply(System.Collections.Generic.Dictionary<string, string> f, out string error)
        {
            error = null;
            lock (sync)
            {
                string v;
                if (f.TryGetValue("collectMs", out v))
                {
                    int n;
                    if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < MinCollectMs) { error = "frequencia de coleta invalida (minimo " + MinCollectMs.ToString(CultureInfo.InvariantCulture) + " ms)"; return Json(); }
                    collectMs = ClampCollect(n);
                }
                if (f.TryGetValue("trayBalloon", out v)) trayBalloon = v == "1" || v == "true";
                if (f.TryGetValue("exportFormat", out v)) exportFormat = ClampFormat(v);
                if (f.TryGetValue("autoUpdate", out v)) autoUpdate = v == "1" || v == "true";
                Save();
            }
            if (f.ContainsKey("autostart"))
            {
                bool on = f["autostart"] == "1" || f["autostart"] == "true";
                Autostart.Set(on);
            }
            return Json();
        }

        // ETAPA 11: registro do que o aplicativo mudou sozinho (retencao aplicada,
        // reinicio da escuta, limpeza do historico). Fica em history\eventos.log.
        static readonly object logSync = new object();

        public static void Log(string what)
        {
            try
            {
                lock (logSync)
                {
                    string d = dir;
                    if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) return;
                    string f = Path.Combine(d, "eventos.log");
                    var lines = new System.Collections.Generic.List<string>();
                    if (File.Exists(f)) lines.AddRange(File.ReadAllLines(f));
                    lines.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + (what ?? ""));
                    while (lines.Count > 60) lines.RemoveAt(0);
                    File.WriteAllLines(f, lines.ToArray(), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static string LogJson()
        {
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"items\":[");
            try
            {
                string d = dir;
                string f = string.IsNullOrEmpty(d) ? "" : Path.Combine(d, "eventos.log");
                if (!string.IsNullOrEmpty(f) && File.Exists(f))
                {
                    var lines = File.ReadAllLines(f);
                    for (int i = lines.Length - 1, n = 0; i >= 0 && n < 12; i--, n++)
                    {
                        if (n > 0) sb.Append(',');
                        sb.Append('"').Append(Esc(lines[i])).Append('"');
                    }
                }
            }
            catch { }
            sb.Append("]}");
            return sb.ToString();
        }

        static string Esc(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char ch in s)
            {
                if (ch == '"') sb.Append("\\\"");
                else if (ch == '\\') sb.Append("\\\\");
                else if (ch == '\n') sb.Append("\\n");
                else if (ch == '\r') sb.Append("\\r");
                else if (ch < ' ') sb.Append(' ');
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}