// Debloat: apps que vêm com o Windows 10/11 (ou que ele instala sozinho) e quase ninguém usa.
// Só aparecem os que estão instalados nesta conta. Remover é para esta conta e dá para reinstalar pela Microsoft Store.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class Debloat
    {
        // nome do pacote (ou trecho dele), nome amigável, o que é, entra no "Remover sugeridos"?
        static readonly object[][] Lista = {
            new object[] { "Microsoft.BingNews", "Notícias", "Notícias do MSN", true },
            new object[] { "Microsoft.BingWeather", "Clima", "Previsão do tempo do MSN", true },
            new object[] { "Microsoft.BingFinance", "Finanças", "Cotações do MSN", true },
            new object[] { "Microsoft.BingSports", "Esportes", "Placar do MSN", true },
            new object[] { "Microsoft.BingSearch", "Pesquisa do Bing", "Atalho de busca do Bing", true },
            new object[] { "Microsoft.GetHelp", "Obter Ajuda", "Atalho para o suporte da Microsoft", true },
            new object[] { "Microsoft.Getstarted", "Dicas", "Dicas do Windows", true },
            new object[] { "Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection", "Jogos de cartas com anúncios", true },
            new object[] { "Microsoft.MicrosoftOfficeHub", "Microsoft 365 (Office)", "Atalho que oferece a assinatura do Office", true },
            new object[] { "Microsoft.People", "Pessoas", "Contatos (app antigo)", true },
            new object[] { "Microsoft.WindowsFeedbackHub", "Hub de Comentários", "Envio de feedback para a Microsoft", true },
            new object[] { "Microsoft.WindowsMaps", "Mapas", "Mapas offline do Windows", true },
            new object[] { "Microsoft.ZuneVideo", "Filmes e TV", "Player e loja de filmes", true },
            new object[] { "Microsoft.MixedReality.Portal", "Realidade Misturada", "Portal para óculos de realidade virtual", true },
            new object[] { "Microsoft.Microsoft3DViewer", "Visualizador 3D", "Abre modelos 3D", true },
            new object[] { "Microsoft.Wallet", "Carteira", "Carteira digital (descontinuada)", true },
            new object[] { "Microsoft.OneConnect", "Planos Móveis", "Planos de dados para chip", true },
            new object[] { "Microsoft.PowerAutomateDesktop", "Power Automate", "Automação para empresas", true },
            new object[] { "Microsoft.549981C3F5F10", "Cortana", "Assistente de voz (descontinuada)", true },
            new object[] { "Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo online", true },
            new object[] { "Microsoft.Copilot", "Copilot (app)", "Assistente de IA da Microsoft", true },
            new object[] { "Microsoft.Windows.DevHome", "Dev Home", "Painel para programadores", true },
            new object[] { "CandyCrush", "Candy Crush", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "BubbleWitch", "Bubble Witch", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "MarchofEmpires", "March of Empires", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "TikTok", "TikTok", "Instalado sozinho pelo Windows", true },
            new object[] { "Microsoft.SkypeApp", "Skype", "Chamadas (descontinuado)", false },
            new object[] { "microsoft.windowscommunicationsapps", "Email e Calendário", "Apps antigos de e-mail", false },
            new object[] { "Microsoft.OutlookForWindows", "Outlook (novo)", "E-mail da Microsoft", false },
            new object[] { "MicrosoftTeams", "Teams (pessoal)", "Chat e chamadas da Microsoft", false },
            new object[] { "MSTeams", "Teams", "Chat e chamadas da Microsoft", false },
            new object[] { "Microsoft.Todos", "To Do", "Lista de tarefas", false },
            new object[] { "Microsoft.Office.OneNote", "OneNote (loja)", "Bloco de anotações", false },
            new object[] { "Microsoft.YourPhone", "Vincular ao Celular", "Liga o Windows ao celular", false },
            new object[] { "SpotifyAB.SpotifyMusic", "Spotify", "Instalado sozinho pelo Windows", false },
            new object[] { "Disney", "Disney+", "Instalado sozinho pelo Windows", false },
            new object[] { "PrimeVideo", "Prime Video", "Instalado sozinho pelo Windows", false },
            new object[] { "Facebook", "Facebook", "Instalado sozinho pelo Windows", false },
            new object[] { "Instagram", "Instagram", "Instalado sozinho pelo Windows", false },
        };

        public static List<AppInicio> Listar()
        {
            var r = new List<AppInicio>();
            // Nome|Pasta de cada app desta conta (sem frameworks e sem os que o Windows não deixa remover)
            string saida = Core.PS("Get-AppxPackage | Where-Object { -not $_.IsFramework -and -not $_.NonRemovable } | ForEach-Object { $_.Name + '|' + $_.InstallLocation }", 60000);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var linha in saida.Split('\n'))
            {
                var p = linha.Trim().Split('|');
                if (p.Length < 2 || p[0].Length == 0 || !vistos.Add(p[0])) continue;
                var d = Lista.FirstOrDefault(x => p[0].Equals((string)x[0], StringComparison.OrdinalIgnoreCase) || (!((string)x[0]).Contains(".") && p[0].IndexOf((string)x[0], StringComparison.OrdinalIgnoreCase) >= 0));
                if (d == null) continue;
                r.Add(new AppInicio { Nome = (string)d[1], Origem = (string)d[2], Comando = p[0], Exe = p[1], Sugerido = (bool)d[3], Botao = "Remover", Situacao = (bool)d[3] ? "Sugerido remover" : "Remova só se não usa", Icone = Logo(p[1]) });
            }
            if (saida.StartsWith("ERRO")) Core.Log("Debloat: não deu para listar os apps (" + saida.Trim() + ")");
            return r.OrderBy(a => a.Sugerido ? 0 : 1).ThenBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // logo do app pelo AppxManifest (o arquivo real tem sufixo de escala: StoreLogo.scale-100.png)
        static Bitmap Logo(string pasta)
        {
            try
            {
                string man = Path.Combine(pasta, "AppxManifest.xml");
                if (!File.Exists(man)) return null;
                var m = Regex.Match(File.ReadAllText(man), @"<Logo>([^<]+)</Logo>");
                if (!m.Success) return null;
                string rel = m.Groups[1].Value.Trim(), dir = Path.Combine(pasta, Path.GetDirectoryName(rel) ?? "");
                string nome = Path.GetFileNameWithoutExtension(rel), ext = Path.GetExtension(rel);
                if (!Directory.Exists(dir)) return null;
                string arq = File.Exists(Path.Combine(pasta, rel)) ? Path.Combine(pasta, rel)
                    : Directory.GetFiles(dir, nome + ".scale-*" + ext).OrderByDescending(f => f).FirstOrDefault()
                      ?? Directory.GetFiles(dir, nome + "*" + ext).FirstOrDefault();
                if (arq == null) return null;
                using (var b = new Bitmap(arq)) return new Bitmap(b); // copia para não prender o arquivo
            }
            catch { return null; }
        }

        // remove para esta conta (todas as versões do pacote) e confere se saiu mesmo
        public static bool Remover(AppInicio a)
        {
            if (Core.Simular) { Core.Log("[simulação] Debloat: removeria " + a.Nome + " (" + a.Comando + ")"); return true; }
            string n = a.Comando.Replace("'", "''");
            string s = Core.PS("Get-AppxPackage -Name '" + n + "' | Remove-AppxPackage -ErrorAction Continue; if (-not (Get-AppxPackage -Name '" + n + "')) { '<<REMOVIDO_OK>>' }", 180000);
            bool ok = s.Contains("<<REMOVIDO_OK>>");
            Core.Log("Debloat: " + a.Nome + (ok ? " removido" : " NÃO foi removido: " + s.Trim()));
            return ok;
        }
    }
}
