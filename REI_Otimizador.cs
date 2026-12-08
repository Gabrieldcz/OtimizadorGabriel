// REI Otimizador — 1 clique: analisa o PC, mede ANTES, otimiza (Gemini fase 1 + Claude fase 2), reinicia e mede DEPOIS.
// C# 5 / .NET Framework 4.8 (vem em todo Windows 10/11). Ferramentas nativas embutidas como recursos.
// Argumentos: --guardiao (reaplica em silêncio no logon) | --continuar (pós-reinício) | --simular (não altera nada)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Otimizador Gabriel")]
[assembly: System.Reflection.AssemblyProduct("Otimizador Gabriel")]
[assembly: System.Reflection.AssemblyDescription("Analisa, mede, otimiza e mede de novo o PC para jogos. Com backup e desfazer.")]
[assembly: System.Reflection.AssemblyCompany("Gabriel")]
[assembly: System.Reflection.AssemblyCopyright("Gabriel 2026")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace REIOtimizador
{
    // ===================================================================== modelos
    public class Mudanca
    {
        public string Item, Tipo, Alvo, Nome, Kind, Antes, Depois;
        public bool Existia, Reboot;
        public List<string> Tambem; // outros itens que mexem no mesmo valor (só volta ao original quando nenhum deles está ativo)
    }

    public class Estado
    {
        public string Fase = "inicio";            // inicio | aguardando_reboot | concluido
        public string JogoExe, Data;
        public Dictionary<string, double> SistemaAntes = new Dictionary<string, double>();
        public Dictionary<string, double> SistemaDepois = new Dictionary<string, double>();
        public Dictionary<string, double> JogoAntes = new Dictionary<string, double>();
        public Dictionary<string, double> JogoDepois = new Dictionary<string, double>();
        public List<string> Aplicados = new List<string>();
        public List<string> Pulados = new List<string>();
        public List<string> Ativos = new List<string>();                              // ids das otimizações ligadas
        public Dictionary<string, string> Resumo = new Dictionary<string, string>();  // última info por item (ex.: MB liberados)
        public int GpuIrqCpu = -1;
    }

    public class Analise
    {
        public string Cpu = "?", Placa = "?", Bios = "?", Windows = "?", RamTexto = "?", Plano = "?";
        public int Nucleos, Threads, RamGB, RamMHz, RamTipo, Impressoras, Vbs = -1;
        public bool Notebook, Hypervisor, Wsl, Docker, HyperV, Vmp, Sandbox, Discord, Nvidia, Amd, EthernetAtiva, DiscoSsd;
        public bool Fraco; // PC fraco: liga por padrão as otimizações mais agressivas (visual, indexação)
        public string GpuNome = "?", GpuPnp, GpuDriver = "", HwinfoExe, SteamPath;
        public List<string> Discos = new List<string>(), Redes = new List<string>(), Recomendacoes = new List<string>();
    }

    public class Item
    {
        public string Id, Titulo, Origem, Motivo, Categoria = "Sistema";
        public bool Reboot;
        public bool Acao; // ação única (limpeza): não fica "ligada" e não tem desfazer
        public bool? Marcado; // null = padrão (marcado se não houver Motivo de pular); true/false força
        public Action Aplicar;
    }

    // ===================================================================== núcleo: log, processos, registro, backup
    public static class Core
    {
        public static string Base = @"C:\ProgramData\OtimizadorGabriel";
        public static string Bin = Path.Combine(Base, "bin");
        public static bool Simular;
        public static Action<string> OnLog;
        public static List<Mudanca> Backup = new List<Mudanca>();
        static readonly object lk = new object();
        public static JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static void Log(string s)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            lock (lk) { try { File.AppendAllText(Path.Combine(Base, "log.txt"), line + "\r\n", Encoding.UTF8); } catch { } }
            if (OnLog != null) OnLog(line);
        }

        public static string Run(string exe, string args, int timeoutMs, bool utf8 = false)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false; psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                if (utf8) { psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8; }
                var sb = new StringBuilder();
                using (var p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } } else p.WaitForExit();
                }
                return sb.ToString();
            }
            catch (Exception ex) { return "ERRO " + ex.Message; }
        }

        public static string PS(string script, int timeoutMs)
        {
            string full = "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue'; $ErrorActionPreference='Continue';\n" + script;
            string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
            return Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + enc, timeoutMs, true);
        }

        public static string Tool(string name) { return Path.Combine(Bin, name); }

        static string Hash(Stream st) { using (var h = System.Security.Cryptography.SHA1.Create()) return Convert.ToBase64String(h.ComputeHash(st)); }

        // a ferramenta existe? (o antivírus de outro PC pode ter apagado/quarentenado)
        public static bool TemTool(string name)
        {
            if (File.Exists(Tool(name))) return true;
            Log("aviso: a ferramenta " + name + " não está em " + Bin + " (o antivírus pode ter bloqueado). Essa parte foi pulada.");
            return false;
        }

        public static void ExtrairFerramentas()
        {
            Directory.CreateDirectory(Bin);
            var asm = Assembly.GetExecutingAssembly();
            foreach (string res in asm.GetManifestResourceNames())
            {
                if (!res.EndsWith(".exe")) continue;
                string dst = Path.Combine(Bin, res);
                try
                {
                    using (var s = asm.GetManifestResourceStream(res))
                    {
                        // compara o conteúdo (não só o tamanho): uma versão nova da ferramenta sempre substitui a antiga
                        if (File.Exists(dst))
                        {
                            string h1 = Hash(s), h2; s.Position = 0;
                            using (var f = File.OpenRead(dst)) h2 = Hash(f);
                            if (h1 == h2) continue;
                            // a antiga pode estar rodando (GameTuner/Timer): fecha antes de trocar
                            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(res)))
                                try { if (p.MainModule.FileName.Equals(dst, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); } } catch { }
                        }
                        using (var f = File.Create(dst)) s.CopyTo(f);
                    }
                }
                catch (Exception ex) { Log("aviso: não extraiu " + res + ": " + ex.Message); }
            }
            // o próprio app fica num lugar fixo para as tarefas agendadas
            string me = Application.ExecutablePath, fixo = Path.Combine(Base, "OtimizadorGabriel.exe");
            if (!string.Equals(me, fixo, StringComparison.OrdinalIgnoreCase))
                try { File.Copy(me, fixo, true); } catch (Exception ex) { Log("aviso: não atualizou a cópia fixa do app (" + ex.Message + ")"); }
        }

        // ---------------- registro
        public static RegistryKey Root(string h) { return h == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser; }

        public static bool RegGet(string h, string path, string name, out string kind, out string val)
        {
            kind = null; val = null;
            using (var k = Root(h).OpenSubKey(path))
            {
                if (k == null) return false;
                object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v == null) return false;
                var vk = k.GetValueKind(name); kind = vk.ToString();
                if (vk == RegistryValueKind.Binary) val = Convert.ToBase64String((byte[])v);
                else if (vk == RegistryValueKind.MultiString) val = string.Join("\n", (string[])v);
                else if (vk == RegistryValueKind.DWord) val = ((int)v).ToString();
                else if (vk == RegistryValueKind.QWord) val = ((long)v).ToString();
                else val = v.ToString();
                return true;
            }
        }

        public static void RegSetRaw(string h, string path, string name, string kind, string val)
        {
            var rk = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), kind);
            object v;
            switch (rk)
            {
                case RegistryValueKind.Binary: v = Convert.FromBase64String(val); break;
                case RegistryValueKind.DWord: v = unchecked((int)long.Parse(val)); break;
                case RegistryValueKind.QWord: v = long.Parse(val); break;
                case RegistryValueKind.MultiString: v = val.Split('\n'); break;
                default: v = val; break;
            }
            using (var k = Root(h).CreateSubKey(path)) k.SetValue(name, v, rk);
        }

        public static void RegDelete(string h, string path, string name)
        {
            using (var k = Root(h).OpenSubKey(path, true)) if (k != null) k.DeleteValue(name, false);
        }

        static Mudanca Find(string tipo, string alvo, string nome)
        {
            return Backup.FirstOrDefault(m => m.Tipo == tipo && m.Alvo == alvo && m.Nome == nome);
        }

        public static void Registrar(Mudanca m)
        {
            var ja = Find(m.Tipo, m.Alvo, m.Nome);
            if (ja == null) Backup.Add(m); // guarda só o valor ORIGINAL
            else if (ja.Item != m.Item)
            {
                if (ja.Tambem == null) ja.Tambem = new List<string>();
                if (!ja.Tambem.Contains(m.Item)) ja.Tambem.Add(m.Item);
            }
            SalvarBackup();
        }

        public static void SetReg(string item, string h, string path, string name, string kind, string val, bool reboot)
        {
            string k0, v0; bool ex = RegGet(h, path, name, out k0, out v0);
            Registrar(new Mudanca { Item = item, Tipo = "reg", Alvo = h + "\\" + path, Nome = name, Kind = ex ? k0 : kind, Antes = v0, Existia = ex, Depois = val, Reboot = reboot });
            var m = Find("reg", h + "\\" + path, name); m.Depois = val; m.Kind = m.Existia ? m.Kind : kind; SalvarBackup();
            if (ex && k0 == kind && v0 == val) { Log("   = " + name + " já estava em " + val); return; }
            if (Simular) { Log("   [simulação] " + name + ": " + (ex ? v0 : "(não existe)") + " -> " + val); return; }
            try { RegSetRaw(h, path, name, kind, val); Log("   " + name + ": " + (ex ? v0 : "(não existia)") + " -> " + val); }
            catch (Exception e) { Log("   ERRO " + name + ": " + e.Message); }
        }

        public static void SalvarBackup()
        {
            try { File.WriteAllText(Path.Combine(Base, "backup.json"), Json.Serialize(Backup), Encoding.UTF8); } catch { }
        }

        public static void CarregarBackup()
        {
            string f = Path.Combine(Base, "backup.json");
            Backup = File.Exists(f) ? (Json.Deserialize<List<Mudanca>>(File.ReadAllText(f)) ?? new List<Mudanca>()) : new List<Mudanca>();
        }

        public static void SalvarEstado(Estado e) { try { File.WriteAllText(Path.Combine(Base, "estado.json"), Json.Serialize(e), Encoding.UTF8); } catch { } }
        public static Estado CarregarEstado()
        {
            string f = Path.Combine(Base, "estado.json");
            try { if (File.Exists(f)) return Json.Deserialize<Estado>(File.ReadAllText(f)) ?? new Estado(); } catch { }
            return new Estado();
        }

        // ---------------- BCD
        public static string BcdGet(string name)
        {
            var m = Regex.Match(Run("bcdedit.exe", "/enum {current}", 15000), "(?m)^" + name + @"\s+(\S+)");
            return m.Success ? m.Groups[1].Value : null;
        }

        public static void SetBcd(string item, string name, string val)
        {
            string cur = BcdGet(name);
            Registrar(new Mudanca { Item = item, Tipo = "bcd", Alvo = "{current}", Nome = name, Antes = cur, Existia = cur != null, Depois = val, Reboot = true });
            if (cur != null && cur.Equals(val, StringComparison.OrdinalIgnoreCase)) { Log("   = bcd " + name + " já estava " + val); return; }
            if (Simular) { Log("   [simulação] bcd " + name + ": " + (cur ?? "(padrão)") + " -> " + val); return; }
            Run("bcdedit.exe", "/set {current} " + name + " " + val, 15000);
            Log("   bcd " + name + ": " + (cur ?? "(padrão)") + " -> " + val);
        }

        // ---------------- serviços (via valor Start do registro)
        public static void SetServico(string item, string svc, int start)
        {
            string path = @"SYSTEM\CurrentControlSet\Services\" + svc;
            using (var k = Registry.LocalMachine.OpenSubKey(path)) if (k == null) { Log("   (serviço " + svc + " não existe neste PC)"); return; }
            SetReg(item, "HKLM", path, "Start", "DWord", start.ToString(), true);
            if (start == 4 && !Simular) Run("sc.exe", "stop " + svc, 15000);
        }

        // ---------------- tarefas agendadas (XML 1.2, logon, privilégio máximo)
        public static void Tarefa(string item, string nome, string cmd, string args, int delaySec, string descricao, bool persistente = true)
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><URI>\\" + nome + "</URI><Description>" + System.Security.SecurityElement.Escape(descricao) + "</Description></RegistrationInfo>" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT" + delaySec + "S</Delay><UserId>" + sid + "</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>" +
                "<IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden>" +
                "<RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(cmd) + "</Command>" +
                (string.IsNullOrEmpty(args) ? "" : "<Arguments>" + System.Security.SecurityElement.Escape(args) + "</Arguments>") + "</Exec></Actions></Task>";
            string xp = Path.Combine(Base, "tarefas", nome + ".xml");
            Directory.CreateDirectory(Path.GetDirectoryName(xp));
            File.WriteAllText(xp, xml, Encoding.Unicode);
            // tarefas transitórias (ex.: a de "continuar após reboot") NÃO entram no backup, senão o Guardião as recria eternamente
            if (persistente) Registrar(new Mudanca { Item = item, Tipo = "tarefa", Alvo = nome, Nome = nome, Antes = null, Existia = false, Depois = xp });
            if (Simular) { Log("   [simulação] tarefa " + nome + " -> " + cmd + " " + args); return; }
            string o = Run("schtasks.exe", "/Create /F /TN \"" + nome + "\" /XML \"" + xp + "\"", 20000);
            Log("   tarefa " + nome + ": " + (o.Contains("ERRO") || o.Contains("ERROR") ? o.Trim() : "registrada"));
        }

        public static void RodarTarefa(string nome) { if (!Simular) Run("schtasks.exe", "/Run /TN \"" + nome + "\"", 15000); }

        // comando reversível (ex.: powercfg /h off  <->  /h on)
        public static void Comando(string item, string exe, string aplicar, string reverter, string descr)
        {
            Registrar(new Mudanca { Item = item, Tipo = "comando", Alvo = exe, Nome = descr, Antes = reverter, Depois = aplicar, Reboot = false });
            if (Simular) { Log("   [simulação] " + descr + " (" + exe + " " + aplicar + ")"); return; }
            Run(exe, aplicar, 20000); Log("   " + descr + ": aplicado");
        }

        // desliga uma tarefa agendada DO WINDOWS (reversível: volta a habilitar)
        public static void DesligarTarefaSistema(string item, string tn)
        {
            string q = Run("schtasks.exe", "/Query /TN \"" + tn + "\"", 10000);
            if (q.Contains("ERRO") || q.Contains("ERROR") || q.Contains("não") && q.Contains("existe")) { Log("   (tarefa " + tn + " não existe)"); return; }
            Registrar(new Mudanca { Item = item, Tipo = "schtask_off", Alvo = tn, Nome = tn, Antes = "ENABLE", Depois = "DISABLE", Reboot = false });
            if (Simular) { Log("   [simulação] desligaria tarefa do Windows: " + tn); return; }
            Run("schtasks.exe", "/Change /TN \"" + tn + "\" /DISABLE", 10000); Log("   tarefa do Windows desligada: " + tn);
        }

        public static double D(Dictionary<string, object> d, string k)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return double.NaN;
            try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return double.NaN; }
        }

        // ---------------- limpeza (apaga de verdade, NÃO entra no backup/undo) ----------------
        public static string MB(long bytes) { return (bytes / 1048576.0).ToString("N0") + " MB"; }
        static long TamanhoDir(DirectoryInfo d) { long t = 0; try { foreach (var f in d.GetFiles("*", SearchOption.AllDirectories)) t += f.Length; } catch { } return t; }
        public static long LimparConteudo(string dir)
        {
            long freed = 0; if (!Directory.Exists(dir)) return 0;
            var di = new DirectoryInfo(dir);
            foreach (var f in di.GetFiles()) { try { long s = f.Length; f.Delete(); freed += s; } catch { } }
            foreach (var d in di.GetDirectories()) { try { long s = TamanhoDir(d); d.Delete(true); freed += s; } catch { } }
            return freed;
        }
    }

    // ===================================================================== análise do PC
    public static class Analisador
    {
        static string Primeira(string s) { s = (s ?? "").Trim(); int n = s.IndexOf('\n'); return n > 0 ? s.Substring(0, n).Trim() : s; }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        class MEMSTATUS { public uint dwLength = 64, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MEMSTATUS m);

        // completa o que o PowerShell não trouxe, lendo direto do Windows (funciona mesmo com o PowerShell bloqueado)
        static void AnaliseBasica(Dictionary<string, object> d)
        {
            Func<string, bool> falta = k => { object v; return !d.TryGetValue(k, out v) || v == null || v.ToString() == "" || v.ToString() == "0"; };
            try
            {
                if (falta("cpu")) using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if (k != null) d["cpu"] = (k.GetValue("ProcessorNameString") ?? "?").ToString().Trim();
                if (!d.ContainsKey("vbs")) d["vbs"] = -1;
                if (!d.ContainsKey("discoSsd")) d["discoSsd"] = true;
                if (falta("threads")) d["threads"] = Environment.ProcessorCount;
                if (falta("nucleos")) d["nucleos"] = Math.Max(1, Environment.ProcessorCount / 2);
                if (falta("ramGB")) { var m = new MEMSTATUS(); if (GlobalMemoryStatusEx(m)) d["ramGB"] = (int)Math.Round(m.ullTotalPhys / 1073741824.0); }
                if (falta("windows")) using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) d["windows"] = (k.GetValue("ProductName") ?? "Windows") + " (build " + (k.GetValue("CurrentBuild") ?? "?") + ")";
            }
            catch (Exception ex) { Core.Log("aviso: análise básica incompleta: " + ex.Message); }
        }

        public static Analise Rodar()
        {
            var a = new Analise();
            // Cada sonda roda isolada (T { ... }) e erros não vão para a saída: em outro PC um erro de
            // WMI (ex.: Win32_Printer com o Spooler parado) trazia texto com '{' e quebrava a leitura do JSON.
            // O JSON sai entre marcadores, então nada antes ou depois dele atrapalha.
            string ps = @"
$ErrorActionPreference = 'SilentlyContinue'
function T($b, $padrao) { try { $r = & $b; if ($null -eq $r) { $padrao } else { $r } } catch { $padrao } }
$o = [ordered]@{}
$c = T { Get-CimInstance Win32_Processor -ErrorAction Stop | Select-Object -First 1 } $null
if ($c) { $o.cpu = ([string]$c.Name).Trim(); $o.nucleos = [int]$c.NumberOfCores; $o.threads = [int]$c.NumberOfLogicalProcessors }
$bb = T { Get-CimInstance Win32_BaseBoard -ErrorAction Stop | Select-Object -First 1 } $null
if ($bb) { $o.placa = ([string]$bb.Manufacturer + ' ' + [string]$bb.Product).Trim() }
$o.bios = T { [string](Get-CimInstance Win32_BIOS -ErrorAction Stop | Select-Object -First 1).SMBIOSBIOSVersion } ''
$g = @(T { Get-CimInstance Win32_VideoController -ErrorAction Stop | Where-Object { $_.PNPDeviceID -match '^PCI\\' } } @())
$gd = $g | Where-Object { $_.PNPDeviceID -match 'VEN_10DE|VEN_1002' } | Select-Object -First 1; if (-not $gd) { $gd = $g | Select-Object -First 1 }
if ($gd) { $o.gpu = [string]$gd.Name; $o.gpuPnp = [string]$gd.PNPDeviceID; $o.gpuDriver = [string]$gd.DriverVersion }
$m = @(T { Get-CimInstance Win32_PhysicalMemory -ErrorAction Stop } @())
if ($m.Count -gt 0) { $o.ramGB = [int][math]::Round(($m | Measure-Object Capacity -Sum).Sum/1GB); $o.ramMHz = [int]($m | Select-Object -First 1).ConfiguredClockSpeed; $o.ramTipo = [int]($m | Select-Object -First 1).SMBIOSMemoryType; $o.ramPentes = $m.Count }
$os = T { Get-CimInstance Win32_OperatingSystem -ErrorAction Stop } $null
if ($os) { $o.windows = [string]$os.Caption + ' (build ' + [string]$os.BuildNumber + ')' }
$o.notebook = T { [bool](Get-CimInstance Win32_Battery -ErrorAction Stop) } $false
$o.vbs = T { [int](Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction Stop).VirtualizationBasedSecurityStatus } -1
$o.hypervisor = T { [bool](Get-CimInstance Win32_ComputerSystem -ErrorAction Stop).HypervisorPresent } $false
$o.discoSsd = T { $md = [string](Get-Partition -DriveLetter C -ErrorAction Stop | Get-Disk -ErrorAction Stop | Get-PhysicalDisk -ErrorAction Stop).MediaType; if ($md -eq '' -or $md -eq 'Unspecified') { $true } else { $md -eq 'SSD' } } $true
$o.discos = @(T { Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { '{0} ({1}, {2} GB)' -f $_.FriendlyName, $_.MediaType, [math]::Round($_.Size/1GB) } } @())
$o.wsl = T { [bool](Get-ChildItem HKCU:\Software\Microsoft\Windows\CurrentVersion\Lxss -ErrorAction Stop) } $false
$o.docker = Test-Path 'C:\Program Files\Docker\Docker'
$o.hyperv = T { [bool](Get-Service vmms -ErrorAction Stop) } $false
$o.vmp = T { (Get-WindowsOptionalFeature -Online -FeatureName VirtualMachinePlatform -ErrorAction Stop).State -eq 'Enabled' } $false
$o.sandbox = Test-Path ""$env:windir\System32\WindowsSandbox.exe""
$o.impressoras = T { @(Get-CimInstance Win32_Printer -ErrorAction Stop | Where-Object { $_.Name -notmatch 'PDF|XPS|OneNote|Fax' }).Count } 0
$o.plano = T { ((powercfg /getactivescheme) -join ' ') -replace '^.*\(', '' -replace '\)\s*$', '' } ''
$o.redes = @(T { Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { '{0} - {1} ({2})' -f $_.Name, $_.InterfaceDescription, $_.LinkSpeed } } @())
$o.ethernet = T { [bool](Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.Status -eq 'Up' -and $_.PhysicalMediaType -notmatch '802\.11|Wireless' -and $_.InterfaceDescription -notmatch 'Wi-?Fi|Wireless|WLAN|802\.11' }) } $false
$o.discord = Test-Path ""$env:APPDATA\discord\settings.json""
$hw = Get-Process HWiNFO64 -ErrorAction SilentlyContinue | Select-Object -First 1
$o.hwinfo = if ($hw -and $hw.Path) { $hw.Path } elseif (Test-Path 'C:\Program Files\HWiNFO64\HWiNFO64.exe') { 'C:\Program Files\HWiNFO64\HWiNFO64.exe' } else { '' }
$o.steam = T { [string](Get-ItemProperty HKCU:\Software\Valve\Steam -ErrorAction Stop).SteamPath } ''
$o.rebar = T { if ([string]$o.gpuPnp -match 'VEN_10DE' -and (Get-Command nvidia-smi -ErrorAction Stop)) { $q = (nvidia-smi -q -d MEMORY) -join ""`n""; $mt = [regex]::Match($q, 'BAR1 Memory Usage\s+Total\s*:\s*(\d+)'); if ($mt.Success) { $mt.Groups[1].Value } else { '' } } else { '' } } ''
'<<<JSON'
$o | ConvertTo-Json -Depth 4 -Compress
'JSON>>>'
";
            string outp = Core.PS(ps, 120000);
            Dictionary<string, object> d = null;
            int i0 = outp.IndexOf("<<<JSON"), i1 = outp.IndexOf("JSON>>>");
            if (i0 >= 0 && i1 > i0)
            {
                string js = outp.Substring(i0 + 7, i1 - i0 - 7).Trim();
                try { d = Core.Json.Deserialize<Dictionary<string, object>>(js); }
                catch (Exception ex) { Core.Log("aviso: análise com JSON inválido (" + ex.Message + "); usando a análise básica."); }
            }
            else Core.Log("aviso: o PowerShell não respondeu à análise; usando a análise básica. " + Primeira(outp));
            if (d == null) d = new Dictionary<string, object>();
            AnaliseBasica(d);
            Func<string, string> S = k => { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; };
            Func<string, bool> B = k => { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; };
            Func<string, int> I = k => { double x = Core.D(d, k); return double.IsNaN(x) ? 0 : (int)x; };
            Func<string, List<string>> L = k => { object v; var r = new List<string>(); if (d.TryGetValue(k, out v) && v is System.Collections.IEnumerable && !(v is string)) foreach (var x in (System.Collections.IEnumerable)v) r.Add(x.ToString()); else if (v is string) r.Add((string)v); return r; };
            a.Cpu = S("cpu"); a.Nucleos = I("nucleos"); a.Threads = I("threads"); a.Placa = S("placa"); a.Bios = S("bios");
            a.GpuNome = S("gpu"); a.GpuPnp = S("gpuPnp"); a.GpuDriver = S("gpuDriver");
            a.Nvidia = a.GpuPnp.Contains("VEN_10DE"); a.Amd = a.GpuPnp.Contains("VEN_1002");
            a.RamGB = I("ramGB"); a.RamMHz = I("ramMHz"); a.RamTipo = I("ramTipo");
            string tipo = a.RamTipo == 26 ? "DDR4" : a.RamTipo == 34 ? "DDR5" : a.RamTipo == 24 ? "DDR3" : "RAM";
            a.RamTexto = string.Format("{0} GB {1} a {2} MT/s ({3} pente(s))", a.RamGB, tipo, a.RamMHz, I("ramPentes"));
            a.Windows = S("windows"); a.Notebook = B("notebook"); a.Vbs = I("vbs"); a.Hypervisor = B("hypervisor");
            a.DiscoSsd = B("discoSsd"); a.Discos = L("discos"); a.Wsl = B("wsl"); a.Docker = B("docker"); a.HyperV = B("hyperv");
            a.Vmp = B("vmp"); a.Sandbox = B("sandbox"); a.Impressoras = I("impressoras"); a.Plano = S("plano");
            a.Redes = L("redes"); a.EthernetAtiva = B("ethernet"); a.Discord = B("discord"); a.HwinfoExe = S("hwinfo"); a.SteamPath = S("steam");
            // recomendações que só a BIOS resolve (o app não mexe em BIOS)
            if ((tipo == "DDR4" && a.RamMHz > 0 && a.RamMHz <= 2666) || (tipo == "DDR5" && a.RamMHz > 0 && a.RamMHz <= 4800))
                a.Recomendacoes.Add(string.Format("RAM a {0} MT/s: provavelmente o XMP/EXPO está DESLIGADO na BIOS. Ligar costuma dar o maior ganho de FPS mínimo que existe.", a.RamMHz));
            string rebar = S("rebar"); int bar1;
            if (int.TryParse(rebar, out bar1) && bar1 > 0 && bar1 <= 256)
                a.Recomendacoes.Add("Resizable BAR DESLIGADO (BAR1 = " + bar1 + " MiB). Ligue 'Re-Size BAR' e 'Above 4G Decoding' na BIOS.");
            if (a.Notebook) a.Recomendacoes.Add("Notebook: jogue na tomada. As otimizações de energia valem para quando está carregando.");
            // PC fraco: pouca RAM, sem SSD, poucos núcleos, ou só gráficos integrados (Intel HD/UHD/Iris, Vega, Radeon Graphics)
            bool gpuIntegrada = Regex.IsMatch(a.GpuNome ?? "", @"(?i)Intel|UHD Graphics|HD Graphics|Iris|Vega\b|Radeon\(TM\) Graphics|Radeon Graphics") && !a.Nvidia;
            a.Fraco = a.RamGB <= 8 || !a.DiscoSsd || a.Threads <= 4 || gpuIntegrada;
            if (a.Fraco) a.Recomendacoes.Add("PC detectado como FRACO: as otimizações mais agressivas (efeitos visuais, indexação) já vêm marcadas.");
            return a;
        }
    }

    // ===================================================================== testes (antes/depois)
    public static class Testes
    {
        // 3 repetições: média + amplitude (chave "__r") para separar ganho real de ruído
        public static Dictionary<string, double> Sistema(Action<string> etapa, Estado est)
        {
            var runs = new List<Dictionary<string, double>>();
            for (int i = 1; i <= 3; i++) runs.Add(SistemaUmaVez(s => etapa(s + " (" + i + "/3)"), est));
            return Agregar(runs);
        }

        public static Dictionary<string, double> Agregar(List<Dictionary<string, double>> runs)
        {
            var r = new Dictionary<string, double>();
            foreach (var k in runs.SelectMany(x => x.Keys).Distinct().ToList())
            {
                var v = runs.Where(x => x.ContainsKey(k)).Select(x => x[k]).Where(x => !double.IsNaN(x)).ToList();
                if (v.Count == 0) continue;
                r[k] = v.Average(); r[k + "__r"] = v.Max() - v.Min();
            }
            return r;
        }

        static Dictionary<string, double> SistemaUmaVez(Action<string> etapa, Estado est)
        {
            var r = new Dictionary<string, double>();
            etapa("Teste do sistema: latência de CPU/memória, timer e GPU");
            string o = Core.TemTool("REI_Bench.exe") ? Core.Run(Core.Tool("REI_Bench.exe"), "", 300000) : "";
            int i0 = o.IndexOf('{'), i1 = o.LastIndexOf('}');
            if (i0 >= 0 && i1 > i0)
            {
                try
                {
                    var d = Core.Json.Deserialize<Dictionary<string, object>>(o.Substring(i0, i1 - i0 + 1));
                    foreach (var k in new[] { "l3_latency_ns", "dram_latency_ns", "dram_read_bw_gbs", "timer_1ms_avg_ms", "timer_1ms_max_ms", "timer_1ms_sd_ms", "gddr7_stream_bw_gbs", "gpu_fp32_tflops" })
                    { double v = Core.D(d, k); if (!double.IsNaN(v)) r[k] = v; }
                }
                catch (Exception ex) { Core.Log("aviso: resultado do teste do sistema ilegível (" + ex.Message + ")"); }
            }
            else if (o.Length > 0) Core.Log("aviso: REI_Bench sem resultado: " + o.Trim());
            etapa("Teste do sistema: interrupções de drivers (DPC/ISR, 10 s)...");
            string jf = Path.Combine(Core.Base, "dpc_" + DateTime.Now.ToString("HHmmss") + ".json");
            if (Core.TemTool("REI_DpcIsr.exe")) Core.Run(Core.Tool("REI_DpcIsr.exe"), "--duration 10 --json \"" + jf + "\"", 60000);
            if (File.Exists(jf))
            {
                // leitura tolerante: num PC com JSON de forma diferente, nada aqui pode derrubar o teste inteiro
                try
                {
                    var d = Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf));
                    object od, oi; d.TryGetValue("dpc", out od); d.TryGetValue("isr", out oi);
                    var dpc = od as Dictionary<string, object>; var isr = oi as Dictionary<string, object>;
                    r["dpcisr_total_ms"] = Core.D(dpc, "total_ms") + Core.D(isr, "total_ms");
                    r["dpc_max_us"] = Math.Max(Core.D(dpc, "max_us"), Core.D(isr, "max_us"));
                    // descobre qual CPU atende as interrupções da placa de vídeo
                    var cnt = new double[64]; bool achou = false;
                    object om; d.TryGetValue("modules", out om);
                    var mods = om as System.Collections.IEnumerable;
                    if (mods != null) foreach (var mo in mods)
                        {
                            var m = mo as Dictionary<string, object>; if (m == null) continue;
                            object onm; if (!m.TryGetValue("module", out onm) || onm == null) continue;
                            string nm = onm.ToString().ToLowerInvariant();
                            if (!(nm.StartsWith("nvlddmkm") || nm.StartsWith("dxgkrnl") || nm.StartsWith("amdkmdag") || nm.StartsWith("atikmpag") || nm.StartsWith("igdkmd"))) continue;
                            object ost; m.TryGetValue("stat", out ost); var st = ost as Dictionary<string, object>; if (st == null) continue;
                            object oa; st.TryGetValue("cpu_n", out oa); var arr = oa as System.Collections.IEnumerable; if (arr == null) continue;
                            int ci = 0; foreach (var x in arr) { if (ci < 64) { try { cnt[ci] += Convert.ToDouble(x, System.Globalization.CultureInfo.InvariantCulture); } catch { } } ci++; achou = true; }
                        }
                    if (achou && est.GpuIrqCpu < 0) { int best = 0; for (int i = 1; i < 64; i++) if (cnt[i] > cnt[best]) best = i; est.GpuIrqCpu = best; Core.Log("Interrupções da placa de vídeo caem na CPU " + best); }
                }
                catch (Exception ex) { Core.Log("aviso: não li o JSON de DPC/ISR (" + ex.Message + ") - seguindo sem essa métrica"); }
            }
            Core.Log(string.Format("Sistema: L3 {0:F2} ns | RAM {1:F2} ns | timer pico {2:F2} ms | DPC+ISR {3:F0} ms/10s",
                r.ContainsKey("l3_latency_ns") ? r["l3_latency_ns"] : double.NaN, r.ContainsKey("dram_latency_ns") ? r["dram_latency_ns"] : double.NaN,
                r.ContainsKey("timer_1ms_max_ms") ? r["timer_1ms_max_ms"] : double.NaN, r.ContainsKey("dpcisr_total_ms") ? r["dpcisr_total_ms"] : double.NaN));
            return r;
        }

        public static Dictionary<string, double> Jogo(string exePath, string fase, Action<string> etapa, Action<string> aviso)
        {
            var acc = new Dictionary<string, List<double>>();
            string exe = Path.GetFileName(exePath);
            if (!Core.TemTool("REI_FrameCap.exe")) return new Dictionary<string, double>();
            for (int rod = 1; rod <= 2; rod++)
            {
                aviso(string.Format("TESTE DO JOGO ({0}) - rodada {1} de 2: abra {2}, vá até a MESMA cena/benchmark e aperte F10. Grava 60 s e toca um bip; aí aperte F10 de novo para a rodada 2.", fase, rod, exe));
                etapa(string.Format("Esperando F10 no jogo ({0}, rodada {1}/2)...", exe, rod));
                string jf = Path.Combine(Core.Base, string.Format("jogo_{0}_{1}.json", fase, rod));
                if (File.Exists(jf)) File.Delete(jf);
                Core.Run(Core.Tool("REI_FrameCap.exe"), "--process " + exe + " --hotkey --duration 60 --wait 1800 --json \"" + jf + "\"", 2400000);
                if (!File.Exists(jf)) { Core.Log("rodada " + rod + " sem frames (jogo fechado?)"); continue; }
                Dictionary<string, object> d;
                try { d = Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(jf)); }
                catch (Exception ex) { Core.Log("rodada " + rod + ": resultado ilegível (" + ex.Message + ")"); continue; }
                foreach (var k in new[] { "avg_fps", "one_pct_low_fps", "point_one_pct_low_fps", "p99_frametime_ms", "max_frametime_ms" })
                {
                    double v = Core.D(d, k); if (double.IsNaN(v)) continue;
                    if (!acc.ContainsKey(k)) acc[k] = new List<double>(); acc[k].Add(v);
                }
                Core.Log(string.Format("rodada {0}: {1:F1} FPS médio, 1% low {2:F1}", rod, Core.D(d, "avg_fps"), Core.D(d, "one_pct_low_fps")));
                aviso("Rodada " + rod + " gravada."); System.Media.SystemSounds.Asterisk.Play();
            }
            aviso("");
            var res = new Dictionary<string, double>();
            foreach (var kv in acc) { res[kv.Key] = kv.Value.Average(); res[kv.Key + "__r"] = kv.Value.Max() - kv.Value.Min(); }
            return res;
        }
    }

    // ===================================================================== otimizações
    public static class Otim
    {
        public static Analise An;
        public static Estado Est;
        // regras do GameTuner por otimização (jogo, discord, jogosconhecidos), guardadas em disco
        static Dictionary<string, List<string>> regras;
        static string ArqRegras { get { return Path.Combine(Core.Base, "regras_tuner.json"); } }
        static Dictionary<string, List<string>> Regras
        {
            get
            {
                if (regras == null)
                {
                    try { if (File.Exists(ArqRegras)) regras = Core.Json.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(ArqRegras)); } catch { }
                    if (regras == null) regras = new Dictionary<string, List<string>>();
                }
                return regras;
            }
        }
        static void Regra(string id, string r)
        {
            if (!Regras.ContainsKey(id)) Regras[id] = new List<string>();
            if (!Regras[id].Contains(r)) Regras[id].Add(r);
        }
        public static int TotalRegras { get { return Regras.Values.Sum(l => l.Count); } }

        // grava o .ini com todas as regras e reinicia o GameTuner; a tarefa de logon fica com quem tem regra
        public static void AtualizarTuner(string id)
        {
            try { File.WriteAllText(ArqRegras, Core.Json.Serialize(Regras), Encoding.UTF8); } catch { }
            if (Core.Simular) { Core.Log("   [simulação] GameTuner com " + TotalRegras + " regra(s)"); return; }
            var ini = new StringBuilder("# Gerado pelo Otimizador Gabriel. Formato: exe;priority=;affinity=;pause=;resume_task=\r\n");
            foreach (var r in Regras.Values.SelectMany(x => x).Distinct()) ini.Append(r).Append("\r\n");
            try { File.WriteAllText(Core.Tool("REI_GameTuner.ini"), ini.ToString(), new UTF8Encoding(false)); } catch (Exception e) { Core.Log("   ERRO ao gravar regras do GameTuner: " + e.Message); }
            foreach (var p in Process.GetProcessesByName("REI_GameTuner")) try { if (p.MainModule.FileName.StartsWith(Core.Bin, StringComparison.OrdinalIgnoreCase)) p.Kill(); } catch { }
            if (TotalRegras == 0) return;
            if (id != null) Core.Tarefa(id, "OtimizadorGabriel_GameTuner", Core.Tool("REI_GameTuner.exe"), "", 15, "Prioridade/afinidade do jogo e do Discord");
            Thread.Sleep(500);
            Core.RodarTarefa("OtimizadorGabriel_GameTuner");
        }

        // liga UMA otimização (usado pelos botões e pela otimização completa)
        public static bool Ativar(Item it)
        {
            bool tinhaRegra = Regras.Remove(it.Id);
            try { it.Aplicar(); }
            catch (Exception e) { Core.Log("   ERRO: " + e.Message); return false; }
            finally { if (tinhaRegra || Regras.ContainsKey(it.Id)) AtualizarTuner(Regras.ContainsKey(it.Id) ? it.Id : null); }
            if (!it.Acao && !Est.Ativos.Contains(it.Id)) Est.Ativos.Add(it.Id);
            Core.SalvarEstado(Est);
            return true;
        }

        // desliga UMA otimização, voltando o que ela mudou
        public static void Desativar(Item it)
        {
            Reverter.Item(it.Id);
            if (Regras.Remove(it.Id)) AtualizarTuner(null);
            Est.Ativos.Remove(it.Id);
            Core.SalvarEstado(Est);
        }
        const string HIGH_PERF = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", BALANCED = "381b4222-f694-41f0-9685-ff5bb260df2e";

        static long MascaraTotal() { int t = Math.Min(An.Threads, 63); return t >= 63 ? long.MaxValue : (1L << t) - 1; }
        static bool UsaAfinidade() { return An.Threads >= 12 && Est.GpuIrqCpu >= 0 && Est.GpuIrqCpu < An.Threads; }
        static long MascaraNucleoGpu()
        {
            long m = 1L << Est.GpuIrqCpu;
            if (An.Threads == 2 * An.Nucleos) m |= 1L << (Est.GpuIrqCpu ^ 1); // irmão SMT
            return m;
        }

        public static void PlanoEnergia(string id)
        {
            string ativo = Regex.Match(Core.Run("powercfg.exe", "/getactivescheme", 10000), @"[0-9a-fA-F]{8}-[0-9a-fA-F-]{27}").Value;
            string lista = Core.Run("powercfg.exe", "/list", 10000);
            var ex = Regex.Match(lista, @"([0-9a-fA-F]{8}-[0-9a-fA-F-]{27})\s+\(Otimizador Gabriel - M");
            string guid = ex.Success ? ex.Groups[1].Value : Guid.NewGuid().ToString();
            Core.Registrar(new Mudanca { Item = id, Tipo = "power_ativo", Alvo = "plano", Nome = "ativo", Antes = ativo, Depois = guid });
            if (Core.Simular) { Core.Log("   [simulação] criaria/ativaria o plano 'Otimizador Gabriel - Maximo' (atual: " + An.Plano + ")"); return; }
            if (!ex.Success)
            {
                string o = Core.Run("powercfg.exe", "-duplicatescheme " + HIGH_PERF + " " + guid, 15000);
                if (!o.Contains(guid)) Core.Run("powercfg.exe", "-duplicatescheme " + BALANCED + " " + guid, 15000);
                Core.Run("powercfg.exe", "-changename " + guid + " \"Otimizador Gabriel - Maximo\" \"Criado pelo Otimizador Gabriel\"", 10000);
                Core.Registrar(new Mudanca { Item = id, Tipo = "power_criado", Alvo = guid, Nome = "plano" });
            }
            string[][] vals = {
                new[] { "SUB_PCIEXPRESS", "ASPM", "0" },               // PCIe sem economia
                new[] { "SUB_PROCESSOR", "CPMINCORES", "100" },        // núcleos nunca "estacionam"
                new[] { "SUB_PROCESSOR", "PERFBOOSTMODE", "2" },       // boost agressivo
                new[] { "SUB_PROCESSOR", "IDLEDISABLE", "0" },         // C-states LIGADOS (desligar custou -5,8% FPS no teste E4)
                new[] { "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", "0" }, // USB sem suspensão seletiva
                new[] { "SUB_DISK", "DISKIDLE", "0" } };
            foreach (var v in vals) Core.Run("powercfg.exe", string.Format("-setacvalueindex {0} {1} {2} {3}", guid, v[0], v[1], v[2]), 10000);
            Core.Run("powercfg.exe", "-setactive " + guid, 10000);
            Core.Log("   plano 'Otimizador Gabriel - Maximo' ativo (" + guid + ")");
        }

        public static void Vbs(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", "DWord", "0", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "RequirePlatformSecurityFeatures", "DWord", "0", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", "DWord", "0", true);
            Core.SetBcd(id, "hypervisorlaunchtype", "off");
        }

        public static void Memoria(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "DisablePagingExecutive", "DWord", "1", true);
            string o = Core.PS("$m = Get-MMAgent; \"$($m.MemoryCompression)|$($m.PageCombining)\"", 30000).Trim();
            var p = o.Split('|');
            if (p.Length == 2)
            {
                Core.Registrar(new Mudanca { Item = id, Tipo = "mmagent", Alvo = "mmagent", Nome = "MemoryCompression", Antes = p[0], Depois = "False", Reboot = true });
                Core.Registrar(new Mudanca { Item = id, Tipo = "mmagent", Alvo = "mmagent", Nome = "PageCombining", Antes = p[1], Depois = "False", Reboot = true });
                if (Core.Simular) Core.Log("   [simulação] compressão de memória " + p[0] + " -> False, combinação de páginas " + p[1] + " -> False");
                else { Core.PS("Disable-MMAgent -MemoryCompression; Disable-MMAgent -PageCombining", 30000); Core.Log("   compressão de memória e combinação de páginas desligadas"); }
            }
        }

        public static void Graficos(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", "DWord", "2", true);
            string k, v; Core.RegGet("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", out k, out v);
            string nv = v ?? "";
            if (Regex.IsMatch(nv, "SwapEffectUpgradeEnable=\\d")) nv = Regex.Replace(nv, "SwapEffectUpgradeEnable=\\d", "SwapEffectUpgradeEnable=1");
            else nv = nv + (nv.Length > 0 && !nv.EndsWith(";") ? ";" : "") + "SwapEffectUpgradeEnable=1;";
            Core.SetReg(id, "HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "String", nv, false);
            Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", "DWord", "1", false);
            Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", "DWord", "1", false);
        }

        public static void Servicos(string id)
        {
            foreach (var s in new[] { "DiagTrack", "dmwappushservice", "MapsBroker", "RetailDemo", "RemoteRegistry", "WerSvc" }) Core.SetServico(id, s, 4);
            if (An.Impressoras == 0) Core.SetServico(id, "Spooler", 4); else Core.Log("   Spooler mantido (" + An.Impressoras + " impressora(s) instalada(s))");
            Core.Log("   XblAuthManager mantido (login Xbox: Forza e jogos da Microsoft precisam)");
        }

        public static void SysMain(string id) { Core.SetServico(id, "SysMain", 4); } // Superfetch

        // ===== Limpeza (apaga de verdade; não tem desfazer) =====
        public static void LimparTemp(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] limparia temporários"); return; }
            long t = 0;
            t += Core.LimparConteudo(Path.GetTempPath());
            t += Core.LimparConteudo(@"C:\Windows\Temp");
            Core.Log(Core.Simular ? "   [simulação] limparia temporários" : "   temporários limpos: " + Core.MB(t) + " liberados");
        }
        public static void LimparUpdate(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] limparia o cache do Windows Update"); return; }
            Core.Run("net.exe", "stop wuauserv", 30000); Core.Run("net.exe", "stop bits", 30000);
            long t = Core.LimparConteudo(@"C:\Windows\SoftwareDistribution\Download");
            Core.Run("net.exe", "start wuauserv", 30000); Core.Run("net.exe", "start bits", 30000);
            Core.Log("   cache do Windows Update limpo: " + Core.MB(t) + " liberados");
        }
        public static void LimparPrefetchDns(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] limparia prefetch e cache de DNS"); return; }
            long t = Core.LimparConteudo(@"C:\Windows\Prefetch");
            Core.Run("ipconfig.exe", "/flushdns", 15000);
            Core.Log("   prefetch limpo (" + Core.MB(t) + ") e cache de DNS zerado");
        }
        public static void LimparLixeiraThumbs(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] esvaziaria a lixeira e o cache de miniaturas"); return; }
            Core.PS("Clear-RecycleBin -Force -ErrorAction SilentlyContinue", 60000);
            long t = 0;
            string thumbs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
            if (Directory.Exists(thumbs)) foreach (var f in Directory.GetFiles(thumbs, "thumbcache_*.db")) { try { long s = new FileInfo(f).Length; File.Delete(f); t += s; } catch { } }
            Core.Log("   lixeira esvaziada e cache de miniaturas limpo (" + Core.MB(t) + ")");
        }

        public static void Rede(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastSendDatagramThreshold", "DWord", "1500", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastCopyReceiveThreshold", "DWord", "1500", true);
            string sim = Core.Simular ? "$true" : "$false";
            string ps = @"
$sim = " + sim + @"
$alvo = [ordered]@{ '*InterruptModeration'='0'; '*EEE'='0'; '*FlowControl'='0'; '*LsoV2IPv4'='0'; '*LsoV2IPv6'='0'; 'EnableGreenEthernet'='0'; 'PowerSavingMode'='0'; 'AdvancedEEE'='0'; 'GigaLite'='0'; '*ReceiveBuffers'='2048'; '*TransmitBuffers'='1024' }
foreach ($a in Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.PhysicalMediaType -notmatch '802\.11|Wireless' -and $_.InterfaceDescription -notmatch 'Wi-?Fi|Wireless|WLAN|802\.11' }) {
  $mudou = $false
  foreach ($kw in $alvo.Keys) {
    # comparacao EXATA: no parametro -RegistryKeyword o '*' e curinga ('*EEE' pegaria tambem 'AdvancedEEE')
    $p = Get-NetAdapterAdvancedProperty -Name $a.Name -AllProperties -ErrorAction SilentlyContinue | Where-Object { $_.RegistryKeyword -eq $kw } | Select-Object -First 1
    if (-not $p) { continue }
    $old = ($p.RegistryValue -join ',')
    if ($kw -like '*Buffers') { $vv = @($p.ValidRegistryValues); $max = 0; if ($p.NumericParameterMaxValue) { $max = [int]$p.NumericParameterMaxValue }; if ($max -gt 0 -and [int]$alvo[$kw] -gt $max) { continue } }
    if ($old -eq $alvo[$kw]) { 'IGUAL|' + $a.Name + '|' + $kw + '|' + $old; continue }
    'MUDA|' + $a.Name + '|' + $kw + '|' + $old + '|' + $alvo[$kw]
    if (-not $sim) { $p | Set-NetAdapterAdvancedProperty -RegistryValue $alvo[$kw] -NoRestart -ErrorAction SilentlyContinue; $mudou = $true }
  }
  if ($mudou) { Restart-NetAdapter -Name $a.Name -Confirm:$false }
}
$t = Get-NetTCPSetting -SettingName Internet -ErrorAction SilentlyContinue
'TCP|timestamps|' + [string]$t.Timestamps; 'TCP|ecncapability|' + [string]$t.EcnCapability; 'TCP|autotuninglevel|' + [string]$t.AutoTuningLevelLocal; 'TCP|rsc|' + [string](Get-NetOffloadGlobalSetting).ReceiveSegmentCoalescing
";
            foreach (var line in Core.PS(ps, 120000).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                var p = line.Split('|');
                if (p[0] == "MUDA" && p.Length == 5)
                {
                    Core.Registrar(new Mudanca { Item = id, Tipo = "nic", Alvo = p[1], Nome = p[2], Antes = p[3], Depois = p[4] });
                    Core.Log(string.Format("   {0}rede {1} {2}: {3} -> {4}", Core.Simular ? "[simulação] " : "", p[1], p[2], p[3], p[4]));
                }
                else if (p[0] == "IGUAL" && p.Length == 4) Core.Log("   = rede " + p[2] + " já estava " + p[3]);
                else if (p[0] == "TCP" && p.Length == 3)
                {
                    string want = p[1] == "autotuninglevel" ? "normal" : "disabled";
                    Core.Registrar(new Mudanca { Item = id, Tipo = "tcp", Alvo = "global", Nome = p[1], Antes = p[2].ToLowerInvariant(), Depois = want });
                    if (p[2].Equals(want, StringComparison.OrdinalIgnoreCase)) { Core.Log("   = tcp " + p[1] + " já estava " + want); continue; }
                    if (Core.Simular) { Core.Log("   [simulação] tcp " + p[1] + ": " + p[2] + " -> " + want); continue; }
                    Core.Run("netsh.exe", "int tcp set global " + p[1] + "=" + want, 15000);
                    Core.Log("   tcp " + p[1] + ": " + p[2] + " -> " + want);
                }
            }
        }

        public static void Msi(string id)
        {
            string path = @"SYSTEM\CurrentControlSet\Enum\" + An.GpuPnp + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
            Core.SetReg(id, "HKLM", path, "MSISupported", "DWord", "1", true);
        }

        static readonly string[][] DRS = { new[] { "0x007BA09E", "0x1" }, new[] { "0x00AC8497", "0xFFFFFFFF" } };
        public static void Nvidia(string id)
        {
            if (!Core.TemTool("REI_NvDrs.exe")) return;
            string o = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", DRS.Select(x => x[0])), 20000);
            foreach (var x in DRS)
            {
                var m = Regex.Match(o, x[0] + @"=(\S+)");
                string antes = m.Success ? m.Groups[1].Value : "?";
                Core.Registrar(new Mudanca { Item = id, Tipo = "drs", Alvo = "global", Nome = x[0], Antes = antes, Depois = x[1] });
            }
            if (Core.Simular) { Core.Log("   [simulação] NVIDIA: " + o.Replace("\r\n", " ").Trim() + " -> Low Latency 1, cache ilimitado"); return; }
            string r = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + string.Join(" ", DRS.Select(x => x[0] + "=" + x[1])), 20000);
            foreach (var l in r.Split('\n').Where(l => l.Trim().Length > 0)) Core.Log("   NVIDIA " + l.Trim());
        }

        public static void Jogo(string id)
        {
            string exe = Path.GetFileName(Est.JogoExe);
            Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe + @"\PerfOptions", "CpuPriorityClass", "DWord", "3", false);
            string regra = exe + ";priority=high";
            if (UsaAfinidade()) regra += string.Format(";affinity=0x{0:X}", MascaraTotal() & ~(1L << Est.GpuIrqCpu));
            if (!string.IsNullOrEmpty(An.HwinfoExe))
            {
                Core.Tarefa(id, "OtimizadorGabriel_HWiNFO", @"C:\Windows\System32\cmd.exe", "/c start \"\" \"" + An.HwinfoExe + "\"", 10, "Reabre o HWiNFO depois do jogo");
                regra += ";pause=HWiNFO64.exe;resume_task=OtimizadorGabriel_HWiNFO";
            }
            Regra(id, regra);
            Core.Log("   regra do jogo: " + regra);
            string q = Core.PS("if (Get-NetQosPolicy -Name 'OtimizadorGabriel_Jogo_" + exe + "' -ErrorAction SilentlyContinue) { 'EXISTE' } elseif (-not $" + (Core.Simular ? "true" : "false") + ") { New-NetQosPolicy -Name 'OtimizadorGabriel_Jogo_" + exe + "' -AppPathNameMatchCondition '" + exe + "' -DSCPAction 46 -NetworkProfile All | Out-Null; 'CRIADA' } else { 'SIM' }", 30000).Trim();
            if (q.Contains("CRIADA")) Core.Registrar(new Mudanca { Item = id, Tipo = "qos", Alvo = "OtimizadorGabriel_Jogo_" + exe, Nome = "qos" });
            Core.Log("   QoS de rede (DSCP 46) para " + exe + ": " + q);
        }

        public static void Discord(string id)
        {
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"discord\settings.json");
            var d = Core.Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)) ?? new Dictionary<string, object>();
            object hw; bool ja = d.TryGetValue("enableHardwareAcceleration", out hw) && hw is bool && !(bool)hw;
            if (ja) Core.Log("   = Discord já estava sem aceleração de hardware");
            else if (Core.Simular) Core.Log("   [simulação] Discord: desligaria a aceleração de hardware");
            else
            {
                bool rodando = Process.GetProcessesByName("Discord").Length > 0;
                foreach (var p in Process.GetProcessesByName("Discord")) try { p.Kill(); } catch { }
                Thread.Sleep(2500);
                string bk = Path.Combine(Core.Base, "discord_settings_original.json");
                if (!File.Exists(bk)) File.Copy(f, bk, true);
                Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = f, Nome = "discord", Antes = bk });
                d["enableHardwareAcceleration"] = false;
                File.WriteAllText(f, Core.Json.Serialize(d), new UTF8Encoding(false));
                Core.Log("   Discord: aceleração de hardware desligada");
                if (rodando)
                {
                    string upd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Discord\Update.exe");
                    if (File.Exists(upd)) Process.Start(upd, "--processStart Discord.exe --process-start-args --start-inactive");
                }
            }
            string regra = "Discord.exe;priority=belownormal";
            if (UsaAfinidade()) regra += string.Format(";affinity=0x{0:X}", MascaraNucleoGpu());
            Regra(id, regra);
            Core.Log("   regra do Discord: " + regra);
        }

        public static void Residentes(string id)
        {
            // timer 0,5 ms (Gemini) — sempre
            if (Core.TemTool("REI_Timer05.exe"))
            {
                Core.Tarefa(id, "OtimizadorGabriel_Timer", Core.Tool("REI_Timer05.exe"), "", 5, "Timer do Windows em 0,5 ms");
                Core.RodarTarefa("OtimizadorGabriel_Timer");
            }
            Core.Tarefa(id, "OtimizadorGabriel_Guardiao", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--guardiao", 60, "Reaplica as otimizações a cada logon");
        }

        // ===== Periféricos =====
        public static void Mouse2(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize", "DWord", "50", true); // fila menor = menos atraso de entrada
        }
        public static void Teclado(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize", "DWord", "50", true);
            Core.SetReg(id, "HKCU", @"Control Panel\Keyboard", "KeyboardDelay", "String", "0", false);   // menor atraso de repetição
            Core.SetReg(id, "HKCU", @"Control Panel\Keyboard", "KeyboardSpeed", "String", "31", false);  // repetição mais rápida
        }
        public static void AudioMic(string id)
        {
            // Windows não abaixa o som do jogo quando chega chamada/voz (ducking off)
            Core.SetReg(id, "HKCU", @"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", "DWord", "3", false);
        }
        public static void UsbSempreAcordado(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\USB", "DisableSelectiveSuspend", "DWord", "1", true); // mouse/teclado/fone não "dormem"
        }
        // ===== Rede =====
        public static void RedeNagle(string id)
        {
            // desliga o algoritmo de Nagle (junta pacotes) nas interfaces ativas -> menos atraso em jogo
            string guids = Core.PS(@"
$r = @()
foreach ($i in Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway }) {
  $g = (Get-NetAdapter -InterfaceIndex $i.InterfaceIndex).InterfaceGuid
  if ($g) { $r += $g }
}
$r -join ','", 30000).Trim();
            int n = 0;
            foreach (var g in guids.Split(',').Where(x => x.Trim().Length > 10))
            {
                string p = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + g.Trim();
                Core.SetReg(id, "HKLM", p, "TcpAckFrequency", "DWord", "1", false);
                Core.SetReg(id, "HKLM", p, "TCPNoDelay", "DWord", "1", false);
                n++;
            }
            Core.Log("   Nagle desligado em " + n + " interface(s) ativa(s)");
        }
        // ===== GPU =====
        public static void NvidiaMax(string id)
        {
            if (!Core.TemTool("REI_NvDrs.exe")) return;
            string antes = Regex.Match(Core.Run(Core.Tool("REI_NvDrs.exe"), "get 0x1057EB71", 20000), @"0x1057EB71=(\S+)").Groups[1].Value;
            Core.Registrar(new Mudanca { Item = id, Tipo = "drs", Alvo = "global", Nome = "0x1057EB71", Antes = antes, Depois = "0x1" });
            if (Core.Simular) { Core.Log("   [simulação] NVIDIA energia -> Preferir Desempenho Máximo"); return; }
            string r = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure 0x1057EB71=0x1", 20000);
            Core.Log("   NVIDIA energia: " + r.Replace("\r\n", " ").Trim());
        }
        // ===== Jogos =====
        static readonly string[][] JOGOS = {
            new[]{"cs2.exe","CS2"}, new[]{"GTA5.exe","GTA V"}, new[]{"GTA5_Enhanced.exe","GTA V"}, new[]{"PlayGTAV.exe","GTA V"},
            new[]{"VALORANT-Win64-Shipping.exe","Valorant"}, new[]{"FortniteClient-Win64-Shipping.exe","Fortnite"},
            new[]{"Minecraft.Windows.exe","Minecraft"}, new[]{"r5apex.exe","Apex"}, new[]{"League of Legends.exe","LoL"},
            new[]{"RainbowSix.exe","R6"}, new[]{"eldenring.exe","Elden Ring"}, new[]{"dota2.exe","Dota 2"},
            new[]{"RocketLeague.exe","Rocket League"}, new[]{"Overwatch.exe","Overwatch"}, new[]{"TslGame.exe","PUBG"}, new[]{"deadlock.exe","Deadlock"}
        };
        static readonly HashSet<string> JOGOS_QOS = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "cs2.exe","VALORANT-Win64-Shipping.exe","FortniteClient-Win64-Shipping.exe","r5apex.exe","League of Legends.exe","RainbowSix.exe","Overwatch.exe","dota2.exe"
        };
        public static void JogosConhecidos(string id)
        {
            long aff = UsaAfinidade() ? (MascaraTotal() & ~(1L << Est.GpuIrqCpu)) : 0;
            foreach (var g in JOGOS)
            {
                string exe = g[0];
                Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe + @"\PerfOptions", "CpuPriorityClass", "DWord", "3", false);
                Regra(id, exe + ";priority=high" + (aff != 0 ? string.Format(";affinity=0x{0:X}", aff) : ""));
                if (JOGOS_QOS.Contains(exe))
                {
                    string nm = "OtimizadorGabriel_Jogo_" + Regex.Replace(exe, "[^a-zA-Z0-9]", "");
                    string q = Core.PS("if (Get-NetQosPolicy -Name '" + nm + "' -ErrorAction SilentlyContinue){'EXISTE'} elseif(-not $" + (Core.Simular ? "true" : "false") + "){New-NetQosPolicy -Name '" + nm + "' -AppPathNameMatchCondition '" + exe + "' -DSCPAction 46 -NetworkProfile All | Out-Null;'CRIADA'}else{'SIM'}", 30000).Trim();
                    if (q.Contains("CRIADA")) Core.Registrar(new Mudanca { Item = id, Tipo = "qos", Alvo = nm, Nome = "qos" });
                }
            }
            Core.Log("   " + JOGOS.Length + " jogos conhecidos otimizados (prioridade alta" + (aff != 0 ? ", fora do núcleo da GPU" : "") + ", QoS nos competitivos)");
        }
        public static void FullscreenOtim(string id)
        {
            Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", "DWord", "2", false);
            Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", "DWord", "1", false);
            Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", "DWord", "1", false);
            Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_EFSEFeatureFlags", "DWord", "0", false);
        }
        public static void FocoJogo(string id)
        {
            Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", "DWord", "0", false); // sem pop-ups de notificação no jogo
        }
        // ===== Sistema =====
        public static void TimerEstavel(string id) { Core.SetBcd(id, "disabledynamictick", "yes"); }
        public static void TarefasTelemetria(string id)
        {
            foreach (var t in new[] {
                @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
                @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
                @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
                @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
                @"\Microsoft\Windows\Autochk\Proxy",
                @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
                @"\Microsoft\Windows\Feedback\Siuf\DmClient",
                @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload" })
                Core.DesligarTarefaSistema(id, t);
        }
        public static void Hibernacao(string id)
        {
            Core.Comando(id, "powercfg.exe", "/hibernate off", "/hibernate on", "Desligar hibernação (libera disco)");
        }

        // ===== CS2: aplica a config competitiva (autoexec) em quem tiver o jogo =====
        public static List<string> CS2CfgDirs()
        {
            var dirs = new List<string>(); var libs = new List<string>();
            string steam = string.IsNullOrEmpty(An.SteamPath) ? null : An.SteamPath.Replace('/', '\\');
            if (!string.IsNullOrEmpty(steam)) libs.Add(steam);
            try
            {
                string lf = steam == null ? null : Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (lf != null && File.Exists(lf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(lf), "\"path\"\\s*\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            }
            catch { }
            foreach (var l in libs.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string cfg = Path.Combine(l, @"steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg");
                if (Directory.Exists(cfg)) dirs.Add(cfg);
            }
            return dirs;
        }

        public static bool TemCS2() { return CS2CfgDirs().Count > 0; }

        public static void ConfigCS2(string id)
        {
            string conteudo = "";
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("cs2_autoexec.cfg")) using (var r = new StreamReader(s)) conteudo = r.ReadToEnd(); }
            catch (Exception e) { Core.Log("   ERRO ao ler autoexec embutido: " + e.Message); return; }
            foreach (var cfg in CS2CfgDirs())
            {
                string ae = Path.Combine(cfg, "autoexec.cfg");
                bool existia = File.Exists(ae);
                string bk = null;
                if (existia) { bk = Path.Combine(Core.Base, "cs2_autoexec_orig_" + Math.Abs(cfg.ToLowerInvariant().GetHashCode()) + ".cfg"); if (!Core.Simular && !File.Exists(bk)) try { File.Copy(ae, bk, true); } catch { } }
                Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = ae, Nome = "cs2cfg", Antes = bk, Existia = existia });
                if (Core.Simular) { Core.Log("   [simulação] escreveria autoexec.cfg em " + cfg); continue; }
                try { File.WriteAllText(ae, conteudo, new UTF8Encoding(false)); Core.Log("   CS2 autoexec aplicado: " + ae + (existia ? " (original guardado)" : "")); }
                catch (Exception e) { Core.Log("   ERRO ao escrever autoexec: " + e.Message); }
            }
            Core.Log("   dica: se não carregar sozinho, adicione  +exec autoexec  nas opções de inicialização do CS2 na Steam.");
        }
    }

    // ===================================================================== desfazer e guardião
    public static class Reverter
    {
        // volta UMA mudança ao valor original
        public static void Desfazer(Mudanca m)
        {
            switch (m.Tipo)
            {
                case "reg":
                    string h = m.Alvo.Substring(0, 4), p = m.Alvo.Substring(5);
                    if (m.Existia) Core.RegSetRaw(h, p, m.Nome, m.Kind, m.Antes); else Core.RegDelete(h, p, m.Nome);
                    break;
                case "power_ativo": if (!string.IsNullOrEmpty(m.Antes)) Core.Run("powercfg.exe", "-setactive " + m.Antes, 10000); break;
                case "power_criado":
                    // o Windows não exclui o plano ativo: reativa o plano original antes
                    var pa = Core.Backup.FirstOrDefault(x => x.Tipo == "power_ativo");
                    if (pa != null && !string.IsNullOrEmpty(pa.Antes)) Core.Run("powercfg.exe", "-setactive " + pa.Antes, 10000);
                    Core.Run("powercfg.exe", "-delete " + m.Alvo, 10000);
                    break;
                case "bcd": Core.Run("bcdedit.exe", m.Existia ? "/set {current} " + m.Nome + " " + m.Antes : "/deletevalue {current} " + m.Nome, 15000); break;
                case "nic": Core.PS("Get-NetAdapterAdvancedProperty -Name '" + m.Alvo + "' -AllProperties | Where-Object { $_.RegistryKeyword -eq '" + m.Nome + "' } | Set-NetAdapterAdvancedProperty -RegistryValue '" + m.Antes + "'", 60000); break;
                case "tcp": Core.Run("netsh.exe", "int tcp set global " + m.Nome + "=" + m.Antes, 15000); break;
                case "mmagent": if (m.Antes == "True") Core.PS("Enable-MMAgent -" + m.Nome, 30000); break;
                case "drs": if (m.Antes != null && m.Antes.StartsWith("0x") && File.Exists(Core.Tool("REI_NvDrs.exe"))) Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + m.Nome + "=" + m.Antes, 20000); break;
                case "qos": Core.PS("Remove-NetQosPolicy -Name '" + m.Alvo + "' -Confirm:$false", 30000); break;
                case "comando": if (!string.IsNullOrEmpty(m.Antes)) Core.Run(m.Alvo, m.Antes, 20000); break;
                case "schtask_off": Core.Run("schtasks.exe", "/Change /TN \"" + m.Alvo + "\" /ENABLE", 10000); break;
                case "arquivo":
                    if (m.Nome == "discord") { foreach (var pr in Process.GetProcessesByName("Discord")) try { pr.Kill(); } catch { } Thread.Sleep(2000); }
                    if (!string.IsNullOrEmpty(m.Antes) && File.Exists(m.Antes)) File.Copy(m.Antes, m.Alvo, true);
                    else if (!m.Existia) { try { File.Delete(m.Alvo); } catch { } } // não havia original: remove o que criamos
                    break;
                case "tarefa":
                    Core.Run("schtasks.exe", "/End /TN \"" + m.Alvo + "\"", 10000);
                    Core.Run("schtasks.exe", "/Delete /F /TN \"" + m.Alvo + "\"", 10000);
                    break;
            }
        }

        // desfaz SÓ uma otimização. Valor dividido com outra otimização ainda ativa fica como está (passa a ser dela).
        public static int Item(string id)
        {
            Core.CarregarBackup();
            int n = 0;
            for (int i = Core.Backup.Count - 1; i >= 0; i--)
            {
                var m = Core.Backup[i];
                if (m.Item != id) { if (m.Tambem != null) m.Tambem.Remove(id); continue; }
                if (m.Tambem != null && m.Tambem.Count > 0) { m.Item = m.Tambem[0]; m.Tambem.RemoveAt(0); continue; }
                try { if (!Core.Simular) Desfazer(m); Core.Log("   desfeito: " + m.Nome); n++; }
                catch (Exception e) { Core.Log("   ERRO ao desfazer " + m.Nome + ": " + e.Message); }
                Core.Backup.RemoveAt(i);
            }
            Core.SalvarBackup();
            return n;
        }

        public static void Tudo()
        {
            Core.CarregarBackup();
            Core.Log("=== DESFAZENDO " + Core.Backup.Count + " mudança(s) ===");
            for (int i = Core.Backup.Count - 1; i >= 0; i--)
            {
                var m = Core.Backup[i];
                try { Desfazer(m); Core.Log("   desfeito: " + m.Tipo + " " + m.Nome); }
                catch (Exception e) { Core.Log("   ERRO ao desfazer " + m.Tipo + " " + m.Nome + ": " + e.Message); }
            }
            foreach (var n in new[] { "REI_GameTuner", "REI_Timer05" }) foreach (var pr in Process.GetProcessesByName(n)) try { if (pr.MainModule.FileName.StartsWith(Core.Bin, StringComparison.OrdinalIgnoreCase)) pr.Kill(); } catch { }
            string bf = Path.Combine(Core.Base, "backup.json");
            if (File.Exists(bf)) File.Move(bf, Path.Combine(Core.Base, "backup_desfeito_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"));
            Core.Backup = new List<Mudanca>();
            var est = Core.CarregarEstado(); est.Fase = "inicio"; est.Ativos.Clear(); Core.SalvarEstado(est);
            Core.Log("=== Tudo desfeito. Reinicie o PC para concluir. ===");
        }

        public static void Guardiao()
        {
            Core.CarregarBackup();
            int fix = 0;
            foreach (var m in Core.Backup)
            {
                try
                {
                    if (m.Tipo == "reg")
                    {
                        string h = m.Alvo.Substring(0, 4), p = m.Alvo.Substring(5), k, v;
                        bool ex = Core.RegGet(h, p, m.Nome, out k, out v);
                        if (!ex || v != m.Depois) { Core.RegSetRaw(h, p, m.Nome, ex ? k : (m.Kind ?? "DWord"), m.Depois); fix++; Core.Log("guardião: corrigido " + m.Alvo + "\\" + m.Nome); }
                    }
                    else if (m.Tipo == "power_ativo")
                    {
                        string ativo = Regex.Match(Core.Run("powercfg.exe", "/getactivescheme", 10000), @"[0-9a-fA-F]{8}-[0-9a-fA-F-]{27}").Value;
                        if (!ativo.Equals(m.Depois, StringComparison.OrdinalIgnoreCase)) { Core.Run("powercfg.exe", "-setactive " + m.Depois, 10000); fix++; Core.Log("guardião: plano de energia reativado"); }
                    }
                    else if (m.Tipo == "bcd")
                    {
                        string cur = Core.BcdGet(m.Nome);
                        if (cur == null || !cur.Equals(m.Depois, StringComparison.OrdinalIgnoreCase)) { Core.Run("bcdedit.exe", "/set {current} " + m.Nome + " " + m.Depois, 15000); fix++; Core.Log("guardião: bcd " + m.Nome + " corrigido"); }
                    }
                    else if (m.Tipo == "tarefa")
                    {
                        if (m.Alvo == "OtimizadorGabriel_Continuar") continue; // tarefa transitória: nunca recriar
                        string q = Core.Run("schtasks.exe", "/Query /TN \"" + m.Alvo + "\"", 10000);
                        if (q.Contains("ERRO") || q.Contains("ERROR")) { Core.Run("schtasks.exe", "/Create /F /TN \"" + m.Alvo + "\" /XML \"" + m.Depois + "\"", 20000); fix++; Core.Log("guardião: tarefa " + m.Alvo + " recriada"); }
                    }
                }
                catch (Exception e) { Core.Log("guardião: erro em " + m.Nome + ": " + e.Message); }
            }
            var drs = Core.Backup.Where(m => m.Tipo == "drs").Select(m => m.Nome + "=" + m.Depois).ToArray();
            if (drs.Length > 0) { string o = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + string.Join(" ", drs), 20000); if (o.Contains("CORRIGIDO")) { fix++; Core.Log("guardião: NVIDIA " + o.Trim()); } }
            File.WriteAllText(Path.Combine(Core.Base, "guardiao_ultimo.txt"), DateTime.Now.ToString("s") + " | corrigidos=" + fix, Encoding.UTF8);
        }
    }

    // ===================================================================== interface
    public class MainForm : Form
    {
        static readonly Color Fundo = Color.FromArgb(18, 18, 22), Painel = Color.FromArgb(30, 30, 38), Texto = Color.FromArgb(235, 235, 240),
            Suave = Color.FromArgb(150, 150, 165), Destaque = Color.FromArgb(255, 122, 26), Verde = Color.FromArgb(70, 200, 120), Vermelho = Color.FromArgb(235, 85, 85);
        static readonly Color Linha = Color.FromArgb(46, 46, 58), Accent2 = Color.FromArgb(120, 70, 20), Trilho = Color.FromArgb(44, 44, 54);
        Label lblPc, lblEtapa, lblPct, lblAviso, lblRec, lblPlano, lblResHdr, lblLogHdr, lblPerfil;
        ListView lvRes;
        Panel pnlPlano, pbTrack, pnlTeste;
        int pbValor;
        List<CheckBox> planoChecks = new List<CheckBox>();
        RadioButton rbJogo, rbSistema, rbRecomendado, rbMaximo, rbSoJogos;
        TextBox txtJogo, txtLog;
        Button btnEscolher, btnOtimizar, btnDesfazer, btnRelatorio;
        Analise an; Estado est; List<Item> plano = new List<Item>();
        bool continuar, ocupado;

        public MainForm(string[] args)
        {
            continuar = args.Contains("--continuar");
            Text = "Otimizador Gabriel" + (Core.Simular ? "  [MODO SIMULAÇÃO - nada é alterado]" : "");
            Width = 1200; Height = 952; StartPosition = FormStartPosition.CenterScreen; BackColor = Fundo; ForeColor = Texto;
            Font = new Font("Segoe UI", 9.5f); MinimumSize = new Size(1040, 760); DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---- cabeçalho com degradê ----
            var header = new Panel { Location = new Point(0, 0), Size = new Size(1200, 78), Dock = DockStyle.Top };
            header.Paint += (s, e) =>
            {
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(header.ClientRectangle, Color.FromArgb(24, 24, 30), Accent2, 0f))
                    e.Graphics.FillRectangle(br, header.ClientRectangle);
                using (var pen = new Pen(Destaque, 2)) e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };
            var logo = new PictureBox { Size = new Size(56, 56), Location = new Point(18, 11), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) logo.Image = Image.FromStream(s); } // PNG 256px = nítido
            catch { try { logo.Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(); } catch { } }
            var titulo = new Label { Text = "Otimizador Gabriel", Font = new Font("Segoe UI Semibold", 21f), AutoSize = true, Location = new Point(82, 10), ForeColor = Texto, BackColor = Color.Transparent };
            var sub = new Label { Text = "Analisa • mede • otimiza • mede de novo   —   com backup e desfazer em 1 clique", AutoSize = true, Location = new Point(85, 48), ForeColor = Color.FromArgb(220, 210, 200), BackColor = Color.Transparent };
            header.Controls.AddRange(new Control[] { logo, titulo, sub });
            Controls.Add(header);

            // ======== FAIXA DE CIMA: info do PC (esq) + perfil/teste/botões (dir) ========
            lblPc = new Label { Location = new Point(20, 92), Size = new Size(620, 200), BackColor = Painel, ForeColor = Texto, Padding = new Padding(12), Font = new Font("Consolas", 9f), Text = "Analisando o PC...", BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(lblPc);
            lblRec = new Label { Location = new Point(20, 298), Size = new Size(620, 60), ForeColor = Destaque, Text = "", Font = new Font("Segoe UI", 8.5f) };
            Controls.Add(lblRec);

            lblPerfil = new Label { Text = "PERFIL:", Location = new Point(664, 94), AutoSize = true, ForeColor = Suave, Font = new Font("Segoe UI Semibold", 9f) };
            rbRecomendado = MkRadio("Recomendado", new Point(724, 92), true);
            rbMaximo = MkRadio("Máximo", new Point(858, 92), false);
            rbSoJogos = MkRadio("Só jogos", new Point(952, 92), false);
            rbRecomendado.CheckedChanged += (s, e) => { if (rbRecomendado.Checked) AplicarPerfil("Recomendado"); };
            rbMaximo.CheckedChanged += (s, e) => { if (rbMaximo.Checked) AplicarPerfil("Máximo"); };
            rbSoJogos.CheckedChanged += (s, e) => { if (rbSoJogos.Checked) AplicarPerfil("Só jogos"); };
            Controls.AddRange(new Control[] { lblPerfil, rbRecomendado, rbMaximo, rbSoJogos });

            pnlTeste = new Panel { Location = new Point(664, 120), Size = new Size(516, 116), BackColor = Painel };
            pnlTeste.Paint += (s, e) => { using (var p = new Pen(Linha)) e.Graphics.DrawRectangle(p, 0, 0, pnlTeste.Width - 1, pnlTeste.Height - 1); };
            var tTeste = new Label { Text = "TESTE DE DESEMPENHO  (antes × depois)", Location = new Point(12, 8), AutoSize = true, ForeColor = Suave, Font = new Font("Segoe UI Semibold", 8.5f), BackColor = Color.Transparent };
            rbSistema = new RadioButton { Text = "Automático do sistema (não precisa fazer nada)", Location = new Point(12, 28), AutoSize = true, Checked = true, ForeColor = Texto, BackColor = Color.Transparent };
            rbJogo = new RadioButton { Text = "Jogo/app (você aperta F10 na cena):", Location = new Point(12, 52), AutoSize = true, Checked = false, ForeColor = Texto, BackColor = Color.Transparent };
            txtJogo = new TextBox { Location = new Point(14, 80), Size = new Size(346, 24), BackColor = Fundo, ForeColor = Texto, BorderStyle = BorderStyle.FixedSingle };
            btnEscolher = MkBtn("Escolher…", new Point(368, 79), new Size(136, 26), Linha);
            btnEscolher.Click += (s, e) => EscolherJogo();
            pnlTeste.Controls.AddRange(new Control[] { tTeste, rbSistema, rbJogo, txtJogo, btnEscolher });
            Controls.Add(pnlTeste);

            btnOtimizar = MkBtn("OTIMIZAR AGORA", new Point(664, 246), new Size(300, 50), Destaque);
            btnOtimizar.Font = new Font("Segoe UI Semibold", 14f); btnOtimizar.ForeColor = Color.Black;
            btnOtimizar.Click += (s, e) => Iniciar();
            btnDesfazer = MkBtn("Desfazer tudo", new Point(972, 246), new Size(100, 50), Linha); btnDesfazer.Click += (s, e) => Desfazer();
            btnRelatorio = MkBtn("Relatório", new Point(1080, 246), new Size(100, 50), Linha); btnRelatorio.Click += (s, e) => AbrirRelatorio();
            Controls.AddRange(new Control[] { btnOtimizar, btnDesfazer, btnRelatorio });

            // barra de progresso limpa (feita à mão, cantos arredondados)
            pbTrack = new Panel { Location = new Point(664, 312), Size = new Size(452, 14), BackColor = Fundo };
            pbTrack.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var full = new Rectangle(0, 0, pbTrack.Width - 1, pbTrack.Height - 1);
                using (var pTrack = Rounded(full, 7)) using (var b = new SolidBrush(Trilho)) g.FillPath(b, pTrack);
                int w = (int)((pbTrack.Width - 2) * Math.Max(0, Math.Min(100, pbValor)) / 100.0);
                if (w > 6) { var fill = new Rectangle(1, 1, w, pbTrack.Height - 3); using (var pf = Rounded(fill, 6)) using (var bf = new SolidBrush(Destaque)) g.FillPath(bf, pf); }
            };
            lblPct = new Label { Location = new Point(1124, 306), Size = new Size(56, 26), Font = new Font("Segoe UI Semibold", 13f), Text = "0%", ForeColor = Destaque };
            lblEtapa = new Label { Location = new Point(664, 334), Size = new Size(516, 24), ForeColor = Texto, Text = "" };
            Controls.AddRange(new Control[] { pbTrack, lblPct, lblEtapa });

            // ======== FAIXA DE BAIXO: a lista (antes) OU resultado+registro (depois), no mesmo espaço ========
            lblPlano = new Label { Text = "O QUE VAI SER OTIMIZADO  —  desmarque o que não quiser", Location = new Point(20, 372), AutoSize = true, ForeColor = Suave, Font = new Font("Segoe UI Semibold", 9f) };
            Controls.Add(lblPlano);
            pnlPlano = new Panel { Location = new Point(20, 394), Size = new Size(1160, 532), BackColor = Painel, BorderStyle = BorderStyle.FixedSingle, AutoScroll = false };
            Controls.Add(pnlPlano);

            lblResHdr = new Label { Text = "RESULTADO", Location = new Point(20, 372), AutoSize = true, ForeColor = Suave, Font = new Font("Segoe UI Semibold", 9f), Visible = false };
            lblLogHdr = new Label { Text = "REGISTRO", Location = new Point(604, 372), AutoSize = true, ForeColor = Suave, Font = new Font("Segoe UI Semibold", 9f), Visible = false };
            Controls.AddRange(new Control[] { lblResHdr, lblLogHdr });

            lblAviso = new Label { Location = new Point(20, 394), Size = new Size(1160, 0), BackColor = Color.FromArgb(255, 214, 0), ForeColor = Color.Black, Font = new Font("Segoe UI Semibold", 11f), Padding = new Padding(10), Visible = false };
            Controls.Add(lblAviso);

            lvRes = new ListView { Location = new Point(20, 394), Size = new Size(560, 532), View = View.Details, FullRowSelect = true, BackColor = Painel, ForeColor = Texto, BorderStyle = BorderStyle.FixedSingle, HeaderStyle = ColumnHeaderStyle.Nonclickable, OwnerDraw = true, Visible = false };
            lvRes.Columns.Add("Métrica", 212); lvRes.Columns.Add("Antes", 78); lvRes.Columns.Add("Depois", 78); lvRes.Columns.Add("Ganho", 178);
            lvRes.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Trilho)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, new Font("Segoe UI Semibold", 8.5f), e.Bounds, Suave, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
            };
            lvRes.DrawSubItem += (s, e) =>
            {
                using (var b = new SolidBrush(Painel)) e.Graphics.FillRectangle(b, e.Bounds);
                var col = e.Item.UseItemStyleForSubItems ? e.Item.ForeColor : e.SubItem.ForeColor;
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lvRes.Font, e.Bounds, col, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.LeftAndRightPadding);
            };
            lvRes.DrawItem += (s, e) => { };
            Controls.Add(lvRes);

            txtLog = new TextBox { Location = new Point(604, 394), Size = new Size(576, 532), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BackColor = Color.FromArgb(12, 12, 15), ForeColor = Color.FromArgb(190, 190, 200), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 8.5f), Visible = false };
            Controls.Add(txtLog);

            Core.OnLog = s => { try { BeginInvoke(new Action(() => { txtLog.AppendText(s + "\r\n"); })); } catch { } };
            Shown += (s, e) => new Thread(Preparar) { IsBackground = true }.Start();
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1; // barra de título escura (Win10 1809+/Win11): tenta os dois atributos conhecidos
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
            try { DwmSetWindowAttribute(Handle, 19, ref on, 4); } catch { }
        }

        RadioButton MkRadio(string t, Point p, bool chk)
        {
            return new RadioButton { Text = t, Location = p, AutoSize = true, Checked = chk, ForeColor = Texto, Font = new Font("Segoe UI", 9f), BackColor = Color.Transparent };
        }

        Button MkBtn(string t, Point p, Size sz, Color bg)
        {
            var b = new Button { Text = t, Location = p, Size = sz, BackColor = bg, ForeColor = (bg == Destaque ? Color.Black : Texto), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            var hover = Color.FromArgb(Math.Min(255, bg.R + 28), Math.Min(255, bg.G + 28), Math.Min(255, bg.B + 28));
            b.FlatAppearance.MouseOverBackColor = hover; b.FlatAppearance.MouseDownBackColor = bg;
            return b;
        }

        void UI(Action a) { try { BeginInvoke(a); } catch { } }
        static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int rad)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath(); int d = rad * 2;
            if (d > r.Width) d = r.Width; if (d > r.Height) d = r.Height; if (d < 2) d = 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        void Progresso(int pct, string etapa) { UI(() => { pbValor = Math.Max(0, Math.Min(100, pct)); pbTrack.Invalidate(); lblPct.Text = pbValor + "%"; if (etapa != null) lblEtapa.Text = etapa; }); }

        // alterna a faixa de baixo entre a LISTA (antes) e RESULTADO+REGISTRO (durante/depois) — mesmo espaço, sem rolagem
        void ModoResultados(bool r)
        {
            lblPlano.Visible = pnlPlano.Visible = !r;
            lblPerfil.Visible = rbRecomendado.Visible = rbMaximo.Visible = rbSoJogos.Visible = !r;
            pnlTeste.Visible = !r;
            lblResHdr.Visible = lblLogHdr.Visible = lvRes.Visible = txtLog.Visible = r;
        }
        void Aviso(string t)
        {
            UI(() =>
            {
                bool on = !string.IsNullOrEmpty(t); lblAviso.Text = t; lblAviso.Visible = on;
                lblAviso.Height = on ? 82 : 0;
                if (on) { lblAviso.BringToFront(); System.Media.SystemSounds.Exclamation.Play(); }
            });
        }

        void Preparar()
        {
            try
            {
                Directory.CreateDirectory(Core.Base);
                Progresso(2, "Preparando ferramentas...");
                Core.ExtrairFerramentas();
                est = Core.CarregarEstado();
                Core.CarregarBackup();
                Progresso(5, "Analisando todas as peças e configurações do PC...");
                an = Analisador.Rodar();
                Otim.An = an; Otim.Est = est;
                UI(MostrarPc);
                if (continuar) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); // some com a tarefa transitória, haja o que houver
                if (est.Fase == "aguardando_reboot")
                {
                    UI(() => { if (!string.IsNullOrEmpty(est.JogoExe)) { rbJogo.Checked = true; txtJogo.Text = est.JogoExe; } MontarPlano(); btnOtimizar.Text = "FAZER TESTE FINAL"; });
                    Progresso(85, "PC reiniciado. Falta o teste DEPOIS para medir o ganho.");
                    Core.Log("Continuação após reinício: pronto para o teste final.");
                    if (continuar) UI(() => Iniciar());  // só auto-roda o teste final quando o estado realmente espera por ele
                }
                else if (est.Fase == "concluido")
                {
                    UI(() => { MontarPlano(); MostrarResultados(); btnOtimizar.Text = "OTIMIZAR DE NOVO"; });
                    Progresso(100, "Otimização concluída. Resultados abaixo.");
                }
                else { UI(MontarPlano); Progresso(10, "Análise concluída. Escolha o teste e clique em OTIMIZAR AGORA."); }
            }
            catch (Exception e) { Core.Log("ERRO na preparação: " + e); }
        }

        void MostrarPc()
        {
            var sb = new StringBuilder();
            sb.AppendLine("CPU     " + an.Cpu + "  (" + an.Nucleos + " núcleos / " + an.Threads + " threads)");
            sb.AppendLine("GPU     " + an.GpuNome + "  (driver " + an.GpuDriver + ")");
            sb.AppendLine("RAM     " + an.RamTexto);
            sb.AppendLine("Placa   " + an.Placa + "  (BIOS " + an.Bios + ")");
            sb.AppendLine("Disco   " + string.Join(" | ", an.Discos));
            sb.AppendLine("Rede    " + string.Join(" | ", an.Redes));
            sb.AppendLine("Sistema " + an.Windows);
            sb.AppendLine("Energia " + an.Plano + (an.Notebook ? "  (notebook)" : ""));
            sb.AppendLine("VBS     " + (an.Vbs == 2 ? "LIGADO (custa desempenho)" : an.Vbs == 0 ? "desligado" : "configurado") + (an.Hypervisor ? " | hipervisor ativo" : ""));
            lblPc.Text = sb.ToString();
            lblRec.Text = an.Recomendacoes.Count > 0 ? "BIOS (o app não mexe, você ganha mais ligando):  " + string.Join("  •  ", an.Recomendacoes) : "";
        }

        void Add(string id, string titulo, string origem, bool reboot, string motivo, Action<string> f, bool? marcado = null, string categoria = "Sistema")
        {
            plano.Add(new Item { Id = id, Titulo = titulo, Origem = origem, Reboot = reboot, Motivo = motivo, Marcado = marcado, Categoria = categoria, Aplicar = () => f(id) });
        }

        void MontarPlano()
        {
            plano.Clear();
            bool precisaHyper = an.Wsl || an.Docker || an.HyperV || an.Vmp || an.Sandbox;
            const string ENE = "Energia & CPU", GPU = "GPU & Jogos", RED = "Rede", PER = "Periféricos", INT = "Interface", SIS = "Sistema", LIMP = "Limpeza (apaga arquivos)";
            Add("energia", "Plano de energia de desempenho máximo", "Gemini+Claude", false, null, Otim.PlanoEnergia, null, ENE);
            Add("prioridade", "Prioridade do Windows para o app em primeiro plano", "Gemini", false, null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", "DWord", "38", false), null, ENE);
            Add("timer", "Timer do sistema em 0,5 ms", "Gemini", true, null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", "DWord", "1", true), null, ENE);
            Add("timerestavel", "Timer estável (disabledynamictick) — menos jitter", "Claude", true, null, Otim.TimerEstavel, null, ENE);
            Add("memoria", "Kernel na RAM, sem compressão de memória", "Gemini", true, an.RamGB < 16 ? "pulado: < 16 GB" : null, Otim.Memoria, null, ENE);
            Add("throttling", "Desligar Power Throttling", "Gemini", true, an.Notebook ? "pulado: notebook" : null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", "DWord", "1", true), null, ENE);
            Add("mmcss", "Jogos com prioridade de CPU/GPU (MMCSS) e sem limite de rede", "Claude", false, null, id =>
            {
                string sp = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
                Core.SetReg(id, "HKLM", sp, "SystemResponsiveness", "DWord", "10", false);
                Core.SetReg(id, "HKLM", sp, "NetworkThrottlingIndex", "DWord", "4294967295", false);
                string t = sp + @"\Tasks\Games";
                Core.SetReg(id, "HKLM", t, "GPU Priority", "DWord", "8", false);
                Core.SetReg(id, "HKLM", t, "Priority", "DWord", "6", false);
                Core.SetReg(id, "HKLM", t, "Scheduling Category", "String", "High", false);
                Core.SetReg(id, "HKLM", t, "SFIO Priority", "String", "High", false);
            }, null, ENE);
            // ---- GPU & Jogos ----
            Add("graficos", "HAGS, otimização de jogos em janela, Modo de Jogo", "Gemini", true, null, Otim.Graficos, null, GPU);
            Add("gamedvr", "Desligar gravação em segundo plano (Game DVR)", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"System\GameConfigStore", "GameDVR_Enabled", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", "DWord", "0", false);
            }, null, GPU);
            Add("fullscreen", "Modo tela cheia otimizado (menos input lag)", "Claude", false, null, Otim.FullscreenOtim, null, GPU);
            Add("focojogo", "Foco total em jogo (sem pop-ups de notificação)", "Claude", false, null, Otim.FocoJogo, null, GPU);
            Add("msi", "Placa de vídeo em modo MSI", "Gemini", true, (an.Nvidia || an.Amd) ? null : "pulado: sem GPU dedicada", Otim.Msi, null, GPU);
            Add("nvidia", "NVIDIA: Low Latency + cache de shader ilimitado", "Gemini", false, an.Nvidia ? null : "pulado: não é NVIDIA", Otim.Nvidia, null, GPU);
            Add("nvidiamax", "NVIDIA: energia em desempenho máximo", "Claude", false, an.Nvidia ? null : "pulado: não é NVIDIA", Otim.NvidiaMax, null, GPU);
            Add("jogosconhecidos", "Otimizar jogos conhecidos (CS2, GTA V, Valorant, Minecraft, Fortnite, LoL…)", "Claude", false, null, Otim.JogosConhecidos, null, GPU);
            Add("cs2cfg", "CS2: aplicar a config competitiva do Gabriel (autoexec)", "Gabriel", false, Otim.TemCS2() ? null : "pulado: CS2 não instalado", Otim.ConfigCS2, null, GPU);
            Add("jogo", "Jogo escolhido no teste: prioridade alta, fora do núcleo da GPU, pausa HWiNFO", "Claude", false, null, Otim.Jogo, null, GPU);
            // ---- Rede ----
            Add("rede", "Rede com fio sem economia/moderação; TCP enxuto", "Gemini", true, an.EthernetAtiva ? null : "pulado: sem cabo", Otim.Rede, null, RED);
            Add("nagle", "Rede anti-lag: desligar Nagle nas interfaces ativas", "Claude", false, null, Otim.RedeNagle, null, RED);
            // ---- Periféricos ----
            Add("mouse", "Mouse 1:1 (sem aceleração do Windows)", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseSpeed", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold1", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Mouse", "MouseThreshold2", "String", "0", false);
            }, null, PER);
            Add("mouse2", "Mouse pró-gamer (fila de entrada menor)", "Claude", true, null, Otim.Mouse2, null, PER);
            Add("teclado", "Teclado pró-gamer (resposta rápida, fila menor)", "Claude", true, null, Otim.Teclado, null, PER);
            Add("audiomic", "Áudio e microfone sem 'ducking' (não abaixa o som do jogo)", "Claude", false, null, Otim.AudioMic, null, PER);
            Add("usb", "USB sempre acordado (mouse/teclado/fone não dormem)", "Claude", true, null, Otim.UsbSempreAcordado, null, PER);
            Add("discord", "Discord: sem aceleração, prioridade baixa, isolado", "Gemini+Claude", false, an.Discord ? null : "pulado: sem Discord", Otim.Discord, null, PER);
            // ---- Interface ----
            Add("visual", "Sem transparência e animações do Windows", "Gemini", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", "DWord", "0", false);
            }, null, INT);
            Add("menurapido", "Menus e inicialização mais rápidos (sem atrasos artificiais)", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "MenuShowDelay", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "AutoEndTasks", "String", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", "DWord", "0", false);
            }, null, INT);
            Add("visualperf", "Efeitos visuais em DESEMPENHO MÁXIMO (tira sombras e animações)", "Claude", false, null, id =>
            {
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", "DWord", "2", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "UserPreferencesMask", "Binary", Convert.ToBase64String(new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 }), false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop", "DragFullWindows", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "String", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", "DWord", "0", false);
            }, an.Fraco, INT);
            // ---- Sistema ----
            Add("vbs", "Desligar VBS/HVCI e hipervisor (maior ganho de CPU/RAM)", "Gemini", true,
                precisaHyper ? "pulado: WSL2/Docker/Hyper-V" : (an.Vbs == 0 && !an.Hypervisor ? "já desligado" : null), Otim.Vbs, null, SIS);
            Add("fastboot", "Desligar Inicialização Rápida (boot limpo)", "Gemini", false, null,
                id => Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", "DWord", "0", false), null, SIS);
            Add("servicos", "Desligar serviços inúteis (telemetria, mapas, erros…)", "Gemini+Claude", true, null, Otim.Servicos, null, SIS);
            Add("servicos2", "Desligar mais serviços sem uso (Fax, Geolocalização, Diagnóstico)", "Claude", false, null, id =>
            {
                Core.SetServico(id, "Fax", 4); Core.SetServico(id, "lfsvc", 4); Core.SetServico(id, "WpcMonSvc", 4);
                Core.SetServico(id, "wisvc", 4); Core.SetServico(id, "PcaSvc", 4);
            }, null, SIS);
            Add("telemetria2", "Desligar apps em segundo plano, sugestões, anúncios e busca na web do Menu", "Claude", false, null, id =>
            {
                string cd = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                foreach (var n in new[] { "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-310093Enabled", "SubscribedContent-338393Enabled", "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled", "SoftLandingEnabled", "RotatingLockScreenOverlayEnabled" })
                    Core.SetReg(id, "HKCU", cd, n, "DWord", "0", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", "DWord", "1", false);
                Core.SetReg(id, "HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", "DWord", "0", false);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCortana", "DWord", "0", false);
            }, null, SIS);
            Add("tarefastelem", "Desligar tarefas agendadas de telemetria do Windows", "Claude", false, null, Otim.TarefasTelemetria, null, SIS);
            Add("sysmain", "Desligar SysMain/Superfetch (acelera em SSD)", "Claude", true, an.DiscoSsd ? null : "pulado: disco é HD (ajuda em HD)", Otim.SysMain, null, SIS);
            Add("indexacao", "Desligar a indexação de busca (libera disco/CPU; a busca fica mais lenta)", "Claude", true, null,
                id => Core.SetServico(id, "WSearch", 4), an.Fraco, SIS);
            Add("hibernacao", "Desligar hibernação (libera vários GB de disco)", "Claude", false, an.Notebook ? "pulado: notebook" : null, Otim.Hibernacao, an.Fraco, SIS);
            // ---- Limpeza (apaga arquivos de verdade; NÃO tem desfazer) ----
            Add("limptemp", "Limpar arquivos temporários", "Claude", false, null, Otim.LimparTemp, null, LIMP);
            Add("limpupdate", "Limpar cache do Windows Update", "Claude", false, null, Otim.LimparUpdate, null, LIMP);
            Add("limplixeira", "Esvaziar lixeira e cache de miniaturas", "Claude", false, null, Otim.LimparLixeiraThumbs, null, LIMP);
            Add("limpprefetch", "Limpar prefetch e cache de DNS", "Claude", false, null, Otim.LimparPrefetchDns, null, LIMP);
            // ---- Persistência (sempre por último) ----
            Add("residentes", "Timer 0,5 ms + GameTuner + Guardião (mantém tudo após reiniciar)", "Claude", false, null, Otim.Residentes, null, SIS);

            // monta em 2 COLUNAS, sem rolagem (categorias inteiras distribuídas entre as colunas)
            string[] ordem = { ENE, GPU, RED, PER, INT, SIS, LIMP };
            var cats = ordem.Concat(plano.Select(p => p.Categoria)).Distinct().Where(c => plano.Any(p => p.Categoria == c)).ToList();
            int totalLinhas = cats.Sum(c => 1 + plano.Count(p => p.Categoria == c));
            int meio = totalLinhas / 2, run = 0, corte = 1;
            for (int i = 0; i < cats.Count; i++)
            {
                int cat = 1 + plano.Count(p => p.Categoria == cats[i]);
                if (run + cat >= meio) { corte = (run > 0 && Math.Abs((run + cat) - meio) >= Math.Abs(meio - run)) ? i : i + 1; break; }
                run += cat;
            }
            if (corte < 1) corte = 1; if (corte >= cats.Count) corte = cats.Count - 1;

            pnlPlano.SuspendLayout(); pnlPlano.Controls.Clear(); planoChecks.Clear();
            int colW = (pnlPlano.ClientSize.Width - 24) / 2;   // 2 colunas
            int[] colX = { 10, 14 + colW };
            int rowH = 18, hdrH = 20;
            Action<int, List<string>> montarColuna = (x, lista) =>
            {
                int y = 10;
                foreach (var cat in lista)
                {
                    var daCat = plano.Where(p => p.Categoria == cat).ToList();
                    if (daCat.Count == 0) continue;
                    pnlPlano.Controls.Add(new Label { Text = cat.ToUpperInvariant(), Location = new Point(x, y), AutoSize = true, ForeColor = Destaque, Font = new Font("Segoe UI Semibold", 9f), BackColor = Color.Transparent });
                    y += hdrH;
                    foreach (var it in daCat)
                    {
                        bool pulado = it.Motivo != null;
                        string txt = it.Titulo + (it.Reboot ? "  (reinício)" : "");
                        if (pulado) txt += "  — " + it.Motivo;
                        var cb = new CheckBox
                        {
                            Text = txt, Location = new Point(x + 4, y), Size = new Size(colW - 10, 20), Tag = it,
                            Checked = !pulado && (it.Marcado ?? true), Enabled = !pulado, ForeColor = pulado ? Suave : Texto,
                            BackColor = Painel, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true
                        };
                        cb.Size = new Size(colW - 10, 17);
                        cb.FlatAppearance.BorderColor = Linha; cb.FlatAppearance.CheckedBackColor = Destaque;
                        pnlPlano.Controls.Add(cb); planoChecks.Add(cb); y += rowH;
                    }
                    y += 3;
                }
            };
            montarColuna(colX[0], cats.Take(corte).ToList());
            montarColuna(colX[1], cats.Skip(corte).ToList());
            pnlPlano.ResumeLayout();
        }

        // perfis: Recomendado (padrão), Máximo (tudo aplicável), Só jogos (só o que afeta jogo)
        void AplicarPerfil(string perfil)
        {
            var jogoCats = new HashSet<string> { "GPU & Jogos", "Rede", "Periféricos", "Energia & CPU" };
            foreach (var cb in planoChecks)
            {
                var it = (Item)cb.Tag;
                if (it.Motivo != null) { cb.Checked = false; continue; }
                if (perfil == "Máximo") cb.Checked = true;
                else if (perfil == "Só jogos") cb.Checked = jogoCats.Contains(it.Categoria) || it.Id == "residentes";
                else cb.Checked = it.Marcado ?? true; // Recomendado
            }
        }

        void EscolherJogo()
        {
            using (var d = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolha o .exe do jogo/app para o teste" })
            {
                string common = string.IsNullOrEmpty(an == null ? null : an.SteamPath) ? null : Path.Combine(an.SteamPath.Replace('/', '\\'), @"steamapps\common");
                if (common != null && Directory.Exists(common)) d.InitialDirectory = common;
                if (d.ShowDialog(this) == DialogResult.OK) { txtJogo.Text = d.FileName; rbJogo.Checked = true; }
            }
        }

        void Iniciar()
        {
            if (ocupado || an == null) return;
            bool fase2 = est.Fase == "aguardando_reboot";
            if (rbJogo.Checked && !File.Exists(txtJogo.Text))
            {
                if (fase2) { Core.Log("teste final: jogo não encontrado (" + txtJogo.Text + "), medindo só o sistema."); est.JogoExe = null; rbJogo.Checked = false; rbSistema.Checked = true; }
                else { MessageBox.Show(this, "Escolha o .exe do jogo (ou marque 'Só teste automático do sistema').", "Otimizador Gabriel"); return; }
            }
            est.JogoExe = rbJogo.Checked ? txtJogo.Text : null;
            var marcados = planoChecks.Where(cb => cb.Checked).Select(cb => (Item)cb.Tag).ToList();
            var desmarcados = planoChecks.Where(cb => !cb.Checked).Select(cb => ((Item)cb.Tag).Titulo).ToList();
            // sem dialogo extra aqui: o clique em OTIMIZAR AGORA ja e a confirmacao
            ocupado = true; btnOtimizar.Enabled = btnDesfazer.Enabled = false;
            ModoResultados(true); // some com a lista, mostra registro + resultado no mesmo espaço
            new Thread(() => Fluxo(marcados, desmarcados, fase2)) { IsBackground = true }.Start();
        }

        void Fluxo(List<Item> marcados, List<string> desmarcados, bool fase2)
        {
            try
            {
                if (!fase2)
                {
                    // ---------- TESTE ANTES (10 -> 30%)
                    Progresso(12, "Teste ANTES...");
                    est.SistemaAntes = Testes.Sistema(e => Progresso(15, e), est);
                    if (est.JogoExe != null) { Progresso(20, null); est.JogoAntes = Testes.Jogo(est.JogoExe, "ANTES", e => Progresso(22, e), Aviso); }
                    est.Data = DateTime.Now.ToString("s"); Core.SalvarEstado(est);
                    // ---------- BACKUP (30 -> 35%)
                    Progresso(31, "Criando ponto de restauração do Windows...");
                    if (!Core.Simular)
                    {
                        string r = Core.PS("Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" -ErrorAction SilentlyContinue; Checkpoint-Computer -Description 'Otimizador Gabriel - antes' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop; 'OK'", 180000);
                        Core.Log("Ponto de restauração: " + (r.Contains("OK") ? "criado" : "não criado (" + r.Trim() + ") - o backup próprio do app continua valendo"));
                    }
                    // ---------- OTIMIZAÇÕES (35 -> 85%)
                    est.Aplicados.Clear(); est.Pulados.Clear();
                    for (int i = 0; i < marcados.Count; i++)
                    {
                        var it = marcados[i];
                        Progresso(35 + 50 * i / Math.Max(1, marcados.Count), "Otimizando: " + it.Titulo);
                        Core.Log("> " + it.Titulo);
                        if (it.Id == "jogo" && est.JogoExe == null) { Core.Log("   (sem jogo escolhido: pulado)"); est.Pulados.Add(it.Titulo); continue; }
                        if (Otim.Ativar(it)) est.Aplicados.Add(it.Titulo); else est.Pulados.Add(it.Titulo);
                    }
                    est.Pulados.AddRange(desmarcados);
                    Progresso(85, "Otimizações aplicadas.");
                    bool reboot = Core.Backup.Any(m => m.Reboot && m.Antes != m.Depois);
                    if (Core.Simular) Core.Log("SIMULAÇÃO: nada foi alterado. Rodando o teste final mesmo assim (para validar a tela de resultados).");
                    else if (reboot)
                    {
                        est.Fase = "aguardando_reboot"; Core.SalvarEstado(est);
                        Core.Tarefa("continuar", "OtimizadorGabriel_Continuar", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--continuar", 20, "Teste final após reiniciar", false);
                        Progresso(85, "Aplicado. Reinicie quando quiser para ativar tudo — nada reinicia sozinho.");
                        UI(() =>
                        {
                            // NUNCA reinicia sozinho: só reinicia se o usuário escolher "Sim"
                            var res = MessageBox.Show(this, "Tudo aplicado!\n\nAlgumas otimizações só valem depois de reiniciar o PC.\nQuando você reiniciar, o teste final abre sozinho e mostra o ganho.\n\nReiniciar agora?\n\n[ Sim ] reinicia agora\n[ Não ] eu reinicio quando quiser (nada reinicia sozinho)", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                            if (res == DialogResult.Yes) Core.Run("shutdown.exe", "/r /t 5 /c \"Otimizador Gabriel: reiniciando\"", 10000);
                        });
                        return;
                    }
                }
                // ---------- TESTE DEPOIS (85 -> 100%)
                Progresso(87, "Teste DEPOIS...");
                Thread.Sleep(fase2 ? 45000 : 20000); // deixa o Windows assentar (boot / ponto de restauração) antes de medir
                est.SistemaDepois = Testes.Sistema(e => Progresso(90, e), est);
                if (est.JogoExe != null) est.JogoDepois = Testes.Jogo(est.JogoExe, "DEPOIS", e => Progresso(94, e), Aviso);
                est.Fase = "concluido"; Core.SalvarEstado(est);
                UI(MostrarResultados);
                GerarRelatorio();
                Progresso(100, "Concluído! Veja os ganhos abaixo.");
            }
            catch (Exception e) { Core.Log("ERRO: " + e); }
            finally { ocupado = false; UI(() => { btnOtimizar.Enabled = btnDesfazer.Enabled = true; }); }
        }

        // nome, chave, maior é melhor?
        static readonly string[][] MetJogo = { new[] { "FPS médio", "avg_fps", "1" }, new[] { "1% low (quedas)", "one_pct_low_fps", "1" }, new[] { "0,1% low (travadas)", "point_one_pct_low_fps", "1" }, new[] { "Frametime P99 (ms)", "p99_frametime_ms", "0" }, new[] { "Pior quadro (ms)", "max_frametime_ms", "0" } };
        static readonly string[][] MetSis = { new[] { "Latência cache L3 (ns)", "l3_latency_ns", "0" }, new[] { "Latência da RAM (ns)", "dram_latency_ns", "0" }, new[] { "Banda da RAM (GB/s)", "dram_read_bw_gbs", "1" }, new[] { "Timer: atraso médio (ms)", "timer_1ms_avg_ms", "0" }, new[] { "Timer: variação (ms)", "timer_1ms_sd_ms", "0" }, new[] { "Timer: pior atraso (ms)", "timer_1ms_max_ms", "0" }, new[] { "Interrupções DPC+ISR (ms/10s)", "dpcisr_total_ms", "0" }, new[] { "Maior DPC/ISR (µs)", "dpc_max_us", "0" }, new[] { "GPU: banda VRAM (GB/s)", "gddr7_stream_bw_gbs", "1" }, new[] { "GPU: FP32 (TFLOPS)", "gpu_fp32_tflops", "1" } };

        // ganho só conta se a diferença for maior que a variação entre repetições (senão: empate/ruído)
        static string Ganho(double a, double d, bool maiorMelhor, double ruido)
        {
            if (double.IsNaN(a) || double.IsNaN(d) || a == 0) return "";
            double g = (maiorMelhor ? (d - a) / a : (a - d) / a) * 100;
            string t = (g >= 0 ? "+" : "") + g.ToString("F1") + "%";
            if (!double.IsNaN(ruido) && Math.Abs(d - a) <= ruido) return "≈ " + t + " (ruído)";
            return t;
        }

        static double Ruido(Dictionary<string, double> a, Dictionary<string, double> d, string k)
        {
            double ra = double.NaN, rd = double.NaN, t;
            if (a != null && a.TryGetValue(k + "__r", out t)) ra = t;
            if (d != null && d.TryGetValue(k + "__r", out t)) rd = t;
            if (double.IsNaN(ra) && double.IsNaN(rd)) return double.NaN;
            return Math.Max(double.IsNaN(ra) ? 0 : ra, double.IsNaN(rd) ? 0 : rd);
        }

        void Linhas(string grupo, string[][] mets, Dictionary<string, double> a, Dictionary<string, double> d)
        {
            if (a == null || a.Count == 0) return;
            var g = new ListViewItem(new[] { grupo, "", "", "" }) { ForeColor = Destaque }; lvRes.Items.Add(g);
            foreach (var m in mets)
            {
                double va, vd; if (!a.TryGetValue(m[1], out va)) continue; if (d == null || !d.TryGetValue(m[1], out vd)) vd = double.NaN;
                string gg = Ganho(va, vd, m[2] == "1", Ruido(a, d, m[1]));
                var li = new ListViewItem(new[] { "  " + m[0], va.ToString("F2"), double.IsNaN(vd) ? "-" : vd.ToString("F2"), gg });
                li.UseItemStyleForSubItems = false;
                if (gg.StartsWith("≈")) li.SubItems[3].ForeColor = Suave; else if (gg.StartsWith("+")) li.SubItems[3].ForeColor = Verde; else if (gg.StartsWith("-")) li.SubItems[3].ForeColor = Vermelho;
                lvRes.Items.Add(li);
            }
        }

        void MostrarResultados()
        {
            ModoResultados(true);
            lvRes.Items.Clear();
            Linhas("JOGO: " + (est.JogoExe == null ? "" : Path.GetFileName(est.JogoExe)), MetJogo, est.JogoAntes, est.JogoDepois);
            Linhas("SISTEMA", MetSis, est.SistemaAntes, est.SistemaDepois);
        }

        void GerarRelatorio()
        {
            var sb = new StringBuilder();
            sb.AppendLine("OTIMIZADOR GABRIEL - RELATÓRIO (" + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + ")\r\n");
            sb.AppendLine(lblPc.Text);
            foreach (var r in an.Recomendacoes) sb.AppendLine("BIOS: " + r);
            sb.AppendLine("\r\nRESULTADOS (antes -> depois, ganho):");
            Action<string[][], Dictionary<string, double>, Dictionary<string, double>> L = (mets, a, d) =>
            {
                if (a == null) return;
                foreach (var m in mets) { double va, vd; if (a.TryGetValue(m[1], out va) && d != null && d.TryGetValue(m[1], out vd)) sb.AppendLine(string.Format("  {0,-32} {1,10:F2} -> {2,10:F2}   {3}", m[0], va, vd, Ganho(va, vd, m[2] == "1", Ruido(a, d, m[1])))); }
            };
            L(MetJogo, est.JogoAntes, est.JogoDepois); L(MetSis, est.SistemaAntes, est.SistemaDepois);
            sb.AppendLine("  (≈ ... (ruído) = diferença menor que a variação entre repetições do mesmo teste: não conta como ganho)");
            sb.AppendLine("\r\nAPLICADO:"); foreach (var a in est.Aplicados) sb.AppendLine("  + " + a);
            sb.AppendLine("\r\nNÃO APLICADO:"); foreach (var a in est.Pulados) sb.AppendLine("  - " + a);
            sb.AppendLine("\r\nPara desfazer: abra o app e clique em 'Desfazer tudo'. Backup em " + Core.Base);
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OtimizadorGabriel_Relatorio.txt");
            try { File.WriteAllText(f, sb.ToString(), Encoding.UTF8); File.Copy(f, Path.Combine(Core.Base, "relatorio.txt"), true); Core.Log("Relatório salvo em " + f); } catch { }
        }

        void AbrirRelatorio()
        {
            string f = Path.Combine(Core.Base, "relatorio.txt");
            if (File.Exists(f)) Process.Start("notepad.exe", "\"" + f + "\""); else MessageBox.Show(this, "Ainda não há relatório.", "Otimizador Gabriel");
        }

        void Desfazer()
        {
            if (ocupado) return;
            if (MessageBox.Show(this, "Desfazer TODAS as mudanças feitas pelo app e voltar o PC ao estado anterior?", "Otimizador Gabriel", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            ocupado = true;
            new Thread(() =>
            {
                Progresso(0, "Desfazendo...");
                if (Core.Simular) Core.Log("[simulação] desfazer não executado"); else Reverter.Tudo();
                Progresso(100, "Desfeito. Reinicie o PC.");
                ocupado = false;
                UI(() => { est = Core.CarregarEstado(); lvRes.Items.Clear(); btnOtimizar.Text = "OTIMIZAR AGORA"; btnOtimizar.Enabled = btnDesfazer.Enabled = true; if (an != null) MontarPlano(); ModoResultados(false); MessageBox.Show(this, "Tudo desfeito. Reinicie o PC para concluir.", "Otimizador Gabriel"); });
            }) { IsBackground = true }.Start();
        }
    }

    static class Program
    {
        static bool EhAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { Directory.CreateDirectory(Core.Base); } catch { }
            Core.Simular = args.Contains("--simular");
            // nenhum erro inesperado vira a janela de exceção do .NET: vai para o log e o app segue
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Core.Log("ERRO inesperado: " + e.ExceptionObject);
            if (args.Contains("--guardiao")) { try { Core.ExtrairFerramentas(); Reverter.Guardiao(); } catch (Exception e) { Core.Log("guardião: " + e.Message); } return 0; }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Core.Log("ERRO na interface (ignorado): " + e.Exception.Message + " | " + e.Exception.StackTrace);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!EhAdmin())
            {
                // aberto sem permissão de administrador (ex.: pelo atalho errado): pede elevação e sai
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, string.Join(" ", args)) { UseShellExecute = true, Verb = "runas" }); }
                catch { MessageBox.Show("O Otimizador Gabriel precisa ser aberto como administrador.\n\nClique com o botão direito no programa e escolha \"Executar como administrador\".", "Otimizador Gabriel", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                return 1;
            }
            Application.Run(new MainForm(args));
            return 0;
        }
    }
}
