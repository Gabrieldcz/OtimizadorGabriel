// AMD: driver Adrenalin mais novo (direto do site da AMD, assinatura conferida, pacote conferido para a placa)
// e telemetria do Adrenalin desligada.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class AmdExtra
    {
        const string SITE = "https://www.amd.com/";

        // RX 400/500, Vega e Radeon VII: ramo separado da AMD (pacote "vega-polaris"), conferido na página da RX 580
        public static bool RamoPolaris(Analise an) { return Antiga(an) && !SemDriver(an); }
        // Radeon HD e R5/R7/R9: a AMD parou de lançar driver
        // o ramo certo vem do código da placa, e não só do nome: sem driver o Windows chama tudo de "Adaptador de Vídeo Básico da Microsoft",
        // e os Ryzen G com Vega (2200G a 5700G) aparecem só como "AMD Radeon(TM) Graphics". Lista tirada do INF do pacote Vega/Polaris 26.12.1
        static bool IdPolarisVega(Analise an) { return Regex.IsMatch(an.GpuPnp ?? "", @"(?i)VEN_1002&DEV_(15D8|15DD|15E7|1636|1638|164C|66A[0-9A-F]|67[C-F][0-9A-F]|686[0-9A-F]|687F|69[89][0-9A-F]|69A[0-9A-F]|6FDF|694[CE])"); }
        public static bool SemDriver(Analise an) { return !IdPolarisVega(an) && Regex.IsMatch(an.GpuNome ?? "", @"(?i)\bR[579]\s|\bHD\s*\d") && !Regex.IsMatch(an.GpuNome ?? "", @"(?i)Vega"); }
        public static bool Antiga(Analise an) { return IdPolarisVega(an) || Regex.IsMatch(an.GpuNome ?? "", @"(?i)RX\s*[45]\d0X?\b|Vega|Radeon\s*VII|R[579]\s|HD\s*\d"); }

        static string DevId(Analise an) { var m = Regex.Match(an.GpuPnp ?? "", @"(?i)VEN_1002&DEV_[0-9A-F]{4}"); return m.Success ? m.Value.ToUpperInvariant() : null; }

        // versão do Adrenalin instalada: o INF do driver grava RadeonSoftwareVersion (ex.: 26.11.2) na chave da placa
        public static string VersaoInstalada(Analise an)
        {
            string dev = DevId(an); if (dev == null) return null; string maior = null;
            // a chave que a placa usa de verdade: placa que mudou de slot deixa a antiga para trás, com a versão velha
            try
            {
                using (var e = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + an.GpuPnp))
                {
                    string d = e == null ? null : e.GetValue("Driver") as string;
                    if (!string.IsNullOrEmpty(d)) using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + d)) { string v = k == null ? null : k.GetValue("RadeonSoftwareVersion") as string; if (!string.IsNullOrEmpty(v)) return v; }
                }
            }
            catch { }
            using (var c = Registry.LocalMachine.OpenSubKey(Otim.CLASSE_VIDEO))
                if (c != null)
                    foreach (var n in c.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                        try
                        {
                            using (var k = c.OpenSubKey(n))
                            {
                                string md = (k.GetValue("MatchingDeviceId") as string ?? "").ToUpperInvariant();
                                if (!md.Contains(dev)) continue;
                                string v = k.GetValue("RadeonSoftwareVersion") as string;
                                if (!string.IsNullOrEmpty(v) && (maior == null || Comparar(v, maior) > 0)) maior = v;
                            }
                        }
                        catch { }
            return maior;
        }

        public class Pacote { public string Versao, Url; }

        // a página da RX 580 lista o pacote atual do ramo Polaris/Vega (o mesmo arquivo serve para RX 400, RX 500, Vega e Radeon VII)
        public static Pacote UltimoPolaris()
        {
            Exception erro = null;
            foreach (var pag in new[] { "radeon-600-500-400/radeon-rx-500-series/radeon-rx-580", "radeon-600-500-400/radeon-rx-500-series/radeon-rx-570", "radeon-600-500-400/radeon-rx-400-series/radeon-rx-480" })
                try { var p = DaPagina(NvidiaExtra.Baixar("https://www.amd.com/en/support/downloads/drivers.html/graphics/" + pag + ".html", 40000)); if (p != null) return p; }
                catch (Exception e) { erro = e; }
            if (erro != null) throw erro;
            return null;
        }
        internal static Pacote DaPagina(string h)
        {
            return Regex.Matches(h, @"https://drivers\.amd\.com/drivers/whql-amd-software-adrenalin-edition-(\d+\.\d+\.\d+)-win1\d-[a-z0-9-]*(?:polaris|vega)[a-z0-9-]*\.exe").Cast<Match>()
                .Select(m => new Pacote { Versao = m.Groups[1].Value, Url = m.Value }).OrderByDescending(p => new Version(p.Versao)).FirstOrDefault();
        }

        // a página de downloads traz o "minimal setup" com a versão recomendada; as notas da versão trazem o pacote completo
        public static Pacote Ultimo()
        {
            string h = NvidiaExtra.Baixar("https://www.amd.com/en/support/download/drivers.html", 90000);
            var m = Regex.Match(h, @"amd-software-adrenalin-edition-(\d+\.\d+\.\d+)-minimalsetup-\d+_web\.exe");
            if (!m.Success) return null;
            string v = m.Groups[1].Value;
            string notas = NvidiaExtra.Baixar("https://www.amd.com/en/resources/support-articles/release-notes/RN-RAD-WIN-" + v.Replace('.', '-') + ".html", 90000);
            var u = Regex.Match(notas, @"https://drivers\.amd\.com/drivers/whql-amd-software-adrenalin-edition-" + Regex.Escape(v) + @"-win1\d-[a-z0-9-]+\.exe");
            if (!u.Success) return null;
            return new Pacote { Versao = v, Url = u.Value };
        }

        static int Comparar(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a ?? "", out va) || !Version.TryParse(b ?? "", out vb)) return -1;
            return va.CompareTo(vb);
        }

        static bool AssinadoPelaAmd(string arq)
        {
            string o = Core.PS("$s = Get-AuthenticodeSignature -LiteralPath '" + arq.Replace("'", "''") + "'; $s.Status.ToString() + '|' + $s.SignerCertificate.Subject", 120000).Trim();
            bool ok = o.StartsWith("Valid|") && Regex.IsMatch(o, "O=\"?Advanced Micro Devices");
            Core.Log("   assinatura do arquivo: " + (ok ? "válida, da AMD" : "NÃO confere (" + o + ")"));
            return ok;
        }

        // o Setup.exe da AMD é só um lançador: quem instala são os programas da pasta Bin64. Enquanto um deles estiver vivo a pasta não pode ser apagada
        static void EsperarInstalador(string pasta, string log, int prazoMs)
        {
            var t = System.Diagnostics.Stopwatch.StartNew(); int quietos = 0, sobra = 0;
            while (t.ElapsedMilliseconds < prazoMs && quietos < 4)
            {
                bool vivo = false;
                foreach (var p in System.Diagnostics.Process.GetProcesses())
                    using (p)
                        try { if (!vivo && Regex.IsMatch(p.ProcessName, @"(?i)^(ATISetup|Setup|AMDSoftwareInstaller|AMDSplashScreen|InstallManagerApp|RadeonInstaller|AMDCleanupUtility|AUEP\w*)$") && p.MainModule.FileName.StartsWith(pasta, StringComparison.OrdinalIgnoreCase)) vivo = true; } catch { }
                bool pronto = false; try { pronto = File.Exists(log) && File.ReadAllText(log).Contains("ResultCode"); } catch { }
                if (pronto && ++sobra > 20) return; // resultado gravado há 1 min e sobrou só uma janela aberta
                quietos = vivo ? 0 : pronto ? 4 : quietos + 1; // sem ninguém vivo e sem resultado: ainda dá 12 s de tolerância
                if (quietos < 4) System.Threading.Thread.Sleep(3000);
            }
        }

        // nome das partes que falharam, do log "-log" da AMD: [Details] Package Name = ... / ErrorCode = 0 certo, 1 falhou, 2 falhou e pede reinício, 3 certo e pede reinício
        internal static string Falhas(string log)
        {
            var f = Regex.Matches(log, @"Package Name\s*=\s*([^\r\n]+)(?:(?!Package Name)[\s\S])*?ErrorCode\s*=\s*(\d+)").Cast<Match>()
                .Where(m => m.Groups[2].Value == "1" || m.Groups[2].Value == "2").Select(m => m.Groups[1].Value.Trim()).Distinct().ToList();
            var rc = Regex.Match(log, @"ResultCode\s*=\s*(\d+)");
            return f.Count > 0 ? "não instalou: " + string.Join(", ", f) : "ResultCode " + (rc.Success ? rc.Groups[1].Value : "?");
        }

        // o painel do Adrenalin, na pasta que o próprio instalador usa, ou a versão dele da Microsoft Store
        internal static bool TemPainel()
        {
            try
            {
                foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                    foreach (var n in new[] { "RadeonSoftware.exe", "RadeonSettings.exe" })
                        if (!string.IsNullOrEmpty(pf) && File.Exists(Path.Combine(pf, @"AMD\CNext\CNext", n))) return true;
                using (var b = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64))
                using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications"))
                    return k != null && k.GetSubKeyNames().Any(x => x.StartsWith("AdvancedMicroDevicesInc-2.", StringComparison.OrdinalIgnoreCase));
            }
            catch { return true; } // não deu para ver: não baixa tudo de novo à toa
        }
        // quantas instalações desta versão terminaram sem o painel: duas bastam, para não baixar centenas de MB a cada clique
        static string ArqPainel { get { return Path.Combine(Core.Base, "amd_painel.txt"); } }
        internal static int Tentativas(string versao) { try { var p = File.ReadAllText(ArqPainel).Split('|'); int n; return p.Length == 2 && p[0] == versao && int.TryParse(p[1], out n) ? n : 0; } catch { return 0; } }
        internal static void Tentou(string versao) { try { File.WriteAllText(ArqPainel, versao + "|" + (Tentativas(versao) + 1)); } catch { } }
        static void DizerPainel(string id, string versao)
        {
            if (Otim.Est == null || Core.Simular) return;
            if (TemPainel()) { Otim.Est.Resumo.Remove(id); return; }
            bool mais = Tentativas(versao) < 2;
            if (mais && !Otim.Est.Pendentes.Contains(id)) Otim.Est.Pendentes.Add(id);
            Otim.Est.Resumo[id] = mais ? "Driver instalado. Falta o painel da AMD: reinicie e o app tenta de novo" : "Driver instalado, mas o painel da AMD não entrou. Os jogos não precisam dele";
            Core.Log("   " + Otim.Est.Resumo[id]);
        }

        static void MarcarFeito(string id, string texto)
        {
            Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = "amd-driver", Nome = texto, Antes = "", Depois = texto });
        }

        public static void Driver(string id, Analise an)
        {
            string atual = VersaoInstalada(an);
            bool polaris = RamoPolaris(an);
            if (polaris && Catalogo.Build() > 0 && Catalogo.Build() < 19044) throw new Exception("o driver novo da AMD para esta placa pede o Windows 10 21H2 ou mais novo; atualize o Windows primeiro (nada foi instalado)");
            Pacote novo;
            try { novo = polaris ? UltimoPolaris() : Ultimo(); }
            catch (Exception e) { throw new Otim.SemSite("não deu para consultar o site da AMD (" + e.Message + "). Confira a internet e tente de novo."); }
            if (novo == null) throw new Exception("não deu para achar o driver mais novo no site da AMD");
            Core.Log("   Adrenalin instalado: " + (atual ?? "?") + " | mais novo da AMD: " + novo.Versao);
            bool emDia = atual != null && Comparar(atual, novo.Versao) >= 0;
            if (emDia && (TemPainel() || Tentativas(novo.Versao) >= 2 || Core.Simular))
            {
                Core.Log("   = o driver já é o mais novo"); Otim.SemMudanca = true; MarcarFeito(id, "driver AMD em dia (" + atual + ")"); DizerPainel(id, novo.Versao); return;
            }
            if (emDia) Core.Log("   o driver já é o mais novo, mas falta o painel da AMD (Adrenalin): rodando o instalador completo outra vez…");
            if (Core.Simular) { Core.Log("   [simulação] baixaria " + novo.Url + " (" + (polaris ? "uns 650 MB" : "uns 1,8 GB") + ") e instalaria em modo silencioso, sem reiniciar sozinho"); MarcarFeito(id, "driver AMD " + novo.Versao); return; }

            string pasta = Path.Combine(Core.Base, "driver-amd");
            Directory.CreateDirectory(pasta);
            // sobras de uma tentativa anterior saem antes de medir o espaço
            string ext = Path.Combine(pasta, "extraido");
            foreach (var velho in Directory.GetFiles(pasta).Where(f => Regex.IsMatch(f, @"(?i)\.(exe|parcial)$"))) try { File.Delete(velho); } catch { }
            try { if (Directory.Exists(ext)) Directory.Delete(ext, true); } catch { }
            double livre = -1; try { livre = new DriveInfo(Path.GetPathRoot(pasta)).AvailableFreeSpace / 1073741824.0; } catch { }
            double precisa = polaris ? 6 : 12;
            if (livre >= 0 && livre < precisa) throw new Exception("falta espaço no disco: o driver precisa de uns " + precisa + " GB livres para baixar, abrir e instalar, e só há " + livre.ToString("0.0") + " GB (nada foi baixado)");
            string exe = Path.Combine(pasta, novo.Versao + ".exe");
            Otim.AntesDeInstalar();
            NvidiaExtra.BaixarArquivo(novo.Url, exe, "driver AMD " + novo.Versao, SITE);
            if (!AssinadoPelaAmd(exe)) { try { File.Delete(exe); } catch { } throw new Exception("o arquivo baixado não tem a assinatura da AMD; nada foi instalado"); }

            if (emDia) Tentou(novo.Versao); // daqui para a frente conta: disco cheio, queda da internet e download cancelado não gastam tentativa
            Directory.CreateDirectory(ext);
            Core.Log("   extraindo o driver…");
            bool extraiu = NvidiaExtra.ExtrairPacote(exe, ext, "Setup.exe", 900000);
            Action limpar = () => { try { File.Delete(exe); } catch { } try { Directory.Delete(ext, true); } catch { } };
            string setup = Path.Combine(ext, "Setup.exe");
            if (!extraiu || !File.Exists(setup)) { limpar(); throw new Exception("não deu para extrair o driver; nada foi instalado (no Windows 10, instalar o 7-Zip resolve)"); }
            if (!AssinadoPelaAmd(setup)) { limpar(); throw new Exception("o instalador extraído não tem a assinatura da AMD; nada foi instalado"); }

            // o pacote tem que listar esta placa (VEN_1002&DEV_xxxx) em algum INF de vídeo
            string dev = DevId(an), drv = Path.Combine(ext, @"Packages\Drivers");
            bool suporta = dev != null && Directory.Exists(drv) && Directory.EnumerateFiles(drv, "*.inf", SearchOption.AllDirectories)
                .Any(f => { try { return File.ReadAllText(f).ToUpperInvariant().Contains(dev); } catch { return false; } });
            if (!suporta) { limpar(); throw new Exception("o pacote " + novo.Versao + " não lista esta placa (" + dev + "); nada foi instalado"); }

            // sem a telemetria (AUEP) no pacote, do mesmo jeito que o Radeon Software Slimmer faz
            string man = Path.Combine(ext, @"Config\InstallManifest.json");
            string inf = Directory.EnumerateFiles(drv, "*.inf", SearchOption.AllDirectories)
                .Where(f => f.IndexOf(@"\Display", StringComparison.OrdinalIgnoreCase) >= 0).FirstOrDefault(f => { try { return File.ReadAllText(f).ToUpperInvariant().Contains(dev); } catch { return false; } });
            try
            {
                if (File.Exists(man))
                {
                    string j = File.ReadAllText(man);
                    var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var raiz = js.Deserialize<System.Collections.Generic.Dictionary<string, object>>(j);
                    var pk = (raiz["Packages"] as System.Collections.Generic.Dictionary<string, object>)["Package"] as System.Collections.ArrayList;
                    int antes = pk.Count;
                    for (int i = pk.Count - 1; i >= 0; i--) if (Regex.IsMatch(js.Serialize(pk[i]), @"(?i)AUEP|User Experience Program")) pk.RemoveAt(i);
                    if (pk.Count < antes) { File.WriteAllText(man, js.Serialize(raiz)); Core.Log("   telemetria da AMD (AUEP) tirada do pacote"); }
                }
            }
            catch (Exception e) { Core.Log("   aviso: não deu para tirar a telemetria do pacote (" + e.Message + "); segue a instalação normal"); }

            Core.Log("   instalando o driver AMD " + novo.Versao + " (a tela pisca algumas vezes; leva uns minutos)…");
            Afterburner.Fechar();
            var telas = Tela.Listar();
            bool tinhaPerfil = File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll")); // antes de instalar: o instalador já copia a DLL nova
            // o Windows Update instalando o driver dele no meio derruba o instalador (erro 205 da AMD): para agora, e o Windows liga de novo sozinho depois
            Core.Run("net.exe", "stop UsoSvc /y", 60000); Core.Run("net.exe", "stop wuauserv /y", 60000);
            Core.Run("schtasks.exe", "/Change /TN AMDInstallLauncher /ENABLE", 15000); // o instalador da AMD usa essa tarefa; "AMD sem telemetria" desligava ela até a 5.9.9
            string log = Path.Combine(pasta, "instalacao.log");
            try { File.Delete(log); } catch { }
            Core.Run(setup, "-install -log \"" + log + "\"", 2400000); // sem -boot: não reinicia sozinho
            int saida = Core.Codigo;
            EsperarInstalador(ext, log, 2400000);
            string res = ""; try { if (File.Exists(log)) res = File.ReadAllText(log); } catch { }
            var rc = Regex.Match(res, @"ResultCode\s*=\s*(\d+)");
            bool certo = rc.Success && rc.Groups[1].Value == "0";
            if (!certo)
            {
                string motivo = rc.Success ? Falhas(res) : "o instalador não deixou resultado (código " + saida + ")";
                // um extra que falha (aplicativo, áudio HDMI) marca a instalação inteira como erro: o que importa é o driver de vídeo, e ele se confere na placa
                if (Comparar(VersaoInstalada(an), novo.Versao) >= 0) { certo = true; Core.Log("   o driver de vídeo entrou; o instalador da AMD reclamou só de uma parte extra: " + motivo); }
                else if (inf != null)
                {
                    Core.Log("   o instalador da AMD falhou (" + motivo + "); instalando só o driver de vídeo, pelo próprio Windows…");
                    string pn = Core.Run(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), "/add-driver \"" + inf + "\" /install", 900000);
                    int cp = Core.Codigo; // 3010 = entrou e pede para reiniciar; 259 = nada a trocar
                    certo = cp == 3010 || (cp == 0 && Comparar(VersaoInstalada(an), novo.Versao) >= 0);
                    if (certo) Core.Log("   driver de vídeo instalado pelo Windows. O painel (Adrenalin) pode faltar: depois de reiniciar o app tenta de novo");
                    else motivo += "; pelo Windows também não entrou (código " + cp + ": " + Regex.Replace(pn, @"\s+", " ").Trim() + ")";
                }
                if (!certo)
                {
                    limpar();
                    foreach (var l in res.Split('\n').Select(x => x.Trim()).Where(x => x != "").Take(60)) Core.Log("      " + l);
                    if (Afterburner.Instalado && Reverter.TarefaExiste("MSIAfterburner")) Afterburner.Abrir();
                    throw new Exception("o driver não instalou: " + motivo + ". Reinicie o PC e tente de novo; se repetir, rode o AMD Cleanup Utility (site da AMD) e tente outra vez");
                }
            }
            limpar();
            Core.Log("   driver AMD " + novo.Versao + " instalado (reinicie para terminar)");
            // driver antigo não tinha a interface do perfil de FPS: depois de reiniciar ele aparece
            if (!tinhaPerfil) Core.Log("   o cartão 'Radeon: perfil de FPS' só funciona depois de reiniciar com o driver novo");
            foreach (var t in Tela.Listar())
            {
                var a = telas.FirstOrDefault(x => x.Device == t.Device);
                string erro;
                if (a != null && a.Atual > t.Atual && Tela.Mudar(t.Device, a.Atual, out erro)) Core.Log("   " + t.Nome + ": taxa devolvida para " + a.Atual + " Hz");
            }
            // reinstalar a mesma versão também pode zerar o perfil: sem isto o guardião acharia que foi a pessoa que mudou no painel
            var rad = Core.Backup.Where(m => (m.Tipo == "radeon" || (m.Tipo == "reg" && (m.Alvo ?? "").IndexOf(Otim.CLASSE_VIDEO, StringComparison.OrdinalIgnoreCase) >= 0)) && !m.DaPessoa).ToList(); foreach (var m in rad) m.Refazer = true; if (rad.Count > 0) Core.SalvarBackup();
            MarcarFeito(id, "driver AMD " + novo.Versao);
            if (!emDia && !TemPainel()) Tentou(novo.Versao);
            DizerPainel(id, novo.Versao);
            if (Afterburner.Instalado && Reverter.TarefaExiste("MSIAfterburner")) Afterburner.Abrir();
        }

        // telemetria do Adrenalin (AMD User Experience Program); FreeSync, Crash Defender e bandeja continuam
        public static void Telemetria(string id)
        {
            Core.SetServico(id, "AUEPLauncher", 4);
            foreach (var t in Core.PS("Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -match '^(StartAUEP|DVRAnalytics|AMDInstallUEP)$' } | ForEach-Object { $_.TaskPath + $_.TaskName }", 30000)
                .Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("\\")))
                Core.DesligarTarefaSistema(id, t);
        }
    }
}
