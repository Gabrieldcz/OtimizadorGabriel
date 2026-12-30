// Programas que abrem sozinhos com o Windows: lista e liga/desliga do mesmo jeito que o Gerenciador de Tarefas
// (chaves StartupApproved). Nada é apagado: o item continua no lugar e pode ser religado aqui ou no Gerenciador.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace REIOtimizador
{
    public class AppInicio
    {
        public string Nome, Comando, Exe, Empresa, Origem;
        public bool Loja; // app da Microsoft Store: liga e desliga pelo State da tarefa dele, não pelo StartupApproved
        public RegistryHive HiveAprov; public string ChaveAprov, ValorAprov;
        public bool Ligado;
        public double Cpu = -1, MB; public DateTime Medido; // quanto pesou na última vez que o Windows mediu a inicialização (-1 = sem medição)
        public Bitmap Icone;
        // modo botão (página Apps do Windows): Botao = texto do botão (null = sem botão), Situacao = texto ao lado
        public string Botao, Situacao; public bool Sugerido, Feito;
    }

    public static class Inicializacao
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string APROV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static List<AppInicio> Listar()
        {
            var lista = new List<AppInicio>();
            LerRun(lista, RegistryHive.CurrentUser, RegistryView.Registry64, "Run", "deste usuário");
            LerRun(lista, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", "de todos os usuários");
            LerRun(lista, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", "de todos os usuários (32 bits)");
            LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, "pasta Inicializar deste usuário");
            LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, "pasta Inicializar de todos");
            foreach (var a in lista) Completar(a);
            LerLoja(lista);
            try
            {
                string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value, dir = Path.Combine(Environment.SystemDirectory, @"WDI\LogFiles\StartupInfo");
                var f = !Directory.Exists(dir) ? null : new DirectoryInfo(dir).GetFiles(sid + "_StartupInfo*.xml").OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
                // mais velha que um mês já não diz nada sobre os programas de hoje
                if (f != null && f.LastWriteTime > DateTime.Now.AddDays(-30)) Pesar(lista, File.ReadAllText(f.FullName), f.LastWriteTime);
            }
            catch (Exception e) { Core.Log("Inicialização: sem a medição do Windows (" + e.Message + ")"); }
            return lista.OrderByDescending(a => Math.Round(a.Cpu)).ThenBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // O Windows mede sozinho quanto cada programa gasta nos primeiros 90 s depois de entrar (é de onde o Gerenciador de Tarefas tira o "impacto").
        // Um programa abre vários processos: soma o que ele abriu e os filhos, netos...
        internal static void Pesar(List<AppInicio> lista, string xml, DateTime quando)
        {
            var d = new System.Xml.XmlDocument { XmlResolver = null }; d.LoadXml(xml.TrimStart('\uFEFF'));
            var ps = d.SelectNodes("/StartupData/Process").Cast<System.Xml.XmlElement>().Select(e => new
            {
                Exe = e.GetAttribute("Name"), Pid = e.GetAttribute("PID"), Pai = Filho(e, "ParentPID"),
                Cpu = Num(Filho(e, "CpuUsage")) / 1e6, MB = Num(Filho(e, "DiskUsage")) / 1048576
            }).ToList();
            foreach (var a in lista)
            {
                var meus = new HashSet<string>(ps.Where(p => string.Equals(p.Exe, a.Exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Pid));
                if (meus.Count == 0) continue;
                for (int antes = 0; antes != meus.Count;) { antes = meus.Count; foreach (var p in ps) if (meus.Contains(p.Pai)) meus.Add(p.Pid); }
                a.Cpu = ps.Where(p => meus.Contains(p.Pid)).Sum(p => p.Cpu); a.MB = ps.Where(p => meus.Contains(p.Pid)).Sum(p => p.MB); a.Medido = quando;
            }
        }
        static string Filho(System.Xml.XmlElement e, string nome) { var x = e[nome]; return x == null ? "" : x.InnerText; }
        static double Num(string s) { double v; return double.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }
        public static string Peso(AppInicio a)
        {
            if (a.Cpu < 0) return null;
            return "ao ligar o PC, gastou " + (a.Cpu < 0.1 ? "quase nada" : a.Cpu.ToString("0.0") + " s de processador") + (a.MB >= 1 ? " e leu/gravou " + a.MB.ToString("0") + " MB" : "") + " (medido pelo Windows em " + a.Medido.ToString("dd/MM") + ")";
        }

        static void LerRun(List<AppInicio> lista, RegistryHive hive, RegistryView vista, string aprov, string origem)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, vista))
                using (var k = b.OpenSubKey(RUN))
                {
                    if (k == null) return;
                    foreach (var n in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        string cmd = Convert.ToString(k.GetValue(n));
                        if (string.IsNullOrWhiteSpace(cmd)) continue;
                        lista.Add(new AppInicio { Nome = n, Comando = cmd, Exe = ExeDoComando(cmd), Origem = origem, HiveAprov = hive, ChaveAprov = APROV + aprov, ValorAprov = n });
                    }
                }
            }
            catch (Exception e) { Core.Log("Inicialização: não leu " + hive + " Run (" + e.Message + ")"); }
        }

        // Apps da Store (WhatsApp, Teams, Spotify...) não ficam no Run nem na pasta Inicializar: cada um declara uma tarefa e o Windows guarda o estado aqui.
        // 0 = nunca ligou, 1 = a pessoa desligou, 2 = liga com o Windows; 3 e 4 são da empresa (política) e não se mexe. Só aparecem 1 e 2
        const string LOJA = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\";
        static void LerLoja(List<AppInicio> lista)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64))
                using (var dados = b.OpenSubKey(LOJA + "SystemAppData")) using (var pacotes = b.OpenSubKey(LOJA + @"Repository\Packages"))
                {
                    if (dados == null || pacotes == null) return;
                    var cheios = pacotes.GetSubKeyNames();
                    foreach (var fam in dados.GetSubKeyNames())
                        try
                        {
                            using (var k = dados.OpenSubKey(fam))
                                foreach (var t in k.GetSubKeyNames())
                                    using (var kt = k.OpenSubKey(t))
                                    {
                                        object st = kt.GetValue("State"); if (!(st is int) || ((int)st != 1 && (int)st != 2)) continue;
                                        var a = DaLoja(cheios, pacotes, fam, t); if (a == null) continue; // desinstalado: o estado fica para trás
                                        a.Loja = true; a.Ligado = (int)st == 2; a.Origem = "app da Microsoft Store"; a.HiveAprov = RegistryHive.CurrentUser; a.ChaveAprov = LOJA + @"SystemAppData\" + fam + "\\" + t; a.ValorAprov = "State"; lista.Add(a);
                                    }
                        }
                        catch (Exception e) { Core.Log("Inicialização: não leu " + fam + " (" + e.Message + ")"); }
                }
            }
            catch (Exception e) { Core.Log("Inicialização: não leu os apps da Store (" + e.Message + ")"); }
        }
        static AppInicio DaLoja(string[] cheios, RegistryKey pacotes, string fam, string tarefa)
        {
            int u = fam.LastIndexOf('_'); if (u < 1) return null;
            foreach (var c in cheios.Where(x => x.StartsWith(fam.Substring(0, u) + "_", StringComparison.OrdinalIgnoreCase) && x.EndsWith("_" + fam.Substring(u + 1), StringComparison.OrdinalIgnoreCase)))
                using (var k = pacotes.OpenSubKey(c))
                {
                    string raiz = Convert.ToString(k.GetValue("PackageRootFolder")), man = Path.Combine(raiz ?? "", "AppxManifest.xml"); if (string.IsNullOrEmpty(raiz) || !File.Exists(man)) continue;
                    var d = new System.Xml.XmlDocument { XmlResolver = null }; d.Load(man);
                    var el = d.SelectNodes("//*[local-name()='StartupTask']").Cast<System.Xml.XmlElement>().FirstOrDefault(e => e.GetAttribute("TaskId").Equals(tarefa, StringComparison.OrdinalIgnoreCase)); if (el == null) continue;
                    var pai = (System.Xml.XmlElement)el.ParentNode; var app = el.SelectSingleNode("ancestor::*[local-name()='Application']") as System.Xml.XmlElement; var pub = d.SelectSingleNode("//*[local-name()='PublisherDisplayName']"); var disp = d.SelectSingleNode("//*[local-name()='Properties']/*[local-name()='DisplayName']");
                    string exe = pai.GetAttribute("Executable"); if (exe == "" && app != null) exe = app.GetAttribute("Executable");
                    string nome = Recurso(el.GetAttribute("DisplayName"), c) ?? Recurso(disp == null ? "" : disp.InnerText, c) ?? fam.Substring(0, u), emp = Recurso(pub == null ? "" : pub.InnerText, c);
                    var a = new AppInicio { Nome = nome, Comando = "loja:" + fam, Exe = Path.Combine(raiz, exe), Empresa = emp };
                    try { a.Icone = Debloat.Logo(raiz); } catch { }
                    return a;
                }
            return null;
        }
        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SHLoadIndirectString(string origem, System.Text.StringBuilder saida, int tam, IntPtr r);
        // "ms-resource:NomeDoApp" é um texto que fica no pacote, no idioma do Windows
        static string Recurso(string s, string pacote)
        {
            s = (s ?? "").Trim(); if (s == "") return null; if (!s.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase)) return s;
            string r = s.Substring(12), nome = pacote.Split('_')[0]; var sb = new System.Text.StringBuilder(512);
            foreach (var x in r.StartsWith("//") ? new[] { r } : r.StartsWith("/") ? new[] { "//" + nome + r } : new[] { "//" + nome + "/Resources/" + r, "//" + nome + "/" + r })
                if (SHLoadIndirectString("@{" + pacote + "?ms-resource:" + x + "}", sb, sb.Capacity, IntPtr.Zero) == 0 && sb.Length > 0) return sb.ToString();
            return null;
        }

        static void LerPasta(List<AppInicio> lista, string pasta, RegistryHive hive, string origem)
        {
            try
            {
                if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta)) return;
                foreach (var f in Directory.GetFiles(pasta))
                {
                    string nomeArq = Path.GetFileName(f);
                    if (nomeArq.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    string alvo = f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? AlvoAtalho(f) : f;
                    lista.Add(new AppInicio { Nome = Path.GetFileNameWithoutExtension(f), Comando = alvo ?? f, Exe = alvo ?? f, Origem = origem, HiveAprov = hive, ChaveAprov = APROV + "StartupFolder", ValorAprov = nomeArq });
                }
            }
            catch (Exception e) { Core.Log("Inicialização: não leu a pasta " + pasta + " (" + e.Message + ")"); }
        }

        // "C:\x\app.exe" --min   ou   C:\x\app.exe -b   ->  C:\x\app.exe
        public static string ExeDoComando(string cmd)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\"")) { int f = cmd.IndexOf('"', 1); return f > 1 ? cmd.Substring(1, f - 1) : cmd.Trim('"'); }
            int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return i > 0 ? cmd.Substring(0, i + 4) : cmd.Split(' ')[0];
        }

        // destino de um atalho .lnk (pelo próprio Windows Script Host, sem referência extra)
        static string AlvoAtalho(string lnk)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object sh = Activator.CreateInstance(t);
                object at = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                string alvo = (string)at.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, at, null);
                return string.IsNullOrEmpty(alvo) ? null : alvo;
            }
            catch { return null; }
        }

        static void Completar(AppInicio a)
        {
            a.Ligado = true;
            try
            {
                using (var b = RegistryKey.OpenBaseKey(a.HiveAprov, RegistryView.Registry64))
                using (var k = b.OpenSubKey(a.ChaveAprov))
                {
                    var v = k == null ? null : k.GetValue(a.ValorAprov) as byte[];
                    if (v != null && v.Length > 0) a.Ligado = (v[0] & 1) == 0; // 02/06 = ligado, 03/07 = desligado (igual ao Gerenciador de Tarefas)
                }
            }
            catch { }
            try
            {
                if (File.Exists(a.Exe))
                {
                    var fv = FileVersionInfo.GetVersionInfo(a.Exe);
                    a.Empresa = string.IsNullOrWhiteSpace(fv.CompanyName) ? null : fv.CompanyName.Trim();
                    using (var ic = Icon.ExtractAssociatedIcon(a.Exe)) a.Icone = ic.ToBitmap();
                }
            }
            catch { }
        }

        // Launchers e programas que não precisam ficar abertos desde o boot (cada um abre sozinho quando a pessoa usa).
        // Fora de propósito: nuvem (pararia de sincronizar), antivírus, Discord, drivers, mouse/teclado e o Afterburner.
        // A Steam também fica: sem abrir com o PC ela não atualiza os jogos e parece que foi desinstalada (aconteceu na 5.9). Quem quiser tira na página Inicialização.
        static readonly string[] SO_QUANDO_USAR = { "epicgameslauncher.exe", "eadesktop.exe", "ealauncher.exe", "origin.exe", "ubisoftconnect.exe", "upc.exe", "battle.net.exe", "battle.net launcher.exe",
            "galaxyclient.exe", "riotclientservices.exe", "spotify.exe", "skype.exe", "ms-teams.exe", "teams.exe", "utorrent.exe", "bittorrent.exe", "qbittorrent.exe", "ccleaner.exe", "ccleaner64.exe", "itunes.exe", "ituneshelper.exe" };
        public static List<AppInicio> Launchers()
        {
            return Listar().Where(a => a.Ligado && (a.Loja ? System.Text.RegularExpressions.Regex.IsMatch(a.Comando, @"(?i)^loja:(SpotifyAB\.SpotifyMusic|MSTeams|MicrosoftTeams|Microsoft\.SkypeApp|Microsoft\.GamingApp|ElectronicArts\.[^_]+|AppleInc\.iTunes)_") : SO_QUANDO_USAR.Contains((Path.GetFileName(a.Exe ?? "") ?? "").ToLowerInvariant())
                || System.Text.RegularExpressions.Regex.IsMatch(a.Comando ?? "", @"(?i)Update\.exe""?\s+--processStart\s+""?(Teams|Spotify)\.exe"))).ToList();
        }
        public static void SemLaunchers(string id)
        {
            var l = Launchers();
            foreach (var a in l)
            {
                if (a.Loja) { Core.Log("   " + a.Nome + ": só abre quando você abrir"); Core.SetReg(id, "HKCU", a.ChaveAprov, a.ValorAprov, "DWord", "1", false); continue; }
                var v = new byte[12]; v[0] = 3; BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()).CopyTo(v, 4);
                Core.Log("   " + a.Nome + ": só abre quando você abrir");
                Core.SetReg(id, a.HiveAprov == RegistryHive.CurrentUser ? "HKCU" : "HKLM", a.ChaveAprov, a.ValorAprov, "Binary", Convert.ToBase64String(v), false);
            }
            if (l.Count == 0) Core.Log("   nenhum desses programas abre com o Windows");
        }

        // liga ou desliga (só muda o byte de aprovação; o item não é apagado)
        public static bool Definir(AppInicio a, bool ligar)
        {
            if (Core.Simular) { Core.Log("[simulação] Inicialização: " + (ligar ? "ligaria " : "desligaria ") + a.Nome); a.Ligado = ligar; return true; }
            try
            {
                var v = new byte[12];
                v[0] = (byte)(ligar ? 2 : 3);
                if (!ligar) { var ft = BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()); Array.Copy(ft, 0, v, 4, 8); } // quando foi desligado (o Gerenciador mostra)
                using (var b = RegistryKey.OpenBaseKey(a.HiveAprov, RegistryView.Registry64))
                using (var k = b.CreateSubKey(a.ChaveAprov))
                    if (a.Loja) { k.SetValue("State", ligar ? 2 : 1, RegistryValueKind.DWord); if (ligar) k.SetValue("UserEnabledStartupOnce", 1, RegistryValueKind.DWord); }
                    else k.SetValue(a.ValorAprov, v, RegistryValueKind.Binary);
                a.Ligado = ligar;
                // a escolha feita aqui vale mais que a da otimização: o desfazer e o guardião não mexem mais nele
                string alvo = (a.HiveAprov == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + "\\" + a.ChaveAprov;
                if (Core.Backup.RemoveAll(m => m.Tipo == "reg" && m.Alvo == alvo && m.Nome == a.ValorAprov) > 0) Core.SalvarBackup();
                Core.Log("Inicialização: " + a.Nome + (ligar ? " ligado" : " desligado") + " (" + a.Origem + ")");
                return true;
            }
            catch (Exception e) { Core.Log("Inicialização: não deu para mudar " + a.Nome + " (" + e.Message + ")"); return false; }
        }
    }
}
