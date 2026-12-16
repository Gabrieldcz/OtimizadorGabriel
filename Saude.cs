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

        public static List<string> Exame(Analise an)
        {
            var r = new List<string>();
            Action<string, Action> ver = (oque, f) => { try { f(); } catch (Exception e) { Core.Log("aviso: exame de " + oque + " não rodou (" + e.Message + ")"); } };
            ver("temperatura", () =>
            {
                // "a velocidade do processador está sendo limitada pelo firmware": o próprio Windows registra quando a placa-mãe puxa o freio
                int vezes = Eventos("Microsoft-Windows-Kernel-Processor-Power", 14, 37) / Math.Max(1, an.Threads); // sai um evento por núcleo lógico
                if (vezes >= 3) r.Add("O Windows registrou pelo menos " + vezes + " vezes nos últimos 14 dias que a placa-mãe FREOU o processador, quase sempre por calor" + (an.Notebook ? " ou por falta de energia do carregador" : "") + ". Limpe a poeira do cooler e das entradas de ar"
                    + (an.Notebook ? ", não tampe as saídas de ar e use o carregador original" : " e confira se a ventoinha gira e se o gabinete respira") + ". É de graça e nenhum ajuste de Windows compensa um processador quente.");
            });
            ver("disco", () =>
            {
                int ruins = Eventos("disk", 30, 7, 11, 51), lentos = Eventos("disk", 30, 153);
                if (ruins + lentos >= 3) r.Add("O Windows registrou " + (ruins + lentos) + " erros de leitura ou escrita em disco nos últimos 30 dias" + (ruins > 0 ? " (inclusive setor ruim ou falha do controlador)" : "") + ": o PC congela enquanto tenta de novo. Guarde uma cópia do que é importante e, com o PC desligado, encaixe de novo o cabo do disco nas duas pontas (cabo frouxo é a causa mais comum). Se foi um pen drive ou HD externo tirado sem ejetar, pode ignorar.");
            });
            ver("memória e processador", () =>
            {
                int n = Eventos("Microsoft-Windows-WHEA-Logger", 30, 18, 19, 47); // 17 é do PCIe e não derruba desempenho
                if (n >= 3) r.Add("O Windows registrou " + (n >= MAX ? "mais de " + MAX : n.ToString()) + " erros de hardware (WHEA) nos últimos 30 dias. Se o processador ou a memória estão com overclock, undervolt ou XMP no limite, diminua um pouco na BIOS: cada erro corrigido é uma travadinha, e pode virar tela azul.");
            });
            ver("espaço", () =>
            {
                var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double livre = c.AvailableFreeSpace / 1073741824.0, pct = 100.0 * c.AvailableFreeSpace / c.TotalSize;
                if (livre < 15 || pct < 8) r.Add("O disco do Windows (" + c.Name.Substring(0, 2) + ") está quase cheio: " + livre.ToString("0") + " GB livres. " + (an.DiscoSsd ? "SSD cheio fica bem mais lento para gravar" : "HD cheio espalha os arquivos e fica mais lento")
                    + ", e a memória virtual pode não ter para onde crescer (jogo fecha sozinho). Passe na página Limpeza e desinstale o que não usa, até sobrar uns 15%.");
            });
            ver("gravação da Steam", () =>
            {
                if (SteamGravando(an)) r.Add("A Steam está gravando seus jogos o tempo todo em segundo plano, e isso ocupa placa de vídeo e disco. Se não usa os clipes, desligue em Steam > Configurações > Gravação de jogo > Gravação desativada.");
            });
            ver("sobreposição da NVIDIA", () =>
            {
                bool aberta = System.Diagnostics.Process.GetProcessesByName("NVIDIA Overlay").Length > 0; // com a sobreposição desligada no app, este processo não existe
                string d = DicaNvidia(aberta, aberta ? LerOuVazio(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NVIDIA Corporation\NVIDIA Overlay\ShareSettings.json")) : "");
                if (d != null) r.Add(d);
            });
            ver("tomada", () =>
            {
                if (an.Notebook && System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline)
                    r.Add("O notebook está na bateria. Fora da tomada o próprio notebook corta a energia da placa de vídeo e do processador, e o FPS cai muito. Para jogar ou medir, ligue o carregador original.");
            });
            ver("cabo de rede", () => { string d = DicaCabo(an.Redes); if (d != null) r.Add(d); });
            ver("programas pesados", () =>
            {
                string d = Pesados.Dica(Pesados.Medir(), an.Threads, an.RamGB, Jogos.Pastas(an).Where(p => p.IndexOf("wallpaper_engine", StringComparison.OrdinalIgnoreCase) < 0).Concat(Jogos.Avulsos().Select(Path.GetDirectoryName))); if (d != null) r.Add(d);
            });
            return r;
        }

        // Montagem do PC de mesa: cabo do monitor na placa-mãe e placa de vídeo num slot de poucas pistas. Consertar não custa nada.
        public static List<string> Montagem(string gpu, string telaEm, string pistas)
        {
            var r = new List<string>();
            if (!string.IsNullOrEmpty(telaEm) && System.Text.RegularExpressions.Regex.IsMatch(telaEm, "(?i)Intel|AMD|Radeon"))
                r.Add("O monitor está ligado na PLACA-MÃE (" + telaEm + ") e não na placa de vídeo (" + gpu + "). Com o PC desligado, passe o cabo para a saída da placa de vídeo, que fica mais embaixo atrás do gabinete: do jeito que está, o jogo pode rodar no vídeo integrado ou perder FPS copiando cada quadro.");
            string[] p = (pistas ?? "").Split('/'); int agora, max;
            // x4 de fábrica (RX 6400/6500 XT e afins) não é defeito
            if (p.Length == 2 && int.TryParse(p[0], out agora) && int.TryParse(p[1], out max) && agora > 0 && agora <= 4 && max >= 8 && !System.Text.RegularExpressions.Regex.IsMatch(gpu ?? "", @"(?i)RX\s*(6[45]|7[34])00"))
                r.Add("A placa de vídeo está conversando com o processador por só " + agora + " das " + max + " pistas. Com o PC desligado da tomada, confira se ela está no slot comprido mais perto do processador, tire e encaixe de novo até o clique. Em placa-mãe antiga isso custa FPS de verdade.");
            return r;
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
            return "A sobreposição da NVIDIA (Alt+Z) está ligada. Os filtros de jogo dela já custaram até 15% de FPS em teste do Tom's Hardware (dezembro de 2024), mesmo sem usar nenhum. Se não usa, desligue em NVIDIA App > Configurações > Recursos > Sobreposição.";
        }

        // Placa gigabit presa em 100 Mbps: quase sempre cabo com um par rompido ou mal encaixado (100 Mbps só precisa de dois dos quatro pares).
        public static string DicaCabo(IEnumerable<string> redes)
        {
            foreach (var x in redes ?? new string[0])
                if (System.Text.RegularExpressions.Regex.IsMatch(x, @"(?i)gigabit|\bGbE\b|2\.5G|\b5G|10G|I21[0-9]|I22[0-9]") && System.Text.RegularExpressions.Regex.IsMatch(x, @"\(100 Mbps\)") && !System.Text.RegularExpressions.Regex.IsMatch(x, @"(?i)Wi-?Fi|Wireless|802\.11"))
                    return "A placa de rede é gigabit, mas o cabo está ligando a só 100 Mbps, e os downloads de jogo ficam até 10 vezes mais lentos. Encaixe de novo as duas pontas e troque a porta do roteador. Se continuar, é o cabo ou um roteador que só vai a 100.";
            return null;
        }
        public static bool GravaSempre(string vdf) { return System.Text.RegularExpressions.Regex.IsMatch(vdf, "\"BackgroundRecordMode\"\\s+\"1\""); }
    }
}
