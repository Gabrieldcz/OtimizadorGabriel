// O que mais pesa em PC fraco (4 núcleos, 8 a 12 GB de RAM, HD): desfazer "dicas de otimização" que seguram o PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class PcFraco
    {
        const string MM = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        const string DEFRAG = @"\Microsoft\Windows\Defrag\ScheduledDefrag";

        static int Dw(string path, string nome, int padrao)
        {
            string k, v; int n;
            return Core.RegGet("HKLM", path, nome, out k, out v) && k == "DWord" && int.TryParse(v, out n) ? n : padrao;
        }

        // Quem costuma gastar CPU, disco e memória por trás do jogo. Fora da lista de propósito: voz e gravação (Discord, OBS), música,
        // antivírus e tudo da Riot (o Vanguard vigia quem mexe nos processos dela).
        static readonly string[] FUNDO = { "chrome.exe", "brave.exe", "msedge.exe", "firefox.exe", "opera.exe", "vivaldi.exe", "msedgewebview2.exe",
            "steamwebhelper.exe", "epicgameslauncher.exe", "epicwebhelper.exe", "eadesktop.exe", "eabackgroundservice.exe", "ubisoftconnect.exe", "upc.exe", "uplaywebcore.exe",
            "battle.net.exe", "galaxyclient.exe", "galaxyclient helper.exe", "whatsapp.exe", "whatsapp.root.exe", "telegram.exe", "ms-teams.exe", "slack.exe",
            "onedrive.exe", "dropbox.exe", "googledrivefs.exe", "creative cloud.exe", "adobeipcbroker.exe", "searchindexer.exe", "searchprotocolhost.exe", "compattelrunner.exe",
            "qbittorrent.exe", "utorrent.exe", "phoneexperiencehost.exe", "widgets.exe", "widgetservice.exe" };
        // Onde o fundo fica enquanto o jogo roda: o último núcleo (até 4 núcleos) ou os dois últimos. Em Intel híbrido são os econômicos;
        // em Ryzen X3D de dois blocos, o bloco sem o cache. Mais de 64 threads: só prioridade.
        // Medido em 16/12/2026 com 4 núcleos e fundo pesado: só prioridade +7% de FPS; confinado no último núcleo, +37% e o dobro de 1% low.
        public static long NucleosDoFundo(int threads, int nucleos)
        {
            if (threads < 2 || threads > 62 || nucleos < 1) return 0;
            int porNucleo = threads >= 2 * nucleos ? 2 : 1, n = Math.Min(threads - 1, porNucleo * (nucleos <= 4 ? 1 : 2));
            return ((1L << n) - 1) << (threads - n);
        }
        public static void FreioFundo(string id)
        {
            string jogo = string.IsNullOrEmpty(Otim.Est.JogoExe) ? "" : ";jogos=" + System.IO.Path.GetFileName(Otim.Est.JogoExe).ToLowerInvariant();
            long nucleos = NucleosDoFundo(Otim.An.Threads, Otim.An.Nucleos);
            Otim.Regra(id, "@fundo;freio=" + string.Join(",", FUNDO) + jogo + ";classe=belownormal;eco=1" + (nucleos != 0 ? string.Format(";nucleos=0x{0:X}", nucleos) : ""));
            Core.Log("   com um jogo na frente, " + FUNDO.Length + " programas de fundo conhecidos cedem CPU, disco e memória; saiu do jogo, tudo volta");
        }

        // Economia de memória oficial dos navegadores: com até 8 GB no nível máximo, acima disso no equilibrado.
        // Políticas documentadas pelo Google (Chrome 108/126) e pela Microsoft (Edge 88); conferido que o Brave tem as mesmas.
        public static void NavegadorLeve(string id, Analise an)
        {
            string nivel = an.RamGB <= 8 ? "2" : "1";
            foreach (var p in new[] { Extras.TemChrome() ? @"SOFTWARE\Policies\Google\Chrome" : null, Extras.TemBrave() ? @"SOFTWARE\Policies\BraveSoftware\Brave" : null })
                if (p != null)
                {
                    Core.SetReg(id, "HKLM", p, "HighEfficiencyModeEnabled", "DWord", "1", false);
                    Core.SetReg(id, "HKLM", p, "MemorySaverModeSavings", "DWord", nivel, false);
                }
            Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "SleepingTabsEnabled", "DWord", "1", false);
            Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Edge", "SleepingTabsTimeout", "DWord", nivel == "2" ? "300" : "900", false);
        }

        // com menos de 16 GB a compressão de memória evita ir ao disco, e ela só liga com o SysMain rodando (conferido em 16/12/2026)
        public static bool PrecisaSysMain(Analise an) { return an.RamGB > 0 && an.RamGB < 16; }

        class Freio { public string Texto; public Action<string> Soltar; }

        static List<Freio> Achar(Analise an)
        {
            var r = new List<Freio>();
            Action<string, Action<string>> f = (t, a) => r.Add(new Freio { Texto = t, Soltar = a });
            string bcd = Core.Run("bcdedit.exe", "/enum {current}", 15000);
            // msconfig > Inicialização do sistema > Opções avançadas: "número de processadores" e "memória máxima" só servem para LIMITAR
            foreach (var x in new[] { new[] { "numproc", "o msconfig está limitando os núcleos do processador" }, new[] { "onecpu", "o Windows está preso a 1 núcleo" },
                                      new[] { "truncatememory", "o msconfig está limitando a memória RAM" }, new[] { "removememory", "o msconfig está escondendo parte da memória RAM" } })
            {
                var m = Regex.Match(bcd, "(?m)^" + x[0] + @"\s+(\S+)");
                if (!m.Success) continue;
                string nome = x[0], antes = m.Groups[1].Value;
                f(x[1], id => Core.Comando(id, "bcdedit.exe", "/deletevalue {current} " + nome, "/set {current} " + nome + " " + antes, "boot sem o limite '" + nome + "' (vale ao reiniciar)"));
            }
            if (Dw(MM, "LargeSystemCache", 0) == 1) f("a RAM está ajustada para servidor de arquivos (LargeSystemCache)", id => Core.SetReg(id, "HKLM", MM, "LargeSystemCache", "DWord", "0", true));
            if (Dw(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "TdrLevel", 3) == 0)
                f("a recuperação da placa de vídeo está desligada: uma falha do driver trava o PC inteiro", id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "TdrLevel", "DWord", "3", true));
            bool poucaRam = PrecisaSysMain(an);
            if (poucaRam && Dw(MM, "DisablePagingExecutive", 0) == 1)
                f("o kernel está preso na RAM, que já é pouca", id => Core.SetReg(id, "HKLM", MM, "DisablePagingExecutive", "DWord", "0", true));
            bool hd = !an.DiscoSsd && !an.Incerto.Contains("discoSsd");
            if (hd && Dw(MM + @"\PrefetchParameters", "EnablePrefetcher", 3) == 0)
                f("o Prefetch está desligado: o HD demora mais para abrir jogos e programas", id => Core.SetReg(id, "HKLM", MM + @"\PrefetchParameters", "EnablePrefetcher", "DWord", "3", true));
            if ((poucaRam || hd) && Dw(@"SYSTEM\CurrentControlSet\Services\SysMain", "Start", 2) == 4)
                f(poucaRam ? "o SysMain está desligado e leva junto a compressão de memória" : "o SysMain está desligado, e em HD ele ajuda", id =>
                {
                    Core.SetServico(id, "SysMain", 2);
                    if (!Core.Simular) Core.Run("sc.exe", "start SysMain", 15000);
                });
            // o Windows mostra a compressão como um processo próprio; sem ele, a RAM cheia vai direto para o disco
            if (poucaRam && Process.GetProcessesByName("Memory Compression").Length == 0)
                f("a compressão de memória está desligada: quando a RAM enche, o jogo engasga no disco", id =>
                    Core.Comando(id, "powershell.exe", "-NoProfile -NonInteractive -Command \"Start-Service SysMain -ErrorAction SilentlyContinue; Enable-MMAgent -MemoryCompression\"",
                        "-NoProfile -NonInteractive -Command \"Start-Service SysMain -ErrorAction SilentlyContinue; Disable-MMAgent -MemoryCompression\"", "compressão de memória ligada"));
            string xml = Core.Run("schtasks.exe", "/Query /TN \"" + DEFRAG + "\" /XML", 10000);
            if (Core.Codigo == 0 && Regex.IsMatch(xml, @"<Settings>[\s\S]*?<Enabled>false</Enabled>[\s\S]*?</Settings>"))
                f(hd ? "a desfragmentação automática do HD está desligada" : "a otimização automática do disco (TRIM semanal) está desligada",
                    id => Core.Comando(id, "schtasks.exe", "/Change /TN \"" + DEFRAG + "\" /ENABLE", "/Change /TN \"" + DEFRAG + "\" /DISABLE", "otimização automática do disco ligada"));
            return r;
        }

        // o que está segurando este PC agora, em palavras (vazio = nada)
        public static List<string> Freios(Analise an)
        {
            try { return Achar(an).Select(x => x.Texto).ToList(); } catch (Exception e) { Core.Log("aviso: não deu para procurar ajustes ruins (" + e.Message + ")"); return new List<string>(); }
        }

        public static void Soltar(string id, Analise an)
        {
            foreach (var x in Achar(an)) { Core.Log("   achado: " + x.Texto); x.Soltar(id); }
        }
    }
}
