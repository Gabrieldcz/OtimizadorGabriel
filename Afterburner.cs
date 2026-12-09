// MSI Afterburner: instala (pelo winget, que confere o SHA256 do instalador oficial) e deixa configurado.
// Cada chave mexida nos .cfg vira uma mudança "ini" no backup, com o valor original: o desfazer volta chave por chave.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Afterburner
    {
        const string CHAVE_AB = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Afterburner";
        const string CHAVE_RTSS = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\RTSS";
        public const string RTX5070 = "VEN_10DE&DEV_2F04";

        static string PastaDe(string chave, string padrao)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(chave))
                {
                    string u = k == null ? null : Convert.ToString(k.GetValue("UninstallString"));
                    if (!string.IsNullOrEmpty(u)) { string d = Path.GetDirectoryName(u.Trim('"', ' ')); if (Directory.Exists(d)) return d; }
                }
            }
            catch { }
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), padrao);
            return Directory.Exists(p) ? p : null;
        }
        public static string Pasta { get { return PastaDe(CHAVE_AB, "MSI Afterburner"); } }
        public static string Exe { get { string d = Pasta; return d == null ? null : Path.Combine(d, "MSIAfterburner.exe"); } }
        public static bool Instalado { get { string e = Exe; return e != null && File.Exists(e); } }

        // prefixo do .cfg da placa no Afterburner: VEN_xxxx&DEV_xxxx&SUBSYS_xxxxxxxx&REV_xx
        public static string PrefixoGpu(string pnp)
        {
            var m = Regex.Match(pnp ?? "", @"(VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}&SUBSYS_[0-9A-F]{8}&REV_[0-9A-F]{2})", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }

        // por que não serve para este PC (null = serve)
        public static string Motivo(Analise an)
        {
            if (!an.Nvidia && !an.Amd) return "precisa de placa de vídeo NVIDIA ou AMD";
            if (PrefixoGpu(an.GpuPnp) == null) return "a placa de vídeo não foi identificada";
            if (!Instalado && Winget() == null) return "o Afterburner não está instalado e este Windows não tem o winget para instalar";
            return null;
        }

        public static string Winget()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
            if (File.Exists(p)) return p;
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                try { string c = Path.Combine(d.Trim(), "winget.exe"); if (d.Trim().Length > 0 && File.Exists(c)) return c; } catch { }
            return null;
        }

        // ---------------------------------------------------------------- arquivos .cfg (formato ini)
        static Encoding Cod { get { return Encoding.Default; } }

        public static string LerIni(string arq, string secao, string chave)
        {
            if (!File.Exists(arq)) return null;
            string sec = null;
            foreach (var l in File.ReadAllLines(arq, Cod))
            {
                string t = l.Trim();
                if (t.StartsWith("[") && t.EndsWith("]")) { sec = t.Substring(1, t.Length - 2); continue; }
                int i = t.IndexOf('=');
                if (i > 0 && string.Equals(sec, secao, StringComparison.OrdinalIgnoreCase) && string.Equals(t.Substring(0, i), chave, StringComparison.OrdinalIgnoreCase))
                    return t.Substring(i + 1);
            }
            return null;
        }

        // valor null apaga a chave
        public static void GravarIni(string arq, string secao, string chave, string valor)
        {
            var ls = File.Exists(arq) ? File.ReadAllLines(arq, Cod).ToList() : new List<string>();
            string sec = null; int fimSecao = -1, achou = -1;
            for (int n = 0; n < ls.Count; n++)
            {
                string t = ls[n].Trim();
                if (t.StartsWith("[") && t.EndsWith("]")) { sec = t.Substring(1, t.Length - 2); continue; }
                if (!string.Equals(sec, secao, StringComparison.OrdinalIgnoreCase)) continue;
                fimSecao = n;
                int i = t.IndexOf('=');
                if (i > 0 && string.Equals(t.Substring(0, i), chave, StringComparison.OrdinalIgnoreCase)) { achou = n; break; }
            }
            if (achou >= 0) { if (valor == null) ls.RemoveAt(achou); else ls[achou] = chave + "=" + valor; }
            else if (valor != null)
            {
                if (fimSecao < 0)
                {
                    int cab = ls.FindIndex(x => string.Equals(x.Trim(), "[" + secao + "]", StringComparison.OrdinalIgnoreCase));
                    if (cab >= 0) fimSecao = cab; else { ls.Add("[" + secao + "]"); fimSecao = ls.Count - 1; }
                }
                ls.Insert(fimSecao + 1, chave + "=" + valor);
            }
            File.WriteAllLines(arq, ls, Cod);
        }

        // muda uma chave guardando o original no backup (tipo "ini"; Alvo = arquivo, Nome = "Seção|Chave")
        static void Ini(string item, string arq, string secao, string chave, string valor)
        {
            string antes = LerIni(arq, secao, chave);
            Func<string, string> curto = v => v == null ? "(não existe)" : v.Length > 24 ? v.Substring(0, 24) + "…" : v.Length == 0 ? "(vazio)" : v;
            Core.Registrar(new Mudanca { Item = item, Tipo = "ini", Alvo = arq, Nome = secao + "|" + chave, Antes = antes, Existia = antes != null, Depois = valor });
            if (antes == valor) { Core.Log("   = " + chave + " já estava em " + valor); return; }
            if (Core.Simular) { Core.Log("   [simulação] Afterburner " + Path.GetFileName(arq) + " [" + secao + "] " + chave + ": " + curto(antes) + " -> " + curto(valor)); return; }
            GravarIni(arq, secao, chave, valor);
            Core.Log("   Afterburner [" + secao + "] " + chave + ": " + curto(antes) + " -> " + curto(valor));
        }

        public static bool DesfazerIni(Mudanca m)
        {
            if (!File.Exists(m.Alvo)) return true; // o Afterburner foi desinstalado: nada a voltar
            int b = m.Nome.IndexOf('|');
            Fechar();
            GravarIni(m.Alvo, m.Nome.Substring(0, b), m.Nome.Substring(b + 1), m.Existia ? m.Antes : null);
            return true;
        }

        // ---------------------------------------------------------------- processo
        public static bool Rodando { get { return Process.GetProcessesByName("MSIAfterburner").Length > 0; } }

        // fecha sem deixar ele regravar os .cfg por cima das nossas mudanças
        public static void Fechar()
        {
            foreach (var p in Process.GetProcessesByName("MSIAfterburner")) try { p.Kill(); p.WaitForExit(5000); } catch { }
        }

        public static void Abrir()
        {
            if (Core.Simular || !Instalado) return;
            try { Process.Start(new ProcessStartInfo(Exe, "/s") { UseShellExecute = true, WorkingDirectory = Pasta }); Core.Log("   Afterburner aberto (minimizado) com o perfil novo"); }
            catch (Exception e) { Core.Log("   aviso: não abriu o Afterburner (" + e.Message + "); ele aplica o perfil quando abrir com o Windows"); }
        }

        // o desfazer volta várias chaves seguidas: reabre uma vez só, uns segundos depois da última
        static System.Threading.Timer reabrir;
        public static void ReabrirDepois()
        {
            if (Core.Simular) return;
            if (reabrir != null) reabrir.Dispose();
            reabrir = new System.Threading.Timer(_ => { if (Instalado && !Rodando && Reverter.TarefaExiste("MSIAfterburner")) Abrir(); }, null, 4000, Timeout.Infinite);
        }

        // ---------------------------------------------------------------- instalação
        static void Instalar(string id)
        {
            if (Instalado) { Core.Log("   = MSI Afterburner já instalado em " + Pasta); return; }
            string wg = Winget();
            if (wg == null) throw new Exception("o Afterburner não está instalado e este Windows não tem o winget. Instale pelo site da MSI e ligue de novo.");
            bool tinhaRtss = PastaDe(CHAVE_RTSS, "RivaTuner Statistics Server") != null;
            if (Core.Simular) { Core.Log("   [simulação] instalaria o MSI Afterburner pelo winget (Guru3D.Afterburner)"); return; }
            Core.Log("   instalando o MSI Afterburner pelo winget (baixa uns 60 MB, pode levar alguns minutos)…");
            string o = Core.Run(wg, "install --id Guru3D.Afterburner -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", 900000);
            if (!Instalado) throw new Exception("o winget não conseguiu instalar o Afterburner (" + Regex.Replace(o ?? "", @"\s+", " ").Trim() + ")");
            Core.Log("   MSI Afterburner instalado em " + Pasta);
            // o desfazer desinstala só o que este app instalou
            Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = Path.Combine(Pasta, "uninstall.exe"), Nome = "desinstalar o MSI Afterburner", Antes = "/S", Depois = "winget install Guru3D.Afterburner" });
            string rtss = PastaDe(CHAVE_RTSS, "RivaTuner Statistics Server");
            if (!tinhaRtss && rtss != null)
                Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = Path.Combine(rtss, "uninstall.exe"), Nome = "desinstalar o RivaTuner", Antes = "/S", Depois = "instalado junto com o Afterburner" });
        }

        // perfis da placa (um por placa igual instalada); o Afterburner cria na primeira vez que abre
        static List<string> PerfisDaPlaca(string prefixo)
        {
            string dir = Path.Combine(Pasta ?? "", "Profiles");
            Func<List<string>> achar = () => Directory.Exists(dir)
                ? Directory.GetFiles(dir, "*.cfg").Where(f => Path.GetFileName(f).StartsWith(prefixo + "&", StringComparison.OrdinalIgnoreCase)).ToList()
                : new List<string>();
            var r = achar();
            if (r.Count > 0 || Core.Simular || !Instalado) return r;
            Core.Log("   abrindo o Afterburner uma vez para ele criar o perfil da placa…");
            try { Process.Start(new ProcessStartInfo(Exe, "/s") { UseShellExecute = true, WorkingDirectory = Pasta }); } catch { }
            for (int i = 0; i < 30 && r.Count == 0; i++) { Thread.Sleep(1000); r = achar(); }
            Thread.Sleep(1500);
            Fechar();
            return achar();
        }

        // limite de energia máximo que o driver NVIDIA deixa, em % do padrão (0 = não deu para ler ou não é ajustável)
        public static int LimiteMaxNvidia()
        {
            try
            {
                string smi = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
                if (!File.Exists(smi)) return 0;
                string o = Core.Run(smi, "--query-gpu=power.default_limit,power.max_limit --format=csv,noheader,nounits", 15000);
                var m = Regex.Match(o ?? "", @"([\d.]+)\s*,\s*([\d.]+)");
                double pad, max;
                if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out pad)
                    || !double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out max) || pad <= 0) return 0;
                int pct = (int)Math.Floor(max / pad * 100 + 0.001);
                return pct > 100 && pct <= 200 ? pct : 0;
            }
            catch { return 0; }
        }

        // ---------------------------------------------------------------- as duas otimizações
        public static void Configurar(string id, Analise an)
        {
            Instalar(id);
            bool estava = Rodando;
            Fechar();
            string pasta = Pasta ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "MSI Afterburner");
            string geral = Path.Combine(pasta, @"Profiles\MSIAfterburner.cfg");
            if (!Core.Simular && !File.Exists(geral)) PerfisDaPlaca(PrefixoGpu(an.GpuPnp)); // primeira vez: deixa ele criar os arquivos
            Ini(id, geral, "Settings", "StartWithWindows", "1");
            Ini(id, geral, "Settings", "StartMinimized", "1");
            Ini(id, geral, "Settings", "RestoreAfterSuspendedMode", "1");
            if (CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "pt") Ini(id, geral, "Settings", "Language", "PTBR");
            if (File.Exists(Path.Combine(pasta, @"Skins\MSIWin11Dark.usf"))) Ini(id, geral, "Settings", "Skin", "MSIWin11Dark.usf");

            // abre com o Windows com permissão de administrador (o próprio Afterburner usa uma tarefa com esse nome)
            if (!Reverter.TarefaExiste("MSIAfterburner"))
                Core.Tarefa(id, "MSIAfterburner", Path.Combine(pasta, "MSIAfterburner.exe"), "/s", 0, "Abre o MSI Afterburner minimizado ao entrar no Windows (Otimizador Gabriel)");
            else Core.Log("   = o Afterburner já abre com o Windows");

            // NVIDIA: limite de energia no máximo que a própria placa aceita (em notebook o driver não deixa mudar e fica como está)
            int lim = an.Nvidia ? LimiteMaxNvidia() : 0;
            var perfis = PerfisDaPlaca(PrefixoGpu(an.GpuPnp));
            if (lim > 0)
            {
                if (perfis.Count == 0 && Core.Simular) Core.Log("   [simulação] limite de energia da placa -> " + lim + "% (máximo que ela aceita)");
                foreach (var f in perfis) Ini(id, f, "Startup", "PowerLimit", lim.ToString());
            }
            else Core.Log("   limite de energia: " + (an.Nvidia ? "o driver não deixa aumentar nesta placa (comum em notebook)" : "fica no padrão da AMD") + "; nada mudado");
            if (perfis.Count == 0 && !Core.Simular) Core.Log("   aviso: o perfil da placa não apareceu; o Afterburner ficou configurado, mas sem mudar o limite de energia");
            if (!Core.Simular && (estava || Instalado)) Abrir();
        }

        // overclock testado pelo Gabriel numa RTX 5070 (Gigabyte): +350 MHz no núcleo e +1500 MHz na memória
        public static void OverclockGabriel(string id, Analise an)
        {
            Instalar(id);
            Fechar();
            var perfis = PerfisDaPlaca(PrefixoGpu(an.GpuPnp));
            if (perfis.Count == 0 && !Core.Simular) throw new Exception("o Afterburner não criou o perfil da placa; abra ele uma vez e tente de novo");
            if (perfis.Count == 0) Core.Log("   [simulação] núcleo +350 MHz, memória +1500 MHz");
            foreach (var f in perfis)
            {
                // quem já usa esse mesmo deslocamento fica com a curva que tem; nos outros a curva sai e o +350 vale para a curva desta placa
                bool jaTem = LerIni(f, "Startup", "CoreClkBoost") == "350000";
                Ini(id, f, "Startup", "CoreClkBoost", "350000");
                Ini(id, f, "Startup", "MemClkBoost", "1500000");
                if (!jaTem) Ini(id, f, "Startup", "VFCurve", "");
            }
            Abrir();
        }
    }
}
