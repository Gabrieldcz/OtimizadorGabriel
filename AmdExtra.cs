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
        public static bool SemDriver(Analise an) { return Regex.IsMatch(an.GpuNome ?? "", @"(?i)\bR[579]\s|\bHD\s*\d") && !Regex.IsMatch(an.GpuNome ?? "", @"(?i)Vega"); }
        public static bool Antiga(Analise an) { return Regex.IsMatch(an.GpuNome ?? "", @"(?i)RX\s*[45]\d0X?\b|Vega|Radeon\s*VII|R[579]\s|HD\s*\d"); }

        static string DevId(Analise an) { var m = Regex.Match(an.GpuPnp ?? "", @"(?i)VEN_1002&DEV_[0-9A-F]{4}"); return m.Success ? m.Value.ToUpperInvariant() : null; }

        // versão do Adrenalin instalada: o INF do driver grava RadeonSoftwareVersion (ex.: 26.11.2) na chave da placa
        public static string VersaoInstalada(Analise an)
        {
            string dev = DevId(an); if (dev == null) return null;
            using (var c = Registry.LocalMachine.OpenSubKey(Otim.CLASSE_VIDEO))
                if (c != null)
                    foreach (var n in c.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                        try
                        {
                            using (var k = c.OpenSubKey(n))
                            {
                                string md = (k.GetValue("MatchingDeviceId") as string ?? "").ToUpperInvariant();
                                if (!md.Contains(dev)) continue;
                                return k.GetValue("RadeonSoftwareVersion") as string;
                            }
                        }
                        catch { }
            return null;
        }

        public class Pacote { public string Versao, Url; }

        // a página da RX 580 lista o pacote atual do ramo Polaris/Vega (o mesmo arquivo serve para RX 400, RX 500, Vega e Radeon VII)
        public static Pacote UltimoPolaris()
        {
            string h = NvidiaExtra.Baixar("https://www.amd.com/en/support/downloads/drivers.html/graphics/radeon-600-500-400/radeon-rx-500-series/radeon-rx-580.html", 90000);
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
            bool ok = o.StartsWith("Valid|") && o.Contains("O=Advanced Micro Devices");
            Core.Log("   assinatura do arquivo: " + (ok ? "válida, da AMD" : "NÃO confere (" + o + ")"));
            return ok;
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
            catch (Exception e) { throw new Exception("não deu para consultar o site da AMD (" + e.Message + "). Confira a internet e tente de novo."); }
            if (novo == null) throw new Exception("não deu para achar o driver mais novo no site da AMD");
            Core.Log("   Adrenalin instalado: " + (atual ?? "?") + " | mais novo da AMD: " + novo.Versao);
            if (atual != null && Comparar(atual, novo.Versao) >= 0) { Core.Log("   = o driver já é o mais novo"); MarcarFeito(id, "driver AMD em dia (" + atual + ")"); return; }
            if (Core.Simular) { Core.Log("   [simulação] baixaria " + novo.Url + " (" + (polaris ? "uns 650 MB" : "uns 1,8 GB") + ") e instalaria em modo silencioso, sem reiniciar sozinho"); MarcarFeito(id, "driver AMD " + novo.Versao); return; }

            string pasta = Path.Combine(Core.Base, "driver-amd");
            Directory.CreateDirectory(pasta);
            foreach (var velho in Directory.GetFiles(pasta, "*.exe")) try { File.Delete(velho); } catch { }
            string exe = Path.Combine(pasta, novo.Versao + ".exe");
            NvidiaExtra.BaixarArquivo(novo.Url, exe, "driver AMD " + novo.Versao, SITE);
            if (!AssinadoPelaAmd(exe)) { try { File.Delete(exe); } catch { } throw new Exception("o arquivo baixado não tem a assinatura da AMD; nada foi instalado"); }

            string ext = Path.Combine(pasta, "extraido");
            try { if (Directory.Exists(ext)) Directory.Delete(ext, true); } catch { }
            Directory.CreateDirectory(ext);
            Core.Log("   extraindo o driver…");
            bool extraiu = NvidiaExtra.ExtrairPacote(exe, ext, "Setup.exe", 900000);
            Action limpar = () => { try { Directory.Delete(ext, true); File.Delete(exe); } catch { } };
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
            string log = Path.Combine(pasta, "instalacao.log");
            try { File.Delete(log); } catch { }
            Core.Run(setup, "-install -log \"" + log + "\"", 2400000); // sem -boot: não reinicia sozinho
            string res = File.Exists(log) ? File.ReadAllText(log) : "";
            limpar();
            var rc = Regex.Match(res, @"ResultCode\s*=\s*(\d)");
            if (!rc.Success || rc.Groups[1].Value != "0") throw new Exception("o instalador da AMD terminou com erro (" + (rc.Success ? "ResultCode " + rc.Groups[1].Value : "sem log") + ")");
            Core.Log("   driver AMD " + novo.Versao + " instalado (reinicie para terminar)");
            // driver antigo não tinha a interface do perfil de FPS: depois de reiniciar ele aparece
            if (!tinhaPerfil) Core.Log("   depois de reiniciar, abra o app de novo e ligue 'Radeon: perfil de FPS' (ou o Recomendado): ele só aparece com o driver novo");
            foreach (var t in Tela.Listar())
            {
                var a = telas.FirstOrDefault(x => x.Device == t.Device);
                string erro;
                if (a != null && a.Atual > t.Atual && Tela.Mudar(t.Device, a.Atual, out erro)) Core.Log("   " + t.Nome + ": taxa devolvida para " + a.Atual + " Hz");
            }
            MarcarFeito(id, "driver AMD " + novo.Versao);
            if (Afterburner.Instalado && Reverter.TarefaExiste("MSIAfterburner")) Afterburner.Abrir();
        }

        // telemetria do Adrenalin (AMD User Experience Program); FreeSync, Crash Defender e bandeja continuam
        public static void Telemetria(string id)
        {
            Core.SetServico(id, "AUEPLauncher", 4);
            foreach (var t in Core.PS("Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -match '^(StartAUEP|DVRAnalytics|AMDInstallUEP|AMDInstallLauncher)$' } | ForEach-Object { $_.TaskPath + $_.TaskName }", 30000)
                .Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("\\")))
                Core.DesligarTarefaSistema(id, t);
        }
    }
}
