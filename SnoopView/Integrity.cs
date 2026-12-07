using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SnoopMon
{
    // ETAPA 12: os dados moram no disco deste PC e continuam validos depois de
    // reiniciar. Gravacao atomica (temporario + troca), registro SHA-256 do que
    // foi gravado, verificacao do JSON e conferencia do CSV do historico.
    public static class Integrity
    {
        static readonly string DQ = char.ConvertFromUtf32(34);
        static readonly object gate = new object();
        static string baseDir = "";
        static string histDir = "";
        static readonly List<string> watch = new List<string>();
        static readonly Dictionary<string, string> manifest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly List<string> startupChanges = new List<string>();
        static string lastRecovery = "";
        static int recoveries;
        static long manifestAt;
        static string lastOffline = "";
        static long lastOfflineAt;
        static int lastOfflineExternal;

        public static int Recoveries { get { lock (gate) return recoveries; } }

        static long Now() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        static string J(string s) { return DQ + Esc(s) + DQ; }

        public static string Esc(string s)
        {
            if (s == null) return "";
            s = s.Replace(char.ConvertFromUtf32(92), char.ConvertFromUtf32(92) + char.ConvertFromUtf32(92));
            s = s.Replace(DQ, char.ConvertFromUtf32(92) + DQ);
            s = s.Replace(char.ConvertFromUtf32(13), " ").Replace(char.ConvertFromUtf32(10), " ");
            return s;
        }

        static void EnsureBaseLocked()
        {
            if (string.IsNullOrEmpty(baseDir))
                baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        }

        static string Full(string rel) { return Path.Combine(baseDir, rel); }

        static string ManifestPath { get { return string.IsNullOrEmpty(histDir) ? "" : Path.Combine(histDir, "integridade.txt"); } }

        static string ConfigPath { get { return Full(Path.Combine("www", "config.json")); } }

        static string ConfigBackupPath { get { return string.IsNullOrEmpty(histDir) ? "" : Path.Combine(histDir, "recuperados", "config-ultimo.json"); } }

        static bool IsWatched(string rel)
        {
            for (int i = 0; i < watch.Count; i++)
                if (string.Equals(watch[i], rel, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string Rel(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            string prefix = baseDir + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return full.Substring(prefix.Length);
            return full;
        }

        static bool IsConfig(string rel) { return rel.EndsWith("config.json", StringComparison.OrdinalIgnoreCase); }

        static string Role(string rel)
        {
            if (IsConfig(rel)) return "preferencias do painel";
            if (rel.EndsWith("app.txt", StringComparison.OrdinalIgnoreCase)) return "preferencias do aplicativo";
            if (rel.EndsWith("settings.txt", StringComparison.OrdinalIgnoreCase)) return "retencao e amostragem";
            if (rel.EndsWith("export.txt", StringComparison.OrdinalIgnoreCase)) return "pasta de exportacao";
            return "dado local";
        }

        public static void Init(string history)
        {
            try
            {
                lock (gate)
                {
                    EnsureBaseLocked();
                    histDir = history ?? "";
                    watch.Clear();
                    watch.Add(Path.Combine("www", "config.json"));
                    string hp = string.IsNullOrEmpty(histDir) ? Path.Combine(baseDir, "history") : histDir;
                    watch.Add(Rel(Path.Combine(hp, "app.txt")));
                    watch.Add(Rel(Path.Combine(hp, "settings.txt")));
                    watch.Add(Rel(Path.Combine(hp, "export.txt")));
                    try { if (!string.IsNullOrEmpty(histDir)) Directory.CreateDirectory(histDir); } catch { }
                    try { if (!string.IsNullOrEmpty(histDir)) Directory.CreateDirectory(Path.Combine(histDir, "recuperados")); } catch { }
                    manifest.Clear();
                    LoadManifestLocked();
                    AuditStartupLocked();
                    RecoverConfigLocked();
                    RefreshManifestLocked();
                }
                for (int i = 0; i < startupChanges.Count; i++) AppSettings.Log("integridade: " + startupChanges[i]);
                AppSettings.Log(recoveries > 0 ? ("integridade: " + lastRecovery) : "integridade: arquivos locais conferidos, nenhum reparo necessario");
            }
            catch (Exception ex)
            {
                try { AppSettings.Log("integridade: falha na verificacao inicial (" + ex.Message + ")"); } catch { }
            }
        }

        static void LoadManifestLocked()
        {
            try
            {
                string f = ManifestPath;
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) return;
                foreach (string raw in File.ReadAllLines(f))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == 35) continue;
                    int p = line.IndexOf('|');
                    if (p <= 0) continue;
                    string sha = line.Substring(0, p);
                    string rest = line.Substring(p + 1);
                    int p2 = rest.IndexOf('|');
                    if (p2 <= 0) continue;
                    string bytes = rest.Substring(0, p2);
                    string rel = rest.Substring(p2 + 1);
                    manifest[rel] = sha + "|" + bytes;
                }
            }
            catch { }
        }

        static void SaveManifestLocked()
        {
            try
            {
                string f = ManifestPath;
                if (string.IsNullOrEmpty(f)) return;
                var sb = new StringBuilder();
                sb.Append("# snoopview integridade 1").Append(Environment.NewLine);
                for (int i = 0; i < watch.Count; i++)
                {
                    string rel = watch[i], v;
                    if (!manifest.TryGetValue(rel, out v)) continue;
                    sb.Append(v).Append('|').Append(rel).Append(Environment.NewLine);
                }
                WriteRawLocked(f, sb.ToString());
                manifestAt = Now();
            }
            catch { }
        }

        static void AuditStartupLocked()
        {
            startupChanges.Clear();
            for (int i = 0; i < watch.Count; i++)
            {
                string rel = watch[i], full = Full(rel), expect;
                if (!File.Exists(full)) continue;
                if (!manifest.TryGetValue(rel, out expect)) continue;
                try
                {
                    long bytes = new FileInfo(full).Length;
                    string cur = Sha(full) + "|" + bytes.ToString(CultureInfo.InvariantCulture);
                    if (!string.Equals(cur, expect, StringComparison.OrdinalIgnoreCase))
                    {
                        string msg = "arquivo mudou fora do aplicativo: " + rel;
                        if (startupChanges.Count < 5) startupChanges.Add(msg);
                    }
                }
                catch { }
            }
        }

        static void RecoverConfigLocked()
        {
            try
            {
                string full = ConfigPath;
                if (!File.Exists(full)) return;
                string text = ReadText(full);
                if (JsonObjectOk(text)) return;
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string q = Path.Combine(histDir, "recuperados", "config-" + stamp + ".json");
                try { Directory.CreateDirectory(Path.GetDirectoryName(q)); } catch { }
                try { File.Copy(full, q, true); } catch { }
                string bak = ConfigBackupPath;
                string bakText = "";
                bool bakOk = false;
                try { if (!string.IsNullOrEmpty(bak) && File.Exists(bak)) { bakText = ReadText(bak); bakOk = JsonObjectOk(bakText); } } catch { }
                if (bakOk)
                {
                    WriteRawLocked(full, bakText);
                    lastRecovery = "configuracao invalida: copia guardada em recuperados e ultimo backup valido restaurado";
                }
                else
                {
                    WriteRawLocked(full, "{}");
                    lastRecovery = "configuracao invalida: copia guardada em recuperados e padroes aplicados";
                }
                recoveries++;
            }
            catch { }
        }

        static void RefreshManifestLocked()
        {
            manifest.Clear();
            for (int i = 0; i < watch.Count; i++)
            {
                string rel = watch[i], full = Full(rel);
                if (!File.Exists(full)) continue;
                try
                {
                    long bytes = new FileInfo(full).Length;
                    manifest[rel] = Sha(full) + "|" + bytes.ToString(CultureInfo.InvariantCulture);
                }
                catch { }
            }
            SaveManifestLocked();
        }

        public static string ReadText(string path)
        {
            try { return File.ReadAllText(path, Encoding.UTF8); } catch { return ""; }
        }

        // JSON valido o bastante para nao derrubar o painel: objeto, chaves
        // balanceadas e nenhuma string aberta. Nao substitui um parser completo.
        public static bool JsonObjectOk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length < 2) return false;
            if ((int)s[0] != 123 || (int)s[s.Length - 1] != 125) return false;
            bool inStr = false, esc = false;
            int depth = 0;
            for (int i = 0; i < s.Length; i++)
            {
                int c = (int)s[i];
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (c == 92) esc = true;
                    else if (c == 34) inStr = false;
                }
                else
                {
                    if (c == 34) inStr = true;
                    else if (c == 123 || c == 91) depth++;
                    else if (c == 125 || c == 93) { depth--; if (depth < 0) return false; }
                }
            }
            return !inStr && depth == 0;
        }

        static string Sha(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = sha.ComputeHash(fs);
                var sb = new StringBuilder(h.Length * 2);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        // temporario + troca: o arquivo antigo nunca fica pela metade
        static bool WriteRawLocked(string path, string text)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    sw.Write(text ?? "");
                    sw.Flush();
                    fs.Flush(true);
                }
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null, true); }
                    catch { File.Copy(tmp, path, true); try { File.Delete(tmp); } catch { } }
                }
                else File.Move(tmp, path);
                return true;
            }
            catch
            {
                try { File.Delete(path + ".tmp"); } catch { }
                return false;
            }
        }

        static void RecordLocked(string full)
        {
            try
            {
                if (string.IsNullOrEmpty(histDir) || string.IsNullOrEmpty(full)) return;
                string rel = Rel(full);
                if (!IsWatched(rel)) return;
                if (!File.Exists(full)) { manifest.Remove(rel); SaveManifestLocked(); return; }
                long bytes = new FileInfo(full).Length;
                manifest[rel] = Sha(full) + "|" + bytes.ToString(CultureInfo.InvariantCulture);
                SaveManifestLocked();
            }
            catch { }
        }

        public static bool AtomicText(string path, string text, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(path)) { error = "caminho vazio"; return false; }
            try
            {
                lock (gate)
                {
                    EnsureBaseLocked();
                    if (!WriteRawLocked(path, text)) { error = "nao foi possivel gravar o arquivo"; return false; }
                    RecordLocked(path);
                    return true;
                }
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        // configuracao do painel: grava, confere e guarda uma copia do ultimo estado bom
        public static bool WriteConfig(string path, string text, out string error)
        {
            if (!AtomicText(path, text, out error)) return false;
            try
            {
                lock (gate)
                {
                    string bak = ConfigBackupPath;
                    if (string.IsNullOrEmpty(bak)) return true;
                    Directory.CreateDirectory(Path.GetDirectoryName(bak));
                    WriteRawLocked(bak, text);
                }
            }
            catch { }
            return true;
        }

        static bool ProbeWritableLocked()
        {
            try
            {
                string d = string.IsNullOrEmpty(histDir) ? baseDir : histDir;
                if (string.IsNullOrEmpty(d)) return false;
                string f = Path.Combine(d, ".escrita-teste");
                File.WriteAllText(f, "ok");
                File.Delete(f);
                return true;
            }
            catch { return false; }
        }

        static bool IsLocalUrl(string u)
        {
            string s = (u ?? "").ToLowerInvariant();
            int p = s.IndexOf("//");
            string host = p >= 0 ? s.Substring(p + 2) : s;
            int slash = host.IndexOf('/');
            if (slash >= 0) host = host.Substring(0, slash);
            int colon = host.IndexOf(':');
            if (colon >= 0) host = host.Substring(0, colon);
            if (host == "localhost" || host == "127.0.0.1" || host == "::1") return true;
            string[] parts = host.Split('.');
            if (parts.Length == 4)
            {
                int a, b;
                if (int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b))
                {
                    if (a == 127 || a == 10) return true;
                    if (a == 192 && b == 168) return true;
                    if (a == 172 && b >= 16 && b <= 31) return true;
                }
            }
            return host.EndsWith(".local", StringComparison.Ordinal);
        }

        static int CountProtocolRelative(string html, List<string> examples)
        {
            int n = 0;
            string a = "=" + DQ + "//";
            string b = "=" + char.ConvertFromUtf32(39) + "//";
            int p = 0;
            while ((p = html.IndexOf(a, p, StringComparison.Ordinal)) >= 0)
            {
                n++;
                if (examples.Count < 5 && examples.IndexOf(a) < 0) examples.Add(a);
                p += a.Length;
            }
            p = 0;
            while ((p = html.IndexOf(b, p, StringComparison.Ordinal)) >= 0)
            {
                n++;
                if (examples.Count < 5 && examples.IndexOf(b) < 0) examples.Add(b);
                p += b.Length;
            }
            return n;
        }

        static string OfflineJsonLocked(out int external)
        {
            long now = Now();
            if (lastOffline.Length > 0 && now - lastOfflineAt < 60000) { external = lastOfflineExternal; return lastOffline; }
            int ext = 0;
            long bytes = 0;
            var examples = new List<string>();
            try
            {
                string f = Path.Combine(baseDir, "www", "index.html");
                if (File.Exists(f))
                {
                    bytes = new FileInfo(f).Length;
                    string html = File.ReadAllText(f, Encoding.UTF8);
                    MatchCollection mc = Regex.Matches(html, "https?://[A-Za-z0-9_.:/-]+");
                    foreach (Match m in mc)
                    {
                        string u = m.Value;
                        if (IsLocalUrl(u)) continue;
                        ext++;
                        if (examples.Count < 5 && examples.IndexOf(u) < 0) examples.Add(u);
                    }
                    ext += CountProtocolRelative(html, examples);
                }
            }
            catch { }
            var sb = new StringBuilder();
            sb.Append("{");
            sb.Append(J("indexBytes")).Append(":").Append(bytes.ToString(CultureInfo.InvariantCulture));
            sb.Append(",").Append(J("external")).Append(":").Append(ext.ToString(CultureInfo.InvariantCulture));
            sb.Append(",").Append(J("examples")).Append(":[");
            for (int i = 0; i < examples.Count; i++) { if (i > 0) sb.Append(','); sb.Append(J(examples[i])); }
            sb.Append("]");
            sb.Append(",").Append(J("csp")).Append(":").Append(HttpServer.Csp.Length > 0 ? "true" : "false");
            sb.Append(",").Append(J("localOnly")).Append(":true");
            sb.Append(",").Append(J("note")).Append(":").Append(J(ext == 0 ? "nenhuma dependencia externa no painel" : "o painel pede recursos fora deste PC"));
            sb.Append("}");
            lastOffline = sb.ToString();
            lastOfflineAt = now;
            lastOfflineExternal = ext;
            external = ext;
            return lastOffline;
        }

        public static string CheckJson()
        {
            try
            {
                lock (gate)
                {
                    EnsureBaseLocked();
                    long now = Now();
                    var files = new StringBuilder("[");
                    bool first = true, jsonOk = true, manifestOk = true;
                    for (int i = 0; i < watch.Count; i++)
                    {
                        string rel = watch[i], full = Full(rel);
                        bool exists = File.Exists(full);
                        long bytes = 0;
                        string sha = "", state = "ausente", detail = "ainda nao criado";
                        if (exists)
                        {
                            try { bytes = new FileInfo(full).Length; sha = Sha(full); } catch (Exception ex) { detail = ex.Message; }
                            string expect;
                            bool known = manifest.TryGetValue(rel, out expect);
                            string cur = sha + "|" + bytes.ToString(CultureInfo.InvariantCulture);
                            if (known && string.Equals(expect, cur, StringComparison.OrdinalIgnoreCase)) { state = "ok"; detail = IsConfig(rel) ? "configuracao valida" : "confere com o registro"; }
                            else if (known) { state = "alterado"; detail = "o conteudo nao confere com o registro"; }
                            else { state = "novo"; detail = "sem registro anterior"; }
                            if (known) manifestOk = manifestOk && string.Equals(expect, cur, StringComparison.OrdinalIgnoreCase);
                            if (IsConfig(rel) && !JsonObjectOk(ReadText(full))) { state = "invalido"; jsonOk = false; detail = "JSON invalido ou vazio"; }
                        }
                        if (!first) files.Append(',');
                        first = false;
                        files.Append("{");
                        files.Append(J("name")).Append(":").Append(J(rel));
                        files.Append(",").Append(J("role")).Append(":").Append(J(Role(rel)));
                        files.Append(",").Append(J("exists")).Append(":").Append(exists ? "true" : "false");
                        files.Append(",").Append(J("bytes")).Append(":").Append(bytes.ToString(CultureInfo.InvariantCulture));
                        files.Append(",").Append(J("sha")).Append(":").Append(J(sha));
                        files.Append(",").Append(J("match")).Append(":").Append(state == "ok" ? "true" : "false");
                        files.Append(",").Append(J("state")).Append(":").Append(J(state));
                        files.Append(",").Append(J("detail")).Append(":").Append(J(detail));
                        files.Append("}");
                    }

                    int csvFiles = 0, scanned = 0, malformed = 0, badStamps = 0;
                    long rows = 0, newest = 0;
                    try
                    {
                        string[] all = Directory.GetFiles(histDir, "*.csv");
                        var metric = new List<string>();
                        for (int i = 0; i < all.Length; i++)
                            if (!Path.GetFileName(all[i]).StartsWith("alerts-", StringComparison.OrdinalIgnoreCase)) metric.Add(all[i]);
                        metric.Sort();
                        metric.Reverse();
                        csvFiles = metric.Count;
                        for (int i = 0; i < metric.Count && i < 2; i++)
                        {
                            scanned++;
                            int lines = 0;
                            long prev = 0;
                            try
                            {
                                using (var fs = new FileStream(metric[i], FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                using (var sr = new StreamReader(fs, Encoding.UTF8))
                                {
                                    string line;
                                    while ((line = sr.ReadLine()) != null)
                                    {
                                        lines++;
                                        if (lines > 60000) break;
                                        if (line.Length == 0) continue;
                                        string[] f = line.Split(new string[] { "," }, StringSplitOptions.None);
                                        if (f.Length != 22) { malformed++; continue; }
                                        long t;
                                        if (!long.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out t)) { malformed++; continue; }
                                        if (prev > 0 && t < prev) badStamps++;
                                        prev = t;
                                        rows++;
                                        if (t > newest) newest = t;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                    catch { }

                    int external;
                    string offline = OfflineJsonLocked(out external);
                    bool writable = ProbeWritableLocked();
                    bool histOk = malformed == 0 && badStamps == 0;
                    bool offOk = external == 0;

                    var sb = new StringBuilder();
                    sb.Append("{");
                    sb.Append(J("ok")).Append(":").Append(jsonOk && histOk && offOk && writable ? "true" : "false");
                    sb.Append(",").Append(J("at")).Append(":").Append(now.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("host")).Append(":").Append(J(Environment.MachineName));
                    sb.Append(",").Append(J("recoveries")).Append(":").Append(recoveries.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("lastRecovery")).Append(":").Append(J(lastRecovery));
                    sb.Append(",").Append(J("manifestAt")).Append(":").Append(manifestAt.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("startup")).Append(":[");
                    for (int i = 0; i < startupChanges.Count; i++) { if (i > 0) sb.Append(','); sb.Append(J(startupChanges[i])); }
                    sb.Append("]");
                    sb.Append(",").Append(J("files")).Append(":").Append(files).Append("]");
                    sb.Append(",").Append(J("history")).Append(":{");
                    sb.Append(J("dir")).Append(":").Append(J(histDir));
                    sb.Append(",").Append(J("files")).Append(":").Append(csvFiles.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("scanned")).Append(":").Append(scanned.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("rows")).Append(":").Append(rows.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("malformed")).Append(":").Append(malformed.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("badStamps")).Append(":").Append(badStamps.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",").Append(J("newest")).Append(":").Append(newest.ToString(CultureInfo.InvariantCulture));
                    sb.Append("}");
                    sb.Append(",").Append(J("offline")).Append(":").Append(offline);
                    sb.Append(",").Append(J("checks")).Append(":{");
                    sb.Append(J("json")).Append(":").Append(jsonOk ? "true" : "false");
                    sb.Append(",").Append(J("manifest")).Append(":").Append(manifestOk ? "true" : "false");
                    sb.Append(",").Append(J("history")).Append(":").Append(histOk ? "true" : "false");
                    sb.Append(",").Append(J("offline")).Append(":").Append(offOk ? "true" : "false");
                    sb.Append(",").Append(J("writable")).Append(":").Append(writable ? "true" : "false");
                    sb.Append("}");
                    sb.Append(",").Append(J("error")).Append(":").Append(J(""));
                    sb.Append("}");
                    return sb.ToString();
                }
            }
            catch (Exception ex)
            {
                return "{" + J("ok") + ":false," + J("error") + ":" + J(ex.Message) + "}";
            }
        }
    }
}
