// AMD Chipset Software mais novo (Ryzen): plano de energia e drivers do processador da AMD (inclui o driver 3D V-Cache dos X3D).
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace REIOtimizador
{
    public static class ChipsetAmd
    {
        public static string Instalado()
        {
            foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista))
                using (var u = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    if (u != null)
                        foreach (var n in u.GetSubKeyNames())
                            using (var k = u.OpenSubKey(n))
                                if (k != null && (k.GetValue("DisplayName") as string ?? "").StartsWith("AMD Chipset Software", StringComparison.OrdinalIgnoreCase))
                                    return k.GetValue("DisplayVersion") as string;
            return null;
        }

        public static void Atualizar(string id, Analise an)
        {
            string novo;
            try { novo = NvidiaExtra.Baixar("https://drivers.amd.com/drivers/installer/chipset/version.txt", 60000).Trim(); }
            catch (Exception e) { throw new Otim.SemSite("não deu para consultar o site da AMD (" + e.Message + ")"); }
            if (!Regex.IsMatch(novo, @"^\d+(\.\d+){3}$")) throw new Exception("o site da AMD respondeu uma versão estranha (" + novo + ")");
            string atual = Instalado();
            Version va, vn = new Version(novo);
            Core.Log("   chipset AMD instalado: " + (atual ?? "nenhum") + " | mais novo: " + novo);
            if (atual != null && Version.TryParse(atual, out va) && va >= vn) { Core.Log("   = o chipset já é o mais novo"); Otim.SemMudanca = true; Marcar(id, "chipset AMD em dia (" + atual + ")"); return; }
            string url = "https://drivers.amd.com/drivers/amd_chipset_software_" + novo + ".exe";
            if (Core.Simular) { Core.Log("   [simulação] baixaria " + url + " e instalaria em modo silencioso"); Marcar(id, "chipset AMD " + novo); return; }
            string pasta = Path.Combine(Core.Base, "chipset-amd"); Directory.CreateDirectory(pasta);
            string exe = Path.Combine(pasta, "amd_chipset_software_" + novo + ".exe");
            Otim.AntesDeInstalar();
            NvidiaExtra.BaixarArquivo(url, exe, "chipset AMD " + novo, "https://www.amd.com/");
            string o = Core.PS("$s = Get-AuthenticodeSignature -LiteralPath '" + exe.Replace("'", "''") + "'; $s.Status.ToString() + '|' + $s.SignerCertificate.Subject", 120000).Trim();
            if (!(o.StartsWith("Valid|") && o.Contains("Advanced Micro Devices"))) { try { File.Delete(exe); } catch { } throw new Exception("o arquivo baixado não tem a assinatura da AMD; nada foi instalado"); }
            Core.Log("   assinatura válida, da AMD; instalando (leva 1 a 3 minutos)…");
            Core.Run(exe, "/S", 900000);
            int cod = Core.Codigo;
            try { File.Delete(exe); } catch { }
            string depois = Instalado();
            Version vd;
            if (depois == null || !Version.TryParse(depois, out vd) || vd < vn) throw new Exception("o instalador do chipset terminou (código " + cod + ") mas a versão nova não aparece instalada");
            Core.Log("   chipset AMD " + depois + " instalado (reinicie para terminar)");
            Marcar(id, "chipset AMD " + depois);
        }

        static void Marcar(string id, string texto) { Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = "amd-chipset", Nome = texto, Antes = "", Depois = texto }); }
    }
}
