using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SnoopMon
{
    // ETAPA 29: atualizacao. O aplicativo pergunta ao GitHub qual e a ultima
    // versao, baixa o zip do programa e, quando a pessoa manda, troca os arquivos
    // e volta a abrir. Nunca mexe em config.json, history nem Backups.
    public static class Updater
    {
        public const string Repo = "xsnoopx/SnoopView";
        const string Asset = "SnoopView.zip";

        static readonly object sync = new object();
        static string state = "idle";      // idle, checking, current, found, downloading, ready, error, installing
        static string latest = "";
        static string lastError = "";
        static string stage = "";
        static DateTime checkedAt = DateTime.MinValue;

        public static event Action Changed;

        public static string State { get { lock (sync) { return state; } } }
        public static string Latest { get { lock (sync) { return latest; } } }
        public static string LastError { get { lock (sync) { return lastError; } } }
        public static bool HasReady { get { lock (sync) { return state == "ready" && !string.IsNullOrEmpty(stage); } } }
        public static bool IsBusy { get { lock (sync) { return state == "checking" || state == "downloading" || state == "installing"; } } }

        static void Set(string st, string version, string err)
        {
            lock (sync) { state = st; if (version != null) latest = version; lastError = err ?? ""; if (st == "current" || st == "found" || st == "ready") checkedAt = DateTime.Now; }
            try { if (Changed != null) Changed(); } catch { }
        }

        public static string Json()
        {
            string st, lv, er, ck;
            lock (sync) { st = state; lv = latest; er = lastError; ck = checkedAt == DateTime.MinValue ? "" : checkedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }
            var sb = new StringBuilder();
            sb.Append("{\"state\":\"").Append(Esc(st)).Append('"');
            sb.Append(",\"latest\":\"").Append(Esc(lv)).Append('"');
            sb.Append(",\"error\":\"").Append(Esc(er)).Append('"');
            sb.Append(",\"checked\":\"").Append(Esc(ck)).Append('"');
            sb.Append(",\"auto\":").Append(AppSettings.AutoUpdate ? "true" : "false");
            sb.Append('}');
            return sb.ToString();
        }

        static string Esc(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            return v.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        // comeca uma verificacao em segundo plano; baixa sozinho quando o modo e automatico
        public static void CheckInBackground(bool manual)
        {
            if (IsBusy) return;
            Set("checking", null, null);
            var t = new Thread(delegate() { Check(manual); });
            t.IsBackground = true;
            t.Start();
        }

        static void Check(bool manual)
        {
            string ver;
            string err;
            if (!TryLatest(out ver, out err))
            {
                Set("error", null, err);
                AppSettings.Log("atualizacao: verificacao falhou - " + err);
                return;
            }
            AppSettings.SetLastCheck(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            if (!Newer(ver, Program.AppVersion))
            {
                Set("current", ver, null);
                if (manual) AppSettings.Log("atualizacao: ja esta na ultima versao (" + ver + ")");
                return;
            }
            Set("found", ver, null);
            AppSettings.Log("atualizacao: versao " + ver + " disponivel");
            bool auto;
            lock (sync) { auto = AppSettings.AutoUpdate; }
            if (!auto && !manual) return;
            if (manual || auto) Download(ver);
        }

        static bool TryLatest(out string version, out string error)
        {
            version = "";
            error = "";
            try
            {
                var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
                req.UserAgent = "SnoopView/" + Program.AppVersion;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 12000;
                req.ReadWriteTimeout = 12000;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    var m = Regex.Match(body, "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)\"");
                    if (!m.Success) { error = "resposta sem versao"; return false; }
                    version = m.Groups[1].Value;
                    return true;
                }
            }
            catch (WebException we)
            {
                error = we.Status == WebExceptionStatus.Timeout ? "sem resposta do GitHub" : "sem conexao com o GitHub";
                return false;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        static void Download(string version)
        {
            Set("downloading", version, null);
            string root = Path.Combine(Path.GetTempPath(), "SnoopView-update");
            string dir = Path.Combine(root, version.Replace('.', '_'));
            string zip = dir + ".zip";
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(root);
                string url = "https://github.com/" + Repo + "/releases/download/v" + version + "/" + Asset;
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "SnoopView/" + Program.AppVersion;
                    wc.DownloadFile(url, zip);
                }
                if (!File.Exists(zip) || new FileInfo(zip).Length < 100000) throw new Exception("arquivo baixado incompleto");
                ZipFile.ExtractToDirectory(zip, dir);
                if (!File.Exists(Path.Combine(dir, "SnoopView.exe"))) throw new Exception("zip sem SnoopView.exe");
                lock (sync) { stage = dir; }
                try { File.Delete(zip); } catch { }
                Set("ready", version, null);
                AppSettings.Log("atualizacao: versao " + version + " pronta para instalar");
            }
            catch (Exception ex)
            {
                string m = ex.Message;
                try { if (File.Exists(zip)) File.Delete(zip); } catch { }
                Set("error", version, m);
                AppSettings.Log("atualizacao: download falhou - " + m);
            }
        }

        // escreve um .cmd que espera o app sair, copia os arquivos e reabre
        public static bool ApplyAndRestart()
        {
            string dir;
            string ver;
            lock (sync) { dir = stage; ver = latest; }
            if (string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "SnoopView.exe"))) return false;
            try
            {
                Set("installing", null, null);
                string app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                string cmd = Path.Combine(Path.GetTempPath(), "snoopview-update-" + ver.Replace('.', '_') + ".cmd");
                var sb = new StringBuilder();
                sb.Append("@echo off\r\n");
                sb.Append("cd /d \"").Append(app).Append("\"\r\n");
                sb.Append("ping -n 6 127.0.0.1 >nul\r\n");
                sb.Append("robocopy \"").Append(dir).Append("\" \"").Append(app).Append("\" /E /XF config.json app.txt /XD history Backups extras /NFL /NDL /NJH /NJS /NP >nul\r\n");
                sb.Append("start \"\" \"").Append(app).Append("\\SnoopView.exe\"\r\n");
                sb.Append("ping -n 15 127.0.0.1 >nul\r\n");
                sb.Append("rd /s /q \"").Append(dir).Append("\" >nul 2>&1\r\n");
                sb.Append("del /q \"%~f0\" >nul 2>&1\r\n");
                File.WriteAllText(cmd, sb.ToString(), Encoding.Default);
                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
                Process.Start(psi);
                AppSettings.Log("atualizacao: instalando " + ver + " e reiniciando");
                return true;
            }
            catch (Exception ex)
            {
                Set("error", null, ex.Message);
                AppSettings.Log("atualizacao: nao foi possivel instalar - " + ex.Message);
                return false;
            }
        }

        // verificacao silenciosa no arranque e de 6 em 6 horas
        public static void Start()
        {
            var t = new Thread(delegate()
            {
                try { Thread.Sleep(20000); } catch { return; }
                while (true)
                {
                    try { if (AppSettings.AutoUpdate) { Set("checking", null, null); Check(false); } } catch { }
                    try { Thread.Sleep(TimeSpan.FromHours(6)); } catch { return; }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public static bool Newer(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return false;
            string[] x = a.Split('.'), y = (b ?? "").Split('.');
            int n = Math.Max(x.Length, y.Length);
            for (int i = 0; i < n; i++)
            {
                int p = i < x.Length ? Parse(x[i]) : 0;
                int q = i < y.Length ? Parse(y[i]) : 0;
                if (p != q) return p > q;
            }
            return false;
        }

        static int Parse(string s)
        {
            int n;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            return 0;
        }
    }
}
