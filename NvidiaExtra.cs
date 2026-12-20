// NVIDIA: driver Game Ready mais novo (direto do site da NVIDIA, assinatura conferida), NVIDIA Profile Inspector
// instalado com o perfil do app, e o perfil de desempenho do driver (o mesmo que o Painel de Controle NVIDIA mostra).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace REIOtimizador
{
    public static class NvidiaExtra
    {
        static void Tls() { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; }

        internal static string Baixar(string url, int timeout = 60000)
        {
            Tls();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = timeout; req.ReadWriteTimeout = timeout;
            req.UserAgent = "OtimizadorGabriel";
            using (var r = req.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
        }

        // Abre o pacote do driver (7-Zip autoextraível, compressão LZMA). O tar do Windows 11 novo abre; o do Windows 10 (bsdtar 3.5.2,
        // só zlib) e o dos primeiros Windows 11 não. Plano B: o 7-Zip instalado no PC; plano C: o 7zr.exe oficial do GitHub do 7-Zip (ip7z), conferido pelo SHA-256.
        internal static bool ExtrairPacote(string pacote, string destino, string setup, int tempo)
        {
            Core.Run(Path.Combine(Environment.SystemDirectory, "tar.exe"), "-xf \"" + pacote + "\" -C \"" + destino + "\"", tempo);
            Func<bool> pronto = () => { try { var fi = new FileInfo(Path.Combine(destino, setup)); return fi.Exists && fi.Length > 0; } catch { return false; } };
            if (Core.Codigo == 0 && pronto()) return true; // código diferente de 0 (ou tempo estourado): refaz com o 7-Zip
            try { foreach (var d in Directory.GetDirectories(destino)) Directory.Delete(d, true); foreach (var f in Directory.GetFiles(destino)) File.Delete(f); } catch { } // o que o tar deixou pela metade
            string z = null;
            foreach (var v in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                try
                {
                    using (var b = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, v))
                    using (var k = b.OpenSubKey(@"SOFTWARE\7-Zip"))
                    { string p = k == null ? null : (k.GetValue("Path64") ?? k.GetValue("Path")) as string; if (p != null && File.Exists(Path.Combine(p, "7z.exe"))) { z = Path.Combine(p, "7z.exe"); break; } }
                }
                catch { }
            if (z == null) foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetEnvironmentVariable("ProgramFiles") })
                    if (!string.IsNullOrEmpty(pf) && File.Exists(Path.Combine(pf, @"7-Zip\7z.exe"))) { z = Path.Combine(pf, @"7-Zip\7z.exe"); break; }
            if (z == null)
            {
                z = Path.Combine(Core.Bin, "7zr.exe");
                if (!File.Exists(z))
                    try
                    {
                        Core.Log("   o extrator do Windows não abre este pacote (Windows 10): baixando o 7zr.exe oficial do 7-Zip…");
                        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var rel = js.Deserialize<Dictionary<string, object>>(Baixar("https://api.github.com/repos/ip7z/7zip/releases/latest"));
                        string url = null, hash = null;
                        foreach (IDictionary a in (ArrayList)rel["assets"])
                            if (Convert.ToString(a["name"]) == "7zr.exe" && Convert.ToString(a["browser_download_url"]).StartsWith("https://github.com/ip7z/7zip/", StringComparison.OrdinalIgnoreCase))
                            { url = Convert.ToString(a["browser_download_url"]); hash = a.Contains("digest") ? a["digest"] as string : null; break; }
                        if (url == null || string.IsNullOrEmpty(hash)) throw new Exception("o GitHub do 7-Zip não publicou o 7zr.exe com hash");
                        Directory.CreateDirectory(Core.Bin); string tmp = z + ".baixando";
                        BaixarArquivo(url, tmp, "7zr.exe");
                        string sha; using (var f = File.OpenRead(tmp)) using (var s = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                        if (!hash.Equals("sha256:" + sha, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(tmp); } catch { } throw new Exception("o 7zr.exe baixado não bate com o hash publicado"); }
                        File.Move(tmp, z);
                    }
                    catch (Exception e) { Core.Log("   aviso: " + e.Message); return false; }
            }
            Core.Log("   extraindo com o 7-Zip (" + Path.GetFileName(z) + ")…");
            Core.Run(z, "x -y \"-o" + destino + "\" \"" + pacote + "\"", tempo);
            return (Core.Codigo == 0 || Core.Codigo == 1) && pronto(); // 1 = só aviso (a assinatura digital fica depois do fim do pacote); o instalador ainda tem a assinatura conferida
        }

        class Recusado : Exception { public Recusado(string m) : base(m) { } }
        // referer: a AMD só entrega o arquivo para quem vem do site dela (sem ele responde 302 para uma página de erro)
        internal static void BaixarArquivo(string url, string destino, string oque, string referer = null)
        {
            Tls();
            string tmp = destino + ".parcial";
            try { File.Delete(tmp); } catch { }
            long lido = 0, total = -1; int ultimo = -1, visto = -1; string marca = null; Core.PararDownload = false;
            // internet que cai no meio de um arquivo grande: continua de onde parou em vez de começar do zero
            try {
            for (int falhas = 0; ;)
            {
                long antes = lido;
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Timeout = 60000; req.ReadWriteTimeout = 60000;
                    req.UserAgent = "OtimizadorGabriel";
                    if (referer != null) { req.Referer = referer; req.AllowAutoRedirect = false; }
                    if (lido > 0) { req.AddRange(lido); if (marca != null) req.Headers["If-Range"] = marca; }
                    using (var r = (HttpWebResponse)req.GetResponse())
                    using (var s = r.GetResponseStream())
                    {
                        int cod = (int)r.StatusCode;
                        if (cod != 200 && cod != 206) throw new Recusado("o servidor recusou o download (HTTP " + cod + ")");
                        if (cod == 200) { lido = 0; total = r.ContentLength; string et = r.Headers["ETag"]; marca = et != null && !et.StartsWith("W/") ? et : null; } // começo, ou o servidor não aceitou continuar
                        using (var f = new FileStream(tmp, cod == 206 ? FileMode.Open : FileMode.Create, FileAccess.Write))
                        {
                            f.SetLength(lido); f.Seek(lido, SeekOrigin.Begin);
                            var buf = new byte[1 << 20]; int n;
                            while ((n = s.Read(buf, 0, buf.Length)) > 0)
                            {
                                f.Write(buf, 0, n); lido += n;
                                int pct = total > 0 ? (int)(lido * 100 / total) : -1;
                                if (total > 8 * 1048576)
                                {
                                    if (pct != visto) { visto = pct; Core.Baixando = true; if (Core.Progresso != null) Core.Progresso("Baixando " + oque + ": " + pct + "% (" + lido / 1048576 + " de " + total / 1048576 + " MB)", pct); }
                                    if (Core.PararDownload) throw new Recusado("você cancelou o download; nada foi instalado");
                                }
                                if (pct >= 0 && pct / 10 != ultimo && total > 8 * 1048576) { ultimo = pct / 10; Core.Log("   baixando " + oque + ": " + pct + "% (" + lido / 1048576 + " de " + total / 1048576 + " MB)"); }
                            }
                        }
                    }
                    if (total > 0 && lido < total) throw new IOException("a conexão caiu em " + lido / 1048576 + " de " + total / 1048576 + " MB");
                    break;
                }
                catch (Exception e)
                {
                    var we = e as WebException; var resp = we == null ? null : we.Response as HttpWebResponse;
                    int st = resp == null ? 0 : (int)resp.StatusCode;
                    bool acabou = e is Recusado || (st >= 400 && st < 500 && st != 408 && st != 416 && st != 429) || e is UnauthorizedAccessException || (e is IOException && (e.HResult & 0xFFFF) == 112); // 112 = disco cheio
                    if (st == 416) lido = 0;
                    if (lido > antes) falhas = 0; // andou: a contagem recomeça
                    if (acabou || ++falhas >= 5) { try { File.Delete(tmp); } catch { } throw; }
                    Core.Log("   a conexão falhou (" + e.Message + "); tentando de novo…");
                    for (int t = 0; t < 2000 * falhas && !Core.PararDownload; t += 250) System.Threading.Thread.Sleep(250);
                    if (Core.PararDownload) { try { File.Delete(tmp); } catch { } throw new Recusado("você cancelou o download; nada foi instalado"); }
                }
            }
            }
            finally { if (Core.Baixando) { Core.Baixando = false; if (Core.Progresso != null) Core.Progresso(null, -1); } }
            if (File.Exists(destino)) File.Delete(destino);
            File.Move(tmp, destino);
        }

        // assinatura válida e emitida para a NVIDIA (o arquivo não foi trocado no caminho)
        static bool AssinadoPelaNvidia(string arq)
        {
            string o = Core.PS("$s = Get-AuthenticodeSignature -LiteralPath '" + arq.Replace("'", "''") + "'; $s.Status.ToString() + '|' + $s.SignerCertificate.Subject", 120000).Trim();
            bool ok = o.StartsWith("Valid|") && o.Contains("NVIDIA Corporation");
            Core.Log("   assinatura do arquivo: " + (ok ? "válida, da NVIDIA" : "NÃO confere (" + o + ")"));
            return ok;
        }

        // ---------------------------------------------------------------- driver
        // versão NVIDIA a partir da versão do Windows (32.0.16.2114 -> 621.14)
        public static string VersaoInstalada(Analise an)
        {
            var d = Regex.Replace(an.GpuDriver ?? "", @"[^\d]", "");
            if (d.Length < 5) return null;
            string u = d.Substring(d.Length - 5);
            return u.Substring(0, 3) + "." + u.Substring(3);
        }

        static string Normal(string s) { return Regex.Replace((s ?? "").ToLowerInvariant().Replace("nvidia", "").Replace("geforce", ""), @"[^a-z0-9]", ""); }

        public class DriverNovo { public string Versao, Url, Tamanho; }

        // consulta o mesmo serviço que o site de downloads da NVIDIA usa
        public static DriverNovo UltimoDriver(Analise an)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string menu = Baixar("https://gfwsl.geforce.com/nvidia_web_services/controller.php?com.nvidia.services.Drivers.getMenuArrayProductOperatingSystemMetaData/" +
                Uri.EscapeDataString("{\"pt\":\"0\",\"pst\":\"0\",\"d2\":\"0\",\"d4\":\"0\",\"d5\":\"0\",\"driverType\":\"all\",\"sa\":\"1\"}"));
            var raiz = js.Deserialize<Dictionary<string, object>>(menu);
            var prods = raiz["ProductNames"] as IDictionary;
            int os = Catalogo.Build() >= 22000 ? 135 : 57;
            string alvo = Normal(an.GpuNome), alvoSemMem = Normal(Regex.Replace(an.GpuNome ?? "", @"(?i)\b\d+\s*GB\b", ""));
            bool note = an.Notebook || Regex.IsMatch(an.GpuNome ?? "", @"(?i)Laptop|Mobile|Max-Q|\bMX\s?\d|GTX?\s*\d{3,4}M\b"); // GTX 1050/1060 de notebook têm o mesmo nome das de mesa
            int psid = 0, pfid = 0;
            for (int tentativa = 0; tentativa < 2 && pfid == 0; tentativa++) // exato; depois sem o "6GB" que o Windows põe no nome
            foreach (DictionaryEntry e in prods)
            {
                var p = e.Value as IDictionary; if (p == null) continue;
                if (Convert.ToInt32(p["ProductTypeID"]) != 1 || Convert.ToInt32(p["OperatingSystemID"]) != os) continue;
                var partes = Convert.ToString(p["ProductNameMeta"]).Split('|').Select(x => x.Trim()).ToArray();
                if (partes.Length < 2 || Normal(partes[1]) != (tentativa == 0 ? alvo : alvoSemMem)) continue;
                if (partes[0].Contains("Notebook") != note) continue;
                psid = Convert.ToInt32(p["ProductSeriesID"]); pfid = Convert.ToInt32(p["ProductFamilyID"]); break;
            }
            if (pfid == 0) return null;
            string r = Baixar("https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid=" + psid + "&pfid=" + pfid +
                "&osID=" + os + "&languageCode=1033&beta=0&isWHQL=1&dltype=-1&dch=1&upCRD=0&sort1=0&numberOfResults=1");
            var dj = js.Deserialize<Dictionary<string, object>>(r);
            var ids = dj.ContainsKey("IDS") ? dj["IDS"] as ArrayList : null;
            if (ids == null || ids.Count == 0) return null;
            var info = ((IDictionary)ids[0])["downloadInfo"] as IDictionary;
            string url = Convert.ToString(info["DownloadURL"]);
            if (!url.StartsWith("https://us.download.nvidia.com/", StringComparison.OrdinalIgnoreCase)) return null; // só do servidor oficial
            return new DriverNovo { Versao = Convert.ToString(info["Version"]), Url = url, Tamanho = Uri.UnescapeDataString(Convert.ToString(info["DownloadURLFileSize"])) };
        }

        static int Comparar(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a, out va) || !Version.TryParse(b, out vb)) return 0;
            return va.CompareTo(vb);
        }

        static void MarcarFeito(string id, string texto)
        {
            // não há como voltar um driver sem risco: o desfazer só tira o cartão de ativo (o Windows tem "Reverter driver")
            Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = "nvidia-driver", Nome = texto, Antes = "", Depois = texto });
        }

        public static void Driver(string id, Analise an)
        {
            string atual = VersaoInstalada(an);
            DriverNovo novo;
            try { novo = UltimoDriver(an); }
            catch (Exception e) { throw new Otim.SemSite("não deu para consultar o site da NVIDIA (" + e.Message + "). Confira a internet e tente de novo."); }
            if (novo == null) throw new Exception("o site da NVIDIA não tem driver para " + an.GpuNome + " neste Windows");
            Core.Log("   driver instalado: " + (atual ?? "?") + " | mais novo da NVIDIA: " + novo.Versao + " (" + novo.Tamanho + ")");
            if (atual != null && Comparar(atual, novo.Versao) >= 0) { Core.Log("   = o driver já é o mais novo"); Otim.SemMudanca = true; MarcarFeito(id, "driver NVIDIA em dia (" + atual + ")"); return; }
            if (Core.Simular) { Core.Log("   [simulação] baixaria " + novo.Url + " e instalaria em modo silencioso (sem apagar as configurações do painel)"); MarcarFeito(id, "driver NVIDIA " + novo.Versao); return; }

            string pasta = Path.Combine(Core.Base, "driver-nvidia");
            Directory.CreateDirectory(pasta);
            foreach (var velho in Directory.GetFiles(pasta).Where(f => Regex.IsMatch(f, @"(?i)\.(exe|parcial)$"))) try { File.Delete(velho); } catch { }
            try { if (Directory.Exists(Path.Combine(pasta, "extraido"))) Directory.Delete(Path.Combine(pasta, "extraido"), true); } catch { }
            double livre = -1; try { livre = new DriveInfo(Path.GetPathRoot(pasta)).AvailableFreeSpace / 1073741824.0; } catch { }
            if (livre >= 0 && livre < 8) throw new Exception("falta espaço no disco: o driver precisa de uns 8 GB livres para baixar, abrir e instalar, e só há " + livre.ToString("0.0") + " GB (nada foi baixado)");
            string exe = Path.Combine(pasta, novo.Versao + ".exe");
            Otim.AntesDeInstalar();
            BaixarArquivo(novo.Url, exe, "driver " + novo.Versao);
            if (!AssinadoPelaNvidia(exe)) { try { File.Delete(exe); } catch { } throw new Exception("o arquivo baixado não tem a assinatura da NVIDIA; nada foi instalado"); }

            string ext = Path.Combine(pasta, "extraido");
            try { if (Directory.Exists(ext)) Directory.Delete(ext, true); } catch { }
            Directory.CreateDirectory(ext);
            Core.Log("   extraindo o driver…");
            bool extraiu = ExtrairPacote(exe, ext, "setup.exe", 600000);
            Action limpar = () => { try { File.Delete(exe); } catch { } try { Directory.Delete(ext, true); } catch { } };
            string setup = Path.Combine(ext, "setup.exe");
            if (!extraiu || !File.Exists(setup)) { limpar(); throw new Exception("não deu para extrair o driver; nada foi instalado (no Windows 10, instalar o 7-Zip resolve)"); }
            if (!AssinadoPelaNvidia(setup)) { limpar(); throw new Exception("o instalador extraído não tem a assinatura da NVIDIA; nada foi instalado"); }

            // só driver, áudio HDMI e PhysX (sem NVIDIA App/telemetria); sem -clean para não apagar as configurações do painel
            // pasta do pacote -> nome do componente no instalador da NVIDIA (o "name" do .nvi)
            var comps = new[] { new[] { "Display.Driver", "Display.Driver" }, new[] { "HDAudio", "HDAudio.Driver" }, new[] { "PhysX", "Display.PhysX" } }
                .Where(c => Directory.Exists(Path.Combine(ext, c[0]))).Select(c => c[1]).ToArray();
            Core.Log("   instalando o driver " + novo.Versao + " (a tela pisca algumas vezes; leva uns minutos)…");
            Afterburner.Fechar();
            var telas = Tela.Listar();
            string o; int cod;
            try { o = Core.Run(setup, string.Join(" ", comps) + " -s -noreboot -noeula", 1800000); cod = Core.Codigo; }
            finally
            {
                limpar();
                // a instalação às vezes volta o monitor para 60 Hz, até quando falha: devolve a taxa que estava
                foreach (var t in Tela.Listar())
                {
                    var a = telas.FirstOrDefault(x => x.Device == t.Device);
                    string erro;
                    if (a != null && a.Atual > t.Atual && Tela.Mudar(t.Device, a.Atual, out erro)) Core.Log("   " + t.Nome + ": taxa devolvida para " + a.Atual + " Hz");
                }
                if (Afterburner.Instalado && Reverter.TarefaExiste("MSIAfterburner")) Afterburner.Abrir(); // fechado antes de instalar: sem ele a ventoinha e o overclock ficam sem dono
            }
            if (cod != 0 && cod != 1) throw new Exception("o instalador da NVIDIA terminou com erro " + cod + " (" + Regex.Replace(o ?? "", @"\s+", " ").Trim() + ")");
            Core.Log("   driver " + novo.Versao + " instalado" + (cod == 1 ? " (pede reiniciar)" : ""));
            MarcarFeito(id, "driver NVIDIA " + novo.Versao);
        }

        // ---------------------------------------------------------------- perfil de desempenho (painel NVIDIA / Profile Inspector)
        // IDs do NvApiDriverSettings.h oficial da NVIDIA (e o CUDA P2 do Profile Inspector)
        public static readonly string[][] PERFIL =
        {
            new[] { "0x007BA09E", "0x1",        "Modo de baixa latência: ligado (1 quadro na fila)" },
            new[] { "0x10835000", "0x1",        "Modo de baixa latência: Ultra (o driver entrega o quadro na hora certa, em DX9/DX11)" },
            new[] { "0x0005F543", "0x2",        "Modo de baixa latência: Ultra no painel NVIDIA" },
            new[] { "0x00AC8497", "0xFFFFFFFF", "Tamanho do cache de shaders: ilimitado" },
            new[] { "0x00CE2691", "0x14",       "Filtragem de textura - qualidade: alto desempenho" },
            new[] { "0x00E73211", "0x1",        "Filtragem de textura - otimização de amostra anisotrópica: ligada" },
            new[] { "0x0084CD70", "0x1",        "Filtragem de textura - otimização do filtro anisotrópico: ligada" },
            new[] { "0x002ECAF2", "0x0",        "Filtragem de textura - otimização trilinear: ligada" }, // neste ID 0 = ligada, 1 = desligada
            new[] { "0x0064B541", "0x1",        "Taxa de atualização preferida: a mais alta disponível" },
            new[] { "0x50166C5E", "0x0",        "CUDA - forçar estado P2: desligado (memória no clock cheio)" },
        };

        // DLSS sempre com a DLL mais nova que o driver tem e o modelo transformer (mais nítido: dá para usar um modo de DLSS mais rápido)
        public static bool Rtx(Analise an) { return Regex.IsMatch(an.GpuNome ?? "", @"(?i)RTX"); }
        public static bool Rtx4050(Analise an) { return Regex.IsMatch(an.GpuNome ?? "", @"(?i)RTX\s*(PRO\s*)?[45]0\d0|RTX\s*[45]\d{3}"); }
        public static void Dlss(string id, Analise an)
        {
            bool nova = Rtx4050(an);
            var itens = new List<string[]> {
                new[] { "0x10E41E01", "0x1", "DLSS: usar a versão mais nova instalada no driver" },
                new[] { "0x10E41E02", "0x1", "DLSS Ray Reconstruction: versão mais nova" },
                // RTX 40/50: o driver escolhe o melhor preset transformer para cada modo; RTX 20/30: preset K (os mais novos custam 20% de FPS nelas)
                new[] { "0x10E41DF3", nova ? "0xFFFFFF" : "0xB", nova ? "DLSS: preset recomendado (transformer mais novo)" : "DLSS: preset K (transformer)" },
                new[] { "0x00634291", nova ? "0x1" : "0x2", "DLSS: preset forçado ativo" } };
            if (nova)
            {
                itens.Add(new[] { "0x10E41E03", "0x1", "DLSS Frame Generation: versão mais nova" });
                itens.Add(new[] { "0x10E41DF7", "0xFFFFFF", "DLSS Ray Reconstruction: preset recomendado" });
            }
            AplicarDrs(id, itens);
        }

        // G-SYNC/VRR ligado no monitor principal? (NvAPI_Disp_GetVRRInfo; null = não deu para saber)
        static bool? vrr;
        public static bool? VrrLigado()
        {
            if (vrr.HasValue) return vrr;
            try
            {
                if (!File.Exists(Core.Tool("REI_NvDrs.exe"))) return null;
                var m = Regex.Match(Core.Run(Core.Tool("REI_NvDrs.exe"), "vrr", 15000) ?? "", @"VRR enabled=(\d)");
                if (m.Success) vrr = m.Groups[1].Value == "1";
            }
            catch { }
            return vrr;
        }

        // Blur Busters (G-SYNC 101, medido com câmera): G-SYNC + V-Sync no driver + limite uns FPS abaixo do Hz = sem tearing e sem o atraso do V-Sync
        public static void GSync(string id)
        {
            var mons = Tela.Listar();
            string prim = System.Windows.Forms.Screen.PrimaryScreen.DeviceName;
            var m = mons.FirstOrDefault(x => x.Device == prim) ?? mons.FirstOrDefault();
            if (m == null || m.Atual < 60) throw new Exception("não deu para ler a taxa do monitor principal");
            int lim = m.Atual - Math.Max(3, m.Atual / 40); // 60→57, 144→141, 240→234
            Core.Log("   monitor principal a " + m.Atual + " Hz: limite do driver em " + lim + " FPS");
            AplicarDrs(id, new List<string[]> {
                new[] { "0x00A879CF", "0x47814940", "V-Sync no driver: ligado (com G-SYNC ele só segura o tearing, sem atraso)" },
                new[] { "0x10835002", lim.ToString(), "Taxa máxima de quadros: " + lim + " FPS (o FPS fica sempre dentro do G-SYNC)" } });
        }

        // "preferir desempenho máximo" saiu do perfil: medido no CS2 (11/12/2026), não muda o FPS médio e piora o 0,1% low em ~9% (item nvidiamax, opcional)
        static IEnumerable<string[]> PerfilPara(Analise an) { return PERFIL; }

        // grava opções no perfil global do driver, guardando o valor de antes de cada uma (o Guardião reaplica no logon)
        public static void AplicarDrs(string id, List<string[]> itens)
        {
            if (!Core.TemTool("REI_NvDrs.exe")) throw new Exception("a ferramenta do driver NVIDIA não está disponível");
            string o = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", itens.Select(x => x[0])), 20000);
            // cada opção vale por si: driver antigo que não conhece uma delas não derruba as outras
            var fora = itens.Where(x => !Regex.IsMatch(o, x[0] + @"=(0x|PADRAO)")).ToList();
            if (fora.Count == itens.Count) throw new Exception("não deu para ler o perfil do driver NVIDIA (" + Regex.Replace(o, @"\s+", " ").Trim() + ")");
            foreach (var x in fora) Core.Log("   este driver não tem: " + x[2]);
            itens = itens.Except(fora).ToList();
            foreach (var x in itens)
            {
                string antes = Regex.Match(o, x[0] + @"=(\S+)").Groups[1].Value;
                Core.Registrar(new Mudanca { Item = id, Tipo = "drs", Alvo = "global", Nome = x[0], Antes = antes, Depois = x[1] });
                foreach (var b in Core.Backup.Where(b => b.Tipo == "drs" && b.Nome == x[0])) { b.Kind = null; b.DaPessoa = false; } // ligada de novo pela pessoa: volta a valer
                Core.Log("   " + x[2] + (antes == x[1] ? " (já estava)" : ""));
            }
            if (Core.Simular) { Core.Log("   [simulação] gravaria " + itens.Count + " opções no perfil global do driver"); }
            else
            {
                string r = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + string.Join(" ", itens.Select(x => x[0] + "=" + x[1])), 20000);
                if (Regex.IsMatch(r, @"(?m)^ERRO")) throw new Exception("o driver NVIDIA não gravou o perfil (" + Regex.Replace(r, @"\s+", " ").Trim() + ")");
                // relê do driver: só conta o que está mesmo valendo
                string depois = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", itens.Select(x => x[0])), 20000);
                int certos = 0;
                foreach (var x in itens)
                {
                    var m = Regex.Match(depois, x[0] + @"=0x([0-9A-Fa-f]+)");
                    if (m.Success && Convert.ToUInt32(m.Groups[1].Value, 16) == Convert.ToUInt32(x[1].StartsWith("0x") ? x[1].Substring(2) : uint.Parse(x[1]).ToString("X"), 16)) { certos++; continue; }
                    Core.Log("   " + (Regex.IsMatch(r, x[0] + @" ERRO_SET\(-160\)") ? "este driver não tem mais: " : "o driver recusou: ") + x[2]);
                    Core.Backup.RemoveAll(b => b.Tipo == "drs" && b.Nome == x[0] && b.Item == id && (b.Tambem == null || b.Tambem.Count == 0));
                }
                Core.SalvarBackup();
                if (certos == 0) throw new Exception("o driver NVIDIA recusou o perfil inteiro");
                Core.Log("   conferido no driver: " + certos + " de " + itens.Count + " opções valendo");
            }
            Otim.Regra(id, "@nvidia"); // o ajustador vigia: perfil apagado por outro programa volta sozinho
        }

        public static void PerfilDesempenho(string id, Analise an)
        {
            var itens = PerfilPara(an).ToList();
            AplicarDrs(id, itens);
            Inspector(id, an, itens);
        }

        // ---------------------------------------------------------------- NVIDIA Profile Inspector
        public static string PastaInspector { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Profile Inspector"); } }
        static string Atalho { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "NVIDIA Profile Inspector.lnk"); } }

        static void Inspector(string id, Analise an, List<string[]> itens)
        {
            string pasta = PastaInspector, exe = Path.Combine(pasta, "nvidiaProfileInspector.exe");
            if (!File.Exists(exe))
            {
                if (Core.Simular) { Core.Log("   [simulação] instalaria o NVIDIA Profile Inspector (GitHub do autor) em " + pasta); return; }
                try
                {
                    var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var rel = js.Deserialize<Dictionary<string, object>>(Baixar("https://api.github.com/repos/Orbmu2k/nvidiaProfileInspector/releases/latest"));
                    string url = null, hash = null, versao = Convert.ToString(rel["tag_name"]);
                    foreach (IDictionary a in (ArrayList)rel["assets"])
                    {
                        string u = Convert.ToString(a["browser_download_url"]);
                        if (u.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && u.StartsWith("https://github.com/Orbmu2k/nvidiaProfileInspector/", StringComparison.OrdinalIgnoreCase))
                        { url = u; hash = a.Contains("digest") ? a["digest"] as string : null; if (hash == "") hash = null; break; }
                    }
                    if (url == null) throw new Exception("a versão " + versao + " não tem o .zip");
                    string zip = Path.Combine(Core.Base, "nvidiaProfileInspector.zip");
                    BaixarArquivo(url, zip, "Profile Inspector " + versao);
                    // o programa não é assinado: confere o SHA-256 que o GitHub publica para o arquivo (sem ele, não instala)
                    string sha; using (var f = File.OpenRead(zip)) using (var s = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                    if (hash == null || !hash.Equals("sha256:" + sha, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(zip); } catch { } throw new Exception(hash == null ? "o GitHub não publicou o hash do arquivo" : "o arquivo baixado não bate com o hash publicado"); }
                    Directory.CreateDirectory(pasta);
                    using (var z = ZipFile.OpenRead(zip))
                        foreach (var e in z.Entries)
                        {
                            if (string.IsNullOrEmpty(e.Name)) continue;
                            string dest = Path.GetFullPath(Path.Combine(pasta, e.FullName));
                            if (!dest.StartsWith(pasta + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue; // nada fora da pasta
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            e.ExtractToFile(dest, true);
                        }
                    try { File.Delete(zip); } catch { }
                    if (!File.Exists(exe)) { var achado = Directory.GetFiles(pasta, "nvidiaProfileInspector.exe", SearchOption.AllDirectories).FirstOrDefault(); if (achado != null) exe = achado; }
                    Core.Registrar(new Mudanca { Item = id, Tipo = "comando", Alvo = "cmd.exe", Nome = "remover o NVIDIA Profile Inspector", Antes = "/c rmdir /s /q \"" + pasta + "\" & del /f /q \"" + Atalho + "\"", Depois = "instalado " + versao });
                    Core.PS("$s = (New-Object -ComObject WScript.Shell).CreateShortcut('" + Atalho.Replace("'", "''") + "'); $s.TargetPath = '" + exe.Replace("'", "''") + "'; $s.WorkingDirectory = '" + Path.GetDirectoryName(exe).Replace("'", "''") + "'; $s.Save()", 30000);
                    Core.Log("   NVIDIA Profile Inspector " + versao + " instalado (menu Iniciar)");
                }
                catch (Exception e) { Core.Log("   aviso: não deu para instalar o Profile Inspector (" + e.Message + "); o perfil foi aplicado mesmo assim"); return; }
            }
            else Core.Log("   = NVIDIA Profile Inspector já instalado");

            // o perfil do app fica ao lado, pronto para abrir/reimportar no Profile Inspector
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-16\"?>");
                sb.AppendLine("<ArrayOfProfile>\r\n  <Profile>\r\n    <ProfileName>Base Profile</ProfileName>\r\n    <Executeables />\r\n    <Settings>");
                foreach (var x in itens)
                    sb.AppendLine("      <ProfileSetting>\r\n        <SettingNameInfo>" + System.Security.SecurityElement.Escape(x[2]) + "</SettingNameInfo>\r\n        <SettingID>" +
                        Convert.ToUInt32(x[0], 16) + "</SettingID>\r\n        <SettingValue>" + Convert.ToUInt32(x[1], 16) + "</SettingValue>\r\n        <ValueType>Dword</ValueType>\r\n      </ProfileSetting>");
                sb.AppendLine("    </Settings>\r\n  </Profile>\r\n</ArrayOfProfile>");
                string nip = Path.Combine(Path.GetDirectoryName(exe), "Otimizador Gabriel.nip");
                if (!Core.Simular) File.WriteAllText(nip, sb.ToString(), Encoding.Unicode);
                Core.Log("   perfil salvo em " + nip);
            }
            catch { }
        }
    }
}
