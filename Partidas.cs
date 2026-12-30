// Últimas partidas medidas pelo ajustador (item "O que segura o seu FPS"): diz se quem limitou foi a placa, o processador ou outro programa.
// Só lê o sessoes.txt que o REI_GameTuner grava quando o jogo fecha.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace REIOtimizador
{
    public static class Partidas
    {
        public class Partida { public string Exe; public int Min, Cheia, Placa, Outros, Cpu, LivreMB; public DateTime Quando; public List<KeyValuePair<string, int>> Quem = new List<KeyValuePair<string, int>>(); }

        public static List<Partida> Ler() { string f = Core.Tool("sessoes.txt"); return File.Exists(f) ? Ler(File.ReadAllLines(f)) : new List<Partida>(); }
        public static List<Partida> Ler(IEnumerable<string> linhas)
        {
            var r = new List<Partida>();
            foreach (var l in linhas)
            {
                var d = new Dictionary<string, string>();
                foreach (var c in l.Split(';')) { int i = c.IndexOf('='); if (i > 0) d[c.Substring(0, i)] = c.Substring(i + 1); }
                Func<string, int> n = k => { string v; int x; return d.TryGetValue(k, out v) && int.TryParse(v, out x) ? x : -1; };
                string q; DateTime dia;
                if (!d.ContainsKey("exe") || n("min") < 2 || n("cheia") < 0 || !d.TryGetValue("quando", out q) || !DateTime.TryParseExact(q, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dia)) continue; // linha cortada ou de outra versão
                var p = new Partida { Exe = d["exe"], Min = n("min"), Cheia = n("cheia"), Placa = n("placa"), Outros = n("outros"), Cpu = n("cpu"), LivreMB = n("livreMB"), Quando = dia };
                if (d.TryGetValue("quem", out q))
                    foreach (var x in q.Split(',')) { int i = x.LastIndexOf(':'), u; if (i > 0 && int.TryParse(x.Substring(i + 1), out u)) p.Quem.Add(new KeyValuePair<string, int>(x.Substring(0, i), u)); }
                r.Add(p);
            }
            return r;
        }

        static readonly Dictionary<string, string> NOMES = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "chrome.exe", "Chrome" }, { "brave.exe", "Brave" }, { "msedge.exe", "Edge" }, { "firefox.exe", "Firefox" }, { "opera.exe", "Opera" }, { "discord.exe", "Discord" }, { "obs64.exe", "OBS" }, { "steamwebhelper.exe", "a janela da Steam" },
            { "wallpaper64.exe", "Wallpaper Engine" }, { "wallpaper32.exe", "Wallpaper Engine" }, { "spotify.exe", "Spotify" }, { "explorer.exe", "o Explorador do Windows" }, { "msedgewebview2.exe", "um programa que usa o Edge por dentro" }, { "nvidia overlay.exe", "a sobreposição da NVIDIA" } };
        internal static string Nome(string exe) { string n; return NOMES.TryGetValue(exe, out n) ? n : Path.GetFileNameWithoutExtension(exe); }

        // os três jogos mais recentes, até 30 dias: partida velha pode ser de antes de trocar a peça ou a configuração
        public static List<string> Dicas(List<Partida> partidas, Analise an, DateTime agora)
        {
            var r = new List<string>(); bool freio = Otim.Est != null && Otim.Est.Ativos.Contains("freiofundo");
            foreach (var p in partidas.Where(x => (agora - x.Quando).TotalDays <= 30).Take(3))
            {
                string jogo = Otim.NomeDoJogo(p.Exe) ?? Path.GetFileNameWithoutExtension(p.Exe); var t = new List<string>();
                // Conferido no CS2 em 18/12/2026, mudando a velocidade da placa: cheia o tempo todo quando era ela que limitava, 0% quando sobrava
                if (p.Cheia >= 60) t.Add("quem segurou o FPS foi a placa de vídeo (cheia em " + p.Cheia + "% do tempo). O que rende aqui é baixar a resolução ou a qualidade da imagem no jogo, ou ligar 'Configs leves nos jogos'");
                else if (p.Cheia <= 10 && p.Cpu >= 85) t.Add("quem segurou o FPS foi o processador (" + p.Cpu + "% em uso, e a placa de vídeo com folga). O que rende aqui é fechar programas antes de jogar e baixar sombras, distância de visão e quantidade de gente na tela");
                else if (p.Cheia <= 10) t.Add("a placa de vídeo ficou com folga o tempo todo: quem segurou o FPS foi o processador ou algum limite de FPS (V-Sync, limite no jogo ou no painel da placa). Confira os limites, ligue 'FPS destravado nos jogos' e feche programas antes de jogar");
                var quem = p.Quem.Where(x => x.Value >= 3).Take(3).ToList();
                if (p.Outros >= 5 && quem.Count > 0)
                    t.Add((quem.Count == 1 ? "outro programa usou" : "outros programas usaram") + " a placa de vídeo no meio do jogo: " + string.Join(", ", quem.Select(x => Nome(x.Key) + " (" + x.Value + "%)")) + ". " + (freio || !quem.Any(x => PcFraco.CedeAPlaca(x.Key)) ? "Feche antes de jogar o que não for usar" : "Ligue 'Jogo na frente, resto devagar' ou feche antes de jogar"));
                if (p.LivreMB >= 0 && p.LivreMB < 700 && an.RamGB > 0)
                    t.Add("a memória chegou a ter só " + p.LivreMB + " MB livres, e aí o PC usa o disco no lugar e o jogo trava: feche programas antes de jogar");
                if (t.Count > 0) r.Add("Na última partida de " + jogo + " (" + p.Min + " min), " + string.Join(". Além disso, ", t) + ".");
            }
            return r;
        }
    }
}
