// Funções da 4.9 que precisam de mais do que gravar um valor: detecção e limpezas.
using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Extras
    {
        static object Ler(RegistryKey raiz, string path, string nome)
        {
            try { using (var k = raiz.OpenSubKey(path)) return k == null ? null : k.GetValue(nome); } catch { return null; }
        }

        // jogos que o Windows marcou para rodar na memória tolerante a falhas (Fault Tolerant Heap), que é mais lenta
        public static List<string> FthJogos()
        {
            var r = new List<string>();
            try
            {
                object lig = Ler(Registry.LocalMachine, @"SOFTWARE\Microsoft\FTH", "Enabled"); if (lig is int && (int)lig == 0) return r;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\FTH\State"))
                    if (k != null) foreach (var n in k.GetValueNames()) if (Otim.PareceJogo(n)) r.Add(Path.GetFileName(n));
            }
            catch { }
            return r.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // memória virtual desligada: PagingFiles existe e está vazio (sem nenhum arquivo de paginação)
        public static bool PaginacaoDesligada()
        {
            var v = Ler(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles") as string[];
            return v != null && v.All(string.IsNullOrWhiteSpace);
        }

        // navegador instalado para todos (Program Files) ou só para o usuário (AppData\Local)
        public static bool Instalado(string relativo)
        {
            foreach (var raiz in new[] { Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
                if (!string.IsNullOrEmpty(raiz) && File.Exists(Path.Combine(raiz, relativo))) return true;
            return false;
        }
        public static bool TemChrome() { return Instalado(@"Google\Chrome\Application\chrome.exe"); }
        public static bool TemBrave() { return Instalado(@"BraveSoftware\Brave-Browser\Application\brave.exe"); }

        // Office 2016 em diante (Microsoft 365 por clique-para-executar ou instalação MSI, 64 ou 32 bits)
        public static bool TemOffice()
        {
            foreach (var p in new[] { @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration", @"SOFTWARE\Microsoft\Office\16.0\Common\InstallRoot", @"SOFTWARE\WOW6432Node\Microsoft\Office\16.0\Common\InstallRoot" })
                try { using (var k = Registry.LocalMachine.OpenSubKey(p)) if (k != null) return true; } catch { }
            return false;
        }

        // quantos layouts de teclado o usuário tem (com 1 só, Alt+Shift não troca nada)
        public static int Teclados()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Preload")) return k == null ? 0 : k.GetValueNames().Length; } catch { return 0; }
        }
        public static bool AtalhoIdiomaDesligado()
        {
            foreach (var n in new[] { "Hotkey", "Language Hotkey", "Layout Hotkey" })
                if (Convert.ToString(Ler(Registry.CurrentUser, @"Keyboard Layout\Toggle", n)) != "3") return false;
            return true;
        }

        // ===== Limpeza (apaga de verdade; não tem desfazer) =====
        static void Resumo(string id, long bytes)
        {
            if (Otim.Est != null) Otim.Est.Resumo[id] = "Liberou " + Core.MB(bytes) + " em " + DateTime.Now.ToString("dd/MM HH:mm");
        }
        static long Tamanho(string dir)
        {
            long t = 0;
            try { if (Directory.Exists(dir)) foreach (var f in new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories)) t += f.Length; } catch { }
            return t;
        }
        static string Win { get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows); } }

        // cache da Otimização de Entrega: atualizações já instaladas guardadas para repassar a outros PCs
        public static void LimparEntrega(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria o cache da Otimização de Entrega"); return; }
            string dir = Path.Combine(Win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache");
            long antes = Tamanho(dir);
            Core.PS("Delete-DeliveryOptimizationCache -Force -ErrorAction SilentlyContinue", 120000);
            long t = Math.Max(0, antes - Tamanho(dir));
            Core.Log("   cache da Otimização de Entrega apagado: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        // componentes do Windows que uma atualização já substituiu: o próprio Windows remove, pelo DISM
        public static void LimparComponentes(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] removeria os componentes antigos do Windows"); return; }
            var d = new DriveInfo(Path.GetPathRoot(Win)); long antes = d.AvailableFreeSpace;
            Core.Log("   pedindo ao Windows para remover componentes antigos (pode levar de 5 a 30 minutos)…");
            Core.Run("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 3600000);
            if (Core.Codigo != 0 && Core.Codigo != 3010) throw new Exception("o Windows não concluiu a limpeza (código " + Core.Codigo + "); reinicie o PC e tente de novo");
            long t = Math.Max(0, d.AvailableFreeSpace - antes);
            Core.Log("   componentes antigos removidos: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        // HD: junta os arquivos espalhados. SSD: manda o TRIM. O Windows escolhe o certo para cada disco (/O).
        public static void ArrumarDiscos(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] otimizaria os discos internos"); return; }
            int ok = 0;
            foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady && x.DriveFormat == "NTFS"))
            {
                string u = d.Name.Substring(0, 2);
                Core.Log("   otimizando " + u + " (num HD pode levar mais de uma hora; dá para usar o PC)…");
                Core.Run("defrag.exe", u + " /O", 4 * 3600000);
                if (Core.Codigo == 0) { ok++; Core.Log("   " + u + " pronto"); } else Core.Log("   " + u + ": o Windows não otimizou (código " + Core.Codigo + ")");
            }
            if (ok == 0) throw new Exception("o Windows não conseguiu otimizar nenhum disco");
            if (Otim.Est != null) Otim.Est.Resumo[id] = ok + " disco(s) em " + DateTime.Now.ToString("dd/MM HH:mm");
        }

        static long ApagarArquivo(string f) { try { if (!File.Exists(f)) return 0; long s = new FileInfo(f).Length; File.Delete(f); return s; } catch { return 0; } }

        // despejos de memória e relatórios de erro (só servem para quem vai analisar um travamento)
        public static void LimparDumps(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria os despejos de memória e relatórios de erro"); return; }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), comum = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            long t = ApagarArquivo(Path.Combine(Win, "MEMORY.DMP"));
            foreach (var d in new[] { Path.Combine(Win, "Minidump"), Path.Combine(local, "CrashDumps"),
                Path.Combine(comum, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(comum, @"Microsoft\Windows\WER\ReportQueue"),
                Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue") })
                t += Core.LimparConteudo(d);
            string lkr = Path.Combine(Win, "LiveKernelReports"); // travamentos da placa de vídeo: só os .dmp
            try { if (Directory.Exists(lkr)) foreach (var f in Directory.GetFiles(lkr, "*.dmp", SearchOption.AllDirectories)) t += ApagarArquivo(f); } catch { }
            Core.Log("   despejos de memória e relatórios de erro apagados: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        static bool InstaladorRodando(string pasta)
        {
            foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p) try { if (p.MainModule.FileName.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase)) return true; } catch { }
            return false;
        }

        // instaladores de driver já usados: C:\NVIDIA e C:\AMD (os instaladores extraem ali) e o que o app baixou
        public static void LimparDrivers(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria os instaladores de driver já usados"); return; }
            string raiz = Path.GetPathRoot(Win);
            long t = 0;
            foreach (var d in new[] { Path.Combine(raiz, "NVIDIA"), Path.Combine(raiz, "AMD") })
                if (Directory.Exists(d) && InstaladorRodando(d)) Core.Log("   " + d + " fica: tem um instalador de driver rodando dali");
                else if (Directory.Exists(d)) { long s = Tamanho(d); try { Directory.Delete(d, true); t += s; } catch { t += s - Tamanho(d); } }
            foreach (var d in new[] { "driver-nvidia", "driver-amd", "chipset-amd" }) t += Core.LimparConteudo(Path.Combine(Core.Base, d));
            Core.Log("   instaladores de driver apagados: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        // logs de manutenção do Windows com mais de 7 dias (o de hoje fica: pode estar em uso e ajuda se algo der errado)
        public static void LimparLogs(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria os logs antigos do Windows"); return; }
            var limite = DateTime.Now.AddDays(-7);
            long t = 0;
            foreach (var d in new[] { @"Logs\CBS", @"Logs\DISM", @"Logs\WindowsUpdate" })
            {
                string dir = Path.Combine(Win, d);
                try { if (Directory.Exists(dir)) foreach (var f in new DirectoryInfo(dir).GetFiles()) if (f.LastWriteTime < limite && f.Extension.ToLowerInvariant() != ".ini") t += ApagarArquivo(f.FullName); } catch { }
            }
            Core.Log("   logs antigos do Windows apagados: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        // Steam, Epic e Discord são navegadores por dentro e guardam imagens das lojas e conversas. Só sai o que eles baixam de novo:
        // login, conversas, biblioteca e configurações moram em outras pastas e não são tocados
        static readonly string[] SO_CACHE = { "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "GrShaderCache", "GraphiteDawnCache", "ShaderCache" };
        public static void LimparLaunchers(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria o cache da Steam, Epic e Discord"); return; }
            CacheLaunchers(id, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        }
        internal static void CacheLaunchers(string id, string loc, string rom)
        {
            var alvos = new List<string[]> { new[] { "steam", "Steam", Path.Combine(loc, @"Steam\htmlcache") }, new[] { "steam", "Steam", Path.Combine(loc, @"Steam\htmlcache\Default") },
                new[] { "Discord", "Discord", Path.Combine(rom, "discord") }, new[] { "DiscordPTB", "Discord PTB", Path.Combine(rom, "discordptb") }, new[] { "DiscordCanary", "Discord Canary", Path.Combine(rom, "discordcanary") } };
            string epic = Path.Combine(loc, @"EpicGamesLauncher\Saved");
            if (Directory.Exists(epic)) foreach (var d in Directory.GetDirectories(epic, "webcache*")) { alvos.Add(new[] { "EpicGamesLauncher", "Epic", d }); alvos.Add(new[] { "EpicGamesLauncher", "Epic", Path.Combine(d, "Default") }); }
            long t = 0; var abertos = new List<string>();
            foreach (var a in alvos.Where(x => Directory.Exists(x[2])))
            {
                if (Process.GetProcessesByName(a[0]).Length > 0) { if (!abertos.Contains(a[1])) abertos.Add(a[1]); continue; }
                foreach (var c in SO_CACHE) { string d = Path.Combine(a[2], c); if (Directory.Exists(d)) t += Core.LimparConteudo(d); }
            }
            if (abertos.Count > 0) Core.Log("   pulado porque está aberto: " + string.Join(", ", abertos) + " (saia do programa, pelo ícone perto do relógio, e limpe de novo)");
            if (t == 0 && abertos.Count > 0) throw new Exception("feche " + string.Join(" e ", abertos) + " e limpe de novo");
            Core.Log("   cache de launchers e Discord: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }

        // varredura agendada do Windows Defender com CPU em prioridade baixa (Set-MpPreference -EnableLowCpuPriority)
        public static void DefenderLeve(string id)
        {
            string r = Core.PS("$s = Get-MpComputerStatus -ErrorAction SilentlyContinue; $p = Get-MpPreference -ErrorAction SilentlyContinue; \"MP|$($s.AMRunningMode)|$($p.EnableLowCpuPriority)\"", 60000);
            var linha = r.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.StartsWith("MP|")) ?? "";
            var p = linha.Split('|');
            if (p.Length < 3 || p[1] != "Normal") throw new Exception("o Windows Defender não é o antivírus ativo neste PC (" + (p.Length > 1 ? p[1] : "sem resposta") + ")");
            if (p[2] == "True") { Core.Log("   = a varredura agendada já estava em prioridade baixa"); return; }
            const string ps = "-NoProfile -NonInteractive -Command \"Set-MpPreference -EnableLowCpuPriority ${0}\"";
            Core.Comando(id, "powershell.exe", string.Format(ps, "true"), string.Format(ps, "false"), "varredura agendada do Defender em prioridade baixa");
            if (Core.Simular) return;
            if (!Core.PS("(Get-MpPreference).EnableLowCpuPriority", 60000).Contains("True"))
                throw new Exception("o Windows não aceitou a mudança (pode estar travada por política da empresa)");
        }
            // ===== Resizable BAR de qualquer marca, sem BIOS e sem programa do fabricante =====
        // O Windows guarda as faixas de memória da placa em HARDWARE\RESOURCEMAP\PnP Manager\PnpManager, valor "<PDO>.Translated"
        // (REG_RESOURCE_LIST, que o RegistryKey do .NET não lê). Sem ReBAR a maior janela é 256 MB; com ReBAR ela cobre a VRAM inteira.
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegOpenKeyEx(UIntPtr hKey, string sub, int opt, int sam, out UIntPtr res);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegQueryValueEx(UIntPtr hKey, string nome, IntPtr res, out int tipo, byte[] dados, ref int tam);
        [DllImport("advapi32.dll")] static extern int RegCloseKey(UIntPtr hKey);

        // maior janela de memória da placa, em MiB (0 = não deu para ler)
        public static long MaiorJanelaMiB(string pdo)
        {
            if (string.IsNullOrEmpty(pdo)) return 0;
            UIntPtr k;
            if (RegOpenKeyEx(new UIntPtr(0x80000002u), @"HARDWARE\RESOURCEMAP\PnP Manager\PnpManager", 0, 0x20019, out k) != 0) return 0;
            try
            {
                int tipo, tam = 0;
                RegQueryValueEx(k, pdo + ".Translated", IntPtr.Zero, out tipo, null, ref tam);
                if (tam < 20) return 0;
                var b = new byte[tam];
                if (RegQueryValueEx(k, pdo + ".Translated", IntPtr.Zero, out tipo, b, ref tam) != 0 || tipo != 8) return 0;
                long maior = 0; uint n = BitConverter.ToUInt32(b, 16);
                for (int i = 0; i < n && 20 + i * 20 + 20 <= tam; i++)
                {
                    int o = 20 + i * 20; int t = b[o]; int fl = BitConverter.ToUInt16(b, o + 2); long len = BitConverter.ToUInt32(b, o + 12);
                    if (t == 3) { }
                    else if (t == 7) len = (fl & 0x800) != 0 ? len << 32 : (fl & 0x400) != 0 ? len << 16 : len << 8;
                    else continue;
                    maior = Math.Max(maior, len);
                }
                return maior >> 20;
            }
            catch { return 0; }
            finally { RegCloseKey(k); }
        }
    }
}
