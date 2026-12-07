using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SnoopMon
{
    // Etapa 10 - exportacao local. Nada aqui usa a internet: os arquivos sao
    // escritos na pasta escolhida pelo usuario, neste PC.
    public static class ExportStore
    {
        static readonly object sync = new object();
        static string folder = "";
        static string settingsPath = "";

        public static readonly string[] Exts = new string[] { "csv", "json", "html" };

        public static string DefaultFolder
        {
            get
            {
                string docs = "";
                try { docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
                if (string.IsNullOrEmpty(docs))
                {
                    try { docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } catch { }
                }
                if (string.IsNullOrEmpty(docs)) docs = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(Path.Combine(docs, "SnoopView"), "Exporta\u00e7\u00f5es");
            }
        }

        public static void Init(string historyDir)
        {
            lock (sync)
            {
                if (folder.Length > 0) return;
                settingsPath = Path.Combine(historyDir ?? "", "export.txt");
                folder = DefaultFolder;
                try
                {
                    if (File.Exists(settingsPath))
                    {
                        foreach (string raw in File.ReadAllLines(settingsPath))
                        {
                            string line = raw.Trim();
                            int p = line.IndexOf('=');
                            if (p <= 0) continue;
                            if (line.Substring(0, p).Trim() == "folder")
                            {
                                string v = line.Substring(p + 1).Trim();
                                if (v.Length > 0) folder = v;
                            }
                        }
                    }
                }
                catch { }
            }
        }

        public static string Folder
        {
            get { lock (sync) { if (folder.Length == 0) folder = DefaultFolder; return folder; } }
        }

        static void Persist()
        {
            try
            {
                if (settingsPath == null || settingsPath.Length == 0) return;
                string text = "folder=" + folder + "\r\n";
                string err;
                if (!Integrity.AtomicText(settingsPath, text, out err)) File.WriteAllText(settingsPath, text, new UTF8Encoding(false));
            }
            catch { }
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

        static string Err(string msg)
        {
            return "{\"ok\":false,\"error\":\"" + Esc(msg) + "\"}";
        }

        // cria a pasta e confirma que da para gravar nela
        public static bool Usable(string dir, out string err)
        {
            err = "";
            try
            {
                if (string.IsNullOrEmpty(dir)) { err = "pasta vazia"; return false; }
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".snoopview-export-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception ex)
            {
                err = "sem permiss\u00e3o de escrita nesta pasta (" + (ex.Message ?? "") + ")";
                return false;
            }
        }

        public static string StatusJson()
        {
            string dir = Folder;
            string err = "";
            bool ok = Usable(dir, out err);
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"folder\":\"").Append(Esc(dir))
              .Append("\",\"defaultFolder\":\"").Append(Esc(DefaultFolder))
              .Append("\",\"writable\":").Append(ok ? "true" : "false")
              .Append(",\"problem\":\"").Append(Esc(err))
              .Append("\",\"local\":true,\"formats\":[\"csv\",\"json\",\"html\"]}");
            return sb.ToString();
        }

        public static string SetFolderJson(string path)
        {
            if (path != null) path = path.Trim().Trim('"');
            if (string.IsNullOrEmpty(path)) return Err("pasta vazia");
            string err = "";
            if (!Usable(path, out err)) return Err(err);
            lock (sync) { folder = path; }
            Persist();
            return StatusJson();
        }

        // abre a janela nativa do Windows para escolher a pasta
        public static string PickFolderJson()
        {
            string picked = null;
            var t = new Thread(delegate()
            {
                try
                {
                    using (var dlg = new FolderBrowserDialog())
                    {
                        dlg.Description = "Escolha a pasta onde os arquivos exportados ser\u00e3o salvos (neste PC)";
                        dlg.ShowNewFolderButton = true;
                        try { dlg.SelectedPath = Folder; } catch { }
                        if (dlg.ShowDialog() == DialogResult.OK && dlg.SelectedPath != null && dlg.SelectedPath.Length > 0)
                            picked = dlg.SelectedPath;
                    }
                }
                catch { }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            try { t.Start(); } catch { return Err("n\u00e3o foi poss\u00edvel abrir o seletor de pasta"); }
            if (!t.Join(180000)) return Err("o seletor de pasta foi fechado por inatividade");
            if (picked == null) return "{\"ok\":false,\"canceled\":true}";
            return SetFolderJson(picked);
        }

        static bool ValidExt(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            ext = ext.TrimStart('.').ToLowerInvariant();
            foreach (string e in Exts) if (e == ext) return true;
            return false;
        }

        // nome de arquivo seguro: sem pasta, sem caracteres proibidos, tamanho limitado
        public static string SafeName(string name, string ext)
        {
            if (string.IsNullOrEmpty(name)) name = "snoopview-export";
            var sb = new StringBuilder();
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == ' ') sb.Append(c);
                else if (c == '.' || c == ',') sb.Append('-');
            }
            string s = sb.ToString().Trim().Trim('-');
            while (s.IndexOf("  ", StringComparison.Ordinal) >= 0) s = s.Replace("  ", " ");
            if (s.Length == 0) s = "snoopview-export";
            if (s.Length > 90) s = s.Substring(0, 90).Trim().Trim('-');
            return s + "." + ext.TrimStart('.').ToLowerInvariant();
        }

        // nunca sobrescreve: acrescenta -2, -3 ...
        public static string UniquePath(string dir, string file)
        {
            string p = Path.Combine(dir, file);
            if (!File.Exists(p)) return p;
            string b = Path.GetFileNameWithoutExtension(file), e = Path.GetExtension(file);
            for (int i = 2; i < 10000; i++)
            {
                p = Path.Combine(dir, b + "-" + i.ToString(CultureInfo.InvariantCulture) + e);
                if (!File.Exists(p)) return p;
            }
            return Path.Combine(dir, b + "-" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture) + e);
        }

        public static string SaveJson(string name, string ext, byte[] data)
        {
            if (!ValidExt(ext)) return Err("formato n\u00e3o permitido");
            ext = ext.TrimStart('.').ToLowerInvariant();
            string dir = Folder;
            string err = "";
            if (!Usable(dir, out err)) return Err(err);
            string file = SafeName(name, ext);
            string full = UniquePath(dir, file);
            try
            {
                if (data == null) data = new byte[0];
                File.WriteAllBytes(full, data);
            }
            catch (Exception ex) { return Err("falha ao gravar: " + (ex.Message ?? "")); }
            var sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"file\":\"").Append(Esc(Path.GetFileName(full)))
              .Append("\",\"path\":\"").Append(Esc(full))
              .Append("\",\"folder\":\"").Append(Esc(dir))
              .Append("\",\"bytes\":").Append(data.Length)
              .Append(",\"format\":\"").Append(ext).Append("\"}");
            return sb.ToString();
        }

        // revela no Explorer somente arquivos que estao dentro da pasta de exportacao
        public static string OpenJson(string what, string name)
        {
            string dir = Folder;
            try
            {
                if (what == "file" && name != null && name.Length > 0)
                {
                    string root = Path.GetFullPath(dir).TrimEnd('\\');
                    string full = Path.GetFullPath(Path.Combine(root, name));
                    string parent = Path.GetDirectoryName(full);
                    if (parent != null && string.Equals(parent.TrimEnd('\\'), root, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    {
                        ProcessStart(full);
                        return "{\"ok\":true}";
                    }
                }
                ProcessStart(dir);
                return "{\"ok\":true}";
            }
            catch (Exception ex) { return Err("n\u00e3o foi poss\u00edvel abrir o Explorer: " + (ex.Message ?? "")); }
        }

        static void ProcessStart(string target)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true };
            System.Diagnostics.Process.Start(psi);
        }
    }
}
