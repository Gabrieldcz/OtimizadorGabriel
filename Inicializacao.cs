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
        public RegistryHive HiveAprov; public string ChaveAprov, ValorAprov;
        public bool Ligado;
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
            LerRun(lista, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", "todos os usuários");
            LerRun(lista, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", "todos os usuários (32 bits)");
            LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, "pasta Inicializar deste usuário");
            LerPasta(lista, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, "pasta Inicializar de todos");
            foreach (var a in lista) Completar(a);
            return lista.OrderBy(a => a.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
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
        // Medido em 16/12/2026: só a Steam parada na bandeja ocupa uns 940 MB.
        static readonly string[] SO_QUANDO_USAR = { "steam.exe", "epicgameslauncher.exe", "eadesktop.exe", "ealauncher.exe", "origin.exe", "ubisoftconnect.exe", "upc.exe", "battle.net.exe", "battle.net launcher.exe",
            "galaxyclient.exe", "riotclientservices.exe", "spotify.exe", "skype.exe", "ms-teams.exe", "teams.exe", "utorrent.exe", "bittorrent.exe", "qbittorrent.exe", "ccleaner.exe", "ccleaner64.exe", "itunes.exe", "ituneshelper.exe" };
        public static List<AppInicio> Launchers()
        {
            return Listar().Where(a => a.Ligado && (SO_QUANDO_USAR.Contains((Path.GetFileName(a.Exe ?? "") ?? "").ToLowerInvariant())
                || System.Text.RegularExpressions.Regex.IsMatch(a.Comando ?? "", @"(?i)Update\.exe""?\s+--processStart\s+""?(Teams|Spotify)\.exe"))).ToList();
        }
        public static void SemLaunchers(string id)
        {
            var l = Launchers();
            foreach (var a in l)
            {
                var v = new byte[12]; v[0] = 3; BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()).CopyTo(v, 4);
                Core.Log("   " + a.Nome + ": só abre quando você abrir");
                Core.SetReg(id, a.HiveAprov == RegistryHive.CurrentUser ? "HKCU" : "HKLM", a.ChaveAprov, a.ValorAprov, "Binary", Convert.ToBase64String(v), false);
            }
            if (l.Count == 0) Core.Log("   nenhum launcher conhecido abre com o Windows");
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
                    k.SetValue(a.ValorAprov, v, RegistryValueKind.Binary);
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
