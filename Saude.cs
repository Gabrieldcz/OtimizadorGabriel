// Exame de saúde: problemas que seguram qualquer PC e que nenhum ajuste do Windows resolve (calor, disco com erro, memória instável,
// disco cheio). Só lê o registro de eventos e o espaço livre; não muda nada. Tudo que ele sugere é de graça.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;

namespace REIOtimizador
{
    public static class Saude
    {
        const int MAX = 600;
        // quantos eventos com esses ids, desse provedor, nos últimos dias (no máximo MAX, para não demorar)
        public static int Eventos(string provedor, int dias, params int[] ids)
        {
            string ms = ((long)dias * 86400000).ToString();
            string xp = "*[System[Provider[@Name='" + provedor + "'] and (" + string.Join(" or ", ids.Select(i => "EventID=" + i)) + ") and TimeCreated[timediff(@SystemTime) <= " + ms + "]]]";
            int n = 0;
            using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, xp)))
                for (EventRecord e = r.ReadEvent(); e != null && n < MAX; e = r.ReadEvent()) { e.Dispose(); n++; }
            return n;
        }

        // { número do disco (-1 = o evento não diz), id do evento, dia }
        static List<int[]> ErrosDeDisco(int dias)
        {
            var l = new List<int[]>();
            string xp = "*[System[Provider[@Name='disk'] and (EventID=7 or EventID=11 or EventID=51 or EventID=153) and TimeCreated[timediff(@SystemTime) <= " + (long)dias * 86400000 + "]]]";
            var quantos = new Dictionary<int, int>(); int lidos = 0; // o limite é por disco: um HD externo ruim não pode esconder o interno
            using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, xp) { ReverseDirection = true }))
                for (EventRecord e = r.ReadEvent(); e != null && lidos++ < 10000; e = r.ReadEvent())
                    using (e)
                    {
                        var m = e.Properties.Select(p => System.Text.RegularExpressions.Regex.Match(Convert.ToString(p.Value), @"(?i)\\Harddisk(\d+)")).FirstOrDefault(x => x.Success);
                        int n = m == null ? -1 : int.Parse(m.Groups[1].Value), q; quantos.TryGetValue(n, out q); quantos[n] = q + 1;
                        if (q < MAX) l.Add(new[] { n, e.Id, e.TimeCreated.HasValue ? (int)(e.TimeCreated.Value.Date - DateTime.MinValue).TotalDays : 0 });
                    }
            return l;
        }
        // Pen drive, HD externo ou disco virtual tirado sem ejetar também deixa erro no registro, tudo no mesmo dia: esses não contam.
        // Disco que sumiu mas deu erro em dias diferentes pode ser um interno com defeito ou cabo frouxo: aviso mais brando.
        // nome: número do disco -> modelo; "" = externo ou virtual; null = não está no PC agora
        internal static string DicaDisco(List<int[]> erros, Func<int, string> nome)
        {
            foreach (var g in erros.Where(e => e[0] >= 0).GroupBy(e => e[0]).Where(g => g.Count() >= 3).OrderByDescending(g => g.Count()))
            {
                string n = nome(g.Key); if (string.IsNullOrEmpty(n)) continue; // ausente: visto logo abaixo
                return "O Windows registrou " + g.Count() + " erros de leitura ou escrita no disco " + n + " nos últimos 30 dias" + (g.Any(e => e[1] != 153) ? " (inclusive setor ruim ou falha do controlador)" : "")
                    + ": o PC congela enquanto tenta de novo. Guarde uma cópia do que é importante e, com o PC desligado, " + (n.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0 ? "confira se ele está bem encaixado no slot." : "encaixe de novo o cabo dele nas duas pontas (cabo frouxo é a causa mais comum).");
            }
            var sumiu = erros.Where(e => e[0] < 0 || nome(e[0]) == null).ToList();
            if (sumiu.Count >= 3 && sumiu.Select(e => e[2]).Distinct().Count() >= 2)
                return "O Windows registrou " + sumiu.Count + " erros, em dias diferentes, num disco que não está conectado agora. Se era um pen drive ou HD externo, pode ignorar. Se algum disco de dentro do PC some de vez em quando, guarde uma cópia do que é importante e, com o PC desligado, encaixe de novo o cabo dele nas duas pontas.";
            return null;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string nome, uint acesso, uint partilha, IntPtr seg, uint modo, uint flags, IntPtr molde);
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint codigo, byte[] entra, int nEntra, byte[] sai, int nSai, out int veio, IntPtr ov);
        internal static string NomeInterno(int n)
        {
            using (var h = CreateFile(@"\\.\PhysicalDrive" + n, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) // acesso 0: só pergunta o que é, não lê o disco
            {
                var b = new byte[1024]; int veio;
                if (h.IsInvalid || !DeviceIoControl(h, 0x2D1400, new byte[12], 12, b, b.Length, out veio, IntPtr.Zero) || veio < 32) return null;
                int bus = BitConverter.ToInt32(b, 28), p = BitConverter.ToInt32(b, 16);
                if (b[10] != 0 || bus == 7 || bus == 4 || bus == 9 || bus == 12 || bus == 13 || bus == 14 || bus == 15) return ""; // removível, USB, FireWire, iSCSI, cartão, virtual
                int f = p; while (p > 0 && f < b.Length && b[f] != 0) f++;
                string t = p > 0 && p < b.Length ? System.Text.Encoding.ASCII.GetString(b, p, f - p).Trim() : "";
                return (t == "" ? "número " + n : t) + (bus == 17 ? " (NVMe)" : "");
            }
        }

        // o registro de eventos é a parte lenta do exame: as três leituras começam junto com o resto e já estão prontas quando chega a vez delas
        static System.Threading.Tasks.Task<int> freou, whea; static System.Threading.Tasks.Task<List<int[]>> disco;
        public static void Adiantar()
        {
            freou = System.Threading.Tasks.Task.Run(() => Eventos("Microsoft-Windows-Kernel-Processor-Power", 14, 37)); whea = System.Threading.Tasks.Task.Run(() => Eventos("Microsoft-Windows-WHEA-Logger", 30, 18, 19, 47)); disco = System.Threading.Tasks.Task.Run(() => ErrosDeDisco(30)); // 17 é do PCIe e não derruba desempenho
        }
        public static List<string> Exame(Analise an)
        {
            var r = new List<string>(); if (freou == null) Adiantar();
            Action<string, Action> ver = (oque, f) => { try { f(); } catch (Exception e) { Core.Log("aviso: exame de " + oque + " não rodou (" + e.Message + ")"); } };
            ver("temperatura", () =>
            {
                // "a velocidade do processador está sendo limitada pelo firmware": o próprio Windows registra quando a placa-mãe puxa o freio
                int vezes = freou.Result / Math.Max(1, an.Threads); // sai um evento por núcleo lógico
                if (vezes >= 3) r.Add("O Windows registrou pelo menos " + vezes + " vezes nos últimos 14 dias que a placa-mãe FREOU o processador, quase sempre por calor" + (an.Notebook ? " ou por falta de energia do carregador" : "") + ". Limpe a poeira do cooler e das entradas de ar"
                    + (an.Notebook ? ", não tampe as saídas de ar e use o carregador original" : " e confira se a ventoinha gira e se o gabinete respira") + ". É de graça e nenhum ajuste de Windows compensa um processador quente.");
            });
            ver("disco", () =>
            {
                string d = DicaDisco(disco.Result, NomeInterno);
                if (d != null) r.Add(d);
            });
            ver("memória e processador", () =>
            {
                int n = whea.Result;
                if (n >= 3) r.Add("O Windows registrou " + (n >= MAX ? "mais de " + MAX : n.ToString()) + " erros de hardware (WHEA) nos últimos 30 dias. Se o processador ou a memória estão com overclock, undervolt ou XMP no limite, diminua um pouco na BIOS: cada erro corrigido é uma travadinha, e pode virar tela azul.");
            });
            ver("espaço", () =>
            {
                var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double livre = c.AvailableFreeSpace / 1073741824.0, pct = 100.0 * c.AvailableFreeSpace / c.TotalSize;
                if (livre < 15 || (pct < 8 && livre < 60)) r.Add("O disco do Windows (" + c.Name.Substring(0, 2) + ") está quase cheio: " + "só " + livre.ToString("0") + " GB de espaço livre. " + (an.DiscoSsd ? "SSD cheio fica bem mais lento para gravar" : "HD cheio espalha os arquivos e fica mais lento")
                    + ", e a memória virtual pode não ter para onde crescer (jogo fecha sozinho). Passe na página Limpeza e desinstale o que não usa, até sobrarem uns 15%.");
            });
            ver("Steam", () => { string d = SteamInstalada(an.SteamPath) ? DicaSteam(an.SteamPath, File.Exists, SteamNoDefender) : null; if (d != null) r.Add(d); });
            ver("gravação da Steam", () =>
            {
                if (SteamGravando(an)) r.Add("A Steam está gravando seus jogos o tempo todo em segundo plano, e isso ocupa a placa de vídeo e o disco. Se não usa os clipes, desligue em Steam > Configurações > Gravação de jogo > Gravação desativada.");
            });
            ver("sobreposição da NVIDIA", () =>
            {
                bool aberta = System.Diagnostics.Process.GetProcessesByName("NVIDIA Overlay").Length > 0; // com a sobreposição desligada no app, este processo não existe
                string d = DicaNvidia(aberta, aberta ? LerOuVazio(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NVIDIA Corporation\NVIDIA Overlay\ShareSettings.json")) : "");
                if (d != null) r.Add(d);
            });
            ver("GTA V", () =>
            {
                if (!an.Fraco && ConfigJogos.TemGtaLegacy() && Otim.Est != null && !Otim.Est.Ativos.Contains("gtasom"))
                    r.Add("Você tem o GTA V Legacy. Neste PC ele pode passar de uns 150 FPS, e aí o motor de som do jogo trava a tela por instantes. Ligue \"GTA V: sem a travada do som\" em Ajustes > Opções avançadas > GPU & Jogos.");
            });
            ver("anti-cheat", () => // instalado depois: na hora de ligar o cartão o app já recusa
            {
                if (Otim.Est != null && Otim.Est.Ativos.Contains("vbs") && an.Hvci == 0 && Catalogo.AnticheatVbs())
                    r.Add("O Vanguard (Valorant, LoL) ou o FACEIT foi instalado depois de \"Sem VBS/HVCI\" ter sido ligado, e eles podem exigir a Integridade de Memória. Se o jogo não abrir (erro VAN: RESTRICTION), desligue esse cartão em Sistema e reinicie. Se abrir normal, deixe como está: rende mais FPS.");
            });
            ver("telagem", () => // vistoria de PC de servidor: serviço desligado conta como tentativa de esconder algo
            {
                if (FiveM.Motivo() != null) return;
                var fora = new[] { "PcaSvc", "DPS", "SysMain", "DiagTrack", "EventLog", "DusmSvc" }.Where(s => { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + s)) return k != null && Convert.ToString(k.GetValue("Start")) == "4"; }).ToList();
                if (fora.Count > 0) r.Add("Você joga FiveM e este PC está com " + (fora.Count == 1 ? "um serviço do Windows desligado: " : "serviços do Windows desligados: ") + string.Join(", ", fora) + ". Servidor que faz telagem (vistoria no PC) costuma exigir " + (fora.Count == 1 ? "esse serviço ligado" : "esses serviços ligados") + " e pode punir quem desliga. Para ligar: Windows+R, services.msc, abra " + (fora.Count == 1 ? "o serviço" : "cada serviço") + ", ponha o Tipo de inicialização em Automático e reinicie.");
            });
            ver("tomada", () =>
            {
                if (an.Notebook && System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline)
                    r.Add("O notebook está na bateria. Fora da tomada, o próprio notebook limita a energia da placa de vídeo e do processador, e o FPS cai muito. Para jogar ou medir, ligue o carregador original.");
            });
            ver("versão do Windows", () =>
            {
                int ubr = 0; using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) int.TryParse(Convert.ToString(k.GetValue("UBR")), out ubr);
                string d = DicaWindows8GB(an.RamGB, Catalogo.Build(), ubr); if (d != null) r.Add(d);
                d = DicaRyzen(an.Cpu, Catalogo.Build(), ubr); if (d != null) r.Add(d);
            });
            ver("memória presa", () =>
            {
                Func<string, double> mb = n => System.Diagnostics.Process.GetProcessesByName(n).Sum(p => { using (p) try { return p.WorkingSet64 / 1048576.0; } catch { return 0; } });
                // o Roblox continua aberto, sem janela, depois que a pessoa fecha
                bool janela = System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Any(p => { using (p) try { return p.MainWindowHandle != IntPtr.Zero; } catch { return true; } });
                r.AddRange(DicaPresa(an.RamGB, janela ? 0 : mb("RobloxPlayerBeta"), Math.Max(mb("vmmemWSL"), mb("vmmem"))));
            });
            ver("cabo de rede", () => { string d = DicaCabo(an.Redes); if (d != null) r.Add(d); });
            if (Otim.Est != null && Otim.Est.Ativos.Contains("medirjogo")) ver("últimas partidas", () => r.AddRange(Partidas.Dicas(Partidas.Ler(), an, DateTime.Now)));
            ver("programas pesados", () =>
            {
                string d = Pesados.Dica(Pesados.Medir(), an.Threads, an.RamGB, Jogos.Pastas(an).Where(p => p.IndexOf("wallpaper_engine", StringComparison.OrdinalIgnoreCase) < 0).Concat(Jogos.Avulsos().Select(Path.GetDirectoryName))); if (d != null) r.Add(d);
            });
            return r;
        }

        // Microsoft, 03/11/2026: com 8 GB, a partir da 26300.9818 o Windows 11 26H2 segura até 2 GB a mais de dados em uso na memória. É atualização de graça.
        internal static string DicaWindows8GB(int ram, int build, int ubr)
        {
            if (ram <= 0 || ram > 8 || build < 22000 || build > 26300 || (build == 26300 && ubr >= 9818)) return null;
            return "Este PC tem " + ram + " GB de memória, e o Windows 11 26H2 (26300.9818 ou mais novo) aproveita melhor: a Microsoft diz que ele mantém até 2 GB a mais de programas na memória em PC de 8 GB. Passe no Windows Update; se a 26H2 aparecer, vale instalar.";
        }
        internal static List<string> DicaPresa(int ram, double roblox, double vm)
        {
            var r = new List<string>(); if (ram <= 0 || ram > 16) return r;
            if (roblox >= 150) r.Add("O Roblox continua aberto, escondido e sem janela, ocupando " + roblox.ToString("0") + " MB. Antes de jogar outra coisa, feche pelo ícone dele perto do relógio ou pelo Gerenciador de Tarefas.");
            if (vm / 1024 >= ram * 0.1) r.Add("O WSL ou o Docker está segurando " + (vm / 1024).ToString("0.0") + " GB de memória. Se não vai usar agora, feche o Docker e rode wsl --shutdown antes de jogar.");
            return r;
        }

        // Montagem do PC de mesa: cabo do monitor na placa-mãe e placa de vídeo num slot de poucas pistas. Consertar não custa nada.
        public static List<string> Montagem(string gpu, string telaEm, string pistas)
        {
            var r = new List<string>();
            if (!string.IsNullOrEmpty(telaEm) && System.Text.RegularExpressions.Regex.IsMatch(telaEm, "(?i)Intel|AMD|Radeon"))
                r.Add("O monitor está ligado na PLACA-MÃE (" + telaEm + ") e não na placa de vídeo (" + gpu + "). Com o PC desligado, passe o cabo para a saída da placa de vídeo, que fica mais embaixo atrás do gabinete: do jeito que está, o jogo pode rodar no vídeo integrado ou perder FPS copiando cada quadro. Até trocar o cabo, ative 'Jogos na placa de vídeo dedicada' (página GPU & Jogos) para os jogos e emuladores pelo menos rodarem nela.");
            string[] p = (pistas ?? "").Split('/'); int agora, max;
            // x4 de fábrica (RX 6400/6500 XT e afins) não é defeito
            if (p.Length == 2 && int.TryParse(p[0], out agora) && int.TryParse(p[1], out max) && agora > 0 && agora <= 4 && max >= 8 && !System.Text.RegularExpressions.Regex.IsMatch(gpu ?? "", @"(?i)RX\s*(6[45]|7[34])00"))
                r.Add("A placa de vídeo está conversando com o processador por apenas " + agora + " das " + max + " pistas. Com o PC desligado da tomada, confira se ela está no slot comprido mais perto do processador, tire e encaixe de novo até o clique. Em placa-mãe antiga isso custa FPS de verdade.");
            return r;
        }

        // O Windows ainda tem a Steam no registro, mas o programa sumiu do disco: alguém apagou (quase sempre o antivírus). O app nunca apaga a Steam.
        internal static string DicaRyzen(string cpu, int build, int ubr)
        {
            // previsão de desvios do Ryzen: já vem no 24H2 (26100) e chegou ao 22H2/23H2 no KB5041587 (22621.4112 e 22631.4112)
            if (build < 22000 || build >= 26100 || ((build == 22621 || build == 22631) && ubr >= 4112)) return null;
            if (!System.Text.RegularExpressions.Regex.IsMatch(cpu ?? "", @"(?i)Ryzen\s+(AI\s+)?\d\s+(PRO\s+)?[5-9]\d{3}")) return null;
            return "Este Windows 11 ainda não tem a atualização que deixa o processador Ryzen mais rápido em jogos (versão 24H2, ou a KB5041587 nas anteriores). É de graça: Configurações > Windows Update > Verificar atualizações.";
        }
        internal static string DicaSteam(string pasta, Func<string, bool> existe, Func<string> culpado)
        {
            if (string.IsNullOrEmpty(pasta)) return null;
            string p = pasta.Replace('/', '\\').TrimEnd('\\'), raiz = Path.GetPathRoot(p);
            if (string.IsNullOrEmpty(raiz) || !Directory.Exists(raiz) || existe(Path.Combine(p, "steam.exe"))) return null; // disco externo desligado não é Steam apagada
            string quem = null; try { quem = culpado(); } catch { }
            return "A Steam está registrada em " + p + ", mas o steam.exe não está mais lá. " + (quem != null ? "O Defender mexeu num arquivo dela (" + quem + "). Veja em Segurança do Windows > Proteção contra vírus > Histórico de proteção: se o arquivo era mesmo o da Steam, restaure por ali."
                : "Quem costuma apagar é o antivírus: olhe a quarentena dele.") + " Para voltar, baixe o instalador em store.steampowered.com e instale na MESMA pasta: os jogos em steamapps continuam valendo. Se ela sumir de novo a cada reinício, procure um programa do tipo Deep Freeze ou vírus no PC.";
        }
        // quem desinstalou de propósito pode continuar com o caminho no registro: só vale avisar com a entrada de desinstalação ou com jogos na pasta
        static bool SteamInstalada(string pasta)
        {
            foreach (var x in new[] { @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Steam", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam" })
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(x)) if (k != null) return true;
            try { return !string.IsNullOrEmpty(pasta) && Directory.GetFiles(Path.Combine(pasta.Replace('/', '\\'), "steamapps"), "appmanifest_*.acf").Length > 0; } catch { return false; }
        }
        // última ação do Defender (detecção, remoção) num caminho com Steam, nos últimos 60 dias
        static string SteamNoDefender()
        {
            string xp = "*[System[(EventID=1116 or EventID=1117 or EventID=1007) and TimeCreated[timediff(@SystemTime) <= 5184000000]]]"; int lidos = 0;
            using (var r = new EventLogReader(new EventLogQuery("Microsoft-Windows-Windows Defender/Operational", PathType.LogName, xp) { ReverseDirection = true }))
                for (EventRecord e = r.ReadEvent(); e != null && lidos++ < 500; e = r.ReadEvent())
                    using (e)
                    {
                        var v = e.Properties.Select(x => Convert.ToString(x.Value)).ToList();
                        if (!v.Any(x => x.IndexOf(@"\Steam\", StringComparison.OrdinalIgnoreCase) >= 0 && x.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) < 0)) continue;
                        return (v.FirstOrDefault(x => x.Contains(":") && x.Contains("/") && x.Length < 80 && !x.Contains("\\") && !x.StartsWith("http")) ?? "ameaça não informada") + (e.TimeCreated.HasValue ? ", em " + e.TimeCreated.Value.ToString("dd/MM") : "");
                    }
            return null;
        }

        // 0 = desligada, 1 = o tempo todo em segundo plano, 2 = só quando a pessoa manda. Vale a conta usada por último.
        public static bool SteamGravando(Analise an)
        {
            if (string.IsNullOrEmpty(an.SteamPath)) return false;
            string u = Path.Combine(an.SteamPath.Replace('/', '\\'), "userdata");
            if (!Directory.Exists(u)) return false;
            var f = Directory.GetDirectories(u).Select(d => new FileInfo(Path.Combine(d, @"config\localconfig.vdf"))).Where(x => x.Exists).OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
            return f != null && GravaSempre(File.ReadAllText(f.FullName));
        }
        static string LerOuVazio(string f) { try { return File.ReadAllText(f); } catch { return ""; } }

        // O NVIDIA App grava na hora em ShareSettings.json se o Replay Instantâneo está ligado ("irEnabled").
        public static string DicaNvidia(bool aberta, string json)
        {
            if (!aberta) return null;
            if (System.Text.RegularExpressions.Regex.IsMatch(json ?? "", "\"irEnabled\"\\s*:\\s*true"))
                return "O Replay Instantâneo da NVIDIA está ligado: a placa grava o jogo o tempo todo. Se não usa os clipes, aperte Alt+Z no jogo e desligue o Replay Instantâneo.";
            return null; // os filtros de jogo, que pesavam até sem uso, vêm desligados desde o NVIDIA App 11.0.1: a sobreposição aberta sozinha não é problema
        }

        // Placa gigabit presa em 100 Mbps: quase sempre cabo com um par rompido ou mal encaixado (100 Mbps só precisa de dois dos quatro pares).
        public static string DicaCabo(IEnumerable<string> redes)
        {
            foreach (var x in redes ?? new string[0])
                if (System.Text.RegularExpressions.Regex.IsMatch(x, @"(?i)gigabit|\bGbE\b|\b(2\.5|5|10)\s?G(bE|bit|igabit|BASE)|I21[0-9]|I22[0-9]") && System.Text.RegularExpressions.Regex.IsMatch(x, @"\(100 Mbps\)") && !System.Text.RegularExpressions.Regex.IsMatch(x, @"(?i)Wi-?Fi|Wireless|802\.11|WLAN|Dual Band|GHz|Modem|WWAN|Mobile|Celular|Bluetooth"))
                    return "A placa de rede é gigabit, mas o cabo está ligando a só 100 Mbps, e os downloads de jogo ficam até 10 vezes mais lentos. Encaixe de novo as duas pontas e troque a porta do roteador. Se continuar, é o cabo ou um roteador que só vai a 100.";
            return null;
        }
        public static bool GravaSempre(string vdf) { return System.Text.RegularExpressions.Regex.IsMatch(vdf, "\"BackgroundRecordMode\"\\s+\"1\""); }
    }
}
