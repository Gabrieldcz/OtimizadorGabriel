// Debloat: o que vem de fábrica (Windows 10/11, fabricante do PC) ou entra sozinho e quase ninguém usa. Só aparece o que está instalado.
//   appx   = app da Microsoft Store: sai desta conta e a cópia que o Windows guarda para contas novas também; volta pela Store
//   comp   = componente antigo do Windows: volta pelo Windows Update
//   prog   = programa comum: quem remove é o desinstalador do próprio programa
//   copias = cópias guardadas de apps que esta conta não tem
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Diagnostics;
using Microsoft.Win32;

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
            new object[] { "Microsoft.GetHelp", "Obter Ajuda", "Os solucionadores de problemas do Windows 11 abrem por ele", false },
            new object[] { "Microsoft.Getstarted", "Dicas", "Dicas do Windows", true },
            new object[] { "Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection", "Jogos de cartas com anúncios", true },
            new object[] { "Microsoft.MicrosoftOfficeHub", "Microsoft 365 (Office)", "Atalho que oferece a assinatura do Office", true },
            new object[] { "Microsoft.People", "Pessoas", "Contatos (app antigo)", true },
            new object[] { "Microsoft.WindowsFeedbackHub", "Hub de Comentários", "Envio de feedback para a Microsoft", true },
            new object[] { "Microsoft.WindowsMaps", "Mapas", "Mapas offline (descontinuado, não funciona mais)", true },
            new object[] { "Microsoft.ZuneVideo", "Filmes e TV", Otim.Win10 ? "No Windows 10 é ele que abre os vídeos (MP4): só remova se tiver outro player, como o VLC" : "Player e loja de filmes", !Otim.Win10 },
            new object[] { "Microsoft.MixedReality.Portal", "Realidade Misturada", "Portal para óculos de realidade virtual", true },
            new object[] { "Microsoft.Microsoft3DViewer", "Visualizador 3D", "Abre modelos 3D", true },
            new object[] { "Microsoft.Wallet", "Carteira", "Carteira digital (descontinuada)", true },
            new object[] { "Microsoft.OneConnect", "Planos Móveis", "Planos de dados para chip", true },
            new object[] { "Microsoft.PowerAutomateDesktop", "Power Automate", "Automação para empresas", true },
            new object[] { "Microsoft.549981C3F5F10", "Cortana", "Assistente de voz (descontinuada)", true },
            new object[] { "Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo online", true },
            new object[] { "Microsoft.Copilot", "Copilot (app)", "Assistente de IA da Microsoft", true },
            new object[] { "Microsoft.Windows.DevHome", "Dev Home", "Painel para programadores (descontinuado)", true },
            new object[] { "Microsoft.Windows.Ai.Copilot.Provider", "Copilot (peça antiga)", "Sobra do Copilot embutido das primeiras versões do Windows 11", true },
            new object[] { "Microsoft.Windows.DevHomeGitHubExtension", "Dev Home (GitHub)", "Peça do Dev Home (descontinuado)", true },
            new object[] { "Microsoft.Windows.DevHomeAzureExtension", "Dev Home (Azure)", "Peça do Dev Home (descontinuado)", true },
            new object[] { "Microsoft.MSPaint", "Paint 3D", "Desenho em 3D (descontinuado). O Paint comum fica", true },
            new object[] { "Microsoft.Edge.GameAssist", "Edge Game Assist", "Navegador da Microsoft por cima do jogo", true },
            new object[] { "Microsoft.MicrosoftMahjong", "Mahjong", "Jogo da Microsoft com anúncios", true },
            new object[] { "Microsoft.MicrosoftSudoku", "Sudoku", "Jogo da Microsoft com anúncios", true },
            new object[] { "Microsoft.MicrosoftJigsaw", "Jigsaw", "Jogo da Microsoft com anúncios", true },
            new object[] { "Microsoft.CommsPhone", "Telefone", "Chamadas do Windows de celular (descontinuado)", true },
            new object[] { "Microsoft.ConnectivityStore", "Wi-Fi da Microsoft", "Venda de Wi-Fi (descontinuada)", true },
            new object[] { "Microsoft.WindowsReadingList", "Lista de Leitura", "App antigo (descontinuado)", true },
            new object[] { "CandyCrush", "Candy Crush", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "BubbleWitch", "Bubble Witch", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "king.com", "Jogo da King", "Jogo instalado sozinho pelo Windows", true },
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
            new object[] { "Disney.37853FC22B2CE", "Disney+", "Instalado sozinho pelo Windows", false },
            new object[] { "PrimeVideo", "Prime Video", "Instalado sozinho pelo Windows", false },
            new object[] { "Instagram", "Instagram", "Instalado sozinho pelo Windows", false }, // antes do Facebook: o pacote é Facebook.InstagramBeta
            new object[] { "FACEBOOK.317180B0BB486", "Messenger", "Instalado sozinho pelo Windows", false },
            new object[] { "Facebook", "Facebook", "Instalado sozinho pelo Windows", false },
            new object[] { "Microsoft.3DBuilder", "3D Builder", "Impressão 3D (descontinuado)", true },
            new object[] { "Microsoft.Print3D", "Print 3D", "Impressão 3D (descontinuado)", true },
            new object[] { "Microsoft.BingFoodAndDrink", "Receitas do MSN", "Descontinuado", true },
            new object[] { "Microsoft.BingHealthAndFitness", "Saúde do MSN", "Descontinuado", true },
            new object[] { "Microsoft.BingTravel", "Viagens do MSN", "Descontinuado", true },
            new object[] { "Microsoft.BingTranslator", "Tradutor", "Tradutor da Microsoft", false },
            new object[] { "Microsoft.Messaging", "Mensagens", "SMS pelo Windows (descontinuado)", true },
            new object[] { "Microsoft.NetworkSpeedTest", "Teste de Velocidade", "Teste de internet da Microsoft", true },
            new object[] { "Microsoft.Office.Sway", "Sway", "Apresentações online", true },
            new object[] { "Microsoft.Windows.AIHub", "AI Hub", "Vitrine de recursos de IA", true },
            new object[] { "Microsoft.M365Companions", "Acompanhantes do Microsoft 365", "Atalhos do Office na barra de tarefas", false },
            new object[] { "MicrosoftCorporationII.MicrosoftFamily", "Family Safety", "Controle dos pais", false },
            new object[] { "MicrosoftCorporationII.QuickAssist", "Assistência Rápida", "Ajuda remota da Microsoft", false },
            new object[] { "MicrosoftCorporationII.Windows365", "Windows 365", "PC na nuvem para empresas", false },
            new object[] { "Microsoft.PCManager", "PC Manager", "Limpeza da Microsoft", false },
            new object[] { "Microsoft.MicrosoftPCManager", "PC Manager", "Limpeza da Microsoft", false },
            new object[] { "Microsoft.MicrosoftPowerBIForWindows", "Power BI", "Relatórios para empresas", false },
            new object[] { "Microsoft.MicrosoftJournal", "Journal", "Anotações com caneta. Salve as suas antes", false },
            new object[] { "Microsoft.Whiteboard", "Whiteboard", "Quadro branco online", false },
            new object[] { "Microsoft.RemoteDesktop", "Área de Trabalho Remota (loja)", "Acesso a outros PCs", false },
            new object[] { "Microsoft.MicrosoftStickyNotes", "Notas Autoadesivas", "Lembretes na tela. Salve suas notas antes", false },
            new object[] { "Microsoft.WindowsAlarms", "Relógio", "Alarmes e cronômetro", false },
            new object[] { "Microsoft.WindowsSoundRecorder", "Gravador de Som", "Salve suas gravações antes", false },
            new object[] { "Microsoft.ZuneMusic", "Reprodutor Multimídia", "Toca músicas e vídeos", false },
            new object[] { "Microsoft.XboxApp", "Xbox (app antigo)", "Versão antiga do app Xbox", false },
            new object[] { "Microsoft.GamingApp", "Xbox", "Precisa dele quem joga pelo Game Pass", false },
            new object[] { "MicrosoftWindows.Client.WebExperience", "Widgets", "Painel de notícias e clima da barra de tarefas", false },
            new object[] { "Microsoft.WidgetsPlatformRuntime", "Motor dos Widgets", "Só serve para os Widgets", false },
            new object[] { "Microsoft.StartExperiencesApp", "Notícias dos Widgets", "Só serve para os Widgets", false },
            new object[] { "MicrosoftWindows.CrossDevice", "Celular no Explorador", "Faz parte do Vincular ao Celular", false },
            new object[] { "Netflix", "Netflix", "Instalado sozinho pelo Windows", false },
            new object[] { "LinkedIn", "LinkedIn", "Instalado sozinho pelo Windows", false },
            new object[] { "Amazon.com.Amazon", "Amazon", "Atalho da loja", true },
            new object[] { "HULUPLUS", "Hulu", "Instalado sozinho pelo Windows", true },
            new object[] { "iHeartRadio", "iHeartRadio", "Instalado sozinho pelo Windows", true },
            new object[] { "PandoraMediaInc", "Pandora", "Instalado sozinho pelo Windows", true },
            new object[] { "TuneInRadio", "TuneIn Radio", "Instalado sozinho pelo Windows", true },
            new object[] { "SlingTV", "Sling TV", "Instalado sozinho pelo Windows", true },
            new object[] { "Flipboard", "Flipboard", "Instalado sozinho pelo Windows", true },
            new object[] { "Duolingo", "Duolingo", "Instalado sozinho pelo Windows", false },
            new object[] { "AdobePhotoshopExpress", "Photoshop Express", "Instalado sozinho pelo Windows", false },
            new object[] { "AutodeskSketchBook", "SketchBook", "Instalado sozinho pelo Windows", false },
            new object[] { "PicsArt", "PicsArt", "Instalado sozinho pelo Windows", false },
            new object[] { "PolarrPhotoEditor", "Polarr", "Instalado sozinho pelo Windows", true },
            new object[] { "PhototasticCollage", "Phototastic Collage", "Instalado sozinho pelo Windows", true },
            new object[] { "ACGMediaPlayer", "ACG Player", "Instalado sozinho pelo Windows", true },
            new object[] { "DrawboardPDF", "Drawboard PDF", "Instalado sozinho pelo Windows", false },
            new object[] { "CyberLinkMediaSuite", "CyberLink Media Suite", "Vem de fábrica em alguns PCs", false },
            new object[] { "WinZipUniversal", "WinZip", "Versão de teste", true },
            new object[] { "OneCalendar", "One Calendar", "Instalado sozinho pelo Windows", false },
            new object[] { "NYTCrossword", "Palavras Cruzadas NYT", "Instalado sozinho pelo Windows", true },
            new object[] { "Asphalt8Airborne", "Asphalt 8", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "CaesarsSlots", "Caesars Slots", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "COOKINGFEVER", "Cooking Fever", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "FarmVille2", "FarmVille 2", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "HiddenCity", "Hidden City", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "RoyalRevolt", "Royal Revolt", "Jogo instalado sozinho pelo Windows", true },
            new object[] { "AD2F1837.HPJumpStarts", "HP JumpStart", "Propaganda da HP", true },
            new object[] { "AD2F1837.HPWelcome", "HP Welcome", "Boas-vindas da HP", true },
            new object[] { "AD2F1837.HPRegistration", "HP Registration", "Cadastro do produto", true },
            new object[] { "AD2F1837.HPConnectedMusic", "HP Connected Music", "App antigo da HP", true },
            new object[] { "AD2F1837.HPConnectedPhotopoweredbySnapfish", "HP Connected Photo", "App antigo da HP", true },
            new object[] { "AD2F1837.HPPrivacySettings", "HP Privacy Settings", "Opções de coleta de dados da HP", false },
            new object[] { "AD2F1837.HPQuickDrop", "HP QuickDrop", "Troca arquivos com o celular", false },
            new object[] { "AD2F1837.HPEasyClean", "HP Easy Clean", "Trava o teclado para limpar", false },
            new object[] { "AD2F1837.HPWorkWell", "HP WorkWell", "Lembretes de pausa", false },
            new object[] { "AD2F1837.myHP", "myHP", "Central da HP", false },
            new object[] { "AD2F1837.HPSupportAssistant", "HP Support Assistant", "Suporte e atualizações da HP", false },
            new object[] { "AD2F1837.HPAIExperienceCenter", "HP AI Experience Center", "Vitrine de IA da HP", false },
            new object[] { "DellInc.DellDigitalDelivery", "Dell Digital Delivery", "Baixa programas comprados com o PC", false },
            new object[] { "DellInc.DellMobileConnect", "Dell Mobile Connect", "Liga o PC ao celular", false },
            new object[] { "DellInc.DellSupportAssistforPCs", "Dell SupportAssist", "Suporte e atualizações da Dell", false },
            new object[] { "E0469640.SmartAppearance", "Lenovo Smart Appearance", "Efeitos de câmera", false },
            new object[] { "AcerIncorporated.AcerRegistration", "Acer Registration", "Cadastro do produto", true },
            new object[] { "B9ECED6F.Glidex", "ASUS GlideX", "Usa o celular como segunda tela", false },
            new object[] { "9426MICRO-STARINTERNATION.BusinessCenter", "MSI Business Center", "Central da MSI para empresas", false },
            new object[] { "SAMSUNGELECTRONICSCO.LTD.SamsungWelcome", "Samsung Welcome", "Boas-vindas da Samsung", true },
            new object[] { "SAMSUNGELECTRONICSCO.LTD.Bixby", "Bixby", "Assistente de voz da Samsung", false },
            new object[] { "SAMSUNGELECTRONICSCO.LTD.PENUP", "PENUP", "Rede social de desenhos", false },
            new object[] { "SAMSUNGELECTRONICSCO.LTD.SmartThingsWindows", "SmartThings", "Casa conectada da Samsung", false },
            new object[] { "SAMSUNGELECTRONICSCO.LTD.PCGallery", "Samsung Gallery", "Galeria de fotos", false },
            new object[] { "SAMSUNGELECTRONICSCoLtd.SamsungNotes", "Samsung Notes", "Anotações. Salve as suas antes", false },
            new object[] { "SAMSUNGELECTRONICSCoLtd.SamsungFlux", "Samsung Flow", "Liga o PC ao celular Samsung", false },
        };

        // só entram no "Remover sugeridos" se esta conta nunca abriu ou não abre há mais de 60 dias. Ficam de fora os que guardam coisa da pessoa só no PC (notas, gravações),
        // os que têm um papel no sistema (Obter Ajuda, player de vídeo, Xbox) e os que trabalham sem ninguém abrir (controle dos pais, atualizações do fabricante, efeitos de câmera)
        const int DIAS = 60;
        static readonly HashSet<string> SemUso = new HashSet<string>(("Microsoft.SkypeApp microsoft.windowscommunicationsapps Microsoft.OutlookForWindows MicrosoftTeams MSTeams Microsoft.Todos Microsoft.Office.OneNote Microsoft.YourPhone SpotifyAB.SpotifyMusic " +
            "Disney.37853FC22B2CE PrimeVideo Instagram FACEBOOK.317180B0BB486 Facebook Netflix LinkedIn Duolingo AdobePhotoshopExpress AutodeskSketchBook PicsArt DrawboardPDF CyberLinkMediaSuite OneCalendar Microsoft.BingTranslator Microsoft.M365Companions " +
            "MicrosoftCorporationII.QuickAssist MicrosoftCorporationII.Windows365 Microsoft.MicrosoftPowerBIForWindows Microsoft.Whiteboard Microsoft.RemoteDesktop Microsoft.WindowsAlarms Microsoft.XboxApp " +
            "AD2F1837.HPQuickDrop AD2F1837.HPEasyClean AD2F1837.HPWorkWell AD2F1837.myHP AD2F1837.HPAIExperienceCenter DellInc.DellMobileConnect B9ECED6F.Glidex 9426MICRO-STARINTERNATION.BusinessCenter " +
            "SAMSUNGELECTRONICSCO.LTD.Bixby SAMSUNGELECTRONICSCO.LTD.PENUP SAMSUNGELECTRONICSCO.LTD.SmartThingsWindows SAMSUNGELECTRONICSCoLtd.SamsungFlux").Split(' '), StringComparer.OrdinalIgnoreCase);
        static readonly string[] DOS_WIDGETS = { "MicrosoftWindows.Client.WebExperience", "Microsoft.WidgetsPlatformRuntime", "Microsoft.StartExperiencesApp" };

        // componente do Windows, nome, o que é, sugerido?
        static readonly object[][] Componentes = {
            new object[] { "App.StepsRecorder", "Gravador de Passos", "Grava passos para o suporte (descontinuado)", true },
            new object[] { "MathRecognizer", "Reconhecedor Matemático", "Lê contas escritas com caneta", true },
            new object[] { "Microsoft.Windows.WordPad", "WordPad", "Editor de texto (descontinuado)", false },
            new object[] { "Print.Fax.Scan", "Fax e Scanner do Windows", "Programa antigo de fax e digitalização", false },
            new object[] { "XPS.Viewer", "Visualizador XPS", "Abre arquivos .xps", false },
            new object[] { "Media.WindowsMediaPlayer", "Windows Media Player antigo", "Alguns jogos antigos usam este player para tocar vídeo", false },
        };

        // nome em Programas e Recursos (regex), o que é. Não entram no "Remover sugeridos", porque cada um abre a própria janela. A exceção é o OneDrive sem conta, que sai sem perguntar.
        static readonly string[][] Programas = {
            new[] { @"^McAfee\b(?! (Agent|Endpoint|DLP|Drive))", "Antivírus de teste. Sem ele, o Defender do Windows assume" },
            new[] { @"^Norton (360|Security|AntiVirus|Internet Security|Private Browser)", "Antivírus de teste. Sem ele, o Defender do Windows assume" },
            new[] { @"WildTangent|^WildGames", "Jogos de demonstração que vêm de fábrica" },
            new[] { @"^Booking\.com", "Atalho de propaganda" },
            new[] { @"^ExpressVPN", "VPN de teste que vem em alguns notebooks" },
            new[] { @"^Dropbox (\d+ ?GB|Promotion)", "Propaganda do Dropbox que vem de fábrica" },
            new[] { @"^App Explorer$|^Amazon Assistant", "Sugere apps e ofertas" },
            new[] { @"^SmartByte", "Controle de rede que vem em PCs da Dell" },
            new[] { @"^Lenovo Now|^Dell Customer Connect|^HP (JumpStart|Registration|Documentation)|^Acer (Jumpstart|Collection|Registration)|^ASUS GiftBox", "Propaganda ou cadastro do fabricante" },
            new[] { @"^Dell (Digital Delivery|SupportAssist$)|^HP Connection Optimizer", "Utilitário do fabricante que roda em segundo plano" },
            new[] { @"^Web Companion|^(Segurazo|SAntivirus)|^ByteFence|^(Reimage|Restoro|Fortect)\b|^PC App Store|^OneLaunch|^Wave Browser|^WebDiscover|^hao123|^Ask Toolbar|^Baidu (PC Faster|Antivirus)", "Costuma entrar junto com outros instaladores" },
            new[] { @"^Advanced SystemCare|^Driver Booster", "Roda em segundo plano e oferece versão paga" },
            new[] { @"^Adobe (Flash|Shockwave) Player|^QuickTime|^Microsoft Silverlight", "Descontinuado, sem correções de segurança" },
            new[] { @"^Warsaw\b", "Módulo de segurança do banco. O site do banco pode pedir para instalar de novo" },
            new[] { @"^Microsoft OneDrive$", "Nuvem da Microsoft. Confira antes se seus arquivos já sincronizaram" },
        };

        static string RemovidosArq { get { return Path.Combine(Core.Base, "apps-removidos.txt"); } }
        static readonly object trava = new object();
        static List<string> copias = new List<string>();

        static object[] Achar(string pacote)
        {
            return Lista.FirstOrDefault(x => pacote.Equals((string)x[0], StringComparison.OrdinalIgnoreCase)) ??
                   Lista.FirstOrDefault(x => (!((string)x[0]).Contains(".") || (string)x[0] == "king.com") && pacote.IndexOf((string)x[0], StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // quando cada app da Loja foi aberto pela última vez nesta conta (o Windows anota para a lista de mais usados). null = o Windows está proibido de anotar, ou anotou pouco: aí não dá para saber
        internal static Dictionary<string, DateTime> Aberturas()
        {
            try
            {
                using (var a = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) if (a != null && Convert.ToString(a.GetValue("Start_TrackProgs")) == "0") return null;
                var r = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); int datas = 0;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count"))
                {
                    if (k == null) return null;
                    foreach (var n in k.GetValueNames())
                    {
                        var d = k.GetValue(n) as byte[]; if (d == null || d.Length < 68) continue; long f = BitConverter.ToInt64(d, 60); if (f <= 0) continue; datas++;
                        string nome = new string(n.Select(c => c >= 'a' && c <= 'z' ? (char)((c - 'a' + 13) % 26 + 'a') : c >= 'A' && c <= 'Z' ? (char)((c - 'A' + 13) % 26 + 'A') : c).ToArray()); int e = nome.IndexOf('!'); if (e < 1) continue; // os nomes ficam em ROT13: família!aplicativo
                        DateTime q = DateTime.FromFileTime(f), v; nome = nome.Substring(0, e); if (!r.TryGetValue(nome, out v) || q > v) r[nome] = q;
                    }
                }
                return datas < 15 ? null : r;
            }
            catch { return null; }
        }
        // o Windows já nasce com alguns apps anotados no dia da instalação, sem ninguém ter aberto
        static DateTime Instalado() { try { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToInt64(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallDate", 0))).ToLocalTime(); } catch { return DateTime.MinValue; } }
        // sugerir ou não, e por quê
        internal static bool Sugerir(object[] d, string familia, Dictionary<string, DateTime> abertos, DateTime instalado, bool semWidgets, out string motivo)
        {
            motivo = null; bool deFabrica = (bool)d[3], pouco = SemUso.Contains((string)d[0]);
            if (DOS_WIDGETS.Contains((string)d[0])) { if (semWidgets) motivo = "Os Widgets estão desligados"; return semWidgets; }
            if ((!deFabrica && !pouco) || abertos == null) return deFabrica;
            DateTime q; bool abriu = abertos.TryGetValue(familia ?? "", out q) && q > instalado.AddDays(1);
            if (abriu && q > DateTime.Now.AddDays(-DIAS)) { motivo = "Aberto em " + q.ToString("dd/MM"); return false; }
            if (!deFabrica) motivo = abriu ? "Sem uso desde " + q.ToString("dd/MM/yyyy") : "Nunca aberto"; return true;
        }
        static bool SemWidgets() { try { return Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", null)) == "0" || Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarDa", null)) == "0"; } catch { return false; } }

        public static List<AppInicio> Listar()
        {
            var r = new List<AppInicio>(); var abertos = Aberturas(); var instalado = Instalado(); bool semWidgets = SemWidgets(), celularSai = true;
            // A|Nome|Pasta|Família de cada app desta conta (sem frameworks e sem os que o Windows não deixa remover)
            // T|Nome de todos, para não confundir "não removível" com "já removido"; P|Nome das cópias guardadas para contas novas
            string saida = Core.PS("Get-AppxPackage | ForEach-Object { 'T|' + $_.Name; if (-not $_.IsFramework -and -not $_.NonRemovable) { 'A|' + $_.Name + '|' + $_.InstallLocation + '|' + $_.PackageFamilyName } }\n" +
                "try { Get-AppxProvisionedPackage -Online -ErrorAction Stop | ForEach-Object { 'P|' + $_.DisplayName } } catch { }", 90000);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var tem = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var guardados = new List<string>();
            if (!saida.StartsWith("ERRO") && saida.Contains("T|")) temLoja = Regex.IsMatch(saida, @"(?m)^T\|Microsoft\.WindowsStore\s*$");
            foreach (var linha in saida.Split('\n'))
            {
                var p = linha.Trim().Split('|');
                if (p.Length == 2 && p[0] == "T") tem.Add(p[1]);
                if (p.Length == 2 && p[0] == "P") guardados.Add(p[1]);
                if (p.Length < 4 || p[0] != "A" || !vistos.Add(p[1])) continue;
                var d = Achar(p[1]);
                if (d == null) continue; string motivo; bool sug = Sugerir(d, p[3], abertos, instalado, semWidgets, out motivo); if ((string)d[0] == "Microsoft.YourPhone") celularSai = sug;
                var it = Item("appx:" + p[1], (string)d[1], (string)d[2], sug, p[3], Logo(p[2])); if (motivo != null && it.Situacao != "Sem loja: não volta") it.Situacao = motivo; r.Add(it);
            }
            // só serve para o Vincular ao Celular: sai junto com ele, ou sozinho se ele já não está
            foreach (var x in r) if (x.Comando == "appx:MicrosoftWindows.CrossDevice" && celularSai) { x.Sugerido = true; x.Situacao = "Sem uso sem o Vincular ao Celular"; }
            bool leu = tem.Count > 0 && !saida.StartsWith("ERRO");
            if (!leu) Core.Log("Debloat: não deu para listar os apps (" + saida.Trim() + ")");
            copias = !leu ? new List<string>() : guardados.Where(g => !tem.Contains(g) && Achar(g) != null && ((bool)Achar(g)[3] || SemUso.Contains((string)Achar(g)[0]))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (copias.Count > 0) r.Add(Item("copias:", "Cópias de apps que esta conta não tem", copias.Count + (copias.Count == 1 ? " guardada" : " guardadas") + " pelo Windows para contas novas", true, null, null));
            foreach (var c in Componentes) if (TemComponente((string)c[0])) r.Add(Item("comp:" + c[0], (string)c[1], (string)c[2], (bool)c[3], null, null));
            LerProgramas(r);
            var agora = new HashSet<string>(r.Select(a => a.Comando), StringComparer.OrdinalIgnoreCase);
            foreach (var l in LerRemovidos())
            {
                var p = l.Split('|');
                if (p.Length < 4 || agora.Contains(p[0]) || (p[0].StartsWith("appx:") && tem.Contains(p[0].Substring(5)))) continue;
                var a = Item(p[0], p[2], p[3], false, p[1], null); Removido(a); r.Add(a);
            }
            return r.OrderBy(a => a.Feito ? 2 : a.Sugerido ? 0 : 1).ThenBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // Windows sem Microsoft Store (10 LTSC, ou a Loja foi removida): app removido não tem como voltar
        // lido da própria lista de apps (Get-AppxPackage); sem conseguir ler, supõe que tem (não tira o botão de quem tem a Loja)
        static bool? temLoja;
        internal static bool TemLoja { get { return temLoja ?? true; } }

        static AppInicio Item(string id, string nome, string oque, bool sugerido, string familia, Bitmap icone)
        {
            return new AppInicio { Nome = nome, Origem = oque, Comando = id, Empresa = familia, Sugerido = sugerido, Botao = id.StartsWith("prog:") ? "Desinstalar" : "Remover", Situacao = (id.StartsWith("appx:") && !TemLoja ? "Sem loja: não volta" : (oque ?? "").IndexOf("descontinuad", StringComparison.OrdinalIgnoreCase) >= 0 ? "Pode não voltar" : sugerido ? "Remoção sugerida" : "Remova só se não usar"), Icone = icone };
        }

        // depois de remover: o que tem como voltar ganha o botão Reinstalar
        public static void Removido(AppInicio a)
        {
            a.Feito = true; a.Situacao = "Removido";
            a.Botao = a.Comando.StartsWith("comp:") || (a.Comando.StartsWith("appx:") && !string.IsNullOrEmpty(a.Empresa) && TemLoja) ? "Reinstalar" : null;
        }

        public static string NomesCopias() { return string.Join(", ", copias.Select(c => (string)Achar(c)[1]).Distinct()); }
        static string[] LerRemovidos() { lock (trava) { try { return File.Exists(RemovidosArq) ? File.ReadAllLines(RemovidosArq) : new string[0]; } catch { return new string[0]; } } }
        static void Anotar(AppInicio a, bool saiu)
        {
            if (!a.Comando.StartsWith("appx:") && !a.Comando.StartsWith("comp:")) return;
            lock (trava)
            {
                try
                {
                    var l = LerRemovidos().Where(x => !x.StartsWith(a.Comando + "|", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (saiu) l.Add(a.Comando + "|" + a.Empresa + "|" + a.Nome + "|" + a.Origem);
                    File.WriteAllLines(RemovidosArq, l);
                }
                catch (Exception e) { Core.Log("Debloat: não anotou " + a.Nome + " (" + e.Message + ")"); }
            }
        }

        // o registro responde na hora; perguntar ao DISM a cada abertura levaria segundos
        static bool TemComponente(string nome)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\CapabilityIndex\" + nome)) return k != null;
            }
            catch { return false; }
        }

        const string UNINST = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        static void LerProgramas(List<AppInicio> r)
        {
            var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var onde in new[] { "HKLM64", "HKLM32", "HKCU" })
                try
                {
                    using (var b = Raiz(onde)) using (var k = b.OpenSubKey(UNINST))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                            using (var s = k.OpenSubKey(sub))
                            {
                                if (s == null) continue;
                                string nome = Convert.ToString(s.GetValue("DisplayName")).Trim(), cmd = Convert.ToString(s.GetValue("UninstallString"));
                                if (nome.Length == 0 || string.IsNullOrWhiteSpace(cmd) || Convert.ToString(s.GetValue("SystemComponent")) == "1") continue;
                                var d = Programas.FirstOrDefault(x => Regex.IsMatch(nome, x[0], RegexOptions.IgnoreCase));
                                bool nuvem = nome == ONEDRIVE; if (d == null || (nuvem && (OneDrivePreso = PastasNoOneDrive())) || !nomes.Add(nome)) continue;
                                string exe = Inicializacao.ExeDoComando(cmd); Bitmap ic = null;
                                try { if (File.Exists(exe)) using (var i = Icon.ExtractAssociatedIcon(exe)) ic = i.ToBitmap(); } catch { }
                                bool livre = nuvem && !ContaNoOneDrive(); var it = Item("prog:" + onde + "|" + sub, nome, livre ? "Nuvem da Microsoft, sem nenhuma conta ligada neste PC" : d[1], livre, null, ic);
                                if (nuvem) it.Situacao = livre ? "Sem conta ligada" : "Tem conta ligada"; r.Add(it);
                            }
                    }
                }
                catch (Exception e) { Core.Log("Debloat: não leu os programas de " + onde + " (" + e.Message + ")"); }
        }
        static RegistryKey Raiz(string onde)
        {
            return RegistryKey.OpenBaseKey(onde == "HKCU" ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, onde == "HKLM32" ? RegistryView.Registry32 : RegistryView.Registry64);
        }
        public const string ONEDRIVE = "Microsoft OneDrive";
        // o OneDrive está instalado, mas não dá para oferecer: a tela diz por quê
        public static bool OneDrivePreso;
        // alguém entrou com uma conta no OneDrive (qualquer conta do Windows aberta agora)
        static bool ContaNoOneDrive()
        {
            try
            {
                foreach (var conta in Registry.Users.GetSubKeyNames())
                    using (var k = Registry.Users.OpenSubKey(conta + @"\Software\Microsoft\OneDrive\Accounts"))
                        if (k != null) foreach (var n in k.GetSubKeyNames()) using (var c = k.OpenSubKey(n)) if (c != null && (Convert.ToString(c.GetValue("UserFolder")) != "" || Convert.ToString(c.GetValue("UserEmail")) != "")) return true;
                return false;
            }
            catch { return true; } // sem conseguir ler, supõe que está em uso
        }
        // Área de Trabalho, Documentos ou Imagens dentro do OneDrive: desinstalar deixaria a pessoa sem achar os arquivos. Aí nem oferece.
        static bool PastasNoOneDrive()
        {
            foreach (var f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures })
                if (Environment.GetFolderPath(f).IndexOf(@"\OneDrive", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            // a desinstalação vale para o PC todo: olha também as outras contas abertas
            foreach (var conta in Registry.Users.GetSubKeyNames())
                try
                {
                    using (var k = Registry.Users.OpenSubKey(conta + @"\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"))
                        if (k != null && new[] { "Desktop", "Personal", "My Pictures" }.Any(n => Convert.ToString(k.GetValue(n)).IndexOf(@"\OneDrive", StringComparison.OrdinalIgnoreCase) >= 0)) return true;
                }
                catch { }
            return false;
        }

        static string ComandoDesinstalar(AppInicio a)
        {
            var p = a.Comando.Substring(5).Split(new[] { '|' }, 2);
            using (var b = Raiz(p[0])) using (var k = b.OpenSubKey(UNINST + "\\" + p[1])) return k == null ? null : Convert.ToString(k.GetValue("UninstallString"));
        }
        public static bool EhPrograma(AppInicio a) { return a.Comando.StartsWith("prog:"); }
        public static bool ProgramaSaiu(AppInicio a) { try { return string.IsNullOrWhiteSpace(ComandoDesinstalar(a)); } catch { return false; } }

        // separa o programa dos argumentos; no MSI, "/I{código}" abre a manutenção: o que remove é "/X{código}"
        internal static string[] Partes(string cmd)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            string exe = Inicializacao.ExeDoComando(cmd);
            // sem aspas: "C:\Program Files\X\desinstala.cmd /s" só se resolve vendo até onde existe um arquivo
            if (!cmd.StartsWith("\"") && !File.Exists(exe))
                for (int i = cmd.IndexOf(' '); ; i = cmd.IndexOf(' ', i + 1))
                {
                    string t = i < 0 ? cmd : cmd.Substring(0, i);
                    if (Regex.IsMatch(t, @"\.(exe|cmd|bat|com)$", RegexOptions.IgnoreCase) && File.Exists(t)) { exe = t; break; }
                    if (i < 0) break;
                }
            string resto = cmd.Substring(Math.Min(cmd.Length, exe.Length + (cmd.StartsWith("\"") ? 2 : 0))).Trim();
            if (exe.IndexOf('\\') < 0)
            {
                string sis = Path.Combine(Environment.SystemDirectory, exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe : exe + ".exe");
                if (File.Exists(sis)) exe = sis; // "rundll32.exe ..." sem a pasta
            }
            if (Regex.IsMatch(Path.GetFileName(exe), @"^msiexec(\.exe)?$", RegexOptions.IgnoreCase))
            {
                exe = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
                resto = Regex.Replace(resto, @"^/I\s*(?=\{)", "/X", RegexOptions.IgnoreCase);
            }
            return new[] { exe, resto };
        }

        public static bool AbrirDesinstalador(AppInicio a)
        {
            try
            {
                string cmd = ComandoDesinstalar(a);
                if (string.IsNullOrWhiteSpace(cmd)) return false;
                var p = Partes(cmd);
                if (Core.Simular) { Core.Log("[simulação] Debloat: abriria o desinstalador de " + a.Nome); return true; }
                if (!File.Exists(p[0])) { Core.Log("Debloat: o desinstalador de " + a.Nome + " não existe mais (" + p[0] + ")"); return false; }
                if (a.Comando.StartsWith("prog:HKCU"))
                {
                    // instalado só para esta conta: abre pelo Explorer, sem passar a permissão de administrador deste app
                    string lnk = Path.Combine(Core.Base, "desinstalar.lnk");
                    var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
                    object at = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                    at.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, at, new object[] { p[0] });
                    at.GetType().InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, at, new object[] { p[1] });
                    at.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, at, null);
                    using (Process.Start("explorer.exe", "\"" + lnk + "\"")) { }
                }
                else using (Process.Start(new ProcessStartInfo(p[0], p[1]) { UseShellExecute = true })) { }
                Core.Log("Debloat: desinstalador de " + a.Nome + " aberto");
                return true;
            }
            catch (Exception e) { Core.Log("Debloat: não abriu o desinstalador de " + a.Nome + " (" + e.Message + ")"); return false; }
        }

        // logo do app pelo AppxManifest (o arquivo real tem sufixo de escala: StoreLogo.scale-100.png)
        internal static Bitmap Logo(string pasta)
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

        // remove e confere se saiu mesmo
        public static bool Remover(AppInicio a)
        {
            if (Core.Simular) { Core.Log("[simulação] Debloat: removeria " + a.Nome + " (" + a.Comando + ")"); return true; }
            if (EhPrograma(a)) // só o OneDrive sem conta chega aqui: o desinstalador dele não pergunta nada
            {
                if (a.Nome != ONEDRIVE || !AbrirDesinstalador(a)) return false;
                for (int i = 0; i < 90 && !ProgramaSaiu(a); i++) System.Threading.Thread.Sleep(1000);
                bool saiu = ProgramaSaiu(a); Core.Log("Debloat: " + a.Nome + (saiu ? " desinstalado" : " NÃO saiu em 90 s")); return saiu;
            }
            string s, n = a.Comando.Substring(a.Comando.IndexOf(':') + 1).Replace("'", "''");
            if (a.Comando.StartsWith("copias:"))
                s = Core.PS("$n = @(" + string.Join(",", copias.Select(c => "'" + c.Replace("'", "''") + "'")) + ")\n" +
                    "Get-AppxProvisionedPackage -Online | Where-Object { $n -contains $_.DisplayName } | Remove-AppxProvisionedPackage -Online -ErrorAction Continue | Out-Null\n" +
                    "try { $f = @(Get-AppxProvisionedPackage -Online -ErrorAction Stop | Where-Object { $n -contains $_.DisplayName }); if ($f.Count -eq 0) { '<<REMOVIDO_OK>>' } } catch { \"$_\" }", 600000);
            else if (a.Comando.StartsWith("comp:"))
                s = Core.PS("Get-WindowsCapability -Online -Name '" + n + "*' | Where-Object State -eq 'Installed' | Remove-WindowsCapability -Online -ErrorAction Continue | Out-Null\n" +
                    "$d = @(Get-WindowsCapability -Online -Name '" + n + "*'); if ($d.Count -gt 0 -and -not ($d | Where-Object State -eq 'Installed')) { '<<REMOVIDO_OK>>' }", 600000);
            else
                // a cópia guardada sai junto: sem isso o app pode voltar numa atualização grande do Windows ou numa conta nova
                s = Core.PS("Get-AppxPackage -Name '" + n + "' | Remove-AppxPackage -ErrorAction Continue\nif (-not (Get-AppxPackage -Name '" + n + "')) { '<<REMOVIDO_OK>>'\n" +
                    "try { Get-AppxProvisionedPackage -Online -ErrorAction Stop | Where-Object DisplayName -eq '" + n + "' | Remove-AppxProvisionedPackage -Online -ErrorAction Stop | Out-Null } catch { \"<<COPIA_FICOU>> $_\" } }", 300000);
            bool ok = s.Contains("<<REMOVIDO_OK>>");
            Core.Log("Debloat: " + a.Nome + (ok ? " removido" : " NÃO foi removido: " + s.Trim()) + (ok && s.Contains("<<COPIA_FICOU>>") ? " (a cópia para contas novas ficou: " + s.Trim() + ")" : ""));
            if (ok) Anotar(a, true);
            return ok;
        }

        // app: abre a página dele na Microsoft Store (true = abriu). Componente: instala de novo pelo Windows Update.
        public static bool Reinstalar(AppInicio a)
        {
            if (Core.Simular) { Core.Log("[simulação] Debloat: reinstalaria " + a.Nome); return true; }
            if (a.Comando.StartsWith("appx:"))
            {
                try { using (Process.Start("explorer.exe", "\"ms-windows-store://pdp/?PFN=" + Uri.EscapeDataString(a.Empresa) + "\"")) { } return true; }
                catch (Exception e) { Core.Log("Debloat: não abriu a Microsoft Store (" + e.Message + ")"); return false; }
            }
            string n = a.Comando.Substring(5).Replace("'", "''");
            string s = Core.PS("Get-WindowsCapability -Online -Name '" + n + "*' | Where-Object State -ne 'Installed' | Add-WindowsCapability -Online -ErrorAction Continue | Out-Null\n" +
                "if (Get-WindowsCapability -Online -Name '" + n + "*' | Where-Object { $_.State -eq 'Installed' -or $_.State -eq 'InstallPending' }) { '<<VOLTOU_OK>>' }", 900000);
            bool ok = s.Contains("<<VOLTOU_OK>>");
            Core.Log("Debloat: " + a.Nome + (ok ? " reinstalado" : " NÃO foi reinstalado: " + s.Trim()));
            if (ok) Anotar(a, false);
            return ok;
        }
    }
}
