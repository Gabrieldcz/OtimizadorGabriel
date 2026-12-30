// O exame do PC feito direto pelo Windows (WMI, registro e gerenciador de dispositivos), com várias consultas ao mesmo tempo.
// Responde às mesmas perguntas do exame em PowerShell, com os mesmos nomes, em cerca de um sexto do tempo. Se alguma parte
// importante falhar, devolve null e o exame em PowerShell entra no lugar dele.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace REIOtimizador
{
    static class Sondas
    {
        const string CIM = @"root\cimv2";
        // uma consulta: a lista vem vazia quando não há nada, e o erro sobe para quem chamou
        static List<Dictionary<string, object>> Ler(string onde, string classe, string campos, string filtro = null)
        {
            var r = new List<Dictionary<string, object>>(); var c = campos.Split(',');
            using (var b = new ManagementObjectSearcher(new ManagementScope(onde), new ObjectQuery("SELECT " + campos + " FROM " + classe + (filtro == null ? "" : " WHERE " + filtro)), new System.Management.EnumerationOptions { ReturnImmediately = true, Rewindable = false }))
            using (var l = b.Get()) foreach (ManagementObject m in l) using (m) r.Add(c.ToDictionary(x => x, x => m[x]));
            return r;
        }
        static string Txt(Dictionary<string, object> d, string k) { return Convert.ToString(d[k]) ?? ""; }
        static long Num(Dictionary<string, object> d, string k) { return d[k] == null ? 0 : Convert.ToInt64(d[k]); }

        [StructLayout(LayoutKind.Sequential)] struct CHAVE { public Guid g; public uint n; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint no, string id, uint f);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint no, ref CHAVE k, out uint tipo, byte[] b, ref uint tam, uint f);
        static byte[] Dispositivo(string id, string g, uint n)
        {
            uint no, tipo, tam = 1024; if (string.IsNullOrEmpty(id) || CM_Locate_DevNodeW(out no, id, 0) != 0) return null; var b = new byte[tam]; var k = new CHAVE { g = new Guid(g), n = n };
            return CM_Get_DevNode_PropertyW(no, ref k, out tipo, b, ref tam, 0) != 0 || tam == 0 ? null : b.Take((int)tam).ToArray();
        }
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr r, IntPtr g, IntPtr a, IntPtr b, byte[] s, ref uint tam);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr h);
        static string Plano()
        {
            IntPtr g; if (PowerGetActiveScheme(IntPtr.Zero, out g) != 0) return ""; try { uint t = 1024; var b = new byte[t]; return PowerReadFriendlyName(IntPtr.Zero, g, IntPtr.Zero, IntPtr.Zero, b, ref t) != 0 ? "" : Encoding.Unicode.GetString(b, 0, (int)t).TrimEnd('\0'); } finally { LocalFree(g); }
        }
        static bool Tem(RegistryKey raiz, string caminho) { using (var k = raiz.OpenSubKey(caminho)) return k != null; }

        const string APU = @"(?i)Radeon\(TM\) Graphics|Radeon Graphics|Vega \d+ (Mobile )?Graphics|";
        public static Dictionary<string, object> Examinar()
        {
            var d = new Dictionary<string, object>(); var erros = new List<string>(); bool grave = false;
            Action<string, object> por = (k, v) => { lock (d) d[k] = v; };
            // cada pergunta responde sozinha: se uma falhar, vale o que ela responderia sem saber
            Func<string, object[], Action, Action> parte = (nome, semSaber, f) => () => { try { f(); } catch (Exception e) { lock (d) { for (int i = 0; i < semSaber.Length; i += 2) if (!d.ContainsKey((string)semSaber[i])) d[(string)semSaber[i]] = semSaber[i + 1]; erros.Add(nome + " (" + e.Message.Trim() + ")"); if (semSaber.Length == 0) grave = true; } } };
            var filas = new[]
            {
                new[] { parte("recursos do Windows", new object[] { "vmp", null }, () => { var l = Ler(CIM, "Win32_OptionalFeature", "Name,InstallState", "Name='VirtualMachinePlatform' OR Name='HypervisorPlatform'"); if (l.Count == 2) por("vmp", l.Any(x => Num(x, "InstallState") == 1)); }) },
                new[]
                {
                    parte("disco do Windows", new object[] { "discoSsd", null, "discos", new object[0] }, () =>
                    {
                        const string ST = @"root\Microsoft\Windows\Storage"; var l = Ler(ST, "MSFT_PhysicalDisk", "DeviceId,FriendlyName,MediaType,BusType,Size"); por("discos", l.Select(x => (object)string.Format("{0} ({1}, {2} GB)", Txt(x, "FriendlyName"), Num(x, "MediaType") == 4 ? "SSD" : Num(x, "MediaType") == 3 ? "HDD" : Num(x, "MediaType") == 5 ? "SCM" : "Unspecified", Math.Round(Convert.ToDouble(x["Size"]) / 1073741824.0))).ToArray());
                        por("discoSsd", null); var c = Ler(ST, "MSFT_Partition", "DiskNumber,DriveLetter").FirstOrDefault(x => x["DriveLetter"] != null && Convert.ToChar(x["DriveLetter"]) == 'C'); var p = c == null ? null : l.FirstOrDefault(x => Txt(x, "DeviceId") == Txt(c, "DiskNumber"));
                        if (p != null) por("discoSsd", Num(p, "MediaType") == 4 || (Num(p, "MediaType") != 3 && Num(p, "BusType") == 17) ? true : Num(p, "MediaType") == 3 ? (object)false : null);
                    }),
                    parte("rede", new object[] { "redes", new object[0], "ethernet", false, "wifi", null }, () =>
                    {
                        const string SEMFIO = @"(?i)Wi-?Fi|Wireless|WLAN|802\.11"; var l = Ler(@"root\StandardCimv2", "MSFT_NetAdapter", "Name,InterfaceDescription,InterfaceOperationalStatus,TransmitLinkSpeed,NdisPhysicalMedium,ConnectorPresent").Where(x => x["ConnectorPresent"] is bool && (bool)x["ConnectorPresent"]).ToList();
                        Func<Dictionary<string, object>, bool> semFio = x => { long m = Num(x, "NdisPhysicalMedium"); return m == 1 || m == 8 || m == 9 || Regex.IsMatch(Txt(x, "InterfaceDescription"), SEMFIO); }; var up = l.Where(x => Num(x, "InterfaceOperationalStatus") == 1).ToList();
                        por("redes", up.Select(x => { double v = x["TransmitLinkSpeed"] == null ? 0 : Convert.ToDouble(x["TransmitLinkSpeed"]); return (object)(Txt(x, "Name") + " - " + Txt(x, "InterfaceDescription") + " (" + (v >= 1e9 ? (v / 1e9).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " Gbps" : (v / 1e6).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " Mbps") + ")"); }).ToArray());
                        por("ethernet", up.Any(x => !semFio(x))); por("wifi", l.Any(x => Num(x, "NdisPhysicalMedium") == 9 || Regex.IsMatch(Txt(x, "InterfaceDescription"), SEMFIO)));
                    }),
                    parte("impressoras", new object[] { "impressoras", null }, () => por("impressoras", Ler(CIM, "Win32_Printer", "Name").Count(x => !Regex.IsMatch(Txt(x, "Name"), "(?i)OneNote|Fax")))),
                },
                new[]
                {
                    parte("processador", new object[0], () =>
                    {
                        // os campos são pedidos pelo nome: com todos, o Windows mede o uso do processador por 1 segundo
                        var c = Ler(CIM, "Win32_Processor", "Name,NumberOfCores,NumberOfLogicalProcessors,VirtualizationFirmwareEnabled,VMMonitorModeExtensions").First(); por("cpu", Txt(c, "Name").Trim()); por("nucleos", (int)Num(c, "NumberOfCores")); por("threads", (int)Num(c, "NumberOfLogicalProcessors")); if (c["VirtualizationFirmwareEnabled"] is bool && c["VMMonitorModeExtensions"] is bool && (bool)c["VMMonitorModeExtensions"]) por("vtx", c["VirtualizationFirmwareEnabled"]);
                    }),
                    parte("placa de vídeo", new object[0], () =>
                    {
                        var g = Ler(CIM, "Win32_VideoController", "Name,PNPDeviceID,DriverVersion,CurrentHorizontalResolution").Where(x => Regex.IsMatch(Txt(x, "PNPDeviceID"), @"(?i)^PCI\\")).ToList(); Func<Dictionary<string, object>, string> nome = x => Txt(x, "Name"), id = x => Txt(x, "PNPDeviceID"); Func<Dictionary<string, object>, bool> tela = x => Num(x, "CurrentHorizontalResolution") > 0;
                        var gd = g.FirstOrDefault(x => Regex.IsMatch(id(x), "(?i)VEN_10DE")) ?? g.FirstOrDefault(x => Regex.IsMatch(id(x), "(?i)VEN_1002") && !Regex.IsMatch(nome(x), APU + @"Radeon(\(TM\))? \d{3,4}[MS]\b")) ?? g.FirstOrDefault(x => Regex.IsMatch(nome(x), @"(?i)Arc.*\b[AB]\d{2,3}")) ?? g.FirstOrDefault(x => Regex.IsMatch(nome(x), "(?i)Arc")) ?? g.FirstOrDefault();
                        por("gpus", g.Count); por("pistas", ""); por("igpu", ""); por("telaEm", ""); por("gpuPdo", ""); por("rebar", ""); if (gd == null) return; por("gpu", nome(gd)); por("gpuPnp", id(gd)); por("gpuDriver", Txt(gd, "DriverVersion"));
                        const string PCI = "3AB22E31-8264-4b4e-9AF5-A8D2D8E33E62"; Func<uint, string> pista = n => { var b = Dispositivo(id(gd), PCI, n); return b == null || b.Length < 4 ? "" : BitConverter.ToUInt32(b, 0).ToString(); }; string p1 = pista(10), p2 = pista(12); if (p1 + p2 != "") por("pistas", p1 + "/" + p2);
                        var pdo = Dispositivo(id(gd), "a45c254e-df1c-4efd-8020-67d146a850e0", 16); if (pdo != null) por("gpuPdo", Encoding.Unicode.GetString(pdo).TrimEnd('\0'));
                        if (tela(gd)) { var i = g.FirstOrDefault(x => id(x) != id(gd) && !tela(x) && ((Regex.IsMatch(id(x), "(?i)VEN_8086") && !Regex.IsMatch(nome(x), @"(?i)Arc.*\b[AB]\d{2,3}")) || (Regex.IsMatch(id(x), "(?i)VEN_1002") && Regex.IsMatch(nome(x), APU + @"Radeon\(TM\) \d+M")))); if (i != null) por("igpu", nome(i)); }
                        else { var t = g.FirstOrDefault(tela); if (t != null) por("telaEm", nome(t)); }
                        if (Regex.IsMatch(id(gd), "(?i)VEN_10DE")) try { var m = Regex.Match(Core.Run("nvidia-smi.exe", "-q -d MEMORY", 15000) ?? "", @"BAR1 Memory Usage\s+Total\s*:\s*(\d+)"); if (m.Success) por("rebar", m.Groups[1].Value); } catch { }
                    }),
                    parte("memória", new object[0], () =>
                    {
                        var m = Ler(CIM, "Win32_PhysicalMemory", "Capacity,ConfiguredClockSpeed,SMBIOSMemoryType,Speed,BankLabel,DeviceLocator"); if (m.Count == 0) return; por("ramGB", (int)Math.Round(m.Sum(x => Convert.ToDouble(x["Capacity"])) / 1073741824.0)); por("ramMHz", (int)Num(m[0], "ConfiguredClockSpeed")); por("ramTipo", (int)Num(m[0], "SMBIOSMemoryType")); por("ramPentes", m.Count);
                        var v = m.Where(x => x["Speed"] != null).Select(x => Num(x, "Speed")).ToList(); por("ramVel", v.Count == 0 ? 0 : (int)v.Min());
                        // canal de cada pente, quando a placa-mãe informa no nome do slot (ChannelA-DIMM0, DIMM_A1, P0 CHANNEL B...)
                        var cn = m.Select(x => Txt(x, "BankLabel") + " " + Txt(x, "DeviceLocator")).Select(t => new { x = Regex.Match(t, @"(?i)CHANNEL[ _-]?([A-D])|DIMM[ _-]?([A-D])\d"), c = Regex.Match(t, @"(?i)CONTROLLER[ _-]?(\d)") }).Where(q => q.x.Success).Select(q => (q.c.Groups[1].Value + q.x.Groups[1].Value + q.x.Groups[2].Value).ToUpperInvariant()).ToList(); por("ramCanais", cn.Count == m.Count ? cn.Distinct().Count() : 0);
                    }),
                    parte("sistema", new object[0], () => { var o = Ler(CIM, "Win32_OperatingSystem", "Caption,BuildNumber").First(); por("windows", Txt(o, "Caption") + " (build " + Txt(o, "BuildNumber") + ")"); }),
                    parte("placa-mãe", new object[] { "bios", "" }, () => { var b = Ler(CIM, "Win32_BaseBoard", "Manufacturer,Product").FirstOrDefault(); if (b != null) por("placa", (Txt(b, "Manufacturer") + " " + Txt(b, "Product")).Trim()); b = Ler(CIM, "Win32_BIOS", "SMBIOSBIOSVersion").FirstOrDefault(); por("bios", b == null ? "" : Txt(b, "SMBIOSBIOSVersion")); }),
                    parte("bateria", new object[] { "notebook", null }, () => por("notebook", Ler(CIM, "Win32_Battery", "Name").Count > 0)),
                    parte("proteção do Windows", new object[] { "vbs", -1, "hvci", -1 }, () => { var g = Ler(@"root\Microsoft\Windows\DeviceGuard", "Win32_DeviceGuard", "VirtualizationBasedSecurityStatus,SecurityServicesRunning").First(); por("vbs", (int)Num(g, "VirtualizationBasedSecurityStatus")); var s = g["SecurityServicesRunning"] as Array; por("hvci", s != null && s.Cast<object>().Any(x => Convert.ToInt32(x) == 2) ? 1 : 0); }),
                    parte("virtualização", new object[] { "hypervisor", false }, () => { var x = Ler(CIM, "Win32_ComputerSystem", "HypervisorPresent").First()["HypervisorPresent"]; por("hypervisor", x is bool && (bool)x); }),
                    parte("gabinete", new object[] { "chassis", "" }, () => { var x = Ler(CIM, "Win32_SystemEnclosure", "ChassisTypes").FirstOrDefault(); var t = x == null ? null : x["ChassisTypes"] as Array; por("chassis", t == null ? "" : string.Join(",", t.Cast<object>().Select(Convert.ToString))); }),
                    parte("dispositivos com erro", new object[] { "erroDispositivos", new object[0], "semDriver", new object[0] }, () =>
                    {
                        var l = Ler(CIM, "Win32_PnPEntity", "Name,ConfigManagerErrorCode", "ConfigManagerErrorCode<>0"); por("erroDispositivos", l.Where(x => Regex.IsMatch(Txt(x, "Name"), "(?i)NVIDIA Platform Controllers and Framework|Dynamic Tuning")).Select(x => (object)Txt(x, "Name")).ToArray()); por("semDriver", l.Where(x => Num(x, "ConfigManagerErrorCode") == 28).Select(x => (object)(Txt(x, "Name") == "" ? "Aparelho desconhecido" : Txt(x, "Name"))).ToArray());
                    }),
                    parte("programas", new object[] { "hwinfo", "", "steam", "", "plano", "" }, () =>
                    {
                        string sis = Environment.SystemDirectory; por("plano", Plano()); por("discord", File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"discord\settings.json"))); por("docker", Directory.Exists(@"C:\Program Files\Docker\Docker")); por("sandbox", File.Exists(Path.Combine(sis, "WindowsSandbox.exe")));
                        por("hyperv", Tem(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\vmms")); por("wsl", Tem(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Lxss") || (File.Exists(Path.Combine(sis, "wsl.exe")) && Tem(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\LxssManager")));
                        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) por("steam", k == null ? "" : Convert.ToString(k.GetValue("SteamPath")));
                        string hw = null; foreach (var p in Process.GetProcessesByName("HWiNFO64")) using (p) try { hw = hw ?? p.MainModule.FileName; } catch { } string inst = @"C:\Program Files\HWiNFO64\HWiNFO64.exe"; por("hwinfo", hw ?? (File.Exists(inst) ? inst : ""));
                    }),
                }
            };
            // WMI estragado pode não responder nunca: passou do prazo, quem responde é o exame em PowerShell
            var ts = filas.Select(f => { var t = new Thread(() => { foreach (var p in f) p(); }) { IsBackground = true }; t.Start(); return t; }).ToList(); var fim = DateTime.UtcNow.AddSeconds(30);
            bool todas = ts.All(t => { var falta = fim - DateTime.UtcNow; return t.Join(falta > TimeSpan.Zero ? falta : TimeSpan.Zero); });
            lock (d)
            {
                if (erros.Count > 0) Core.Log("aviso: o exame direto não leu: " + string.Join("; ", erros)); if (!todas) Core.Log("aviso: o exame direto passou de 30 s");
                return !todas || grave ? null : new Dictionary<string, object>(d);
            }
        }
    }
}
