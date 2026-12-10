// Funções da 4.9 que precisam de mais do que gravar um valor: detecção e limpezas.
using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class Extras
    {
        static object Ler(RegistryKey raiz, string path, string nome)
        {
            try { using (var k = raiz.OpenSubKey(path)) return k == null ? null : k.GetValue(nome); } catch { return null; }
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

        // instaladores de driver já usados: C:\NVIDIA e C:\AMD (os instaladores extraem ali) e o que o app baixou
        public static void LimparDrivers(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] apagaria os instaladores de driver já usados"); return; }
            string raiz = Path.GetPathRoot(Win);
            long t = 0;
            foreach (var d in new[] { Path.Combine(raiz, "NVIDIA"), Path.Combine(raiz, "AMD") })
                if (Directory.Exists(d)) { long s = Tamanho(d); try { Directory.Delete(d, true); t += s; } catch { t += s - Tamanho(d); } }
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
    }
}
