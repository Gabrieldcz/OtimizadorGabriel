// O que mais pesa em PC fraco (4 núcleos, 8 a 12 GB de RAM, HD): desfazer "dicas de otimização" que seguram o PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace REIOtimizador
{
    public static class PcFraco
    {
        const string MM = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
        const string DEFRAG = @"\Microsoft\Windows\Defrag\ScheduledDefrag";

        internal static int Dw(string path, string nome, int padrao)
        {
            string k, v; int n;
            return Core.RegGet("HKLM", path, nome, out k, out v) && k == "DWord" && int.TryParse(v, out n) ? n : padrao;
        }

        // Quem costuma gastar CPU, disco e memória por trás do jogo. Fora da lista de propósito: voz e gravação (Discord, OBS), música,
        // antivírus, quem está com o microfone aberto (chamada no navegador, na Steam, no WhatsApp: o REI_GameTuner solta na hora) e tudo da Riot (o Vanguard vigia quem mexe nos processos dela).
        static readonly string[] FUNDO = { "chrome.exe", "brave.exe", "msedge.exe", "firefox.exe", "opera.exe", "vivaldi.exe", "msedgewebview2.exe",
            "steamwebhelper.exe", "epicgameslauncher.exe", "epicwebhelper.exe", "eadesktop.exe", "eabackgroundservice.exe", "ubisoftconnect.exe", "upc.exe", "uplaywebcore.exe",
            "battle.net.exe", "galaxyclient.exe", "galaxyclient helper.exe", "whatsapp.exe", "whatsapp.root.exe", "telegram.exe", "ms-teams.exe", "slack.exe",
            "onedrive.exe", "dropbox.exe", "googledrivefs.exe", "creative cloud.exe", "adobeipcbroker.exe", "searchindexer.exe", "searchprotocolhost.exe", "compattelrunner.exe",
            "qbittorrent.exe", "utorrent.exe", "phoneexperiencehost.exe", "widgets.exe", "widgetservice.exe",
            "tiworker.exe", "trustedinstaller.exe", "mousocoreworker.exe", "searchfilterhost.exe", "mscorsvw.exe" }; // o Windows Update e a otimização do .NET, quando resolvem trabalhar no meio do jogo
        // estes só desenham: cedem a placa de vídeo e mais nada
        // os launchers com sobreposição dentro do jogo estão no FUNDO mas não cedem a placa (SOBREPOE, no REI_GameTuner.cpp)
        static readonly string[] SOBREPOE = { "steamwebhelper.exe", "epicwebhelper.exe", "epicgameslauncher.exe", "eadesktop.exe", "eabackgroundservice.exe", "ubisoftconnect.exe", "upc.exe", "uplaywebcore.exe", "battle.net.exe", "galaxyclient.exe", "galaxyclient helper.exe" };
        public static bool CedeAPlaca(string exe) { exe = (exe ?? "").ToLowerInvariant(); return SO_PLACA.Contains(exe) || (FUNDO.Contains(exe) && !SOBREPOE.Contains(exe)); }
        static readonly string[] SO_PLACA = { "wallpaper32.exe", "wallpaper64.exe", "lively.exe", "lively.player.cefsharp.exe", "lively.player.webview2.exe", "spotify.exe" };
        // Onde o fundo fica enquanto o jogo roda: o último núcleo (até 4 núcleos) ou os dois últimos. Em Intel híbrido são os econômicos;
        // em Ryzen X3D de dois blocos, o bloco sem o cache. Mais de 64 threads: só prioridade.
        // Medido em 16/12/2026 com 4 núcleos e fundo pesado: num jogo simulado, confinar no último núcleo deu +36% de FPS; no CS2 não mudou nada (-0,8% e +3,4%, ruído).
        // Medido em 18/12/2026 com a placa em 600 MHz e um programa de fundo desenhando: Minecraft de 226 para 524 FPS (1% low de 82 para cerca de 130); CS2 de 0 a +4,5% de FPS e de +6% a +20% no 1% low.
        public static long NucleosDoFundo(int threads, int nucleos)
        {
            if (threads < 2 || threads > 62 || nucleos < 1) return 0;
            int porNucleo = threads >= 2 * nucleos ? 2 : 1, n = Math.Min(threads - 1, porNucleo * (nucleos <= 4 ? 1 : 2));
            return ((1L << n) - 1) << (threads - n);
        }
        // Em Intel recente os núcleos rápidos e os econômicos vêm intercalados: quem diz qual é qual é o Windows (classe de eficiência), não a posição.
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int rel, byte[] b, ref int n);
        internal static List<KeyValuePair<int, long>> Nucleos() // classe de eficiência, máscara de cada núcleo físico do grupo 0
        {
            if (Core.Simular && Analisador.PcTeste != null) return PcsDeTeste.Nucleos(Analisador.PcTeste) ?? new List<KeyValuePair<int, long>>();
            var r = new List<KeyValuePair<int, long>>(); int n = 0; GetLogicalProcessorInformationEx(0, null, ref n); if (n <= 0) return r;
            var b = new byte[n]; if (!GetLogicalProcessorInformationEx(0, b, ref n)) return r;
            for (int i = 0; i + 48 <= n;) { int t = BitConverter.ToInt32(b, i + 4); if (t <= 0) break; if (BitConverter.ToUInt16(b, i + 40) == 0) r.Add(new KeyValuePair<int, long>(b[i + 9], BitConverter.ToInt64(b, i + 32))); i += t; }
            return r;
        }
        internal static long FundoPelaClasse(List<KeyValuePair<int, long>> nuc, int threads)
        {
            if (threads < 2 || threads > 62 || nuc.Count < 3 || nuc.Min(x => x.Key) == nuc.Max(x => x.Key)) return 0; // todos iguais: vale a posição
            int menor = nuc.Min(x => x.Key); long m = 0; foreach (var x in nuc.Where(x => x.Key == menor).OrderByDescending(x => (ulong)x.Value).Take(2)) m |= x.Value;
            return m;
        }
        internal static string LinhaFundo()
        {
            string jogo = string.IsNullOrEmpty(Otim.Est.JogoExe) ? "" : ";jogos=" + System.IO.Path.GetFileName(Otim.Est.JogoExe).ToLowerInvariant();
            long nucleos = 0; try { nucleos = FundoPelaClasse(Nucleos(), Otim.An.Threads); } catch { } if (nucleos == 0) nucleos = NucleosDoFundo(Otim.An.Threads, Otim.An.Nucleos);
            return "@fundo;freio=" + string.Join(",", FUNDO) + ";placa=" + string.Join(",", SO_PLACA) + jogo + ";classe=belownormal;eco=1" + (nucleos != 0 ? string.Format(";nucleos=0x{0:X}", nucleos) : "");
        }
        public static void FreioFundo(string id)
        {
            Otim.Regra(id, LinhaFundo());
            Core.Log("   com um jogo na frente, " + FUNDO.Length + " programas de fundo conhecidos cedem o processador, a placa de vídeo, o disco e a memória; saiu do jogo, tudo volta");
        }

        // Conectado, o Windows e o driver procuram outras redes de tempos em tempos, e cada busca segura os pacotes do jogo (pico de ping).
        // A opção é da API do Windows e vale só enquanto o ajustador está com ela aberta; nada fica gravado.
        public static void WifiJogo(string id)
        {
            string jogo = string.IsNullOrEmpty(Otim.Est.JogoExe) ? "" : ";jogos=" + System.IO.Path.GetFileName(Otim.Est.JogoExe).ToLowerInvariant();
            Otim.Regra(id, "@wifi" + jogo);
            Core.Log("   com um jogo na frente, o Wi-Fi para de procurar outras redes e usa o modo de baixa latência do driver; saiu do jogo, volta ao normal");
        }

        // Medido no CS2 em 11/12/2026: com o HWiNFO lendo sensores por trás, o 0,1% low cai cerca de 7%. Só o programa de monitoramento é fechado; o jogo não é tocado.
        public static void MonitorJogo(string id)
        {
            Core.Tarefa(id, "OtimizadorGabriel_HWiNFO", @"C:\Windows\System32\cmd.exe", "/c start \"\" /min \"" + Otim.An.HwinfoExe + "\"", 10, "Reabre o HWiNFO depois do jogo", true, false);
            Otim.Regra(id, "@pausa=" + System.IO.Path.GetFileName(Otim.An.HwinfoExe).ToLowerInvariant() + ";resume_task=OtimizadorGabriel_HWiNFO");
            Core.Log("   com um jogo na frente, o HWiNFO fecha; quando o jogo fecha, ele abre de novo");
        }

        // GTA V Legacy acima de uns 140 FPS: o motor de som faz o jogo esperar por ele e a tela trava por um instante. A correção é a mesma que o FiveM traz ligada.
        public static string SemGtaSom() { return ConfigJogos.TemGtaLegacy() ? null : "não achei o GTA V Legacy neste PC; abra o jogo uma vez e volte aqui"; }
        // sobra de luz que caiu com o GTA aberto: o limite só sai se ainda for o que a ferramenta pôs
        // queda de luz com o GTA Online aberto: o limite ficaria no driver até a próxima partida
        public static void GtaLimiteSobrou() { if (!Core.Simular && System.IO.File.Exists(System.IO.Path.Combine(Core.Bin, "gta_limite.txt")) && Process.GetProcessesByName("REI_GtaAudio").Length == 0 && Process.GetProcessesByName("GTA5").Length == 0) GtaLimiteFora(); }
        public static void GtaLimiteFora()
        {
            try
            {
                string marca = Core.Tool("gta_limite.txt"); if (Core.Simular || !System.IO.File.Exists(marca) || System.Diagnostics.Process.GetProcessesByName("REI_GtaAudio").Length > 0) return;
                bool zero = System.IO.File.ReadAllText(marca).StartsWith("0", StringComparison.Ordinal);
                string agora = Core.Run(Core.Tool("REI_NvDrs.exe"), "app GTA5.exe get 0x10835002", 20000);
                if (!agora.Contains("0x10835002=")) { Core.Log("   aviso: o driver da NVIDIA não respondeu; o limite do GTA V fica para conferir na próxima vez"); return; }
                if (agora.Contains("=0xAA ")) Core.Run(Core.Tool("REI_NvDrs.exe"), "app GTA5.exe " + (zero ? "ensure 0x10835002=0x0" : "reset 0x10835002"), 20000);
                agora = Core.Run(Core.Tool("REI_NvDrs.exe"), "app GTA5.exe get 0x10835002", 20000);
                if (!agora.Contains("0x10835002=") || agora.Contains("=0xAA ")) { Core.Log("   aviso: o driver da NVIDIA não confirmou a saída do limite do GTA V; confiro de novo na próxima vez"); return; }
                System.IO.File.Delete(marca); Core.Log("   limite de 170 FPS do GTA V tirado do driver");
            }
            catch (Exception e) { Core.Log("   aviso: limite do GTA V: " + e.Message); }
        }
        public static void GtaSom(string id)
        {
            Otim.Regra(id, "GTA5.exe;abrir=REI_GtaAudio.exe");
            Otim.Regra(id, "GTA5_BE.exe;abrir=REI_GtaAudio.exe"); // o iniciador do BattlEye: o limite do driver precisa estar lá antes de o jogo nascer
            Core.Log("   no modo história (BattlEye desligado), a espera do som sai alguns segundos depois de o jogo abrir; com o BattlEye ligado o app não encosta no jogo e, em placa NVIDIA, segura o GTA em 170 FPS enquanto está aberto");
        }

        // O Roblox não tem opção de resolução. Com ele em tela cheia, o monitor desce para perto de 720p na mesma proporção e na maior taxa de Hz, e volta quando ele sai da frente.
        // A troca é temporária: nada fica gravado, e se o ajustador parar o Windows desfaz sozinho.
        public static void TelaRoblox(string id)
        {
            Otim.Regra(id, "@tela;jogos=robloxplayerbeta.exe");
            Core.Log("   vale com o Roblox em tela cheia (F11 ou Alt+Enter no jogo); em janela não muda nada");
        }

        // só lê: a cada 10 s de jogo, quanto da placa foi do jogo e de cada programa, o processador e a memória livre (0,3 ms por leitura)
        public static void MedirJogo(string id)
        {
            string jogo = string.IsNullOrEmpty(Otim.Est.JogoExe) ? "" : ";jogos=" + System.IO.Path.GetFileName(Otim.Est.JogoExe).ToLowerInvariant();
            Otim.Regra(id, "@medir" + jogo);
            Core.Log("   jogue pelo menos 2 minutos e abra o app de novo: as dicas do Início dizem se foi a placa, o processador ou outro programa");
        }

        // Medido no CS2 em 16/12/2026 com 4 núcleos: fundo pesado aberto custa 22% do FPS, e frear ou confinar o fundo não recupera isso; fechar recupera.
        public static void HoraDoJogo(string id)
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Hora do jogo.lnk"), exe = Core.Tool("REI_HoraDoJogo.exe");
            Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = lnk, Nome = "atalho Hora do jogo", Antes = null, Existia = false });
            if (Core.Simular) { Core.Log("   [simulação] criaria o atalho " + lnk); return; }
            Func<string, string> q = s => "'" + s.Replace("'", "''") + "'";
            Core.PS("$s = (New-Object -ComObject WScript.Shell).CreateShortcut(" + q(lnk) + "); $s.TargetPath = " + q(exe) + "; $s.WorkingDirectory = " + q(Path.GetDirectoryName(exe))
                + "; $s.IconLocation = " + q(Path.Combine(Core.Base, "OtimizadorGabriel.exe") + ",0") + "; $s.Description = 'Fecha o que pesa no jogo e reabre depois'; $s.Save()", 20000);
            if (!File.Exists(lnk)) throw new Exception("o Windows não deixou criar o atalho na Área de Trabalho");
            Core.Log("   atalho 'Hora do jogo' criado na Área de Trabalho");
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

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string nome, uint acesso, uint partilha, IntPtr seg, uint criar, uint flags, IntPtr modelo);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint cod, byte[] ent, int nEnt, byte[] sai, int nSai, out int lidos, IntPtr ov);

        // true = HD (o disco precisa mover a cabeça), false = SSD, null = o disco não informa (pen drive, rede, alguns USB)
        public static bool? EhHd(char letra)
        {
            try
            {
                using (var h = CreateFile(@"\\.\" + letra + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) return null;
                    var q = new byte[12]; q[0] = 7; // STORAGE_PROPERTY_QUERY com StorageDeviceSeekPenaltyProperty
                    var r = new byte[12]; int n;
                    return DeviceIoControl(h, 0x2D1400, q, 12, r, 12, out n, IntPtr.Zero) && n >= 9 ? r[8] != 0 : (bool?)null;
                }
            }
            catch { return null; }
        }

        // jogo instalado no HD com um SSD de sobra no mesmo PC: mudar de disco não custa nada e acaba com as travadas de carregamento
        public static string JogosNoHd(Analise an)
        {
            try
            {
                var tipo = new Dictionary<char, bool?>();
                var fixos = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).ToList();
                foreach (var d in fixos) tipo[char.ToUpperInvariant(d.Name[0])] = EhHd(d.Name[0]);
                var ssd = fixos.Where(d => tipo[char.ToUpperInvariant(d.Name[0])] == false).OrderByDescending(d => d.AvailableFreeSpace).FirstOrDefault();
                if (ssd == null) return null;
                long livre = ssd.AvailableFreeSpace / (1L << 30);
                bool? hd;
                var jogos = Jogos.Pastas(an).Where(p => p.Length > 2 && p[1] == ':' && tipo.TryGetValue(char.ToUpperInvariant(p[0]), out hd) && hd == true).Select(Path.GetFileName).ToList();
                if (jogos.Count == 0 || livre < 60) return null; // o SSD também precisa de folga para não ficar lento
                return "Jogos no HD: " + string.Join(", ", jogos.Take(4)) + (jogos.Count > 4 ? " e mais " + (jogos.Count - 4) : "") + ". O seu SSD (" + ssd.Name.Substring(0, 2) + ") tem " + livre
                    + " GB livres: passe para ele o que você mais joga (na Steam: botão direito no jogo > Propriedades > Arquivos instalados > Mover). Carrega muito mais rápido e acaba com a travada de quando o mapa vai aparecendo.";
            }
            catch (Exception e) { Core.Log("aviso: não deu para ver em que disco os jogos estão (" + e.Message + ")"); return null; }
        }

        // até 16 GB a compressão de memória evita ir ao disco, e ela só liga com o SysMain rodando (conferido em 16/12/2026)
        public static bool PrecisaSysMain(Analise an) { return an.RamGB > 0 && an.RamGB <= 16; }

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
                string nome = x[0], antes = nome == "onecpu" ? Core.BcdGet(nome) : m.Groups[1].Value; if (antes == null || antes == "No") continue;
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
                    if (!Core.Simular) { Core.Run("sc.exe", "start SysMain", 15000); System.Threading.Thread.Sleep(2000); } // a compressão de memória, logo abaixo, só liga com ele rodando
                });
            // o Windows mostra a compressão como um processo próprio; sem ele, a RAM cheia vai direto para o disco
            if (poucaRam && Process.GetProcessesByName("Memory Compression").Length == 0)
                f("a compressão de memória está desligada: quando a RAM enche, o jogo engasga no disco", id =>
                    Core.Comando(id, "powershell.exe", "-NoProfile -NonInteractive -Command \"Start-Service SysMain -ErrorAction SilentlyContinue; Enable-MMAgent -MemoryCompression\"",
                        "-NoProfile -NonInteractive -Command \"Start-Service SysMain -ErrorAction SilentlyContinue; Disable-MMAgent -MemoryCompression\"", "compressão de memória ligada"));
            try
            {
                string tipo, pag; char win = Environment.SystemDirectory[0];
                string ruim = Core.RegGet("HKLM", MM, "PagingFiles", out tipo, out pag) && new DriveInfo(win.ToString()).AvailableFreeSpace > (20L << 30)
                    ? PaginacaoRuim(pag, win, an.RamGB, l => EhHd(l)) : null;
                if (ruim != null) f(ruim, id => Core.SetReg(id, "HKLM", MM, "PagingFiles", "MultiString", @"?:\pagefile.sys", true));
            }
            catch (Exception e) { Core.Log("aviso: memória virtual não conferida (" + e.Message + ")"); }
            foreach (var raiz in new[] { "HKCU", "HKLM" })
                foreach (var x in ModoAntigo(raiz, Jogos.Pastas(an)))
                {
                    string r0 = raiz, exe = x.Key, novo = x.Value;
                    f(Path.GetFileName(exe) + " está em modo de compatibilidade com Windows antigo", id => Core.SetReg(id, r0, CAMADAS, exe, "String", novo, false));
                }
            string xml = Core.Run("schtasks.exe", "/Query /TN \"" + DEFRAG + "\" /XML", 10000);
            if (Core.Codigo == 0 && Regex.IsMatch(xml, @"<Settings>[\s\S]*?<Enabled>false</Enabled>[\s\S]*?</Settings>"))
                f(hd ? "a desfragmentação automática do HD está desligada" : "a otimização automática do disco (TRIM semanal) está desligada",
                    id => Core.Comando(id, "schtasks.exe", "/Change /TN \"" + DEFRAG + "\" /ENABLE", "/Change /TN \"" + DEFRAG + "\" /DISABLE", "otimização automática do disco ligada"));
            return r;
        }

        // "passe a memória virtual para o HD para poupar o SSD" e "fixe em 1 GB": com pouca RAM, as duas dicas fazem o jogo engasgar ou fechar
        internal static string PaginacaoRuim(string valor, char windows, double ramGB, Func<char, bool?> ehHd)
        {
            var linhas = (valor ?? "").Split(new[] { '\n', '\r', '|', '\0' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 2).ToList();
            if (linhas.Count == 0 || linhas.Any(x => x[0] == '?')) return null; // desligada tem item próprio; automática está certa
            if (ehHd(windows) == false && linhas.All(x => ehHd(x[0]) == true)) return "a memória virtual está no HD, e o Windows está no SSD: quando a RAM enche, o jogo espera o disco lento";
            double teto = 0;
            foreach (var l in linhas)
            {
                var m = Regex.Match(l, @"\s(\d+)\s+(\d+)$"); double max = m.Success ? double.Parse(m.Groups[2].Value) : 0;
                if (max <= 0) return null; // 0 0 = o Windows escolhe o tamanho
                teto += max / 1024;
            }
            return ramGB > 0 && ramGB <= 16.5 && teto < 4 ? "a memória virtual está presa em " + teto.ToString("0.0") + " GB: jogo pesado fecha sozinho quando a RAM enche" : null;
        }

        const string CAMADAS = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        static readonly Regex ANTIGO = new Regex(@"(?i)\b(WIN95|WIN98|WINXPSP[23]|VISTARTM|VISTASP[12]|WIN7RTM|WIN8RTM|256COLOR|16BITCOLOR|640X480)\b\s*");
        // só em jogo de 64 bits: jogo antigo, de 32 bits, às vezes precisa mesmo do modo de compatibilidade
        internal static Dictionary<string, string> ModoAntigo(string raiz, List<string> jogos)
        {
            var r = new Dictionary<string, string>();
            using (var k = Core.Root(raiz).OpenSubKey(CAMADAS))
                if (k != null) foreach (var exe in k.GetValueNames())
                {
                    string v = k.GetValue(exe) as string;
                    if (v == null || !ANTIGO.IsMatch(v) || !jogos.Any(j => exe.StartsWith(j.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) || !Bits64(exe)) continue;
                    string novo = ANTIGO.Replace(v, "").Trim(); r[exe] = novo.Length == 0 ? "~" : novo;
                }
            return r;
        }
        static bool Bits64(string exe)
        {
            try
            {
                using (var b = new BinaryReader(new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
                { b.BaseStream.Position = 0x3C; int pe = b.ReadInt32(); b.BaseStream.Position = pe + 4; return b.ReadUInt16() == 0x8664; }
            }
            catch { return false; }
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
