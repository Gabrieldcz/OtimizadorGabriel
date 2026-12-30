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
            if (!an.Nvidia && !an.Amd && Regex.IsMatch(an.GpuNome ?? "", @"(?i)\bArc\b"))
                return "o Afterburner só monitora as Intel Arc (overclock nelas é pelo Intel Graphics Software)";
            if (!an.Nvidia && !an.Amd) return "precisa de placa de vídeo NVIDIA ou AMD";
            if (an.GpuIntegrada) return "sem placa de vídeo dedicada: no vídeo do processador não há overclock nem limite de energia para subir";
            if (PrefixoGpu(an.GpuPnp) == null) return "a placa de vídeo não foi identificada";
            if (an.Notebook) return "em notebook o limite é o calor e a energia, e a fabricante trava os dois: o app não faz overclock nele, e o programa só ficaria aberto gastando memória";
            return null; // sem winget (Windows 10 antigo, LTSC) o app baixa o instalador oficial direto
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

        public static bool DesfazerIni(Mudanca m) { lock (placa) return VoltarIni(m); }
        static bool VoltarIni(Mudanca m)
        {
            if (!File.Exists(m.Alvo)) return true; // o Afterburner foi desinstalado: nada a voltar
            int b = m.Nome.IndexOf('|');
            Fechar();
            string chave = m.Nome.Substring(b + 1);
            GravarIni(m.Alvo, m.Nome.Substring(0, b), chave, m.Existia ? m.Antes : null);
            if (m.Nome.StartsWith("Startup|") && Regex.IsMatch(chave, "^((Core|Mem)Clk(Boost)?|PowerLimit)$") && string.IsNullOrEmpty(m.Existia ? m.Antes : null))
                lock (vazios) vazios.Add(new[] { m.Alvo, chave });
            return true;
        }

        // Perfil que volta a ficar vazio não diz nada à placa: ela seguiria com o overclock até reiniciar.
        // Então o Afterburner abre uma vez com os valores de fábrica, a placa volta na hora, e só depois o perfil fica vazio de novo.
        static readonly List<string[]> vazios = new List<string[]>();
        static readonly object placa = new object();
        static void PlacaDeFabrica() { lock (placa) VoltarPlaca(); }
        // antes de desinstalar o Afterburner ou fechar o app: depois não haveria quem devolvesse a placa
        public static void FabricaAgora()
        {
            if (Core.Simular) return;
            if (reabrir != null) { reabrir.Dispose(); reabrir = null; }
            try { PlacaDeFabrica(); } catch (Exception e) { Core.Log("   aviso: a placa de vídeo volta aos valores de fábrica quando o PC reiniciar (" + e.Message + ")"); }
        }
        public static void Concluir()
        {
            if (reabrir == null) return;
            FabricaAgora();
            if (Instalado && !Rodando && Reverter.TarefaExiste("MSIAfterburner")) Abrir();
        }
        // fechou o app logo depois de desligar o overclock: mostra o que falta em vez de ficar invisível
        public static void ConcluirComAviso()
        {
            if (Core.Simular || reabrir == null) return;
            using (var f = new System.Windows.Forms.Form { Text = "Otimizador Gabriel", FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog, ControlBox = false, StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen, ClientSize = new System.Drawing.Size(420, 90), BackColor = System.Drawing.Color.FromArgb(24, 24, 30) })
            {
                f.Controls.Add(new System.Windows.Forms.Label { Text = "Devolvendo a placa de vídeo aos valores de fábrica…\nEsta janela fecha sozinha em alguns segundos.", Dock = System.Windows.Forms.DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Segoe UI", 10f) });
                f.Shown += (s, e) => new Thread(() => { try { Concluir(); } catch { } try { f.BeginInvoke(new Action(f.Close)); } catch { } }) { IsBackground = true }.Start();
                f.ShowDialog();
            }
        }
        static void VoltarPlaca()
        {
            List<string[]> v; lock (vazios) { v = vazios.ToList(); vazios.Clear(); }
            if (v.Count == 0 || !Instalado) return;
            Fechar();
            var postos = new List<string[]>();
            foreach (var x in v)
            {
                string fab = LerIni(x[0], "Defaults", x[1]);
                if (!string.IsNullOrEmpty(fab) && string.IsNullOrEmpty(LerIni(x[0], "Startup", x[1]))) { GravarIni(x[0], "Startup", x[1], fab); postos.Add(x); }
            }
            if (postos.Count == 0) return;
            var formatos = postos.Select(x => x[0]).Distinct().ToDictionary(a => a, a => LerIni(a, "Startup", "Format"));
            foreach (var a in formatos.Keys) if (string.IsNullOrEmpty(formatos[a])) GravarIni(a, "Startup", "Format", LerIni(a, "Defaults", "Format") ?? "2");
            Abrir();
            bool clock = postos.Any(x => x[1].Contains("Clk"));
            bool? ok = clock ? OcSeguro.Entrou(0, 0, 20) : null;
            if (ok == null) Thread.Sleep(8000); else Thread.Sleep(1500);
            Fechar();
            foreach (var x in postos) GravarIni(x[0], "Startup", x[1], "");
            foreach (var a in formatos.Keys) GravarIni(a, "Startup", "Format", formatos[a]);
            Core.Log(ok == false ? "   a placa volta aos valores de fábrica quando o PC reiniciar" : "   placa de vídeo de volta aos valores de fábrica" + (ok == true ? " (conferido na placa)" : ""));
        }

        // ---------------------------------------------------------------- processo
        public static bool Rodando { get { return Process.GetProcessesByName("MSIAfterburner").Length > 0; } }

        // fecha sem deixar ele regravar os .cfg por cima das nossas mudanças
        public static void Fechar()
        {
            if (Core.Simular) return; // simulação e auditoria não fecham nada (fechavam, e ninguém reabria)
            foreach (var p in Process.GetProcessesByName("MSIAfterburner")) try { p.Kill(); p.WaitForExit(5000); } catch { }
        }

        public static void Abrir()
        {
            if (Core.Simular || !Instalado) return;
            try { Process.Start(new ProcessStartInfo(Exe, "/s") { UseShellExecute = true, WorkingDirectory = Pasta }); Core.Log("   Afterburner aberto (minimizado) com o perfil novo"); }
            catch (Exception e) { Core.Log("   aviso: o Afterburner não abriu (" + e.Message + "); ele aplica o perfil quando abrir com o Windows"); }
        }

        // o desfazer volta várias chaves seguidas: reabre uma vez só, uns segundos depois da última
        static System.Threading.Timer reabrir;
        public static void ReabrirDepois()
        {
            if (Core.Simular) return;
            if (reabrir != null) reabrir.Dispose();
            System.Threading.Timer t = null;
            t = new System.Threading.Timer(_ =>
            {
                lock (placa)
                {
                    if (reabrir != t) return; // alguém já assumiu: ligou de novo, desinstalou ou fechou o app
                    try { PlacaDeFabrica(); } catch (Exception e) { Core.Log("aviso: " + e.Message); }
                    if (Instalado && !Rodando && Reverter.TarefaExiste("MSIAfterburner")) Abrir();
                    if (reabrir == t) reabrir = null;
                }
            }, null, Timeout.Infinite, Timeout.Infinite);
            reabrir = t; t.Change(4000, Timeout.Infinite);
        }

        // ---------------------------------------------------------------- instalação
        static void Instalar(string id)
        {
            if (Instalado)
            {
                Core.Log("   = MSI Afterburner já instalado em " + Pasta);
                Atualizar();
                // se foi este app que instalou para o outro cartão, os dois passam a ser donos: só sai quando os dois forem desligados
                foreach (var m in Core.Backup.Where(x => x.Tipo == "comando" && (x.Nome == "desinstalar o MSI Afterburner" || x.Nome == "desinstalar o RivaTuner")).ToList())
                    Core.Registrar(new Mudanca { Item = id, Tipo = m.Tipo, Alvo = m.Alvo, Nome = m.Nome });
                return;
            }
            string wg = Winget();
            bool tinhaRtss = PastaDe(CHAVE_RTSS, "RivaTuner Statistics Server") != null;
            if (Core.Simular) { Core.Log("   [simulação] instalaria o MSI Afterburner (Guru3D.Afterburner)"); return; }
            if (wg != null) Core.Log("   instalando o MSI Afterburner pelo winget (baixa uns 60 MB, pode levar alguns minutos)…");
            if (wg != null) Core.Run(wg, "install --id Guru3D.Afterburner -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity", 900000);
            if (!Instalado)
            {
                Core.Log(wg == null ? "   este Windows não tem o winget; baixando direto" : "   o winget não conseguiu (código " + Core.Codigo + "); baixando direto");
                try { InstalarDireto(); }
                catch (Exception e) { throw new Exception("não deu para instalar o Afterburner (" + e.Message + "). Confira a internet e ligue de novo."); }
                if (!Instalado) throw new Exception("o instalador do Afterburner rodou, mas ele não apareceu no PC");
            }
            Core.Log("   MSI Afterburner instalado em " + Pasta);
            // o desfazer desinstala só o que este app instalou
            Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = Path.Combine(Pasta, "uninstall.exe"), Nome = "desinstalar o MSI Afterburner", Antes = "/S", Depois = "winget install Guru3D.Afterburner" });
            string rtss = PastaDe(CHAVE_RTSS, "RivaTuner Statistics Server");
            if (!tinhaRtss && rtss != null)
                Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = Path.Combine(rtss, "uninstall.exe"), Nome = "desinstalar o RivaTuner", Antes = "/S", Depois = "instalado junto com o Afterburner" });
        }

        // RTX 50 e RX 9000 só entraram na 4.6.6: num Afterburner mais velho o perfil dessas placas fica sem efeito
        static void Atualizar()
        {
            Version v; var i = FileVersionInfo.GetVersionInfo(Exe); v = new Version(i.FileMajorPart, i.FileMinorPart, i.FileBuildPart);
            if (Core.Simular || Otim.An == null || v >= new Version(4, 6, 6) || !Regex.IsMatch(Otim.An.GpuNome ?? "", @"(?i)RTX\s*50\d0|RX\s*90\d0")) return;
            Core.Log("   o Afterburner deste PC (" + v + ") é anterior a esta placa; atualizando…");
            try { Fechar(); InstalarDireto(); Core.Log("   Afterburner atualizado"); } catch (Exception e) { Core.Log("   aviso: não deu para atualizar (" + e.Message + ")"); }
        }

        // Segunda via: o mesmo instalador que o winget usaria. Endereço e SHA-256 vêm do repositório oficial da Microsoft (winget-pkgs);
        // se o arquivo baixado não bater com o SHA-256, não roda.
        const string MANIFESTO = "https://raw.githubusercontent.com/microsoft/winget-pkgs/master/manifests/g/Guru3D/Afterburner/";
        internal static string BaixarInstalador(string pasta)
        {
            string versao = "4.6.6";
            try
            {
                var vs = Regex.Matches(NvidiaExtra.Baixar("https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/g/Guru3D/Afterburner"), "\"name\":\\s*\"(\\d+(?:\\.\\d+)+)\"")
                    .Cast<Match>().Select(m => new Version(m.Groups[1].Value)).ToList();
                if (vs.Count > 0) versao = vs.Max().ToString();
            }
            catch { } // o GitHub limita consultas por hora: segue com a versão conhecida
            string y = NvidiaExtra.Baixar(MANIFESTO + versao + "/Guru3D.Afterburner.installer.yaml");
            Func<string, string> campo = c => { var m = Regex.Match(y, @"(?m)^[\s-]*" + c + @":\s*(\S.*?)\s*$"); return m.Success ? m.Groups[1].Value.Trim('\'', '"') : null; };
            string url = campo("InstallerUrl"), sha = campo("InstallerSha256"), dentro = campo("RelativeFilePath");
            if (url == null || sha == null || !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) throw new Exception("o endereço oficial mudou de formato");
            if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
            Directory.CreateDirectory(pasta);
            string arq = Path.Combine(pasta, dentro == null ? "instalador.exe" : "instalador.zip");
            NvidiaExtra.BaixarArquivo(url.Replace("[", "%5B").Replace("]", "%5D"), arq, "MSI Afterburner " + versao);
            string lido;
            using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(arq)) lido = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
            if (!lido.Equals(sha, StringComparison.OrdinalIgnoreCase)) { File.Delete(arq); throw new Exception("o arquivo baixado não é o original (SHA-256 diferente)"); }
            Core.Log("   SHA-256 conferido com o repositório oficial do winget");
            if (dentro == null) return arq;
            string exe = Path.Combine(pasta, "instalador.exe");
            using (var z = System.IO.Compression.ZipFile.OpenRead(arq))
            {
                var e = z.Entries.FirstOrDefault(x => x.FullName.Replace('\\', '/').Equals(dentro.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase));
                if (e == null) throw new Exception("o pacote não trouxe o instalador");
                using (var de = e.Open()) using (var para = File.Create(exe)) de.CopyTo(para);
            }
            File.Delete(arq);
            return exe;
        }
        static void InstalarDireto()
        {
            string pasta = Path.Combine(Core.Base, "afterburner-instalador");
            try { Core.Run(BaixarInstalador(pasta), "/S", 600000); for (int i = 0; i < 20 && !Instalado; i++) Thread.Sleep(1000); }
            finally { try { Directory.Delete(pasta, true); } catch { } }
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
        // Afterburner abre sozinho com o Windows, minimizado, e aplica o perfil da placa sem ninguém clicar
        static void ComOWindows(string id, Analise an)
        {
            string pasta = Pasta ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "MSI Afterburner");
            string geral = Path.Combine(pasta, @"Profiles\MSIAfterburner.cfg");
            if (!Core.Simular && !File.Exists(geral)) PerfisDaPlaca(PrefixoGpu(an.GpuPnp)); // primeira vez: deixa ele criar os arquivos
            Ini(id, geral, "Settings", "StartWithWindows", "1");
            Ini(id, geral, "Settings", "StartMinimized", "1");
            Ini(id, geral, "Settings", "RestoreAfterSuspendedMode", "1"); // volta o overclock depois de suspender/hibernar
            if (an.Amd) Ini(id, geral, "ATIADLHAL", "EraseStartupSettings", "1"); // o driver da AMD guarda o overclock e aplica no boot por conta própria: se travasse ali, baixar o degrau não adiantaria
            // leitura de sensores custa CPU a cada ciclo (Unwinder: custo = tempo de leitura / período); abaixo de 1 s só pesa no jogo
            int poll;
            if (int.TryParse(LerIni(geral, "Settings", "HwPollPeriod"), out poll) && poll < 1000) Ini(id, geral, "Settings", "HwPollPeriod", "1000");
            if (CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "pt") Ini(id, geral, "Settings", "Language", "PTBR");
            if (File.Exists(Path.Combine(pasta, @"Skins\MSIWin11Dark.usf"))) Ini(id, geral, "Settings", "Skin", "MSIWin11Dark.usf");
            // abre com o Windows com permissão de administrador (o próprio Afterburner usa uma tarefa com esse nome)
            // se a tarefa foi este app que criou (pelo outro cartão), registra de novo: assim ela só sai quando os dois cartões forem desligados
            // no overclock vale sempre a nossa, que espera 90 s: com a da pessoa ele entraria no logon, antes de o Guardião ver se o PC caiu. A dela volta ao desligar
            if (id == "afterburneroc" || !Reverter.TarefaExiste("MSIAfterburner") || Core.Find("tarefa", "MSIAfterburner", "MSIAfterburner") != null)
                Core.Tarefa(id, "MSIAfterburner", Path.Combine(pasta, "MSIAfterburner.exe"), "/s", 90, "Abre o MSI Afterburner minimizado ao entrar no Windows (Otimizador Gabriel)");
            else Core.Log("   = o Afterburner já abre com o Windows");
        }

        // até a 5.9.9 o Afterburner abria junto com o Windows e punha o overclock de volta antes de o Guardião ver se o PC tinha caído
        public static void AtrasarAbertura()
        {
            if (Core.Simular) return;
            if (Otim.Est != null && Otim.Est.Ativos.Contains("afterburneroc") && Instalado && Reverter.TarefaExiste("MSIAfterburner") && Core.Find("tarefa", "MSIAfterburner", "MSIAfterburner") == null)
                Core.Tarefa("afterburneroc", "MSIAfterburner", Exe, "/s", 90, "Abre o MSI Afterburner minimizado ao entrar no Windows (Otimizador Gabriel)"); // a dela fica guardada e volta ao desligar
            foreach (var m in Core.Backup.Where(x => x.Tipo == "tarefa" && x.Alvo == "MSIAfterburner" && File.Exists(x.Depois)).ToList())
            {
                string xml = File.ReadAllText(m.Depois); if (!xml.Contains("<Delay>PT0S</Delay>")) continue;
                File.WriteAllText(m.Depois, xml.Replace("<Delay>PT0S</Delay>", "<Delay>PT90S</Delay>"), Encoding.Unicode);
                if (Reverter.TarefaExiste("MSIAfterburner")) Core.Run("schtasks.exe", "/Create /F /TN \"MSIAfterburner\" /XML \"" + m.Depois + "\"", 20000);
            }
        }

        // a seção [Startup] do perfil da placa é o "aplicar ao iniciar" do Afterburner: com ela, os valores entram sozinhos a cada boot
        static void AplicarNoBoot(string id, string perfil) { Ini(id, perfil, "Startup", "Format", "2"); }

        // ligar logo depois de desligar: espera a placa terminar de voltar, senão a volta apagaria o perfil novo
        public static void Configurar(string id, Analise an) { FabricaAgora(); lock (placa) FazerConfig(id, an); }
        static void FazerConfig(string id, Analise an)
        {
            Instalar(id);
            bool estava = Rodando;
            Fechar();
            ComOWindows(id, an);

            // NVIDIA: limite de energia no máximo que a própria placa aceita (em notebook o driver não deixa mudar e fica como está)
            var perfis = PerfisDaPlaca(PrefixoGpu(an.GpuPnp));
            foreach (var f in perfis) AplicarNoBoot(id, f);
            if (EnergiaArriscada(an)) Core.Log("   limite de energia mantido: na " + an.GpuNome + ", subir arrisca o conector 12VHPWR");
            else if (an.Nvidia && !Piora.Tem("afterburneroc"))
            {
                int lim = LimiteMaxNvidia();
                if (lim <= 0) Core.Log("   limite de energia: o driver não deixa aumentar nesta placa (comum em notebook); nada foi mudado");
                else
                {
                    if (perfis.Count == 0 && Core.Simular) Core.Log("   [simulação] limite de energia da placa -> " + lim + "% (máximo que ela aceita)");
                    foreach (var f in perfis) Ini(id, f, "Startup", "PowerLimit", lim.ToString());
                }
            }
            else if (Piora.Tem("afterburneroc")) Core.Log("   limite de energia mantido: o overclock já não deu certo nesta placa");
            else if (an.Amd && !an.Notebook)
            {
                // na AMD o Afterburner guarda o limite como deslocamento sobre o padrão; o máximo depende da série
                foreach (var f in perfis)
                {
                    int pad;
                    if (!int.TryParse(LerIni(f, "Defaults", "PowerLimit"), out pad)) { Core.Log("   limite de energia: o perfil não diz o padrão desta placa; nada foi mudado"); continue; }
                    Ini(id, f, "Startup", "PowerLimit", (pad + ExtraEnergiaAmd(an)).ToString());
                }
            }
            if (perfis.Count == 0 && !Core.Simular) Core.Log("   aviso: o perfil da placa não apareceu; o Afterburner ficou configurado, mas sem mudar o limite de energia");
            if (!Core.Simular && (estava || Instalado)) Abrir();
        }

        // ---------------------------------------------------------------- overclock por modelo
        // Um valor por modelo, em MHz como o Afterburner mostra. Base: reviews do TechPowerUp (máximo de
        // várias marcas por modelo) e relatos de donos (overclock.net, Reddit), pesquisados em 12/2026.
        // O app usa uns 70% do típico de cada modelo (o típico fica no comentário): cada placa é uma,
        // e a GDDR6X/GDDR7 corrige erro sozinha e perde FPS calada se passar do ponto.
        public class PerfilOc { public string Serie; public int Nucleo, Memoria, Tensao; public bool Porcento; } // Tensao > 0 = undervolt: o clock sobe até essa tensão (mV) e a placa não passa dela

        class Modelo
        {
            public string Rx, Nome; public int Nuc, Mem;
            public Modelo(string rx, string nome, int nuc, int mem) { Rx = rx; Nome = nome; Nuc = nuc; Mem = mem; }
        }

        // do mais específico para o mais geral (a "4070 Ti SUPER" vem antes da "4070 Ti", que vem antes da "4070")
        static readonly Modelo[] MODELOS =
        {
            // RTX 50 (GDDR7: o driver trava a memória em +3000)
            new Modelo(@"RTX\s*5090", "RTX 5090", 200, 1500),          // típico +300 / +2000..3000
            new Modelo(@"RTX\s*5080", "RTX 5080", 250, 2000),          // +350..400 / +3000
            new Modelo(@"RTX\s*5070\s*Ti", "RTX 5070 Ti", 250, 2000), // +350 / +3000
            new Modelo(@"RTX\s*5070", "RTX 5070", 225, 2000),          // +300 / +3000 (um relato instável em jogo no teto)
            new Modelo(@"RTX\s*5060\s*Ti", "RTX 5060 Ti", 225, 2000), // +300 / +2900
            new Modelo(@"RTX\s*5060", "RTX 5060", 250, 1500),          // +400 (poucos dados) / +2000..2500
            new Modelo(@"RTX\s*5050", "RTX 5050", 200, 1000),          // +350 / +1300..1500 (GDDR6, sem a trava)
            // RTX 40 (GDDR6X, a 4060 e a 4060 Ti com GDDR6)
            new Modelo(@"RTX\s*4090", "RTX 4090", 150, 1000),          // +200 / +1500
            new Modelo(@"RTX\s*4080\s*SUPER", "RTX 4080 SUPER", 125, 1000), // +150..200 / +1500
            new Modelo(@"RTX\s*4080", "RTX 4080", 125, 1000),          // +150..200 / +1700
            new Modelo(@"RTX\s*4070\s*Ti\s*SUPER", "RTX 4070 Ti SUPER", 150, 1250), // +200 / +2000
            new Modelo(@"RTX\s*4070\s*Ti", "RTX 4070 Ti", 150, 800),  // +200 / +1250
            new Modelo(@"RTX\s*4070\s*SUPER", "RTX 4070 SUPER", 125, 1000), // +150..200 / +1500..2000
            new Modelo(@"RTX\s*4070", "RTX 4070", 125, 900),           // +150..200 / +1400
            new Modelo(@"RTX\s*4060\s*Ti", "RTX 4060 Ti", 150, 1000), // +200 / +1750
            new Modelo(@"RTX\s*4060", "RTX 4060", 150, 1200),          // +200..250 / +2000
            // RTX 30 (GDDR6X nas 3070 Ti para cima: memória bem abaixo do máximo)
            new Modelo(@"RTX\s*3090\s*Ti", "RTX 3090 Ti", 75, 800),   // +100 / +1400
            new Modelo(@"RTX\s*3090", "RTX 3090", 75, 500),            // +110 / +850 (memória de trás passa de 100 °C)
            new Modelo(@"RTX\s*3080\s*Ti", "RTX 3080 Ti", 75, 750),   // +100 / +1300
            new Modelo(@"RTX\s*3080", "RTX 3080", 100, 600),           // +150 / +1000..1130
            new Modelo(@"RTX\s*3070\s*Ti", "RTX 3070 Ti", 100, 800),  // +150 / +1460
            new Modelo(@"RTX\s*3070", "RTX 3070", 100, 700),           // +150 / +1000..1100
            new Modelo(@"RTX\s*3060\s*Ti", "RTX 3060 Ti", 100, 700),  // +150 / +1320 (GDDR6) e ~+1000 (GDDR6X)
            new Modelo(@"RTX\s*3060", "RTX 3060", 100, 800),           // +150 / +1240
            new Modelo(@"RTX\s*3050", "RTX 3050", 100, 600),           // +150 / ~+1000
            // RTX 20
            new Modelo(@"RTX\s*2080\s*Ti", "RTX 2080 Ti", 75, 700),   // +120 / +1200
            new Modelo(@"RTX\s*2080\s*SUPER", "RTX 2080 SUPER", 75, 800), // +105 / +1430
            new Modelo(@"RTX\s*2080", "RTX 2080", 75, 700),            // +100 / +1280
            new Modelo(@"RTX\s*2070\s*SUPER", "RTX 2070 SUPER", 100, 600), // +130 / +1000
            new Modelo(@"RTX\s*2070", "RTX 2070", 100, 500),           // +130 / +890
            new Modelo(@"RTX\s*2060\s*SUPER", "RTX 2060 SUPER", 100, 600), // +155 / +1060
            new Modelo(@"RTX\s*2060", "RTX 2060", 100, 600),           // +130 / +1000..1360
            // GTX 16
            new Modelo(@"GTX\s*1660\s*Ti", "GTX 1660 Ti", 100, 500),  // +170 / +600..1600 (varia muito)
            new Modelo(@"GTX\s*1660\s*SUPER", "GTX 1660 SUPER", 100, 500), // +160 / +890
            new Modelo(@"GTX\s*1660", "GTX 1660", 100, 400),           // +150 / +800 (GDDR5)
            new Modelo(@"GTX\s*1650\s*SUPER", "GTX 1650 SUPER", 100, 600), // +150 / +1520
            new Modelo(@"GTX\s*1650", "GTX 1650", 100, 400),           // +175 / +830 (GDDR5) e +1540 (GDDR6)
            new Modelo(@"GTX\s*1630", "GTX 1630", 75, 300),            // ? / +700 (memória Hynix trava logo acima)
            // GTX 10
            new Modelo(@"GTX\s*1080\s*Ti", "GTX 1080 Ti", 50, 300),   // +63..177 / +560
            new Modelo(@"GTX\s*1080", "GTX 1080", 100, 300),           // +200 / +400..800
            new Modelo(@"GTX\s*1070\s*Ti", "GTX 1070 Ti", 125, 350),  // +228 / +620
            new Modelo(@"GTX\s*1070", "GTX 1070", 100, 300),           // +200 / +600
            new Modelo(@"GTX\s*1060", "GTX 1060", 125, 350),           // +215..230 / +680..800
            new Modelo(@"GTX\s*1050\s*Ti", "GTX 1050 Ti", 100, 300),  // +150 / +500 (teto do driver)
            new Modelo(@"GTX\s*1050", "GTX 1050", 100, 300),           // +150 / +500
            // GTX 900 e 750 (Maxwell). Máximos do TechPowerUp; a memória no Afterburner vale o dobro do clock que o TPU mostra
            new Modelo(@"GTX\s*980\s*Ti", "GTX 980 Ti", 130, 350),  // +188..260 / +630
            new Modelo(@"GTX\s*980", "GTX 980", 140, 300),            // +223 / +430
            new Modelo(@"GTX\s*970", "GTX 970", 120, 300),            // +140..190 / +450..610
            new Modelo(@"GTX\s*960", "GTX 960", 60, 320),             // +50..115 (já vêm altas de fábrica) / +460..660
            new Modelo(@"GTX\s*950", "GTX 950", 70, 250),             // +97..244 / +410..810
            new Modelo(@"GTX\s*750", "GTX 750/750 Ti", 90, 300),      // +130 (teto do driver +135) / +650
            // GT 1030: tem versão DDR4 que não dá para separar pelo nome; fica de fora
        };

        public static PerfilOc Perfil(Analise an)
        {
            string n = an.GpuNome ?? "", pnp = (an.GpuPnp ?? "").ToUpperInvariant();
            if (an.Amd) return PerfilAmd(an);
            if (!an.Nvidia) return null;                                    // Intel Arc: o Afterburner só monitora
            if (Regex.IsMatch(n, @"(?i)Laptop|Mobile|Max-Q|\bMX\s?\d|GTX?\s*\d{3,4}M\b")) return null; // notebook: sem folga de energia e temperatura
            if (pnp.Contains("DEV_2F04&SUBSYS_41A91458"))
                // medido nela em 30/12/2026, com a placa quente e a mesma carga: fábrica 62,4 quadros, 223 W, 67 graus; +350 em toda a curva 69,3, 247 W, 70 graus; assim 68,6, 196 W, 63 graus
                return new PerfilOc { Serie = "RTX 5070 (testado pelo Gabriel nesta placa)", Nucleo = 458, Memoria = 1500, Tensao = 1000 };
            foreach (var m in MODELOS)
                if (Regex.IsMatch(n, "(?i)" + m.Rx + @"(?![0-9])")) return new PerfilOc { Serie = m.Nome, Nucleo = m.Nuc, Memoria = m.Mem };
            return null;                                                     // GTX 700/600 (Kepler), Quadro/RTX A, GT 1030: sem dados confiáveis
        }

        // ---------------------------------------------------------------- AMD
        // Nas Radeon o ganho vem da memória e da energia; subir o clock do núcleo quase não rende (RDNA 1 a 4,
        // segundo o TechPowerUp) e a tensão varia demais de placa para placa. Os valores são % sobre o clock de
        // fábrica da própria placa, que o Afterburner guarda em [Defaults] no mesmo formato em que aplica:
        // assim não depende da unidade que cada geração usa. Uns 40% do ganho típico de cada modelo.
        static readonly Modelo[] MODELOS_AMD =
        {
            new Modelo(@"RX\s*9070\s*GRE", "RX 9070 GRE", 0, 6),     // memória 2250 -> 2640 (+17%)
            new Modelo(@"RX\s*90[67]0", "RX 9000", 0, 4),              // 2518 -> 2760..2780 (+10%)
            new Modelo(@"RX\s*7900\s*GRE", "RX 7900 GRE", 0, 5),     // 2250 -> 2614 (+16%, driver 24.3.1 ou mais novo)
            new Modelo(@"RX\s*7900", "RX 7900 XT/XTX", 0, 4),          // 2500 -> 2750 (+10%)
            new Modelo(@"RX\s*7800", "RX 7800 XT", 0, 3),              // 2438 -> 2640 (+8%)
            new Modelo(@"RX\s*7700", "RX 7700 XT", 0, 4),              // 2250 -> 2520 (+12%)
            new Modelo(@"RX\s*7600", "RX 7600", 0, 3),                 // 2250 -> 2400..2500 (+7..11%)
            new Modelo(@"RX\s*6950", "RX 6950 XT", 0, 1),              // 2250 -> 2325 (+3%): já vem no limite
            new Modelo(@"RX\s*6[6-9]\d0", "RX 6000", 0, 3),           // 2000 -> 2140..2150 (+7%); 6600 1750 -> 1900
            new Modelo(@"RX\s*5[5-7]00", "RX 5000", 0, 2),             // 1750 -> 1840..1860 (+5%)
            new Modelo(@"RX\s*(4[6-8]0|5[6-9]0)(?!\d)", "RX 400/500", 3, 3), // núcleo +5..12%, memória 2000 -> 2250 (+12%)
            // RX 6400/6500 XT (sem folga), Vega e Radeon VII (HBM): sem overclock
        };

        static PerfilOc PerfilAmd(Analise an)
        {
            string n = an.GpuNome ?? "";
            if (an.Notebook || Regex.IsMatch(n, @"(?i)\bM\b|Mobile|Laptop|\d{4}M\b|\d{4}S\b")) return null;
            foreach (var m in MODELOS_AMD)
                if (Regex.IsMatch(n, "(?i)" + m.Rx)) return new PerfilOc { Serie = m.Nome, Nucleo = m.Nuc, Memoria = m.Mem, Porcento = true };
            return null;
        }

        static bool AmdDeFabrica(Analise an)
        {
            var f = PerfisDaPlaca(PrefixoGpu(an.GpuPnp));
            return f.Count > 0 && f.All(x => new[] { "CoreClk", "MemClk" }.All(c => { string s = LerIni(x, "Startup", c); return string.IsNullOrEmpty(s) || s == LerIni(x, "Defaults", c); }));
        }

        // aplica X% sobre o clock de fábrica que o próprio perfil traz; se o formato não for o esperado, não mexe
        static bool SobeAmd(string id, string perfil, string chave, int pct)
        {
            if (pct <= 0) return true;
            long pad;
            string d = LerIni(perfil, "Defaults", chave);
            if (!long.TryParse(d, out pad) || pad < 100)
            {
                Core.Log("   " + chave + ": o perfil não traz o clock de fábrica desta placa; nada foi mudado");
                return false;
            }
            long novo = (long)Math.Round(pad * (1 + pct / 100.0));
            Ini(id, perfil, "Startup", chave, novo.ToString());
            return true;
        }

        // limite de energia que o Afterburner aceita nas Radeon (deslocamento em %): RX 9000 +10, RX 7000 +15 (7600 XT +20)
        public static int ExtraEnergiaAmd(Analise an)
        {
            string n = an.GpuNome ?? "";
            if (Regex.IsMatch(n, @"(?i)RX\s*7600\s*XT")) return 20;
            if (Regex.IsMatch(n, @"(?i)RX\s*7\d00")) return 15;
            return 10;                                                       // RX 9000 e anteriores: +10 é aceito por todas
        }

        // placas com conector 12VHPWR de 450 W ou mais: não sobe o limite de energia (risco de derreter o cabo)
        static bool EnergiaArriscada(Analise an) { return Regex.IsMatch(an.GpuNome ?? "", @"(?i)RTX\s*(4090|5090)"); }

        public static string MotivoOc(Analise an)
        {
            string mb = Motivo(an); if (mb != null) return mb;
            if (an.Notebook) return "em notebook não (pouca folga de temperatura e energia)";
            if (Perfil(an) == null) return "sem dados de overclock confiáveis para " + (an.GpuNome ?? "esta placa");
            return null;
        }

        public static void Overclock(string id, Analise an) { FabricaAgora(); lock (placa) FazerOverclock(id, an); }
        static void FazerOverclock(string id, Analise an)
        {
            var p = Perfil(an);
            if (p == null) throw new Exception("sem perfil de overclock para " + an.GpuNome);
            OcSeguro.Placa = OcSeguro.CodigoDaPlaca(an.GpuPnp);
            if (!Core.Simular && OcSeguro.DegrauAprendido() == 0) throw new Otim.NaoServe("no último mês, esta placa não aguentou o overclock ou não ficou mais rápida com ele; ela ficou nos valores de fábrica");
            Instalar(id);
            // velocidade de fábrica, para comparar depois (só quando a placa ainda está de fábrica)
            int n0, m0; OcSeguro.Teste fabrica = null;
            if (!Core.Simular && Core.TemTool("REI_OcTeste.exe") && (p.Porcento ? AmdDeFabrica(an) : OcSeguro.Ler(out n0, out m0) && Math.Abs(m0) < 30 && Math.Abs(n0) < 45))
            {
                Core.Log("   medindo a placa como veio de fábrica (" + MEDE_FABRICA + " s)…");
                fabrica = OcSeguro.Testar(MEDE_FABRICA); if (fabrica.Codigo != 0) fabrica = null;
                if (fabrica != null && !p.Porcento) OcSeguro.GuardarFabrica(fabrica);
            }
            Fechar();
            var perfis = PerfisDaPlaca(PrefixoGpu(an.GpuPnp));
            if (perfis.Count == 0 && !Core.Simular) throw new Exception("o Afterburner não criou o perfil da placa; abra o programa uma vez e tente de novo");
            // sem o clock de fábrica no perfil não há sobre o que calcular os %: melhor dizer isso do que marcar ativo sem mudar nada
            if (p.Porcento && !Core.Simular && !perfis.Any(f => { long x; return long.TryParse(LerIni(f, "Defaults", "MemClk"), out x) && x >= 100; }))
            {
                Abrir(); Thread.Sleep(8000); Fechar(); // acabou de instalar o driver ou o Afterburner: a leitura entra na segunda abertura
                if (!perfis.Any(f => { long x; return long.TryParse(LerIni(f, "Defaults", "MemClk"), out x) && x >= 100; }))
                    throw new Exception("o Afterburner não conseguiu ler o clock de fábrica desta placa (driver de vídeo recém-instalado ou faltando); reinicie o PC e ligue de novo");
            }
            ComOWindows(id, an);
            // a cada logon o app confere se o overclock está valendo e se o driver de vídeo caiu desde a última vez
            Core.Tarefa(id, "OtimizadorGabriel_Guardiao", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--guardiao", 60, "Reaplica as otimizações a cada logon");
            if (p.Porcento)
            {
                Core.Log("   perfil " + p.Serie + ": " + (p.Nucleo > 0 ? "núcleo +" + p.Nucleo + "%, " : "") + "memória +" + p.Memoria + "% sobre o clock de fábrica (aplicado agora e a cada vez que o Windows iniciar)");
                foreach (var f in perfis)
                {
                    AplicarNoBoot(id, f);
                    SobeAmd(id, f, "CoreClk", p.Nucleo);
                    SobeAmd(id, f, "MemClk", p.Memoria);
                }
                if (Core.Simular && perfis.Count == 0) Core.Log("   [simulação] gravaria núcleo/memória no perfil da placa");
                Garantir(0, 0, true, fabrica);
                return;
            }
            int nucleo = p.Nucleo, propria, sobe; var curvas = new Dictionary<string, string>();
            if (p.Tensao > 0) foreach (var f in perfis) { string c = MontarCurva(LerIni(f, "Defaults", "VFCurve"), p.Tensao, p.Nucleo); if (c != null) curvas[f] = c; }
            // quem já fez o próprio undervolt no Afterburner fica com ele: o app só garante que ele abre com o Windows
            if (perfis.Count > 0 && perfis.All(f => CurvaPropria(LerIni(f, "Startup", "VFCurve"), out propria, out sobe) && !(curvas.ContainsKey(f) && MesmaCurva(LerIni(f, "Startup", "VFCurve"), curvas[f]))))
            {
                foreach (var f in perfis) { AplicarNoBoot(id, f); CurvaPropria(LerIni(f, "Startup", "VFCurve"), out propria, out sobe); Core.Log("   esta placa já tem um undervolt feito no Afterburner (" + propria + " mV); ele fica como está e passa a valer a cada vez que o Windows iniciar"); }
                if (!Core.Simular) Abrir(); return;
            }
            if (p.Tensao > 0 && curvas.Count == 0) nucleo = 225; // sem a curva de fábrica não dá para limitar a tensão: vale o que serve para qualquer placa deste modelo
            Core.Log("   perfil " + p.Serie + ": " + (curvas.Count > 0 ? "undervolt em " + p.Tensao + " mV com o núcleo a +" : "núcleo +") + nucleo + " MHz, memória +" + p.Memoria + " MHz (aplicado agora e a cada vez que o Windows iniciar)");
            string nuc = (nucleo * 1000).ToString(), mem = (p.Memoria * 1000).ToString();
            foreach (var f in perfis)
            {
                string curva; bool uv = curvas.TryGetValue(f, out curva);
                // quem já usa esse mesmo deslocamento fica com a curva que tem; nos outros a curva sai e o deslocamento vale para a curva desta placa
                bool jaTem = !uv && LerIni(f, "Startup", "CoreClkBoost") == nuc;
                AplicarNoBoot(id, f);
                Ini(id, f, "Startup", "CoreClkBoost", uv ? "0" : nuc); // com a curva, 0: se um dia o Afterburner não a aceitar, a placa fica de fábrica
                Ini(id, f, "Startup", "MemClkBoost", mem);
                if (!jaTem) Ini(id, f, "Startup", "VFCurve", uv ? curva : "");
            }
            OcSeguro.Tensao = curvas.Count > 0 ? p.Tensao : 0;
            Garantir(nucleo, p.Memoria, false, fabrica);
        }
        static bool MesmaCurva(string a, string b)
        {
            var x = LerCurva(a); var y = LerCurva(b); if (x == null || y == null || x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i += 3) if (Math.Abs(x[i + 2] - y[i + 2]) > 8) return false; return true;
        }

        // ---------------------------------------------------------------- curva de tensão (undervolt)
        // O Afterburner guarda a curva em hexadecimal: versão, número de pontos, um campo vazio e, por ponto, tensão (mV), clock de fábrica e deslocamento (MHz), tudo em float.
        static float[] LerCurva(string hex)
        {
            try
            {
                hex = (hex ?? "").Trim().TrimEnd('h', 'H'); if (hex.Length < 24 + 24 * 60 || hex.Length % 8 != 0) return null;
                var b = new byte[hex.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                int n = BitConverter.ToInt32(b, 4); if (BitConverter.ToInt32(b, 0) != 0x20000 || n < 60 || n > 255 || 12 + n * 12 > b.Length) return null;
                var f = new float[n * 3]; Buffer.BlockCopy(b, 12, f, 0, n * 12); return f;
            }
            catch { return null; }
        }
        // a curva tem formato próprio (undervolt), ou é só o mesmo deslocamento em todos os pontos? tensao = onde ela para de subir; nucleo = o deslocamento nesse ponto
        internal static bool CurvaPropria(string hex, out int tensao, out int nucleo)
        {
            tensao = nucleo = 0; var f = LerCurva(hex); if (f == null) return false; float menor = f[2], maior = f[2], topo = 0;
            for (int i = 0; i < f.Length; i += 3) { menor = Math.Min(menor, f[i + 2]); maior = Math.Max(maior, f[i + 2]); topo = Math.Max(topo, f[i + 1] + f[i + 2]); }
            if (maior - menor < 16) return false;
            for (int i = 0; i < f.Length; i += 3) if (f[i + 1] + f[i + 2] >= topo - 8) { tensao = (int)Math.Round(f[i]); nucleo = (int)Math.Round(f[i + 2]); break; }
            return true;
        }
        // Sobe o clock até a tensão pedida e reta daí em diante: a placa não usa mais tensão que isso, e gasta e esquenta menos. Até 800 mV fica de fábrica: é a parte de quem está
        // na área de trabalho, onde subir não dá FPS nenhum. null = o Afterburner não tem a curva de fábrica desta placa
        internal static string MontarCurva(string fabrica, int tensao, int nucleo)
        {
            const float BAIXA = 800; var f = LerCurva(fabrica); if (f == null) return null; int p = 0;
            for (int i = 0; i < f.Length; i += 3) if (Math.Abs(f[i] - tensao) < Math.Abs(f[p] - tensao)) p = i;
            if (Math.Abs(f[p] - tensao) > 15 || f[p + 1] < 1200 || f[p + 1] > 3600) return null;
            float alvo = (float)Math.Round((f[p + 1] + nucleo) / 15) * 15, sobe = alvo - f[p + 1];
            for (int i = 0; i < f.Length; i += 3)
            {
                float v = f[i], d = i >= p ? alvo - f[i + 1] : v <= BAIXA ? 0 : Math.Min(sobe * (v - BAIXA) / (f[p] - BAIXA), alvo - f[i + 1]);
                f[i + 2] = i >= p ? d : (float)(Math.Round(d / 7.5) * 7.5);
            }
            string h = fabrica.Trim().TrimEnd('h', 'H'); var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length);
            return h.Substring(0, 24) + BitConverter.ToString(b).Replace("-", "") + h.Substring(24 + b.Length * 2);
        }

        // valores do overclock que estão gravados no perfil (NVIDIA, em MHz). Com undervolt, o núcleo é o deslocamento na tensão mais alta da curva
        public static bool ValoresGravados(out int nucleo, out int memoria)
        {
            nucleo = memoria = 0;
            var ms = Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburneroc" && x.Nome == "Startup|CoreClkBoost").ToList(); string placa = OcSeguro.Placa ?? OcSeguro.PlacaDaNota();
            var m = ms.LastOrDefault(x => placa != null && Path.GetFileName(x.Alvo).StartsWith(placa, StringComparison.OrdinalIgnoreCase)) ?? ms.LastOrDefault(); // placa trocada: o arquivo da antiga continua no backup
            int n, v;
            if (m == null || !int.TryParse(LerIni(m.Alvo, "Startup", "CoreClkBoost"), out n) || !int.TryParse(LerIni(m.Alvo, "Startup", "MemClkBoost"), out v)) return false;
            nucleo = n / 1000; memoria = v / 1000; int t, c; OcSeguro.Tensao = CurvaPropria(LerIni(m.Alvo, "Startup", "VFCurve"), out t, out c) ? t : 0; if (OcSeguro.Tensao > 0) nucleo = c; return true;
        }

        // passa o overclock gravado de um degrau para outro (100, 75, 50, 25 ou 0% do valor do modelo)
        public static void MudarDegrau(int de, int para)
        {
            if (de <= 0) return; int tensao, sobe; var feitas = new HashSet<string>();
            foreach (var m in Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburneroc" && x.Nome == "Startup|VFCurve" && !string.IsNullOrEmpty(x.Depois)).ToList())
            {
                if (!CurvaPropria(LerIni(m.Alvo, "Startup", "VFCurve"), out tensao, out sobe)) continue;
                string nova = para <= 0 ? "" : MontarCurva(LerIni(m.Alvo, "Defaults", "VFCurve"), tensao, sobe * para / de) ?? "";
                GravarIni(m.Alvo, "Startup", "VFCurve", nova); m.Depois = nova; feitas.Add(m.Alvo); Core.Log("   Afterburner undervolt em " + tensao + " mV: +" + sobe + " -> +" + (nova == "" ? 0 : sobe * para / de) + " MHz");
            }
            foreach (var m in Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburneroc" && Regex.IsMatch(x.Nome, @"^Startup\|(Core|Mem)Clk(Boost)?$")).ToList())
            {
                string chave = m.Nome.Substring(8); long agora, fabrica = 0;
                if (!long.TryParse(LerIni(m.Alvo, "Startup", chave), out agora)) continue;
                if (!chave.EndsWith("Boost") && !long.TryParse(LerIni(m.Alvo, "Defaults", chave), out fabrica)) continue; // Radeon: clock inteiro, não deslocamento
                long novo = fabrica + (long)Math.Round((agora - fabrica) * (double)para / de);
                if (chave.EndsWith("Boost")) novo = novo / 1000 * 1000;
                GravarIni(m.Alvo, "Startup", chave, novo.ToString()); m.Depois = novo.ToString();
                Core.Log("   Afterburner " + chave + ": " + agora + " -> " + novo);
                // a curva manda mais que o deslocamento: se o Afterburner gravou uma de novo (Aplicar/Salvar nele), baixar só o deslocamento não baixaria nada
                if (chave == "CoreClkBoost" && !string.IsNullOrEmpty(LerIni(m.Alvo, "Startup", "VFCurve")) && !feitas.Contains(m.Alvo)) { Ini("afterburneroc", m.Alvo, "Startup", "VFCurve", ""); Core.Log("   Afterburner: curva de clock tirada, para o degrau valer"); }
            }
            Core.SalvarBackup();
        }

        // placa que esquentou ou derrubou o driver: além do overclock, o limite de energia volta ao de fábrica (mais energia é mais calor)
        // o app deixou o limite de energia acima do de fábrica?
        public static bool EnergiaAcima()
        {
            return Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburner" && x.Nome == "Startup|PowerLimit" && File.Exists(x.Alvo)).ToList().Any(m => { string p = LerIni(m.Alvo, "Defaults", "PowerLimit"), a = LerIni(m.Alvo, "Startup", "PowerLimit"); return Acima(a, p); });
        }
        // só para baixo: quem diminuiu o limite à mão, por causa do calor, fica com o dele
        static bool Acima(string a, string p) { long x, y; return long.TryParse(a, out x) && long.TryParse(p, out y) && x > y; }
        public static void EnergiaDeFabrica()
        {
            foreach (var m in Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburner" && x.Nome == "Startup|PowerLimit" && File.Exists(x.Alvo)).ToList())
            {
                string p = LerIni(m.Alvo, "Defaults", "PowerLimit"), a = LerIni(m.Alvo, "Startup", "PowerLimit"); if (!Acima(a, p)) continue;
                GravarIni(m.Alvo, "Startup", "PowerLimit", p); m.Depois = p; Core.Log("   limite de energia da placa: " + a + " -> " + p + " (de fábrica)");
            }
            Core.SalvarBackup();
        }

        // Radeon com o overclock já gravado: põe os clocks de fábrica por uns segundos, mede e devolve o perfil. null = não deu para medir
        public static OcSeguro.Teste FabricaDaRadeon()
        {
            var v = Core.Backup.Where(x => x.Tipo == "ini" && x.Item == "afterburneroc" && Regex.IsMatch(x.Nome, @"^Startup\|(Core|Mem)Clk$") && File.Exists(x.Alvo)).Select(x => new[] { x.Alvo, x.Nome.Substring(8), LerIni(x.Alvo, "Startup", x.Nome.Substring(8)), LerIni(x.Alvo, "Defaults", x.Nome.Substring(8)) }).Where(x => !string.IsNullOrEmpty(x[2]) && !string.IsNullOrEmpty(x[3])).ToList();
            if (v.Count == 0) return null;
            Core.Log("   medindo a placa como veio de fábrica (" + MEDE_FABRICA + " s)…");
            if (!Core.GravarSeguro(ArqFabrica, Core.Json.Serialize(v))) return null; // sem anotar, não mexe: PC desligado no meio ficaria de fábrica com o cartão dizendo outra coisa
            try
            {
                Fechar(); foreach (var x in v) GravarIni(x[0], "Startup", x[1], x[3]);
                Abrir(); Thread.Sleep(9000);
                var t = OcSeguro.Testar(MEDE_FABRICA); return t.Codigo == 0 ? t : null;
            }
            finally { Fechar(); foreach (var x in v) GravarIni(x[0], "Startup", x[1], x[2]); try { File.Delete(ArqFabrica); } catch { } Abrir(); }
        }
        static string ArqFabrica { get { return Path.Combine(Core.Base, "oc_medindo_fabrica.json"); } }
        // o PC desligou enquanto a placa era medida de fábrica: o perfil volta ao que era
        internal static void PerfilInterrompido()
        {
            try
            {
                if (Core.Simular || !File.Exists(ArqFabrica)) return; var v = Core.LerJson<List<string[]>>(ArqFabrica);
                if (v != null && Core.Backup.Any(m => m.Tipo == "ini" && m.Item == "afterburneroc")) { foreach (var x in v.Where(x => x != null && x.Length == 4 && File.Exists(x[0]))) GravarIni(x[0], "Startup", x[1], x[2]); Core.Log("overclock: a medição de fábrica tinha parado no meio; perfil de volta"); }
                File.Delete(ArqFabrica);
            }
            catch (Exception e) { Core.Log("aviso: perfil do overclock: " + e.Message); }
        }
        const int MEDE_FABRICA = 25; // quase o mesmo tempo do teste com overclock: 8 s de placa fria contra 30 s de placa quente faria o overclock parecer pior do que é

        // abre o Afterburner, confere na placa se o valor entrou e testa; se a placa errar ou não ficar mais rápida, desce de degrau
        static void Garantir(int nucleo, int memoria, bool amd, OcSeguro.Teste fabrica)
        {
            if (Core.Simular) { Core.Log("   [simulação] conferiria o overclock na placa e testaria a estabilidade"); return; }
            int degrau = OcSeguro.DegrauAprendido();
            if (degrau < 100) { Core.Log("   esta placa já ficou firme em " + degrau + "% e não passou acima disso: começando daí"); MudarDegrau(100, degrau); }
            string motivo; int parou; DateTime inicio = DateTime.Now;
            if (amd && fabrica == null) fabrica = FabricaDaRadeon(); // o overclock já estava ligado: sem isto não haveria com o que comparar
            degrau = OcSeguro.Escada(amd, degrau, fabrica, (d, reabrir) =>
            {
                int n = nucleo * d / 100, m = memoria * d / 100; bool recusou = false;
                if (reabrir) Fechar();
                OcSeguro.AnotarTeste(d); Abrir();
                if (amd) Thread.Sleep(9000);
                else
                {
                    bool? ok = OcSeguro.Entrou(n, m, 25);
                    if (ok == false) { Core.Log("   o valor ainda não entrou; abrindo o Afterburner de novo"); Fechar(); Abrir(); ok = OcSeguro.Entrou(n, m, 25); }
                    recusou = ok == false;
                    Core.Log(ok == true ? "   conferido na placa: núcleo +" + n + " MHz e memória +" + m + " MHz valendo" :
                        ok == false ? "   ATENÇÃO: a placa não aceitou os valores agora; ficou gravado e o Guardião tenta de novo quando o Windows iniciar" :
                        "   esta placa não deixa ler o overclock; seguindo para o teste");
                }
                if (recusou || !Core.TemTool("REI_OcTeste.exe")) return new OcSeguro.Teste { Codigo = OcSeguro.SEM_TESTE }; // sem o valor na placa, o teste só aprovaria a placa de fábrica
                Core.Log("   testando a estabilidade da placa (30 s; a tela pode dar umas engasgadas)…");
                inicio = DateTime.Now; var t = OcSeguro.Testar(30);
                if (Testes.Cancelado && t.Codigo != 0 && t.Codigo != 1 && t.Codigo != 2) return new OcSeguro.Teste { Codigo = OcSeguro.PAROU }; // o app foi fechado: não é queda da placa
                // o teste morreu sem responder: se ele funciona nesta placa de fábrica, ou se o driver caiu, quem derrubou foi o overclock
                if (t.Codigo != 0 && t.Codigo != 1 && t.Codigo != 2 && (fabrica != null || OcSeguro.Quedas(inicio) > 0)) t.Codigo = 2;
                return t;
            }, (de, para) => { Thread.Sleep(OcSeguro.Quedas(inicio) > 0 ? 8000 : 1000); Fechar(); MudarDegrau(de, para); }, s => Core.Log("   " + s), out motivo, out parou);
            if (amd && parou == OcSeguro.SEM_TESTE) { Fechar(); MudarDegrau(degrau, 0); EnergiaDeFabrica(); OcSeguro.Anotar(0); Abrir(); throw new Otim.NaoServe("a ferramenta que testa a placa não está no lugar, e sem prova o overclock não fica"); }
            if (parou != 0) { OcSeguro.AnotarSemTeste(degrau); Core.Log(parou == OcSeguro.PAROU ? "   teste interrompido: o Guardião termina quando o Windows iniciar" : "   falta o teste de estabilidade: o Guardião faz quando o Windows iniciar e o valor estiver na placa"); return; }
            OcSeguro.Anotar(degrau); OcSeguro.AnotarRegra();
            if (degrau == 0) { Fechar(); EnergiaDeFabrica(); Abrir(); // sem overclock, a energia extra só esquenta
                throw new Otim.NaoServe(motivo + "; ela ficou nos valores de fábrica"); }
        }
    }
}
