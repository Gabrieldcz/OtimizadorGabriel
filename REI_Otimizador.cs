// Otimizador Gabriel 4.0 — motor: analisa o PC, mede, aplica cada otimização com backup e desfaz uma a uma ou tudo.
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
[assembly: System.Reflection.AssemblyVersion("8.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("8.0.0.0")]

namespace REIOtimizador
{
    // ===================================================================== modelos
    public class Mudanca
    {
        public string Item, Tipo, Alvo, Nome, Kind, Antes, Depois;
        public bool Existia, Reboot;
        public string Conta;  // SID de quem ligou, nos ajustes que são da conta (HKCU): noutra conta do mesmo PC o registro é outro
        public bool DaPessoa; // a pessoa mudou depois, fora do app: o guardião não mexe mais
        public bool Refazer;  // a atualização desfez e o guardião não conseguiu pôr de volta: tenta de novo no próximo logon
        public List<string> Tambem; // outros itens que mexem no mesmo valor (só volta ao original quando nenhum deles está ativo)
    }

    public class Estado
    {
        public string Fase = "inicio";            // inicio | aguardando_reboot | concluido
        public string JogoExe, JogoTeste, Data; // o do cartão "Jogo principal" e o que foi medido no teste
        public Dictionary<string, double> SistemaAntes = new Dictionary<string, double>();
        public Dictionary<string, double> SistemaDepois = new Dictionary<string, double>();
        public Dictionary<string, double> JogoAntes = new Dictionary<string, double>();
        public Dictionary<string, double> JogoDepois = new Dictionary<string, double>();
        public List<string> Ativos = new List<string>();                              // ids das otimizações ligadas
        public Dictionary<string, string> Falhas = new Dictionary<string, string>();  // por que a última tentativa não deu certo (some quando dá)
        public Dictionary<string, string> Resumo = new Dictionary<string, string>();  // última info por item (ex.: MB liberados)
        public List<string> Pendentes = new List<string>();                           // o que só dá para ligar depois de reiniciar com o driver de vídeo novo (overclock, perfil da Radeon)
        public string DriverBoot;                                                      // boot em que o driver de vídeo foi trocado: até reiniciar, nada de testar overclock
        public bool ReinicioPendente; public string BootRef;                           // mudança que só vale após reiniciar (e em qual boot foi feita)
        public string TesteBoot; public int TestesTentados, SemReinicio; public bool TesteRemovido;                             // boot em que as mudanças do teste foram feitas (o DEPOIS só vale em outro) e quantas vezes o DEPOIS já começou
        public int GpuIrqCpu = -1;
        public Dictionary<string, string> Piorou = new Dictionary<string, string>();  // o que deixou ESTE PC pior: "data|peças|motivo". Não volta no 1 clique nem pelo Guardião; só a pessoa religa, no cartão
        // o ANTES de quando o PC ainda não tinha nada do app: um teste novo não apaga este, só o Desfazer tudo
        public Dictionary<string, double> SistemaPrimeiro = new Dictionary<string, double>(), JogoPrimeiro = new Dictionary<string, double>(); public string PrimeiroJogo, PrimeiroData, PrimeiroPc;
        public string AntesPc, AntesQuando; public bool Travou;                          // em que peças e quando o ANTES foi medido; DEPOIS que começou 3 vezes e não terminou (a pergunta fica até ser respondida)
        public Caca Caca;                                                              // procura do culpado em andamento: se o app fechar no meio, continua daqui
    }

    public class Analise
    {
        public string Cpu = "?", Placa = "?", Bios = "?", Windows = "?", RamTexto = "?", Plano = "?";
        public int Nucleos, Threads, RamGB, RamMHz, RamTipo, Impressoras, Vbs = -1, Hvci = -1; // Hvci = Integridade de Memória rodando: 1 sim, 0 não, -1 não deu para ler
        public bool Notebook, Hypervisor, Wsl, Docker, HyperV, Vmp, Sandbox, Discord, Nvidia, Amd, EthernetAtiva, WifiTem, DiscoSsd;
        // dados que a análise não conseguiu ler: "não sei" nunca vira "não tem" (as otimizações que dependem deles ficam indisponíveis)
        public HashSet<string> Incerto = new HashSet<string>();
        public bool GpuIntegrada; // a placa principal é o vídeo do processador (sem placa dedicada)
        public bool Fraco; // PC fraco: liga por padrão as otimizações mais agressivas (visual, indexação)
        public int Gpus;
        public string GpuNome = "?", GpuPnp, GpuDriver = "", HwinfoExe, SteamPath;
        public List<string> Discos = new List<string>(), Redes = new List<string>(), Recomendacoes = new List<string>(), SemDriver = new List<string>(); // SemDriver: aparelhos com o código 28 no Gerenciador de Dispositivos
    }

    public class Item
    {
        public string Id, Titulo, Descricao, Origem, Motivo, Categoria = "Sistema";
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
        static int linhasLog = 199; // a primeira linha da sessão já confere o tamanho
        public static JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static void Log(string s)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            lock (lk)
            {
                try
                {
                    string f = Path.Combine(Base, "log.txt");
                    // passou de 2 MB: o atual vira log_anterior.txt e começa outro (o log não cresce para sempre)
                    if (++linhasLog % 200 == 0 && File.Exists(f) && new FileInfo(f).Length > 2 * 1024 * 1024)
                    { string ant = Path.Combine(Base, "log_anterior.txt"); if (File.Exists(ant)) File.Delete(ant); File.Move(f, ant); }
                    File.AppendAllText(f, line + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
            if (OnLog != null) OnLog(line);
        }

        // código de saída do último Run desta thread (-1 = não rodou ou estourou o tempo)
        [ThreadStatic] public static int Codigo;
        public static string Run(string exe, string args, int timeoutMs, bool utf8 = false)
        {
            Codigo = -1;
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
                    // o fim da saída tem prazo: um programa que o instalador deixou aberto (ex.: o Adrenalin) herda a saída dele e a
                    // mantém aberta para sempre; esperar por ela (WaitForExit sem prazo) prendia o app em "aplicando"
                    var fimO = new ManualResetEvent(false); var fimE = new ManualResetEvent(false); // sem Dispose: o leitor pode avisar depois daqui
                    p.OutputDataReceived += (s, e) => { if (e.Data == null) fimO.Set(); else lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data == null) fimE.Set(); else lock (sb) sb.AppendLine(e.Data); };
                    p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                    else { Codigo = p.ExitCode; if (fimO.WaitOne(10000)) fimE.WaitOne(10000); }
                }
                lock (sb) return sb.ToString();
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

        // a cópia fixa é de uma versão mais nova que esta? (exe velho esquecido em Downloads não pode rebaixar o guardião nem as ferramentas)
        internal static bool HaMaisNova()
        {
            try
            {
                string fixo = Path.Combine(Base, "OtimizadorGabriel.exe");
                string eu = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(eu) || string.Equals(eu, fixo, StringComparison.OrdinalIgnoreCase) || !File.Exists(fixo)) return false;
                var v = FileVersionInfo.GetVersionInfo(fixo); return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart) > Assembly.GetExecutingAssembly().GetName().Version;
            }
            catch { return false; }
        }
        public static void ExtrairFerramentas()
        {
            if (HaMaisNova()) { Log("esta cópia do app é mais antiga que a instalada: continuam valendo as ferramentas e o Guardião da versão nova"); return; }
            Directory.CreateDirectory(Bin);
            var asm = Assembly.GetExecutingAssembly();
            var fechadas = new List<string>();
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
                                try { if (p.MainModule.FileName.Equals(dst, StringComparison.OrdinalIgnoreCase)) { Fechar(p); fechadas.Add(res); } } catch { }
                        }
                        using (var f = File.Create(dst)) s.CopyTo(f);
                    }
                }
                catch (Exception ex) { Log("aviso: não extraiu " + res + ": " + ex.Message); }
            }
            if (fechadas.Contains(Clipes.EXE) && Clipes.Cfg.Ligado) RodarTarefa(Clipes.TAREFA); if (fechadas.Contains(SegundoPlano.EXE)) RodarTarefa(SegundoPlano.TAREFA);
            // a versão nova volta a rodar na hora (senão ficaria parada até o próximo logon)
            if (fechadas.Count > 0)
            {
                CarregarBackup();
                foreach (var m in Backup.Where(x => x.Tipo == "tarefa" && x.Depois != null && File.Exists(x.Depois)))
                    try { string xml = File.ReadAllText(m.Depois); if (fechadas.Any(xml.Contains)) { RodarTarefa(m.Alvo); Log("ferramenta atualizada e reaberta: " + m.Alvo); } } catch { }
            }
            // o próprio app fica num lugar fixo para as tarefas agendadas
            string me = Application.ExecutablePath, fixo = Path.Combine(Base, "OtimizadorGabriel.exe");
            // a cópia já é esta mesma (tamanho e data)? copiar 8 MB a cada abertura custava 0,3 s, com o antivírus lendo o arquivo inteiro
            bool igual = false; try { var a = new FileInfo(me); var b = new FileInfo(fixo); igual = b.Exists && a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc; } catch { }
            if (!igual && !string.Equals(me, fixo, StringComparison.OrdinalIgnoreCase))
            {
                try { if (File.Exists(fixo + ".old") && File.Exists(fixo)) File.Delete(fixo + ".old"); } catch { } // sobra da troca anterior (o guardião antigo já terminou)
                try { File.Copy(me, fixo, true); }
                catch (IOException)
                {
                    // o guardião da versão anterior está rodando dela (esperando o app fechar): exe em uso pode ser renomeado, então troca por baixo
                    try { File.Move(fixo, fixo + ".old"); File.Copy(me, fixo, true); Log("cópia fixa do app atualizada (a anterior ainda estava rodando)"); }
                    catch (Exception ex) { Log("aviso: não atualizou a cópia fixa do app (" + ex.Message + ")"); }
                }
                catch (Exception ex) { Log("aviso: não atualizou a cópia fixa do app (" + ex.Message + ")"); }
                // as tarefas agendadas apontam para a cópia fixa: se a troca parou no meio, a anterior volta para o lugar
                try { if (!File.Exists(fixo) && File.Exists(fixo + ".old")) { File.Move(fixo + ".old", fixo); Log("cópia fixa anterior devolvida ao lugar"); } } catch { }
            }
        }

        // ---------------- registro
        // "o arquivo sumiu" só quer dizer "foi apagado" se o disco dele estiver ligado: HD externo desconectado volta depois
        public static bool DiscoAusente(string caminho)
        {
            try { string r = Path.GetPathRoot(caminho); return !string.IsNullOrEmpty(r) && !Directory.Exists(r); } catch { return false; }
        }
        [ThreadStatic] static string contaAlvo; // desfazendo um ajuste de outra conta que também está aberta neste PC
        public static RegistryKey Root(string h) { return h == "HKLM" ? Registry.LocalMachine : contaAlvo != null ? Registry.Users.OpenSubKey(contaAlvo, true) : Registry.CurrentUser; }
        internal static string Eu = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
        internal static bool DeOutra(Mudanca m) { return m.Conta != null && m.Conta != Eu; }
        internal static bool SoDeOutraConta(string item)
        {
            try { var l = Backup.ToList(); return l.Any(m => DeOutra(m) && m.Item == item) && !l.Any(x => !DeOutra(x) && x.Tipo == "reg" && (x.Alvo ?? "").StartsWith("HKCU") && (x.Item == item || (x.Tambem != null && x.Tambem.Contains(item)))); }
            catch { return false; }
        }
        // faz f no registro da conta dona do ajuste. null = a conta não está aberta agora
        internal static bool? NaConta(Mudanca m, Func<bool> f)
        {
            using (var k = Registry.Users.OpenSubKey(m.Conta)) if (k == null) return null;
            contaAlvo = m.Conta; try { return f(); } finally { contaAlvo = null; }
        }
        internal static string NomeDaConta(string sid)
        {
            try { return new System.Security.Principal.SecurityIdentifier(sid).Translate(typeof(System.Security.Principal.NTAccount)).Value; } catch { }
            // conta de empresa sem rede não responde o nome, mas a pasta dela continua registrada
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid)) return k == null ? null : Path.GetFileName(k.GetValue("ProfileImagePath") as string ?? sid); } catch { return sid; }
        }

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
                case RegistryValueKind.MultiString: v = val == "" ? new string[0] : val.Split('\n'); break; // lista vazia volta vazia (não com uma linha em branco)
                default: v = val; break;
            }
            using (var k = Root(h).CreateSubKey(path)) k.SetValue(name, v, rk);
        }

        public static void RegDelete(string h, string path, string name)
        {
            using (var k = Root(h).OpenSubKey(path, true)) if (k != null) k.DeleteValue(name, false);
        }

        public static Mudanca Find(string tipo, string alvo, string nome)
        {
            // o registro e os arquivos não diferenciam maiúsculas: "gta5.exe" e "GTA5.exe" são a mesma chave, e duas entradas guardariam o valor do app como original
            return Backup.FirstOrDefault(m => m.Tipo == tipo && !DeOutra(m) && string.Equals(m.Alvo, alvo, StringComparison.OrdinalIgnoreCase) && string.Equals(m.Nome, nome, StringComparison.OrdinalIgnoreCase));
        }

        public static void Registrar(Mudanca m)
        {
            if (m.Tipo == "reg" && (m.Alvo ?? "").StartsWith("HKCU")) m.Conta = Eu;
            var ja = Find(m.Tipo, m.Alvo, m.Nome);
            if (ja != null) ja.DaPessoa = ja.Refazer = false; // a pessoa mandou ligar de novo: volta a valer o ajuste do app
            if (ja == null) Backup.Add(m); // guarda só o valor ORIGINAL
            else if (ja.Item == m.Item && m.Depois != null) ja.Depois = m.Depois; // o app mudou o valor ideal: o Guardião passa a usar o novo
            if (ja != null && ja.Item != m.Item)
            {
                if (ja.Tambem == null) ja.Tambem = new List<string>();
                if (!ja.Tambem.Contains(m.Item)) ja.Tambem.Add(m.Item);
            }
            SalvarBackup();
        }

        public static void SetReg(string item, string h, string path, string name, string kind, string val, bool reboot)
        {
            string k0, v0; bool ex = RegGet(h, path, name, out k0, out v0);
            bool primeira = Find("reg", h + "\\" + path, name) == null;
            Registrar(new Mudanca { Item = item, Tipo = "reg", Alvo = h + "\\" + path, Nome = name, Kind = ex ? k0 : kind, Antes = v0, Existia = ex, Depois = val, Reboot = reboot });
            var m = Find("reg", h + "\\" + path, name); m.Depois = val; m.DaPessoa = false; m.Kind = m.Existia ? m.Kind : kind; SalvarBackup();
            if (ex && k0 == kind && Reverter.MesmoValor(k0, v0, val)) { Log("   = " + name + " já estava em " + val); return; }
            if (ex && k0 != kind) Log("   AVISO TIPO: " + name + " é " + k0 + " neste PC e será gravado como " + kind);
            if (Simular) { Log("   [simulação] " + name + ": " + (ex ? v0 : "(não existe)") + " -> " + val); return; }
            try { RegSetRaw(h, path, name, kind, val); Log("   " + name + ": " + (ex ? v0 : "(não existia)") + " -> " + val); }
            catch (Exception e)
            {
                Log("   ERRO " + name + ": " + e.Message);
                // o Windows não deixou gravar e nada mudou: tira do backup, senão o interruptor ficaria preso tentando desfazer o que não foi feito
                string k1, v1; bool ex1 = false, leu = true; v1 = null;
                try { ex1 = RegGet(h, path, name, out k1, out v1); } catch { leu = false; }
                if (primeira && leu && ex1 == ex && v1 == v0) { Backup.Remove(m); SalvarBackup(); Negados++; }
            }
        }
        // a mudança foi anotada mas o Windows recusou: sai do backup (só se nasceu agora) e conta como negada
        internal static void NaoEntrou(string tipo, string alvo, string nome, bool primeira) { if (primeira) { Backup.Remove(Find(tipo, alvo, nome)); SalvarBackup(); } Negados++; }
        public static Action<string, int> Progresso; // download grande: texto e % para a tela (null = acabou)
        public static volatile bool Baixando, PararDownload;
        public static int Negados; // escritas que o Windows recusou desde que a otimização começou (Otim.Ativar zera)

        // grava em .tmp e troca de uma vez, guardando a versão anterior em .bak:
        // se o PC desligar no meio, o arquivo bom continua lá
        static readonly object lkArq = new object();
        // Troca o arquivo inteiro de uma vez. O Flush(true) obriga o texto novo a chegar no disco antes da troca: sem ele, faltando luz, o arquivo podia ficar zerado.
        public static void Trocar(string arquivo, byte[] dados)
        {
            // antivírus e nuvem seguram o arquivo por um instante logo depois de cada gravação: insiste por quase um segundo antes de desistir
            for (int t = 1; ; t++) try { TrocarUma(arquivo, dados); return; } catch (IOException) { if (t >= 4) throw; Thread.Sleep(120 * t); } catch (UnauthorizedAccessException) { if (t >= 4 || (File.Exists(arquivo) && (File.GetAttributes(arquivo) & FileAttributes.ReadOnly) != 0)) throw; Thread.Sleep(120 * t); }
        }
        static void TrocarUma(string arquivo, byte[] dados)
        {
            string tmp = arquivo + ".otimizador";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { fs.Write(dados, 0, dados.Length); fs.Flush(true); }
                if (!File.Exists(arquivo)) { File.Move(tmp, arquivo); return; }
                try { File.Replace(tmp, arquivo, null, true); }
                catch
                {
                    // antivírus segurando o arquivo: o Windows pode ter tirado o antigo do lugar sem pôr o novo. FAT e pasta na nuvem não trocam: grava por cima
                    if (File.Exists(arquivo)) File.WriteAllBytes(arquivo, dados); else if (File.Exists(tmp)) File.Move(tmp, arquivo); else File.WriteAllBytes(arquivo, dados);
                }
            }
            finally { try { if (File.Exists(arquivo) && File.Exists(tmp)) File.Delete(tmp); } catch { } } // o novo só sai se houver um no lugar
        }
        public static byte[] Bytes(string texto, Encoding enc) { return enc.GetPreamble().Concat(enc.GetBytes(texto)).ToArray(); }
        // false = não gravou: quem ia mexer em algo que depende desta anotação não mexe
        public static bool GravarSeguro(string arquivo, string conteudo)
        {
            lock (lkArq)
            {
                try
                {
                    string tmp = arquivo + ".tmp";
                    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { var b = Bytes(conteudo, Encoding.UTF8); fs.Write(b, 0, b.Length); fs.Flush(true); }
                    if (File.Exists(arquivo)) File.Replace(tmp, arquivo, arquivo + ".bak", true);
                    else File.Move(tmp, arquivo);
                    return true;
                }
                catch (Exception e)
                {
                    int erro = System.Runtime.InteropServices.Marshal.GetHRForException(e) & 0xFFFF; bool cheio = erro == 112 || erro == 39, foi = false; // disco cheio: escrever por cima zeraria o arquivo bom
                    if (!cheio) try { File.WriteAllText(arquivo, conteudo, Encoding.UTF8); foi = true; } catch { }
                    Log("aviso: gravação segura de " + Path.GetFileName(arquivo) + " falhou (" + e.Message + ")");
                    return foi;
                }
            }
        }

        // lê o JSON; se estiver estragado, usa a cópia .bak
        public static T LerJson<T>(string arquivo) where T : class
        {
            if (!File.Exists(arquivo))
            {
                // a troca parou no meio (antivírus): o novo ficou no .tmp ou o anterior no .bak. Apagado de propósito (Desfazer tudo) leva o .bak junto
                if (!Regex.IsMatch(Path.GetFileName(arquivo), "^(backup|estado|regras_tuner)\\.json$", RegexOptions.IgnoreCase)) return null; // os outros somem de propósito quando já foram usados
                foreach (var f in new[] { arquivo + ".tmp", arquivo + ".bak" })
                    try { if (File.Exists(f)) { var v = Json.Deserialize<T>(File.ReadAllText(f)); if (v != null) { File.Copy(f, arquivo, false); Log("aviso: " + Path.GetFileName(arquivo) + " sumiu numa gravação interrompida; voltou da cópia " + Path.GetExtension(f)); return v; } } } catch { }
                return null;
            }
            foreach (var f in new[] { arquivo, arquivo + ".bak" })
            {
                bool preso = false;
                for (int vez = 0; vez < 20; vez++) // arquivo preso um instante (antivírus, OneDrive): tenta de novo antes de dar como perdido
                try { if (File.Exists(f)) { var v = Json.Deserialize<T>(File.ReadAllText(f)); if (v != null) { if (f != arquivo) Log("aviso: " + Path.GetFileName(arquivo) + " estava corrompido; usei a cópia de segurança."); return v; } } break; }
                catch (IOException) { preso = vez == 19; Thread.Sleep(500); }
                catch { break; }
                // preso não é estragado: seguir com a cópia velha (ou vazio) faria a próxima gravação perder os valores originais do PC
                if (preso && f == arquivo) throw new IOException("o arquivo " + Path.GetFileName(arquivo) + " está preso por outro programa (antivírus ou nuvem)");
            }
            // ninguém conseguiu ler: guarda como está antes que a próxima gravação passe por cima (são os valores originais do PC)
            try { File.Copy(arquivo, arquivo + ".ilegivel_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"), true); Log("ERRO: não deu para ler " + Path.GetFileName(arquivo) + "; uma cópia ficou guardada ao lado"); } catch { }
            return null;
        }

        public static void SalvarBackup()
        {
            string js; lock (lkArq) js = Json.Serialize(Backup);
            GravarSeguro(Path.Combine(Base, "backup.json"), js);
        }

        public static void CarregarBackup()
        {
            Backup = LerJson<List<Mudanca>>(Path.Combine(Base, "backup.json")) ?? new List<Mudanca>();
        }

        public static void SalvarEstado(Estado e) { GravarSeguro(Path.Combine(Base, "estado.json"), Json.Serialize(e)); }
        public static Estado CarregarEstado()
        {
            var e = LerJson<Estado>(Path.Combine(Base, "estado.json")) ?? new Estado(); Cs2Bench.Antigo(e.JogoAntes, e.JogoDepois, e.JogoPrimeiro); return e;
        }

        // ---------------- BCD
        public static string BcdGet(string name)
        {
            var m = Regex.Match(Run("bcdedit.exe", "/enum {current}", 15000), "(?m)^" + name + @"\s+(\S+)");
            if (!m.Success) return null;
            string v = m.Groups[1].Value;
            // os nomes saem sempre em inglês, mas sim/não vêm no idioma do Windows (Sim, Ja, Oui, Sí...)
            if (Regex.IsMatch(v, @"^(?i:yes|sim|ja|oui|s[ií]|tak|evet|da|是|はい|예)$")) return "Yes";
            if (Regex.IsMatch(v, @"^(?i:no|n[ãa]o|nein|non|nie|hay[ıi]r|nu|否|いいえ|아니요)$")) return "No";
            return v;
        }

        public static void SetBcd(string item, string name, string val)
        {
            string cur = BcdGet(name); bool primeira = Find("bcd", "{current}", name) == null;
            Registrar(new Mudanca { Item = item, Tipo = "bcd", Alvo = "{current}", Nome = name, Antes = cur, Existia = cur != null, Depois = val, Reboot = true });
            if (cur != null && cur.Equals(val, StringComparison.OrdinalIgnoreCase)) { Log("   = bcd " + name + " já estava " + val); return; }
            if (Simular) { Log("   [simulação] bcd " + name + ": " + (cur ?? "(padrão)") + " -> " + val); return; }
            string o = Run("bcdedit.exe", "/set {current} " + name + " " + val, 15000);
            if (Codigo != 0) { Log("   o Windows não deixou mudar o boot (" + name + "): " + o.Trim()); NaoEntrou("bcd", "{current}", name, primeira); return; }
            Log("   bcd " + name + ": " + (cur ?? "(padrão)") + " -> " + val);
        }

        // ---------------- serviços (via valor Start do registro)
        public static void SetServico(string item, string svc, int start)
        {
            string path = @"SYSTEM\CurrentControlSet\Services\" + svc;
            using (var k = Registry.LocalMachine.OpenSubKey(path)) if (k == null) { Log("   (serviço " + svc + " não existe neste PC)"); return; }
            SetReg(item, "HKLM", path, "Start", "DWord", start.ToString(), true);
            if (start == 4 && !Simular) Run("sc.exe", "stop " + svc, 15000);
            else if (!Simular) Run("sc.exe", "config " + svc + " start= " + (start == 2 ? "auto" : "demand"), 15000); // o Windows só relê o registro ao ligar: sem isto, abrir o serviço agora falha
        }

        // ---------------- tarefas agendadas (XML 1.2, logon, privilégio máximo)
        public static void Tarefa(string item, string nome, string cmd, string args, int delaySec, string descricao, bool persistente = true, bool noLogon = true, bool comum = false)
        {
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string xml = "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><URI>\\" + nome + "</URI><Description>" + System.Security.SecurityElement.Escape(descricao) + "</Description></RegistrationInfo>" +
                (noLogon ? "<Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT" + delaySec + "S</Delay><UserId>" + sid + "</UserId></LogonTrigger></Triggers>" : "<Triggers />") +
                "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>" + (comum ? "LeastPrivilege" : "HighestAvailable") + "</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>" +
                "<IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden>" +
                "<RunOnlyIfIdle>false</RunOnlyIfIdle><WakeToRun>false</WakeToRun><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>" + (nome == "OtimizadorGabriel_Continuar" ? 5 : 7) + "</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(cmd) + "</Command>" +
                (string.IsNullOrEmpty(args) ? "" : "<Arguments>" + System.Security.SecurityElement.Escape(args) + "</Arguments>") + "</Exec></Actions></Task>";
            string xp = Path.Combine(Base, "tarefas", nome + ".xml"), original = null;
            Directory.CreateDirectory(Path.GetDirectoryName(xp));
            // tarefa com o mesmo nome que já era da pessoa: guarda para devolver
            if (persistente && !Simular && !nome.StartsWith("OtimizadorGabriel_") && Find("tarefa", nome, nome) == null && Reverter.TarefaExiste(nome))
            {
                string velha = Run("schtasks.exe", "/Query /TN \"" + nome + "\" /XML", 15000) ?? ""; int ini = velha.IndexOf("<Task");
                if (Codigo == 0 && ini >= 0 && velha.Contains("</Task>") && !velha.Contains("(Otimizador Gabriel)")) { original = Path.Combine(Base, "tarefas", nome + "_original.xml"); File.WriteAllText(original, "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" + velha.Substring(ini, velha.LastIndexOf("</Task>") + 7 - ini), Encoding.Unicode); }
            }
            File.WriteAllText(xp, xml, Encoding.Unicode);
            // tarefas transitórias (ex.: a de "continuar após reboot") NÃO entram no backup, senão o Guardião as recria eternamente
            bool primeira = Find("tarefa", nome, nome) == null;
            if (persistente) Registrar(new Mudanca { Item = item, Tipo = "tarefa", Alvo = nome, Nome = nome, Antes = original, Existia = original != null, Depois = xp });
            if (Simular) { Log("   [simulação] tarefa " + nome + " -> " + cmd + " " + args); return; }
            string o = Run("schtasks.exe", "/Create /F /TN \"" + nome + "\" /XML \"" + xp + "\"", 20000);
            if (Codigo != 0) { if (persistente) NaoEntrou("tarefa", nome, nome, primeira); throw new Exception("o Windows não criou a tarefa agendada " + nome + " (" + o.Trim() + ")"); }
            Log("   tarefa " + nome + ": registrada");
        }

        // o GameTuner recebe um aviso e sai sozinho, devolvendo a prioridade de quem ele freou; só mata se não sair
        static void Fechar(Process p)
        {
            if (p.ProcessName == "REI_GameTuner")
                try { using (var e = EventWaitHandle.OpenExisting(@"Global\REI_GameTuner_Sair")) e.Set(); if (p.WaitForExit(15000)) return; } catch { } // pode estar reabrindo um programa: morto no meio, deixaria o fundo freado
            if (p.ProcessName == "REI_Clipes" && Clipes.Sinal("Sair") && p.WaitForExit(6000)) return;
            if (p.ProcessName == "REI_Fundo" && SegundoPlano.Sinal("Sair") && p.WaitForExit(8000)) return; // devolve a prioridade de todos antes de sair
            p.Kill(); p.WaitForExit(3000);
        }
        public static void FecharResidente(string nome)
        {
            foreach (var p in Process.GetProcessesByName(nome)) try { if (p.MainModule.FileName.StartsWith(Bin, StringComparison.OrdinalIgnoreCase)) Fechar(p); } catch { }
        }
        public static void RodarTarefa(string nome) { if (!Simular) Run("schtasks.exe", "/Run /TN \"" + nome + "\"", 15000); }

        // comando reversível (ex.: powercfg /h off  <->  /h on)
        public static void Comando(string item, string exe, string aplicar, string reverter, string descr)
        {
            bool primeira = Find("comando", exe, descr) == null;
            Registrar(new Mudanca { Item = item, Tipo = "comando", Alvo = exe, Nome = descr, Antes = reverter, Depois = aplicar, Reboot = false });
            if (Simular) { Log("   [simulação] " + descr + " (" + exe + " " + aplicar + ")"); return; }
            string o = Run(exe, aplicar, Prazo(exe));
            if (Codigo == 0) { Log("   " + descr + ": aplicado"); return; }
            Log("   NÃO aplicou: " + descr + " (código " + Codigo + ") " + o.Trim()); NaoEntrou("comando", exe, descr, primeira && Codigo != -1); // -1 = passou do tempo: pode ter entrado em parte, o desfazer fica guardado
        }
        // o DISM e o PowerShell demoram em PC fraco: matar no meio deixava a mudança pela metade
        public static int Prazo(string exe) { return exe.StartsWith("dism", StringComparison.OrdinalIgnoreCase) ? 600000 : exe.StartsWith("powershell", StringComparison.OrdinalIgnoreCase) ? 120000 : 30000; }

        // desliga uma tarefa agendada DO WINDOWS (reversível: volta a habilitar)
        public static void DesligarTarefaSistema(string item, string tn)
        {
            // pelo código de saída (o texto de erro muda com o idioma do Windows)
            string xml = Run("schtasks.exe", "/Query /TN \"" + tn + "\" /XML", 10000);
            if (Codigo != 0) { Log("   (tarefa " + tn + " não existe)"); return; }
            // já desligada (pelo usuário ou outro programa): não registra, senão o desfazer ligaria ela
            if (Regex.IsMatch(xml, @"<Settings>[\s\S]*?<Enabled>false</Enabled>[\s\S]*?</Settings>")) { Log("   = tarefa " + tn + " já estava desligada"); return; }
            bool primeira = Find("schtask_off", tn, tn) == null;
            Registrar(new Mudanca { Item = item, Tipo = "schtask_off", Alvo = tn, Nome = tn, Antes = "ENABLE", Depois = "DISABLE", Reboot = false });
            if (Simular) { Log("   [simulação] desligaria tarefa do Windows: " + tn); return; }
            Run("schtasks.exe", "/Change /TN \"" + tn + "\" /DISABLE", 10000);
            if (Codigo == 0) Log("   tarefa do Windows desligada: " + tn); else { Log("   o Windows não deixou desligar a tarefa " + tn); NaoEntrou("schtask_off", tn, tn, primeira); }
        }

        public static double D(Dictionary<string, object> d, string k)
        {
            object v; if (d == null || !d.TryGetValue(k, out v) || v == null) return double.NaN;
            try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return double.NaN; }
        }

        // ---------------- limpeza (apaga de verdade, NÃO entra no backup/undo) ----------------
        public static string MB(long bytes) { return (bytes / 1048576.0).ToString("N0") + " MB"; }
        static long TamanhoDir(DirectoryInfo d) { long t = 0; try { foreach (var f in d.GetFiles("*", SearchOption.AllDirectories)) t += f.Length; } catch { } return t; }
        // programa aberto que roda dali de dentro (instalador, app portátil): apagar o resto da pasta quebraria ele
        static bool EmUso(DirectoryInfo d)
        {
            try
            {
                foreach (var f in d.EnumerateFiles("*", SearchOption.AllDirectories).Where(x => Regex.IsMatch(x.Extension, @"(?i)^\.(exe|dll|pyd|node)$")).Take(400))
                    try { using (new FileStream(f.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
                    catch (IOException) { return true; } catch { }
            }
            catch { }
            return false;
        }
        // a data da pasta não muda quando mexem num arquivo lá dentro: olha os arquivos também
        static bool Recente(DirectoryInfo d, DateTime limite)
        {
            try { return d.LastWriteTime > limite || d.CreationTime > limite || d.EnumerateFiles("*", SearchOption.AllDirectories).Take(5000).Any(f => f.LastWriteTime > limite || f.CreationTime > limite); }
            catch { return true; } // não deu para olhar tudo: fica
        }
        // pasta temporária: só o que está parado há um dia, e nunca a de um programa aberto
        public static long LimparTemporarios(string dir)
        {
            long freed = 0; var limite = DateTime.Now.AddDays(-1); if (!Directory.Exists(dir)) return 0;
            var di = new DirectoryInfo(dir);
            foreach (var f in di.GetFiles()) try { if (f.LastWriteTime > limite || f.CreationTime > limite) continue; long s = f.Length; f.Delete(); freed += s; } catch { }
            foreach (var d in di.GetDirectories()) try { if (Recente(d, limite) || EmUso(d)) continue; long s = TamanhoDir(d); d.Delete(true); freed += s; } catch { }
            return freed;
        }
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
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        class POWERSTATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] POWERSTATUS p);

        // classe PCI da placa ("0300" VGA, "0302" 3D controller) pelos CompatibleIDs do dispositivo; "" se não deu para ler
        static string ClassePci(string pnp)
        {
            try
            {
                if (string.IsNullOrEmpty(pnp)) return "";
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + pnp))
                {
                    var ids = k == null ? null : k.GetValue("CompatibleIDs") as string[];
                    if (ids == null) return "";
                    foreach (var id in ids) { var m = Regex.Match(id, @"(?i)PCI\\CC_(03\d\d)$"); if (m.Success) return m.Groups[1].Value; }
                }
            }
            catch { }
            return "";
        }

        // placas de vídeo ligadas agora, sem WMI: a subchave volátil "Control" só existe em aparelho presente
        internal static void VideoPeloRegistro(Dictionary<string, object> d)
        {
            const string CLS = "{4d36e968-e325-11ce-bfc1-08002be10318}"; var pl = new List<string[]>();
            using (var pci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI"))
                if (pci != null) foreach (var dv in pci.GetSubKeyNames().Where(x => Regex.IsMatch(x, "(?i)^VEN_(10DE|1002|8086)&")))
                    using (var kd = pci.OpenSubKey(dv)) foreach (var ins in kd.GetSubKeyNames())
                        try
                        {
                            using (var ki = kd.OpenSubKey(ins)) using (var viva = ki.OpenSubKey("Control"))
                            {
                                if (viva == null || !CLS.Equals(Convert.ToString(ki.GetValue("ClassGUID")), StringComparison.OrdinalIgnoreCase)) continue;
                                string nome = "", ver = "";
                                using (var c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + ki.GetValue("Driver"))) if (c != null) { nome = Convert.ToString(c.GetValue("DriverDesc")); ver = Convert.ToString(c.GetValue("DriverVersion")); }
                                pl.Add(new[] { (@"PCI\" + dv + "\\" + ins).ToUpperInvariant(), nome, ver });
                            }
                        }
                        catch { }
            var g = pl.FirstOrDefault(x => x[0].Contains("VEN_10DE")) ?? pl.FirstOrDefault(x => x[0].Contains("VEN_1002") && !Regex.IsMatch(x[1], @"Radeon\(TM\) Graphics|Radeon Graphics|Vega \d+ (Mobile )?Graphics")) ?? pl.FirstOrDefault();
            if (g == null) return;
            d["gpuPnp"] = g[0]; d["gpu"] = g[1]; d["gpuDriver"] = g[2]; d["gpus"] = pl.Count;
            Core.Log("aviso: o Windows não listou a placa de vídeo; lida pelo registro: " + g[1]);
        }

        // completa o que o PowerShell não trouxe, lendo direto do Windows (funciona mesmo com o PowerShell bloqueado)
        static void AnaliseBasica(Dictionary<string, object> d)
        {
            Func<string, bool> falta = k => { object v; return !d.TryGetValue(k, out v) || v == null || v.ToString() == "" || v.ToString() == "0"; };
            try
            {
                if (falta("cpu")) using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) if (k != null) d["cpu"] = (k.GetValue("ProcessorNameString") ?? "?").ToString().Trim();
                if (!d.ContainsKey("vbs")) d["vbs"] = -1;
                if (!d.ContainsKey("hvci")) d["hvci"] = -1;
                if (falta("threads")) d["threads"] = Environment.ProcessorCount;
                if (falta("nucleos")) d["nucleos"] = Math.Max(1, Environment.ProcessorCount / 2);
                if (falta("ramGB")) { var m = new MEMSTATUS(); if (GlobalMemoryStatusEx(m)) d["ramGB"] = (int)Math.Round(m.ullTotalPhys / 1073741824.0); }
                if (falta("windows")) using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (k != null) d["windows"] = (Catalogo.Build() >= 22000 ? Convert.ToString(k.GetValue("ProductName") ?? "Windows").Replace("Windows 10", "Windows 11") : (k.GetValue("ProductName") ?? "Windows")) + " (build " + (k.GetValue("CurrentBuild") ?? "?") + ")"; // no 11 o ProductName ainda diz "Windows 10"
                if (falta("gpuPnp")) VideoPeloRegistro(d);
                if (falta("steam")) using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) if (k != null) d["steam"] = Convert.ToString(k.GetValue("SteamPath"));
                if (!d.ContainsKey("discord")) d["discord"] = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"discord\settings.json"));
                if (!d.ContainsKey("ethernet"))
                {
                    var cabo = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
                        && (n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.GigabitEthernet)
                        && !Regex.IsMatch(n.Description, @"(?i)virtual|hyper-v|vpn|tap-|wintun|wireless|wi-?fi|802\.11|bluetooth")).ToList();
                    d["ethernet"] = cabo.Count > 0; d["redes"] = cabo.Select(n => (object)(n.Name + " - " + n.Description)).ToArray();
                }
            }
            catch (Exception ex) { Core.Log("aviso: análise básica incompleta: " + ex.Message); }
        }

        // só na simulação (--simular --pcteste=fraco): mostra o que o app oferece num PC antigo sem precisar ter um
        public static string PcTeste;
        // quem reabre o HWiNFO é uma tarefa de administrador: só de uma pasta onde programa comum não consegue trocar o arquivo
        internal static string HwSeguro(string exe)
        {
            string pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            foreach (var p in new[] { pf, x86 }) if (!string.IsNullOrEmpty(p) && (exe ?? "").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase) && exe.IndexOf("..", StringComparison.Ordinal) < 0) return exe;
            string inst = Path.Combine(pf, @"HWiNFO64\HWiNFO64.exe"); return File.Exists(inst) ? inst : "";
        }
        // o exame em PowerShell é a reserva: só roda quando o direto (Sondas.cs) não consegue responder
        // Cada sonda roda isolada (T { ... }) e erros não vão para a saída: em outro PC um erro de
        // WMI (ex.: Win32_Printer com o Spooler parado) trazia texto com '{' e quebrava a leitura do JSON.
        // O JSON sai entre marcadores, então nada antes ou depois dele atrapalha.
        const string EXAME = @"
$ErrorActionPreference = 'SilentlyContinue'
function T($b, $padrao) { try { $r = & $b; if ($null -eq $r) { $padrao } else { $r } } catch { $padrao } }
$o = [ordered]@{}
$c = T { Get-CimInstance Win32_Processor -ErrorAction Stop | Select-Object -First 1 } $null
if ($c) { $o.cpu = ([string]$c.Name).Trim(); $o.nucleos = [int]$c.NumberOfCores; $o.threads = [int]$c.NumberOfLogicalProcessors; if ($null -ne $c.VirtualizationFirmwareEnabled -and $c.VMMonitorModeExtensions -eq $true) { $o.vtx = [bool]$c.VirtualizationFirmwareEnabled } }
$bb = T { Get-CimInstance Win32_BaseBoard -ErrorAction Stop | Select-Object -First 1 } $null
if ($bb) { $o.placa = ([string]$bb.Manufacturer + ' ' + [string]$bb.Product).Trim() }
$o.bios = T { [string](Get-CimInstance Win32_BIOS -ErrorAction Stop | Select-Object -First 1).SMBIOSBIOSVersion } ''
$g = @(T { Get-CimInstance Win32_VideoController -ErrorAction Stop | Where-Object { $_.PNPDeviceID -match '^PCI\\' } } @())
$gd = $g | Where-Object { $_.PNPDeviceID -match 'VEN_10DE' } | Select-Object -First 1
if (-not $gd) { $gd = $g | Where-Object { $_.PNPDeviceID -match 'VEN_1002' -and $_.Name -notmatch 'Radeon\(TM\) Graphics|Radeon Graphics|Vega \d+ (Mobile )?Graphics|Radeon(\(TM\))? \d{3,4}[MS]\b' } | Select-Object -First 1 }
if (-not $gd) { $gd = $g | Where-Object { $_.Name -match 'Arc.*\b[AB]\d{2,3}' } | Select-Object -First 1 }
if (-not $gd) { $gd = $g | Where-Object { $_.Name -match 'Arc' } | Select-Object -First 1 }
if (-not $gd) { $gd = $g | Select-Object -First 1 }
$o.gpus = $g.Count
if ($gd) { $o.gpu = [string]$gd.Name; $o.gpuPnp = [string]$gd.PNPDeviceID; $o.gpuDriver = [string]$gd.DriverVersion }
$o.pistas = T { (@('DEVPKEY_PciDevice_CurrentLinkWidth','DEVPKEY_PciDevice_MaxLinkWidth') | ForEach-Object { [string](Get-PnpDeviceProperty -InstanceId $o.gpuPnp -KeyName $_ -ErrorAction Stop).Data }) -join '/' } ''
$o.igpu = T { if ($gd -and $gd.CurrentHorizontalResolution) { [string](@($g | Where-Object { $_.PNPDeviceID -ne $gd.PNPDeviceID -and -not $_.CurrentHorizontalResolution -and (($_.PNPDeviceID -match 'VEN_8086' -and $_.Name -notmatch 'Arc.*\b[AB]\d{2,3}') -or ($_.PNPDeviceID -match 'VEN_1002' -and $_.Name -match 'Radeon\(TM\) Graphics|Radeon Graphics|Vega \d+ (Mobile )?Graphics|Radeon\(TM\) \d+M')) })[0].Name) } else { '' } } ''
$o.telaEm = T { if ($gd -and -not $gd.CurrentHorizontalResolution) { [string](@($g | Where-Object { $_.CurrentHorizontalResolution })[0].Name) } else { '' } } ''
$o.gpuPdo = T { [string](Get-PnpDeviceProperty -InstanceId $o.gpuPnp -KeyName DEVPKEY_Device_PDOName -ErrorAction Stop).Data } ''
$m = @(T { Get-CimInstance Win32_PhysicalMemory -ErrorAction Stop } @())
if ($m.Count -gt 0) { $o.ramGB = [int][math]::Round(($m | Measure-Object Capacity -Sum).Sum/1GB); $o.ramMHz = [int]($m | Select-Object -First 1).ConfiguredClockSpeed; $o.ramTipo = [int]($m | Select-Object -First 1).SMBIOSMemoryType; $o.ramPentes = $m.Count
  $o.ramVel = [int](($m | Measure-Object Speed -Minimum).Minimum)
  # canal de cada pente, quando a placa-mae informa no nome do slot (ChannelA-DIMM0, DIMM_A1, P0 CHANNEL B...)
  $cn = @($m | ForEach-Object { $t = [string]$_.BankLabel + ' ' + [string]$_.DeviceLocator; $x = [regex]::Match($t, '(?i)CHANNEL[ _-]?([A-D])|DIMM[ _-]?([A-D])\d'); $c = [regex]::Match($t, '(?i)CONTROLLER[ _-]?(\d)'); if ($x.Success) { ($c.Groups[1].Value + $x.Groups[1].Value + $x.Groups[2].Value).ToUpper() } })
  $o.ramCanais = if ($cn.Count -eq $m.Count) { @($cn | Select-Object -Unique).Count } else { 0 } }
$os = T { Get-CimInstance Win32_OperatingSystem -ErrorAction Stop } $null
if ($os) { $o.windows = [string]$os.Caption + ' (build ' + [string]$os.BuildNumber + ')' }
$o.notebook = T { [bool](Get-CimInstance Win32_Battery -ErrorAction Stop) } $null
$o.vbs = T { [int](Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction Stop).VirtualizationBasedSecurityStatus } -1
$o.hvci = T { [int](@((Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction Stop).SecurityServicesRunning) -contains 2) } -1
$o.hypervisor = T { [bool](Get-CimInstance Win32_ComputerSystem -ErrorAction Stop).HypervisorPresent } $false
$o.discoSsd = T { $pd = Get-Partition -DriveLetter C -ErrorAction Stop | Get-Disk -ErrorAction Stop | Get-PhysicalDisk -ErrorAction Stop; $md = [string]$pd.MediaType; if ($md -eq 'SSD') { $true } elseif ($md -eq 'HDD') { $false } elseif ([string]$pd.BusType -eq 'NVMe') { $true } else { $null } } $null
$o.chassis = T { (@((Get-CimInstance Win32_SystemEnclosure -ErrorAction Stop).ChassisTypes) | ForEach-Object { [string]$_ }) -join ',' } ''
$o.discos = @(T { Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { '{0} ({1}, {2} GB)' -f $_.FriendlyName, $_.MediaType, [math]::Round($_.Size/1GB) } } @())
$o.wsl = (Test-Path HKCU:\Software\Microsoft\Windows\CurrentVersion\Lxss) -or ((Test-Path ""$env:windir\System32\wsl.exe"") -and (Test-Path HKLM:\SYSTEM\CurrentControlSet\Services\LxssManager))
$o.docker = Test-Path 'C:\Program Files\Docker\Docker'
$o.hyperv = Test-Path HKLM:\SYSTEM\CurrentControlSet\Services\vmms
$o.sandbox = Test-Path ""$env:windir\System32\WindowsSandbox.exe""
$o.impressoras = T { @(Get-CimInstance Win32_Printer -ErrorAction Stop | Where-Object { $_.Name -notmatch 'OneNote|Fax' }).Count } $null
$o.plano = T { ((powercfg /getactivescheme) -join ' ') -replace '^.*\(', '' -replace '\)\s*$', '' } ''
$o.redes = @(T { Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { '{0} - {1} ({2})' -f $_.Name, $_.InterfaceDescription, $_.LinkSpeed } } @())
$o.ethernet = T { [bool](Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.Status -eq 'Up' -and $_.PhysicalMediaType -notmatch '802\.11|Wireless' -and $_.InterfaceDescription -notmatch 'Wi-?Fi|Wireless|WLAN|802\.11' }) } $false
$o.wifi = T { [bool](Get-NetAdapter -Physical -ErrorAction Stop | Where-Object { $_.PhysicalMediaType -match '802\.11' -or $_.InterfaceDescription -match 'Wi-?Fi|Wireless|WLAN|802\.11' }) } $null
$o.discord = Test-Path ""$env:APPDATA\discord\settings.json""
$hw = Get-Process HWiNFO64 -ErrorAction SilentlyContinue | Select-Object -First 1
$o.hwinfo = if ($hw -and $hw.Path) { $hw.Path } elseif (Test-Path 'C:\Program Files\HWiNFO64\HWiNFO64.exe') { 'C:\Program Files\HWiNFO64\HWiNFO64.exe' } else { '' }
$o.steam = T { [string](Get-ItemProperty HKCU:\Software\Valve\Steam -ErrorAction Stop).SteamPath } ''
$o.erroDispositivos = @(T { Get-CimInstance Win32_PnPEntity -ErrorAction Stop | Where-Object { $_.Name -match 'NVIDIA Platform Controllers and Framework|Dynamic Tuning' -and $_.ConfigManagerErrorCode -ne 0 } | ForEach-Object { [string]$_.Name } } @())
$o.semDriver = @(T { Get-CimInstance Win32_PnPEntity -Filter 'ConfigManagerErrorCode=28' -ErrorAction Stop | ForEach-Object { if ($_.Name) { [string]$_.Name } else { 'Aparelho desconhecido' } } } @())
$o.rebar = T { if ([string]$o.gpuPnp -match 'VEN_10DE' -and (Get-Command nvidia-smi -ErrorAction Stop)) { $q = (nvidia-smi -q -d MEMORY) -join ""`n""; $mt = [regex]::Match($q, 'BAR1 Memory Usage\s+Total\s*:\s*(\d+)'); if ($mt.Success) { $mt.Groups[1].Value } else { '' } } else { '' } } ''
'<<<JSON'
$o | ConvertTo-Json -Depth 4 -Compress
'JSON>>>'
# por ultimo e fora do JSON: passa pelo DISM, que em PC lento pode estourar o tempo e levaria a analise inteira junto
# VirtualMachinePlatform: WSL2. HypervisorPlatform: Google Play Games, emulador do Android Studio e afins
$v = T { $r = $false; foreach ($f in 'VirtualMachinePlatform', 'HypervisorPlatform') { if ((Get-WindowsOptionalFeature -Online -FeatureName $f -ErrorAction Stop).State -eq 'Enabled') { $r = $true } }; [string]$r } ''
'VMP=' + $v
";
        internal static Dictionary<string, object> PeloPowerShell()
        {
            string outp = Core.PS(EXAME, 120000); Dictionary<string, object> d = null;
            int i0 = outp.IndexOf("<<<JSON"), i1 = outp.IndexOf("JSON>>>");
            if (i0 >= 0 && i1 > i0)
            {
                string js = outp.Substring(i0 + 7, i1 - i0 - 7).Trim();
                try { d = Core.Json.Deserialize<Dictionary<string, object>>(js); }
                catch (Exception ex) { Core.Log("aviso: análise com JSON inválido (" + ex.Message + "); usando a análise básica."); }
            }
            else Core.Log("aviso: o PowerShell não respondeu à análise; usando a análise básica. " + Primeira(outp));
            if (d == null) d = new Dictionary<string, object>();
            var mv = Regex.Match(outp, @"(?m)^VMP=(True|False)"); if (mv.Success) d["vmp"] = mv.Groups[1].Value == "True";
            return d;
        }
        public static Analise Rodar()
        {
            var a = new Analise(); var relogio = Stopwatch.StartNew(); Saude.Adiantar();
            Dictionary<string, object> d = null; try { d = Sondas.Examinar(); } catch (Exception ex) { Core.Log("aviso: o exame direto falhou: " + ex.Message); }
            if (d == null) d = PeloPowerShell();
            AnaliseBasica(d);
            if (Core.Simular && PcTeste != null) PcsDeTeste.Aplicar(PcTeste, d);
            Func<string, string> S = k => { object v; return d.TryGetValue(k, out v) && v != null ? v.ToString() : ""; };
            Func<string, bool> B = k => { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; };
            Func<string, int> I = k => { double x = Core.D(d, k); return double.IsNaN(x) ? 0 : (int)x; };
            Func<string, List<string>> L = k => { object v; var r = new List<string>(); if (d.TryGetValue(k, out v) && v is System.Collections.IEnumerable && !(v is string)) foreach (var x in (System.Collections.IEnumerable)v) r.Add(x.ToString()); else if (v is string) r.Add((string)v); return r; };
            a.Cpu = S("cpu"); a.Nucleos = I("nucleos"); a.Threads = I("threads"); a.Placa = S("placa"); a.Bios = S("bios");
            a.Gpus = I("gpus"); a.GpuNome = S("gpu"); a.GpuPnp = S("gpuPnp"); a.GpuDriver = S("gpuDriver");
            a.Nvidia = a.GpuPnp.Contains("VEN_10DE"); a.Amd = a.GpuPnp.Contains("VEN_1002");
            a.RamGB = I("ramGB"); a.RamMHz = I("ramMHz"); a.RamTipo = I("ramTipo");
            string tipo = a.RamTipo == 26 ? "DDR4" : a.RamTipo == 34 ? "DDR5" : a.RamTipo == 24 ? "DDR3" : "RAM";
            a.RamTexto = string.Format("{0} GB {1} a {2} MT/s ({3} {4})", a.RamGB, tipo, a.RamMHz, I("ramPentes"), I("ramPentes") == 1 ? "pente" : "pentes");
            string gab = "," + S("chassis") + ",";
            bool gabineteDesktop = Regex.IsMatch(gab, ",(3|4|5|6|7|13|15|16|17|23|24|35|36),") && !Regex.IsMatch(gab, ",(8|9|10|11|12|14|18|21|30|31|32),");
            // notebook com a bateria morta ou tirada: o Windows diz "sem bateria", mas o gabinete continua dizendo o que ele é
            bool gabineteNotebook = Regex.IsMatch(gab, ",(8|9|10|14|31|32),");
            a.Windows = S("windows"); a.Notebook = !gabineteDesktop && (B("notebook") || gabineteNotebook); a.Vbs = I("vbs"); a.Hvci = I("hvci"); a.Hypervisor = B("hypervisor");
            a.DiscoSsd = B("discoSsd"); a.Discos = L("discos"); a.Wsl = B("wsl"); a.Docker = B("docker"); a.HyperV = B("hyperv");
            a.Vmp = B("vmp"); a.Sandbox = B("sandbox"); a.Impressoras = I("impressoras"); a.Plano = S("plano");
            foreach (var k in new[] { "notebook", "discoSsd", "vmp", "impressoras", "wifi" }) { object v; if (!d.TryGetValue(k, out v) || v == null) a.Incerto.Add(k); }
            // notebook também pelo próprio Windows (bateria), que funciona mesmo sem o WMI
            var ps2 = new POWERSTATUS();
            bool psOk = GetSystemPowerStatus(ps2);
            if (psOk && ps2.BatteryFlag != 255)
            {
                bool temBateria = (ps2.BatteryFlag & 128) == 0;
                if (temBateria && !gabineteDesktop) a.Notebook = true; // no-break USB também aparece como bateria
                a.Incerto.Remove("notebook");
            }
            if (a.Incerto.Contains("discoSsd")) a.DiscoSsd = true; // para o perfil "fraco"; o SysMain fica indisponível
            if (a.Incerto.Count > 0) Core.Log("aviso: a análise não confirmou: " + string.Join(", ", a.Incerto) + ". As otimizações que dependem disso ficam desligadas.");
            a.Redes = L("redes"); a.EthernetAtiva = B("ethernet"); a.WifiTem = B("wifi"); a.Discord = B("discord"); a.HwinfoExe = HwSeguro(S("hwinfo")); a.SteamPath = S("steam");
            if (Regex.IsMatch(a.GpuNome ?? "", "(?i)Basic Display|V[ií]deo B[aá]sic"))
                a.Recomendacoes.Add("A placa de vídeo está SEM DRIVER: o Windows usa um vídeo básico e nenhum jogo roda bem assim. Ligue o item do driver mais novo da sua placa, em Ajustes > Opções avançadas > GPU & Jogos.");
            // recomendações que só a BIOS resolve (o app não mexe em BIOS)
            if (!a.Notebook && ((tipo == "DDR4" && a.RamMHz > 0 && a.RamMHz <= 2666) || (tipo == "DDR5" && a.RamMHz > 0 && a.RamMHz <= 4800))) // notebook não tem XMP: é a velocidade do pente
                a.Recomendacoes.Add(string.Format("RAM a {0} MT/s: provavelmente o XMP/EXPO está DESLIGADO na BIOS. Ligar costuma dar o maior ganho de FPS mínimo que existe.", a.RamMHz));
            string rebar = S("rebar"); int bar1;
            bool bar1Ok = int.TryParse(rebar, out bar1) && bar1 > 0;
            if (bar1Ok && bar1 <= 256)
                a.Recomendacoes.Add("Resizable BAR DESLIGADO (BAR1 = " + bar1 + " MiB). Ligue 'Re-Size BAR' e 'Above 4G Decoding' na BIOS.");
            // de graça: os pentes que a pessoa já tem, no canal errado ou mais lentos do que podem
            if (I("ramPentes") == 2 && I("ramCanais") == 1 && !a.Notebook)
                a.Recomendacoes.Add("Os 2 pentes de RAM estão no MESMO canal: a memória trabalha com metade da velocidade. Com o PC desligado da tomada, passe um deles para o slot da outra cor (o manual da placa-mãe mostra o par certo). Não custa nada e sobe o FPS mínimo.");
            if (tipo == "DDR3" && a.RamMHz > 0 && I("ramVel") > a.RamMHz)
                a.Recomendacoes.Add("Sua RAM é de " + I("ramVel") + " MT/s e está rodando a " + a.RamMHz + ". Na BIOS, deixe a memória no automático ou no perfil XMP para usar a velocidade que ela já tem (algumas placas-mãe e processadores antigos não passam disso).");
            if (Regex.IsMatch(a.Cpu ?? "", @"(?i)Ryzen") && !a.Notebook)
                a.Recomendacoes.Add("Ryzen: se a sua BIOS tiver o PBO (Precision Boost Overdrive), ligá-lo rende alguns por cento a mais de desempenho. Placa-mãe com chipset A e os modelos X3D da série 5000 não têm. O app não mexe na BIOS.");
            if (a.Notebook)
            {
                a.Recomendacoes.Add("Notebook: jogue na tomada. As otimizações de energia valem quando ele está ligado nela.");
                a.Recomendacoes.Add("Notebook: no app do fabricante (Armoury Crate, Legion Space/Vantage, Omen, MSI Center, Acer NitroSense), use o modo Turbo/Desempenho para jogar.");
                // NVIDIA: placa "3D controller" (PCI classe 0302) não tem saída de vídeo, então não há MUX; "VGA" (0300) pode ter.
                // No modo híbrido cada quadro é copiado para a integrada, o que custa desempenho e latência (NVIDIA, Advanced Optimus).
                string cls = ClassePci(a.GpuPnp);
                if ((a.Nvidia || a.Amd) && a.Gpus >= 2 && cls == "0300")
                    a.Recomendacoes.Add("Seu notebook pode ter MUX: no app do fabricante (MSI Center > GPU, Armoury Crate > Ultimate, Legion > modo de GPU, Omen > só dedicada), escolha o modo 'só placa dedicada' para jogar na tomada. Sai a cópia de cada quadro pela placa integrada, que custa FPS e atraso.");
                else if ((a.Nvidia || a.Amd) && a.Gpus >= 2 && cls == "0302")
                    a.Recomendacoes.Add("Este notebook não tem MUX: a tela interna sempre passa pela placa integrada. Para tirar esse atraso, ligue um monitor externo na saída ligada à placa dedicada (veja no manual qual HDMI/USB-C é).");
                if (a.Nvidia) a.Recomendacoes.Add("Notebook NVIDIA: no NVIDIA App, deixe o Battery Boost e o Whisper Mode desligados (eles travam o FPS).");
                // NVIDIA: sem o Dynamic Boost (dispositivo NVPCF) "o desempenho pode cair"; Intel: o DTT nunca deve ficar desligado ou com erro
                foreach (var dev in L("erroDispositivos").Distinct())
                    a.Recomendacoes.Add(dev + " está com erro no Gerenciador de Dispositivos: " + (Regex.IsMatch(dev, "(?i)NVIDIA") ? "sem ele, o Dynamic Boost não passa energia da CPU para a placa de vídeo, e o FPS cai." : "sem ele, o notebook não controla direito a temperatura e a potência da CPU.") + " Reinstale o driver do chipset/placa pelo site do fabricante do notebook.");
                if (psOk && ps2.ACLineStatus == 0) a.Recomendacoes.Add("O notebook está na BATERIA agora: a CPU e a placa de vídeo rodam com o freio puxado. Ligue na tomada antes de jogar ou de testar.");
            }
            // Microsoft: com a Economia de energia ligada, o Windows não deixa trocar o modo de energia e segura a CPU
            if (psOk && ps2.SystemStatusFlag == 1 && ps2.ACLineStatus == 1)
                a.Recomendacoes.Add("A Economia de energia do Windows está LIGADA mesmo na tomada. Desligue em Configurações > Sistema > Energia, senão ela segura o desempenho.");
            a.SemDriver = L("semDriver").Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            string td, vd;
            if (a.SemDriver.Count > 0)
                a.Recomendacoes.Add("Sem driver neste PC: " + string.Join(", ", a.SemDriver.Take(4)) + (a.SemDriver.Count > 4 ? " e mais " + (a.SemDriver.Count - 4) : "") + ". " + (Core.RegGet("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate", out td, out vd) && vd == "1"
                    ? "Desligue \"Update sem trocar drivers\" no app, procure atualizações no Windows Update e ligue de novo depois." : "Procure em Windows Update > Opções avançadas > Atualizações opcionais, ou no site do fabricante."));
            // limite de FPS no perfil global do driver (FRL_FPS do NVAPI); o Whisper Mode também usa esse limite
            if (a.Nvidia && Core.TemTool("REI_NvDrs.exe"))
                try
                {
                    var fl = Regex.Match(Core.Run(Core.Tool("REI_NvDrs.exe"), "get 0x10835002", 15000) ?? "", @"0x10835002=0x([0-9A-Fa-f]+)");
                    int lim = fl.Success ? Convert.ToInt32(fl.Groups[1].Value, 16) : 0;
                    bool doApp = Core.Backup.Any(m => m.Item == "gsync" && m.Nome == "0x10835002"); // o limite do item G-SYNC é de propósito
                    if (lim > 0 && lim < 1000 && !doApp) a.Recomendacoes.Add("O driver NVIDIA está limitando TODOS os jogos a " + lim + " FPS (Taxa máxima de quadros no perfil global). Se não foi você, tire esse limite no Painel de Controle NVIDIA ou no NVIDIA App.");
                }
                catch { }
            // AMD: o mesmo teto no Radeon Software (FRTC); vem desligado de fábrica, 30 a 300 FPS
            if (a.Amd)
                for (int n = 0; n < 6; n++)
                    try
                    {
                        using (var k = Registry.LocalMachine.OpenSubKey(Otim.CLASSE_VIDEO + "\\" + n.ToString("0000")))
                        {
                            if (k == null || Convert.ToString(k.GetValue("KMD_FRTEnabled")) != "1") continue;
                            int lim; if (!int.TryParse(Convert.ToString(k.GetValue("KMD_MaxFrameRateRequested")), out lim) || lim < 30 || lim > 300) continue;
                            a.Recomendacoes.Add("O Radeon Software está limitando os jogos a " + lim + " FPS (Controle de taxa de quadros). Para FPS máximo, desligue em AMD Software > Jogos > Gráficos, junto com o Radeon Chill se estiver ligado."); break;
                        }
                    }
                    catch { }
            // PC fraco: pouca RAM, sem SSD, poucos núcleos, ou só gráficos integrados (Intel HD/UHD/Iris, Vega, Radeon Graphics)
            // Intel: integrada é tudo menos as Arc de placa (A380/A770/B580...); o "Arc Graphics" do Core Ultra e o "Arc 140V" são integrados.
            // AMD: APU é "Radeon(TM) Graphics", "Radeon 780M/890M/8060S Graphics" ou "(RX) Vega 8/11 Graphics"; placa tem RX, Pro, VII, R9 ou HD 4 dígitos.
            string gn = a.GpuNome ?? "";
            bool gpuIntegrada = !a.Nvidia && ((Regex.IsMatch(gn, @"(?i)Intel|UHD Graphics|HD Graphics|Iris") && !Regex.IsMatch(gn, @"(?i)\bArc\b.*\b[AB]\d{3}"))
                || Regex.IsMatch(gn, @"(?i)Vega \d+ (Mobile )?Graphics") || (Regex.IsMatch(gn, @"(?i)Vega\b|Radeon") && !Regex.IsMatch(gn, @"(?i)\bRX\b|Pro\b|\bVII\b|\bR[579] (M?\d{3}|Fury|Nano)|\bHD \d{4}M?\b|Radeon(\(TM\))? \d{3}(?![0-9MS])")));
            // canal único em integrada: o vídeo usa a RAM do sistema, então cai quase pela metade (medido: +79% a +83% de FPS com canal duplo numa APU).
            // A Intel muda até o nome: Iris Xe em canal único aparece como "UHD Graphics"; Core Ultra H sem 16 GB em canal duplo aparece como "Intel Graphics".
            if (gpuIntegrada && a.Notebook && (I("ramPentes") == 1
                    || (Regex.IsMatch(a.Cpu ?? "", @"(?i)i[357]-1[1-4]\d{2,3}(G7|U|P|H)") && Regex.IsMatch(gn, @"(?i)UHD"))
                    || (Regex.IsMatch(a.Cpu ?? "", @"(?i)Core\(TM\) Ultra \d+ \d{3}H") && Regex.IsMatch(gn, @"(?i)^Intel\(R\) Graphics$"))))
                a.Recomendacoes.Add("A memória está em canal único e o vídeo integrado usa essa memória: ele roda com bem menos força (numa APU medida, o canal duplo deu cerca de +80% de FPS). Para compensar sem mexer no notebook, use as configs leves dos jogos e uma resolução menor com FSR.");
            // AMD e Intel Arc não têm nvidia-smi: lê a maior janela de memória da placa direto do Windows (256 MB = ReBAR desligado)
            if (!bar1Ok && !gpuIntegrada)
            {
                long jan = Extras.MaiorJanelaMiB(S("gpuPdo"));
                Core.Log("Maior janela de memória da placa de vídeo: " + (jan > 0 ? jan + " MiB" : "não lida"));
                if (jan > 0 && jan <= 256 && !AmdExtra.Antiga(a)) // RX 400/500/Vega não têm ReBAR
                    a.Recomendacoes.Add("Resizable BAR DESLIGADO (a placa de vídeo só mostra " + jan + " MB de memória ao processador). Ligue 'Above 4G Decoding' e 'Re-Size BAR' na BIOS, com o CSM desligado."
                        + (Regex.IsMatch(gn, @"(?i)\bArc\b") ? " Na Intel Arc isso é obrigatório: a Intel diz que, sem ReBAR, a placa perde desempenho em todos os jogos." : ""));
            }
            a.GpuIntegrada = gpuIntegrada && a.Gpus < 2;
            a.Fraco = a.RamGB <= 8 || !a.DiscoSsd || a.Threads <= 4 || gpuIntegrada;
            if (a.Fraco) a.Recomendacoes.Add("Este PC ganha mais com o app do que um PC forte: as Recomendadas já vêm com os ajustes que aliviam o processador, a memória e o disco dele.");
            if (!a.Notebook && !a.Incerto.Contains("notebook") && !gpuIntegrada) a.Recomendacoes.AddRange(Saude.Montagem(gn, S("telaEm"), S("pistas")));
            // PC de mesa com o vídeo do processador ligado à toa (monitor já na placa de vídeo): só recomenda, quem mexe na BIOS é a pessoa
            if (!a.Notebook && !a.Incerto.Contains("notebook") && !gpuIntegrada && S("igpu") != "" && S("telaEm") == "")
                a.Recomendacoes.Add("O vídeo integrado do processador (" + S("igpu") + ") está ligado, mas o monitor está na placa de vídeo (" + gn + "). Ele não ajuda no jogo, ocupa um pedaço da RAM, e o Windows pode mandar programas para ele. "
                    + "Na BIOS (tecla Del ou F2 ao ligar o PC), deixe 'Init Display First' (ou 'Primary Display') em PEG/PCIe e desligue o 'Internal Graphics' (ou 'iGPU'). Só deixe ligado se usa um segundo monitor nele ou o Quick Sync para gravar. "
                    + "Enquanto isso, 'Jogos na placa de vídeo dedicada' (em Ajustes > Opções avançadas > GPU & Jogos) já põe jogos e emuladores na placa."); 
            Core.Log("Placa de vídeo: pistas PCIe " + (S("pistas") == "" ? "não lidas" : S("pistas")) + (S("telaEm") == "" ? "" : ", monitor em " + S("telaEm")));
            string noHd = PcFraco.JogosNoHd(a);
            if (noHd != null) a.Recomendacoes.Add(noHd);
            // emulador de Android sem a virtualização do processador (VT-x/SVM, desligada na BIOS) roda muitas vezes mais lento;
            // com o Hyper-V ligado o Windows sempre diz "desligada", então aí não dá para saber
            if (d.ContainsKey("vtx") && !B("vtx") && !a.Hypervisor)
                try
                {
                    string emu = Jogos.EmuladorAndroid();
                    if (emu != null) a.Recomendacoes.Add("Você tem o " + emu + " e a virtualização do processador está DESLIGADA na BIOS: emulador de Android sem ela roda bem mais lento e trava. Na BIOS, ligue '"
                        + (Regex.IsMatch(a.Cpu ?? "", "(?i)AMD|Ryzen") ? "SVM Mode" : "Intel Virtualization Technology (VT-x)") + "' (fica em Advanced ou CPU Configuration). É de graça e o app não mexe na BIOS.");
                }
                catch (Exception ex) { Core.Log("aviso: não deu para procurar emuladores (" + ex.Message + ")"); }
            long semExame = relogio.ElapsedMilliseconds;
            a.Recomendacoes.AddRange(Saude.Exame(a));
            a.Recomendacoes.AddRange(ConfigJogos.DicasConta(a));
            Core.Log("Exame do PC levou " + (relogio.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s (saúde: " + (relogio.ElapsedMilliseconds - semExame) + " ms)");
            return a;
        }
    }

    // ===================================================================== testes (antes/depois)
    public static class Testes
    {
        // botão Cancelar: interrompe entre etapas e fecha o gravador de quadros que espera o F10
        public static volatile bool Cancelado;
        public static void Cancelar()
        {
            Cancelado = true;
            var mortos = new HashSet<string>();
            foreach (var n in new[] { "REI_FrameCap", "REI_Bench", "REI_DpcIsr", "REI_OcTeste" }) foreach (var p in Process.GetProcessesByName(n)) try { p.Kill(); p.WaitForExit(3000); mortos.Add(n); } catch { }
            // a gravação de eventos do Windows não para sozinha quando o processo morre: ficaria ligada (pesando em cada quadro ou interrupção) até reiniciar
            try
            {
                if (mortos.Contains("REI_FrameCap")) Core.Run("logman.exe", "stop REI_FRAMECAP_ETW -ets", 10000);
                if (mortos.Contains("REI_DpcIsr")) Core.Run("logman.exe", "stop \"NT Kernel Logger\" -ets", 10000);
            }
            catch { }
            Core.Log("Teste cancelado pelo usuário.");
        }
        // gravador que passou do prazo e foi morto: fecha também a gravação de eventos dele
        internal static string Gravador(string exe, string args, int prazo)
        {
            string r = Core.Run(Core.Tool(exe), args, prazo);
            if (Core.Codigo == -1) { Core.Run("logman.exe", exe == "REI_FrameCap.exe" ? "stop REI_FRAMECAP_ETW -ets" : "stop \"NT Kernel Logger\" -ets", 10000); Core.Codigo = -1; }
            return r;
        }

        // 3 repetições: média + amplitude (chave "__r") para separar ganho real de ruído
        // só o programa de teste usa: medições de mentira, para provar o ciclo inteiro sem abrir jogo
        internal static Func<string, Dictionary<string, double>> Falso;
        public static Dictionary<string, double> Sistema(Action<string> etapa, Estado est)
        {
            if (Falso != null) return Falso("sistema");
            var runs = new List<Dictionary<string, double>>();
            for (int i = 1; i <= 3 && !Cancelado; i++) runs.Add(SistemaUmaVez(s => etapa(s + " (" + i + "/3)"), est));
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
                    { double v = Core.D(d, k); if (!double.IsNaN(v) && v >= 0) r[k] = v; } // -1 = essa parte não rodou
                }
                catch (Exception ex) { Core.Log("aviso: resultado do teste do sistema ilegível (" + ex.Message + ")"); }
            }
            else if (o.Length > 0) Core.Log("aviso: REI_Bench sem resultado: " + o.Trim());
            etapa("Teste do sistema: interrupções de drivers (DPC/ISR, 10 s)...");
            // os JSON das medições anteriores não servem mais: apaga para a pasta não crescer a cada teste
            foreach (var velho in Directory.GetFiles(Core.Base, "dpc_*.json")) try { File.Delete(velho); } catch { }
            string jf = Path.Combine(Core.Base, "dpc_" + DateTime.Now.ToString("HHmmss") + ".json");
            if (Core.TemTool("REI_DpcIsr.exe")) Gravador("REI_DpcIsr.exe", "--duration 10 --json \"" + jf + "\"", 60000);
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
                    var dica = Travadas.DicaDriver(Travadas.Modulos(d)); if (dica != null) { Travadas.Driver = dica; Core.Log(dica); } // são 3 repetições: vale a que pegou o driver travando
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

        public static Dictionary<string, double> Jogo(string exePath, string fase, Action<string> etapa, Action<string> aviso, bool f10 = true)
        {
            if (Falso != null) return Falso("jogo") ?? new Dictionary<string, double>();
            var acc = new Dictionary<string, List<double>>();
            string exe = Path.GetFileName(exePath);
            if (!Core.TemTool("REI_FrameCap.exe")) return new Dictionary<string, double>();
            // CS2: o app abre o jogo e mede sozinho numa cena fixa; se não der, cai no modo F10
            if (Cs2Bench.EhCs2(exePath))
            {
                var auto = Cs2Bench.Medir(fase, etapa, aviso);
                if (auto != null || Cancelado || !f10) return auto ?? new Dictionary<string, double>(); // sem F10 no teste obrigatório: ele não pode ficar parado esperando a pessoa
                aviso("O teste automático do CS2 não deu certo (o motivo está no registro). O teste segue no modo F10. Atenção: ANTES e DEPOIS só podem ser comparados se os dois forem feitos do mesmo jeito.");
                Trava.Soltar(); Thread.Sleep(8000);
            }
            for (int rod = 1; rod <= 2 && !Cancelado; rod++)
            {
                aviso(string.Format("TESTE DO JOGO ({0}) - rodada {1} de 2: abra {2}, vá até a MESMA cena/benchmark e aperte F10. Grava 60 s e toca um bip; aí aperte F10 de novo para a rodada 2.", fase, rod, exe));
                etapa(string.Format("Esperando F10 no jogo ({0}, rodada {1}/2)...", exe, rod));
                string jf = Path.Combine(Core.Base, string.Format("jogo_{0}_{1}.json", fase, rod));
                if (File.Exists(jf)) File.Delete(jf);
                Gravador("REI_FrameCap.exe", "--process \"" + exe + "\" --hotkey --duration 60 --wait 1800 --json \"" + jf + "\"", 2400000);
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
            if (res.Count > 0 && Cs2Bench.EhCs2(exePath)) res["auto_cs2"] = 0; // medido com F10: não se compara com o automático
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
                    regras = Core.LerJson<Dictionary<string, List<string>>>(ArqRegras);
                    if (regras == null) regras = new Dictionary<string, List<string>>();
                }
                return regras;
            }
        }
        public static void Regra(string id, string r)
        {
            if (!Regras.ContainsKey(id)) Regras[id] = new List<string>();
            if (!Regras[id].Contains(r)) Regras[id].Add(r);
        }
        // o guardião do app está com o freio dos programas de fundo. Com outro guardião aberto no lugar dele, o do app não roda e o freio fica com o segundo plano
        public static bool FreioNoGuardiao { get { return Regras.Values.Any(l => l.Any(r => r.StartsWith("@fundo", StringComparison.Ordinal))) && !OutroGuardiao(); } }
        static bool OutroGuardiao() { bool r = false; foreach (var p in Process.GetProcessesByName("REI_GameTuner")) { try { r |= !p.MainModule.FileName.StartsWith(Core.Bin, StringComparison.OrdinalIgnoreCase); } catch { } p.Dispose(); } return r; }
        public static int TotalRegras { get { return Regras.Values.Sum(l => l.Count); } }
        public static void ZerarRegras() { regras = new Dictionary<string, List<string>>(); foreach (var f in new[] { ArqRegras, ArqRegras + ".bak", ArqRegras + ".tmp" }) try { File.Delete(f); } catch { } if (File.Exists(ArqRegras + ".bak") || File.Exists(ArqRegras + ".tmp")) Core.GravarSeguro(ArqRegras, "{}"); } // cópia presa (antivírus): vazio no lugar, senão a cópia voltaria

        // a janela do emulador (no BlueStacks, Nox e afins não é a máquina virtual), para os portáteis que a busca não acha
        static readonly string[] JANELA_EMU = { "Nox.exe", "MEmu.exe", "dnplayer.exe", "HD-Player.exe", "AndroidEmulator.exe", "AndroidEmulatorEn.exe", "AndroidEmulatorEx.exe", "PPSSPPWindows.exe", "PPSSPPWindows64.exe", "pcsx2.exe", "pcsx2-qt.exe", "duckstation-qt.exe", "duckstation-qt-x64-ReleaseLTCG.exe",
            "snes9x.exe", "snes9x-x64.exe", "mGBA.exe", "melonDS.exe", "flycast.exe", "redream.exe", "ePSXe.exe", "Project64.exe", "lime3ds.exe", "lime3ds-gui.exe", "azahar.exe", "Dolphin.exe", "DolphinWX.exe", "xenia.exe", "xenia_canary.exe", "retroarch.exe", "xemu.exe", "shadPS4.exe", "Vita3K.exe" };
        // com "CS2: um núcleo por thread" ligado, os núcleos dele valem no lugar dos que os outros cartões pedem; o resto da regra (pausa do HWiNFO) continua
        internal static List<string> JuntarNucleos(List<string> todas, string cs2)
        {
            if (cs2 == null) return todas; string aff = Regex.Match(cs2, ";sets=0x[0-9A-Fa-f]+(;boost=0)?").Value; var outras = todas.Where(r => r != cs2 && r.StartsWith("cs2.exe;", StringComparison.OrdinalIgnoreCase)).ToList(); if (outras.Count == 0 || aff == "") return todas;
            string cheia = outras.OrderByDescending(r => r.Length).First(), certa = Regex.Replace(cheia, ";affinity=0x[0-9A-Fa-f]+", ""); certa = certa.Contains(";priority=high") ? certa.Replace(";priority=high", ";priority=high" + aff) : certa + aff;
            return todas.Where(r => r != cs2 && !outras.Contains(r)).Concat(new[] { certa }).ToList();
        }
        // uma thread em cada núcleo físico, menos no que atende a placa de vídeo. 0 = não serve para este processador
        internal static long MascaraNucleos(int threads, int nucleos, int irq)
        {
            if (threads != 2 * nucleos || nucleos < 8 || threads > 64) return 0; long m = 0; for (int i = 0; i < nucleos; i++) if (irq < 0 || irq / 2 != i) m |= 1L << (2 * i); return m;
        }
        internal static string MotivoNucleos(Analise an) { return !TemCS2() ? "o CS2 não está instalado" : !PodeAfinidade(an) ? "neste processador quem escolhe o núcleo do jogo é o Windows" : MascaraNucleos(an.Threads, an.Nucleos, -1) == 0 ? "só para processador com 8 núcleos ou mais e duas threads em cada um" : null; }
        // "sets" é preferência, não trava. Medido em 22/12/2026 no CS2 (Ryzen 7 5700X, 0x5545): o mesmo ganho de FPS da afinidade, com o 1% low melhor
        // "boost=0": sem o empurrão de prioridade do Windows. Medido em 02/01/2027 (partida gravada, 2 sessões): mesmo FPS, 99% dos quadros 6% mais rápidos, 4% menos atraso
        static string RegraNucleos() { return string.Format("cs2.exe;priority=high;sets=0x{0:X};boost=0", MascaraNucleos(An.Threads, An.Nucleos, Est.GpuIrqCpu)); }
        public static void Cs2Nucleos(string id)
        {
            // com o núcleo da placa junto, o ganho medido não aparece e as quedas podem piorar
            if (Est.GpuIrqCpu < 0 && !Core.Simular) throw new Exception("nada foi mudado: o app ainda não sabe qual núcleo atende a placa de vídeo. Faça um teste na página Teste e ligue de novo");
            string r = RegraNucleos(); Regras.Remove(id); Regra(id, r); Core.Log("   regra do CS2: " + r);
        }
        public static string TextoIni()
        {
            var todas = JuntarNucleos(Regras.Values.SelectMany(x => x).Distinct().ToList(), Regras.ContainsKey("cs2nucleos") ? Regras["cs2nucleos"].FirstOrDefault() : null);
            var ini = new StringBuilder("# Gerado pelo Otimizador Gabriel. Formato: exe;priority=;affinity=;sets=;boost=;pause=;resume_task=\r\n");
            foreach (var r in todas.Where(x => x != "@nvidia")) ini.Append(r).Append("\r\n");
            // marca dos itens da NVIDIA: aqui viram os valores que estão mesmo valendo, um de cada
            var nv = todas.Contains("@nvidia") ? Core.Backup.Where(m => m.Tipo == "drs" && !m.DaPessoa && m.Kind != Reverter.GSYNC_FORA && (m.Item != "gsync" || NvidiaExtra.VrrLigado() != false)).GroupBy(m => m.Nome.ToLowerInvariant()).Select(g => g.Last().Nome + "=" + g.Last().Depois).ToList() : new List<string>();
            if (nv.Count > 1) ini.Append("@nvidia=" + string.Join(" ", nv) + "\r\n");
            // jogo em janela e fora das pastas de loja (WoW, Genshin, emulador portátil) também conta como "jogo na frente"
            if (todas.Any(r => r.StartsWith("@", StringComparison.Ordinal)))
            {
                string[] js, ps; QuemEJogo(out js, out ps); ini.Append("@jogos=" + string.Join(",", js) + "\r\n");
                if (ps.Length > 0) ini.Append("@pastas=" + string.Join("|", ps) + "\r\n");
            }
            return ini.ToString();
        }
        // o que conta como jogo: o guardião e os clipes usam a mesma lista
        public static void QuemEJogo(out string[] jogos, out string[] pastas)
        {
            var emus = new List<string>(); try { emus = Jogos.Emuladores().Select(Path.GetFileName).ToList(); } catch { }
            jogos = JOGOS.Select(g => g[0]).Concat(ExesFiveM().Select(g => g[0])).Concat(JANELA_EMU).Concat(emus).Select(x => x.ToLowerInvariant()).Distinct().ToArray();
            // jogo instalado fora das pastas de costume (GOG, Epic em pasta própria, Battle.net, Ubisoft em outro disco)
            var ps = new List<string>(); try { ps = Jogos.Pastas(An ?? new Analise()).Concat(Jogos.PastasOutras()).Where(p => p.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) < 0 && p.Split('\\').Length > 2 && p.IndexOf('|') < 0).Select(p => p.TrimEnd('\\').ToLowerInvariant() + "\\").Distinct().OrderBy(p => p).Take(80).ToList(); } catch { }
            pastas = ps.ToArray();
        }

        // grava o .ini com todas as regras e reinicia o GameTuner; a tarefa de logon fica com quem tem regra
        static void GravarRegras()
        {
            Core.GravarSeguro(ArqRegras, Core.Json.Serialize(Regras));
            if (!Core.Simular) try { File.WriteAllText(Core.Tool("REI_GameTuner.ini"), TextoIni(), new UTF8Encoding(false)); } catch (Exception e) { Core.Log("   ERRO ao gravar regras do GameTuner: " + e.Message); }
            SegundoPlano.Avisar();
        }
        public static void AtualizarTuner(string id)
        {
            GravarRegras();
            if (Core.Simular) { Core.Log("   [simulação] GameTuner com " + TotalRegras + (TotalRegras == 1 ? " regra" : " regras")); return; }
            Core.FecharResidente("REI_GameTuner");
            if (TotalRegras == 0) return;
            if (id != null) TarefaTuner(id);
            Thread.Sleep(500);
            if (!Core.TemTool("REI_GameTuner.exe")) throw new Exception("falta a ferramenta que acompanha o jogo: o antivírus pode ter apagado; abra o app de novo");
            Core.RodarTarefa("OtimizadorGabriel_GameTuner");
            for (int i = 0; i < 20 && !TunerVivo(); i++) Thread.Sleep(250);
            if (!TunerVivo()) Core.Log("   aviso: a ferramenta que acompanha o jogo não abriu agora; o Guardião tenta de novo no próximo logon. Se repetir, veja se o antivírus bloqueou " + Core.Tool("REI_GameTuner.exe"));
        }
        public static bool TunerVivo() { var l = Process.GetProcessesByName("REI_GameTuner"); foreach (var p in l) p.Dispose(); return l.Length > 0; }

        // só a linha da NVIDIA conta: o resto é assunto da janela do app
        public static bool IniVelho() { string ini = Core.Tool("REI_GameTuner.ini"); if (TotalRegras == 0 || !File.Exists(ini)) return false; Func<string, string> nv = s => Regex.Match(s, "(?m)^@nvidia=.*$").Value.Trim(); string a = File.ReadAllText(ini); return nv(a) != nv(TextoIni()); }
        // teste interrompido: a opção que vive no ajustador sai dele já no logon, sem esperar o app abrir
        internal static bool TirarRegra(string id) { if (!Regras.Remove(id)) return false; try { AtualizarTuner(null); } catch (Exception e) { Core.Log("   aviso: " + e.Message); } return true; }
        // quem já tem o ajustador rodando de outra pasta, com regras próprias: só um funciona por vez, e o dele continua abrindo primeiro no logon
        static bool OutroTuner() { bool r = false; foreach (var p in Process.GetProcessesByName("REI_GameTuner")) { try { r |= !p.MainModule.FileName.StartsWith(Core.Bin, StringComparison.OrdinalIgnoreCase); } catch { } p.Dispose(); } return r; }
        static void TarefaTuner(string id) { Core.Tarefa(id, "OtimizadorGabriel_GameTuner", Core.Tool("REI_GameTuner.exe"), "", OutroTuner() ? 90 : 15, "Prioridade/afinidade do jogo e do Discord"); }

        internal static string HwDaTarefa(string xml) { return Regex.Match(xml, @"[A-Za-z]:\\[^""&<]*HWiNFO64\.exe", RegexOptions.IgnoreCase).Value; }
        // versão nova do app com lista de programas ou de jogos diferente: quem já tinha o item ligado recebe a regra nova sem precisar religar
        public static void RenovarRegras()
        {
            if (Core.Simular) return;
            try
            {
                var tinham = new HashSet<string>(Regras.Keys);
                if (!Est.Ativos.Contains("discord") && Regras.Remove("discord")) AtualizarTuner(null); // desligado pela versão nova: a regra sai junto
                string antes = Core.Json.Serialize(Regras), ini = Core.Tool("REI_GameTuner.ini");
                foreach (var x in new[] { new KeyValuePair<string, Action<string>>("freiofundo", PcFraco.FreioFundo), new KeyValuePair<string, Action<string>>("wifijogo", PcFraco.WifiJogo), new KeyValuePair<string, Action<string>>("medirjogo", PcFraco.MedirJogo), new KeyValuePair<string, Action<string>>("telaroblox", PcFraco.TelaRoblox) })
                    if (Est.Ativos.Contains(x.Key)) { Regras.Remove(x.Key); x.Value(x.Key); } // mesmo sem a regra: o arquivo pode ter se perdido
                foreach (var m in Core.Backup.Where(x => x.Tipo == "drs" && x.Item != null && Est.Ativos.Contains(x.Item))) Regra(m.Item, "@nvidia"); // quem vem de versão anterior
                foreach (var m in Core.Backup.Where(x => x.Tipo == "power_ativo" && x.Item != null && Est.Ativos.Contains(x.Item))) { Regras.Remove(m.Item); Regra(m.Item, "@plano=" + m.Depois); }
                // até a 5.9.7 a tarefa que reabre o HWiNFO também disparava no logon, e aceitava o programa em qualquer pasta
                foreach (var m in Core.Backup.Where(x => x.Tipo == "tarefa" && x.Alvo == "OtimizadorGabriel_HWiNFO" && File.Exists(x.Depois)).ToList())
                {
                    string xml = File.ReadAllText(m.Depois), novo = Regex.Replace(xml, "(?s)<Triggers>.*?</Triggers>", "<Triggers />"), hw = HwDaTarefa(xml), bom = hw == "" ? "" : Analisador.HwSeguro(hw);
                    if (hw != "" && bom == "") // portátil, fora de Arquivos de Programas: a tarefa sai e o HWiNFO deixa de ser fechado
                    {
                        Core.Run("schtasks.exe", "/Delete /F /TN \"" + m.Alvo + "\"", 20000); Core.Backup.Remove(m); Core.SalvarBackup();
                        foreach (var k in Regras.Keys.ToList()) Regras[k] = Regras[k].Select(r => r.Replace(";pause=HWiNFO64.exe;resume_task=OtimizadorGabriel_HWiNFO", "")).Where(r => r != "@pausa=hwinfo64.exe;resume_task=OtimizadorGabriel_HWiNFO").ToList();
                        Core.Log("   o HWiNFO está numa pasta comum: por segurança, o app não fecha nem reabre mais o programa durante o jogo"); continue;
                    }
                    if (hw != bom) novo = novo.Replace(hw, bom);
                    if (novo != xml) { File.WriteAllText(m.Depois, novo, Encoding.Unicode); Core.Run("schtasks.exe", "/Create /F /TN \"" + m.Alvo + "\" /XML \"" + m.Depois + "\"", 20000); }
                }
                if (Est.Ativos.Contains("discord") && Regras.ContainsKey("discord")) Regras["discord"] = new List<string> { RegraDiscord() }; // até a 5.9.9 ele ficava preso justamente no núcleo da placa
                if (!UsaAfinidade()) // núcleos P e E ou X3D de dois blocos: até a 5.9.9 os jogos também ficavam presos
                    foreach (var k in Regras.Keys.ToList())
                        if (Regras[k].Any(r => r.Contains(";affinity=")))
                            Regras[k] = Regras[k].Select(r => Regex.Replace(r, ";affinity=0x[0-9A-Fa-f]+", "")).Where(r => !Regex.IsMatch(r, "^[^;@]+;priority=(high|normal)$")).ToList();
                RenovarPrioridade(); foreach (var k in Regras.Keys.ToList()) if (k != "cs2nucleos") Regras[k] = Regras[k].Select(r => Regex.Replace(r, @"(?i)^(cs2\.exe;priority=)(high|normal)", "$1" + NomePrioridade("cs2.exe"))).ToList();
                if (Regras.ContainsKey("cs2nucleos")) Regras["cs2nucleos"] = MotivoNucleos(An) != null ? new List<string>() : new List<string> { RegraNucleos() }; // trocou o processador: a conta é refeita
                if ((TotalRegras == 0 && antes == Core.Json.Serialize(Regras)) || (antes == Core.Json.Serialize(Regras) && File.Exists(ini) && File.ReadAllText(ini) == TextoIni())) return;
                foreach (var id in Regras.Keys.Where(k => !tinham.Contains(k)).ToList()) TarefaTuner(id); // item que não usava o ajustador passa a usar: a tarefa de logon fica no nome dele também
                AtualizarTuner(null); Core.Log("ajustador atualizado com as listas desta versão");
            }
            catch (Exception e) { Core.Log("aviso: regras do ajustador: " + e.Message); }
        }

        // liga UMA otimização (usado pelos botões e pela otimização completa)
        public static string UltimoMotivo = ""; // por que o último Ativar falhou, para a tela
        public static bool SemMudanca;          // o item conferiu e não precisou mudar nada (driver já é o mais novo): não pede reinício
        public static bool FaltouSite;          // não deu para falar com o site do fabricante
        internal const string PARCIAL = "entrou em parte: ", RECUSOU = "o Windows não deixou mudar ";
        internal static string Parcial; // o item mudou alguma coisa, mas não tudo: o motivo fica no cartão
        // o driver novo vai mesmo ser baixado: hora de medir o PC de antes (null fora da janela)
        internal static Func<bool> VaiMudar;
        internal static void AntesDeInstalar() { var f = VaiMudar; if (f != null && !f()) throw new SemSite("o teste ANTES foi cancelado: nada foi instalado."); }
        public class SemSite : Exception { public SemSite(string m) : base(m) { } } // não deu para perguntar a versão nova: não é defeito do que já está ligado
        // testado aqui e não ajudou: não é defeito. O que ela mudou volta, e ela sai do 1 clique neste PC
        public class NaoServe : Exception { public NaoServe(string m) : base(m) { } }
        public static bool Descartada; // o último Ativar terminou assim
        static bool Falhou(Item it, string motivo) { UltimoMotivo = motivo; Est.Falhas[it.Id] = motivo; Core.SalvarEstado(Est); return false; }
        public static bool Ativar(Item it)
        {
            List<string> velhas; Regras.TryGetValue(it.Id, out velhas); bool tinhaRegra = Regras.Remove(it.Id); string semTuner = null;
            Core.Negados = 0; UltimoMotivo = ""; Parcial = null; SemMudanca = FaltouSite = Descartada = false;
            try { it.Aplicar(); }
            catch (Exception e)
            {
                FaltouSite = e is SemSite;
                if (velhas != null && !Regras.ContainsKey(it.Id) && Est.Ativos.Contains(it.Id)) Regras[it.Id] = velhas; // já estava ligada: a nova tentativa falhou, o que valia continua valendo
                if (FaltouSite && Est.Ativos.Contains(it.Id)) { Core.Log("   aviso: " + e.Message + " O que já está instalado continua valendo."); SemMudanca = true; Est.Falhas.Remove(it.Id); return true; }
                if (e is NaoServe && !Core.Simular)
                {
                    Core.Log("   não serve para este PC: " + e.Message);
                    if (!Est.Ativos.Contains(it.Id)) Est.Ativos.Add(it.Id);
                    Piora.Marcar(it.Id, e.Message);
                    if (Desativar(it)) { Descartada = true; UltimoMotivo = e.Message; }
                    return false;
                }
                Core.Log("   ERRO: " + e.Message);
                // parou no meio: o que já mudou está no backup; fica marcada como ativa para o interruptor conseguir desfazer
                if (!it.Acao && Core.Backup.Any(m => m.Item == it.Id || (m.Tambem != null && m.Tambem.Contains(it.Id))) && !Est.Ativos.Contains(it.Id)) Est.Ativos.Add(it.Id);
                return Falhou(it, e.Message);
            }
            finally
            {
                if (tinhaRegra || Regras.ContainsKey(it.Id))
                    try { AtualizarTuner(Regras.ContainsKey(it.Id) ? it.Id : null); } catch (Exception e) { bool extra = Regras.ContainsKey(it.Id) && Regras[it.Id].All(r => r.StartsWith("@plano=", StringComparison.Ordinal)); Core.Log((extra ? "   aviso: " : "   ERRO: ") + e.Message); if (!extra) semTuner = e.Message; } // o plano de energia vale sem o ajustador: ele só vigia
            }
            if (semTuner != null && !it.Acao) { Regras.Remove(it.Id); GravarRegras(); if (Core.Backup.Any(m => m.Item == it.Id || (m.Tambem != null && m.Tambem.Contains(it.Id))) && !Est.Ativos.Contains(it.Id)) Est.Ativos.Add(it.Id); return Falhou(it, semTuner); }
            // o Windows recusou tudo que ela mudaria: não diz que está ativada sem estar
            if (!it.Acao && Core.Negados > 0 && !Core.Backup.Any(m => m.Item == it.Id || (m.Tambem != null && m.Tambem.Contains(it.Id))))
            {
                Core.Log("   o Windows protege essa configuração e não deixou mudar: a opção \"" + it.Titulo + "\" não foi ativada");
                Est.Ativos.Remove(it.Id); return Falhou(it, "o Windows protege essa configuração e não deixou mudar");
            }
            if (!it.Acao && Core.Negados > 0) Core.Log("   aviso: entrou em parte; " + Core.Negados + (Core.Negados == 1 ? " ajuste" : " ajustes") + " o Windows não deixou mudar");
            if (!it.Acao && Core.Negados > 0 && Parcial == null) Parcial = PARCIAL + RECUSOU + Core.Negados + (Core.Negados == 1 ? " ajuste" : " ajustes") + "; o resto está valendo";
            if (!it.Acao && Parcial != null) Est.Falhas[it.Id] = Parcial; else Est.Falhas.Remove(it.Id);
            Vivo.Empurrar(it.Id);
            if (!it.Acao && !Est.Ativos.Contains(it.Id)) Est.Ativos.Add(it.Id); SegundoPlano.Otimizou();
            Est.Piorou.Remove(it.Id); // só chega aqui marcada se a pessoa religou no cartão: vale a escolha dela
            Core.SalvarEstado(Est);
            return true;
        }

        // desliga UMA otimização, voltando o que ela mudou
        // false = alguma parte não voltou: a otimização continua marcada como ativa para tentar de novo
        public static bool Desativar(Item it)
        {
            // o ajustador para de vigiar antes: com ele vivo, o perfil da NVIDIA que voltou pareceria apagado e seria reposto
            List<string> velhas; Regras.TryGetValue(it.Id, out velhas);
            if (Regras.Remove(it.Id)) try { AtualizarTuner(null); } catch (Exception e) { Core.Log("   aviso: " + e.Message); } // falta da ferramenta não é motivo para ele continuar ligado
            Reverter.OutraConta = null; int falhas = Reverter.Item(it.Id);
            if (falhas > 0 && velhas != null && Est.Ativos.Contains(it.Id)) { Regras[it.Id] = velhas; try { AtualizarTuner(null); } catch (Exception e) { Core.Log("   aviso: " + e.Message); } } // continua ligada: o que sobrou dela segue vigiado
            if (it.Id == "gtasom" && !Core.Simular) PcFraco.GtaLimiteFora();
            Vivo.Empurrar(it.Id);
            if (falhas > 0 && Reverter.OutraConta != null) return Falhou(it, falhas + (falhas == 1 ? " ajuste é da conta " : " ajustes são da conta ") + Reverter.OutraConta + " deste PC: entre nela, abra o app e desligue por lá");
            if (falhas > 0) return Falhou(it, falhas + (falhas == 1 ? " ajuste não voltou" : " ajustes não voltaram") + " ao original; tente de novo depois de reiniciar");
            Est.Falhas.Remove(it.Id); if (Est.Pendentes.Remove(it.Id) && Est.Pendentes.Count == 0 && Est.Fase != "aguardando_reboot" && !Core.Simular) Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); // não há mais o que terminar: o app não precisa abrir sozinho
            if (it.Id == "amddriver") Est.Resumo.Remove(it.Id);
            if (it.Id == "fivemleve") FiveM.SemVisao(null); // a distância de visão mora nos arquivos da citizen: sai junto com ela
            Est.Ativos.Remove(it.Id);
            Core.SalvarEstado(Est);
            return true;
        }
        const string HIGH_PERF = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", BALANCED = "381b4222-f694-41f0-9685-ff5bb260df2e";

        static long MascaraTotal() { int t = Math.Min(An.Threads, 64); return t >= 64 ? -1L : (1L << t) - 1; }
        // Ryzen X3D de dois CCDs, de mesa e de notebook (7945HX3D, 9955HX3D): só um dos lados tem o cache grande
        internal static bool X3dDuplo(string cpu) { return Regex.IsMatch(cpu ?? "", @"(?i)(79|99)([05]0X|[45]5HX)3D"); }
        // núcleos diferentes entre si (P e E, ou só um lado com o cache grande): quem escolhe o núcleo do jogo é o Windows
        internal static bool PodeAfinidade(Analise an) { return !Catalogo.IntelHibrido(an) && !X3dDuplo(an.Cpu) && an.Threads >= 12 && an.Threads <= 64; } // acima de 64 o Windows divide em grupos e uma máscara só não cobre
        static bool UsaAfinidade() { return PodeAfinidade(An) && Est.GpuIrqCpu >= 0 && Est.GpuIrqCpu < An.Threads; }
        static long MascaraNucleoGpu()
        {
            long m = 1L << Est.GpuIrqCpu;
            if (An.Threads == 2 * An.Nucleos) m |= 1L << (Est.GpuIrqCpu ^ 1); // irmão SMT
            return m;
        }

        internal static string PlanoArq { get { return Path.Combine(Core.Base, "plano.pow"); } }
        public static void PlanoEnergia(string id)
        {
            string ativo = Regex.Match(Core.Run("powercfg.exe", "/getactivescheme", 10000), @"[0-9a-fA-F]{8}-[0-9a-fA-F-]{27}").Value;
            string lista = Core.Run("powercfg.exe", "/list", 10000);
            var ex = Regex.Match(lista, @"([0-9a-fA-F]{8}-[0-9a-fA-F-]{27})\s+\(Otimizador Gabriel - M");
            string guid = ex.Success ? ex.Groups[1].Value : Guid.NewGuid().ToString();
            if (ativo == "" || ativo.Equals(guid, StringComparison.OrdinalIgnoreCase)) ativo = BALANCED; // o original perdido não pode ser o próprio plano do app: desligar voltaria para ele
            Core.Registrar(new Mudanca { Item = id, Tipo = "power_ativo", Alvo = "plano", Nome = "ativo", Antes = ativo, Depois = guid });
            if (Core.Simular) { Core.Log("   [simulação] criaria/ativaria o plano 'Otimizador Gabriel - Maximo' (atual: " + An.Plano + ")"); return; }
            if (!ex.Success)
            {
                // notebook: copia do Equilibrado (Modern Standby só aceita ele, e o "Modo de energia" que libera o turbo do fabricante só existe nele)
                // Ryzen X3D de dois CCDs: o driver 3D V-Cache só manda o jogo para o CCD com cache no plano Equilibrado
                string o = An.Notebook || X3dDuplo(An.Cpu) ? "" : Core.Run("powercfg.exe", "-duplicatescheme " + HIGH_PERF + " " + guid, 15000);
                if (!o.Contains(guid)) Core.Run("powercfg.exe", "-duplicatescheme " + BALANCED + " " + guid, 15000);
                Core.Run("powercfg.exe", "-changename " + guid + " \"Otimizador Gabriel - Maximo\" \"Criado pelo Otimizador Gabriel\"", 10000);
                Core.Registrar(new Mudanca { Item = id, Tipo = "power_criado", Alvo = guid, Nome = "plano" });
                // dormir, apagar a tela e botões continuam como a pessoa usava: o plano de fábrica que serve de base nunca deixa o PC dormir
                if (ativo != "") foreach (var s in new[] { "SUB_SLEEP STANDBYIDLE", "SUB_SLEEP HIBERNATEIDLE", "SUB_VIDEO VIDEOIDLE", "SUB_BUTTONS PBUTTONACTION", "SUB_BUTTONS SBUTTONACTION", "SUB_BUTTONS LIDACTION" })
                {
                    var v = Regex.Matches(Core.Run("powercfg.exe", "/qh " + ativo + " " + s, 10000) ?? "", @"0x([0-9a-fA-F]{8})\s*$", RegexOptions.Multiline);
                    if (v.Count < 2) continue; // os dois últimos números são o valor na tomada e na bateria, em qualquer idioma
                    Core.Run("powercfg.exe", "-setacvalueindex " + guid + " " + s + " 0x" + v[v.Count - 2].Groups[1].Value, 10000);
                    Core.Run("powercfg.exe", "-setdcvalueindex " + guid + " " + s + " 0x" + v[v.Count - 1].Groups[1].Value, 10000);
                }
            }
            // Ryzen X3D de dois CCDs (7900X3D, 7950X3D, 9900X3D, 9950X3D): o driver da AMD estaciona o CCD sem cache no jogo; não mexer
            bool x3dDuplo = X3dDuplo(An.Cpu);
            if (x3dDuplo) Core.Log("   Ryzen X3D de dois CCDs: estacionamento de núcleos fica com o driver da AMD");
            bool nb = An.Notebook;
            // { subgrupo, configuração, na tomada, na bateria }  ("" = não mexe). PC de mesa: bateria igual à tomada (no-break não vira economia)
            string[][] vals = {
                // Intel Arc de placa: a Intel pede a economia do PCIe ligada (consumo parado); não muda FPS, então fica o valor do Windows
                Regex.IsMatch(An.GpuNome ?? "", @"(?i)\bArc\b.*\b[AB]\d{3}") ? null :
                new[] { "SUB_PCIEXPRESS", "ASPM", "0", nb ? "2" : "0" },               // PCIe sem economia
                new[] { "SUB_PROCESSOR", "CPMINCORES", x3dDuplo || nb ? "" : "100", "" }, // núcleos nunca "estacionam" (notebook: fica com o Windows)
                new[] { "SUB_PROCESSOR", "0cc5b647-c1df-4637-891a-dec35c318584", x3dDuplo || nb ? "" : "100", "" }, // CPMINCORES1: idem nos núcleos P do Intel híbrido
                new[] { "SUB_PROCESSOR", "PERFBOOSTMODE", "2", nb ? "4" : "2" },       // boost agressivo (bateria: agressivo eficiente)
                new[] { "SUB_PROCESSOR", "IDLEDISABLE", "0", "0" },         // C-states LIGADOS (desligar custou -5,8% FPS no teste E4)
                new[] { "2a737441-1930-4402-8d77-b2bebba308a3", "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", "0", nb ? "1" : "0" }, // USB sem suspensão seletiva
                new[] { "SUB_DISK", "DISKIDLE", "0", nb ? "" : "0" },
                new[] { "SUB_PROCESSOR", "PERFEPP", nb ? "10" : "0", nb ? "70" : "0" }, // preferência de energia do processador: desempenho
                new[] { "SUB_PROCESSOR", "36687f9e-e3a5-4dbf-b1dc-15eb381c6864", nb ? "10" : "0", nb ? "70" : "0" }, // idem nos núcleos de classe 1 (PERFEPP1: P-cores do Intel híbrido; sem isto ficam no padrão do Equilibrado)
                new[] { "SUB_PROCESSOR", "PROCTHROTTLEMAX", "100", "" },    // na tomada, ninguém limita o teto da CPU
                new[] { "SUB_PROCESSOR", "bc5038f7-23e0-4960-96da-33abaf5935ed", "100", "" }, // PROCTHROTTLEMAX1
                new[] { "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1", "12bbebe6-58d6-4636-95bb-3217ef867c1a", "0", nb ? "2" : "0" } }; // Wi-Fi sem economia (picos de ping)
            foreach (var v in vals.Where(x => x != null))
            {
                if (v[2] != "") Core.Run("powercfg.exe", string.Format("-setacvalueindex {0} {1} {2} {3}", guid, v[0], v[1], v[2]), 10000);
                if (v[3] != "") Core.Run("powercfg.exe", string.Format("-setdcvalueindex {0} {1} {2} {3}", guid, v[0], v[1], v[3]), 10000);
            }
            // vídeo no máximo pelo próprio driver, só quando ele criou a opção no plano:
            // Intel "Intel(R) Graphics Power Plan" (vem em Equilibrado; 2 = Máximo desempenho), quando o vídeo Intel é o que roda o jogo;
            // AMD híbrida "Switchable Dynamic Graphics" (3 = Maximizar desempenho: qualquer programa pode ir para a placa dedicada).
            foreach (var g in new[] {
                new[] { "44f3beca-a7c0-460e-9df2-bb8b99e0cba6", "3619c3f2-afb2-4afc-b0e9-e7fef372de36", "2", !nb || An.Gpus < 2 ? "vídeo Intel" : "" },
                new[] { "e276e160-7cb0-43c6-b20b-73f5dce39954", "a1662ab2-9d34-4e53-ba8b-2639b9e20857", "3", "vídeo híbrido AMD" } })
            {
                if (g[3] == "") continue;
                string q = Core.Run("powercfg.exe", "/qh " + guid + " " + g[0] + " " + g[1], 10000) ?? "";
                if (!Regex.IsMatch(q, @":\s*00" + g[2] + @"\s*$", RegexOptions.Multiline)) continue; // o driver não tem a opção (ou não tem esse nível)
                Core.Run("powercfg.exe", string.Format("-setacvalueindex {0} {1} {2} {3}", guid, g[0], g[1], g[2]), 10000);
                if (!nb) Core.Run("powercfg.exe", string.Format("-setdcvalueindex {0} {1} {2} {3}", guid, g[0], g[1], g[2]), 10000);
                Core.Log("   " + g[3] + " no máximo desempenho" + (nb ? " na tomada" : ""));
            }
            Core.Run("powercfg.exe", "-setactive " + guid, 10000);
            if (Core.Codigo != 0) throw new Exception("o Windows não deixou ativar o plano de energia");
            try { if (File.Exists(PlanoArq)) File.Delete(PlanoArq); } catch { }
            Core.Run("powercfg.exe", "-export \"" + PlanoArq + "\" " + guid, 15000); // se alguém apagar o plano, o guardião traz de volta daqui
            Core.Log("   plano 'Otimizador Gabriel - Maximo' ativo (" + guid + ")");
            Regra(id, "@plano=" + guid); // programa da fabricante que troca o plano sozinho: com um jogo aberto vale o do app
        }

        public static void Vbs(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity", "DWord", "0", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard", "RequirePlatformSecurityFeatures", "DWord", "0", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", "DWord", "0", true);
            Core.SetBcd(id, "hypervisorlaunchtype", "off");
        }

        const string HVCI = @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity";
        // desde outubro de 2026 o Windows Update liga a Integridade de Memória em quem nunca escolheu; a escolha anotada é respeitada
        public static bool HvciRecusada() { string t, v; return Core.RegGet("HKLM", HVCI, "Enabled", out t, out v) && v == "0"; }
        // com WSL2, Docker ou Hyper-V o hipervisor precisa ficar: sai só a conferência de cada driver, que é a parte que custa FPS
        public static void SoHvci(string id)
        {
            bool rodando = An != null && An.Hvci != 0;
            Core.SetReg(id, "HKLM", HVCI, "Enabled", "DWord", "0", rodando);
            Core.Log(rodando ? "   só a Integridade de Memória foi desligada; WSL2, Docker e Hyper-V continuam funcionando" : "   já estava desligada; a escolha ficou anotada, e o Windows Update não liga sozinho");
        }

        public static void Memoria(string id)
        {
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "DisablePagingExecutive", "DWord", "1", true);
            string o = Core.PS("$m = Get-MMAgent; \"$($m.MemoryCompression)|$($m.PageCombining)\"", 30000).Trim();
            var p = o.Split('|');
            if (p.Length != 2 || !Regex.IsMatch(p[0] + p[1], "^(True|False){2}$")) throw new Exception("o Windows não respondeu sobre a compressão de memória");
            {
                Core.Registrar(new Mudanca { Item = id, Tipo = "mmagent", Alvo = "mmagent", Nome = "MemoryCompression", Antes = p[0], Depois = "False", Reboot = true });
                Core.Registrar(new Mudanca { Item = id, Tipo = "mmagent", Alvo = "mmagent", Nome = "PageCombining", Antes = p[1], Depois = "False", Reboot = true });
                if (Core.Simular) Core.Log("   [simulação] compressão de memória " + p[0] + " -> False, combinação de páginas " + p[1] + " -> False");
                else
                {
                    // o SysMain parado volta exatamente ao tipo de início que tinha (parado não quer dizer desativado)
                    string r = Core.PS("$s = Get-Service SysMain -ErrorAction SilentlyContinue; $tipo = if ($s) { [string]$s.StartType } else { 'Manual' }; if ($s -and $s.Status -ne 'Running') { Set-Service SysMain -StartupType Manual -ErrorAction SilentlyContinue; Start-Service SysMain -ErrorAction SilentlyContinue; $volta = $true }; " +
                        "Disable-MMAgent -MemoryCompression -ErrorAction SilentlyContinue; Disable-MMAgent -PageCombining -ErrorAction SilentlyContinue; $m = Get-MMAgent; " +
                        "if ($volta) { Stop-Service SysMain -Force -ErrorAction SilentlyContinue; Set-Service SysMain -StartupType $tipo -ErrorAction SilentlyContinue }; \"$($m.MemoryCompression)|$($m.PageCombining)\"", 60000).Trim();
                    if (r.EndsWith("False|False")) Core.Log("   compressão de memória e combinação de páginas desligadas");
                    else throw new Exception("o Windows não deixou desligar a compressão de memória (" + r + ")");
                }
            }
        }

        public static void Graficos(string id)
        {
            int build = Catalogo.Build(); // 0 = não deu para ler: aplica tudo como antes
            // HAGS existe a partir do Windows 10 2004 (19041); "otimização de jogos em janela" só no Windows 11
            if (build == 0 || build >= 19041) Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", "DWord", "2", true);
            string k, v; Core.RegGet("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", out k, out v);
            string nv = v ?? "";
            if (build == 0 || build >= 22000)
            {
                if (Regex.IsMatch(nv, "SwapEffectUpgradeEnable=\\d")) nv = Regex.Replace(nv, "SwapEffectUpgradeEnable=\\d", "SwapEffectUpgradeEnable=1");
                else nv = nv + (nv.Length > 0 && !nv.EndsWith(";") ? ";" : "") + "SwapEffectUpgradeEnable=1;";
            }
            if (Catalogo.Build() >= 18362) // "Taxa de atualização variável" existe desde o Windows 10 1903
            {
                if (Regex.IsMatch(nv, "VRROptimizeEnable=\\d")) nv = Regex.Replace(nv, "VRROptimizeEnable=\\d", "VRROptimizeEnable=1");
                else nv = nv + (nv.Length > 0 && !nv.EndsWith(";") ? ";" : "") + "VRROptimizeEnable=1;";
            }
            if (nv.Length > 0) Core.SetReg(id, "HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "String", nv, false);
            Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", "DWord", "1", false);
            Core.SetReg(id, "HKCU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", "DWord", "1", false);
        }

        // Windows 10: o botão de entrar nas atualizações de segurança estendidas (ESU) some sem o serviço de telemetria, o nível mínimo e o Compatibility Appraiser
        internal static bool Win10 { get { int b = Catalogo.Build(); return b > 0 && b < 22000; } }
        public static void Servicos(string id)
        {
            // DiagTrack fica: o Windows 10 precisa dele para as atualizações estendidas, conquista do Xbox para de contar sem ele, e a vistoria de PC (telagem) de servidor de FiveM e Minecraft trata serviço desligado como tentativa de esconder algo
            foreach (var s in new[] { "dmwappushservice", "MapsBroker", "RetailDemo", "RemoteRegistry", "WerSvc" }) Core.SetServico(id, s, 4);
            // o Spooler fica: parado ele não devolve FPS, e sem ele o Windows não instala uma impressora comprada depois
            Core.Log("   XblAuthManager mantido (login do Xbox: o Forza e os jogos da Microsoft precisam dele)");
        }

        public static void SysMain(string id) { Core.SetServico(id, "SysMain", 4); } // Superfetch

        // ===== Limpeza (apaga de verdade; não tem desfazer) =====
        internal static void Resumo(string id, long bytes)
        {
            if (Est != null) Est.Resumo[id] = "Liberou " + Core.MB(bytes) + " em " + DateTime.Now.ToString("dd/MM HH:mm");
        }
        public static void LimparTemp(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] limparia temporários"); return; }
            long t = 0;
            string tp = Path.GetTempPath().TrimEnd('\\'); // TEMP apontado para um disco ou para a pasta do usuário apagaria tudo
            if (Regex.IsMatch(Path.GetFileName(tp) ?? "", "(?i)^(temp|tmp)$")) t += Core.LimparTemporarios(tp); else Core.Log("   a pasta temporária deste PC é " + tp + ": por segurança, ela não foi limpa");
            t += Core.LimparTemporarios(@"C:\Windows\Temp");
            Core.Log("   temporários limpos: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }
        public static void LimparUpdate(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] limparia o cache do Windows Update"); return; }
            Core.Run("net.exe", "stop wuauserv", 30000); Core.Run("net.exe", "stop bits", 30000);
            long t = Core.LimparConteudo(@"C:\Windows\SoftwareDistribution\Download");
            Core.Run("net.exe", "start wuauserv", 30000); Core.Run("net.exe", "start bits", 30000);
            Core.Log("   cache do Windows Update limpo: " + Core.MB(t) + " liberados"); Resumo(id, t);
        }
        public static void LimparPrefetchDns(string id) // só o DNS: apagar o prefetch deixa os próximos boots e aberturas mais lentos
        {
            if (Core.Simular) { Core.Log("   [simulação] zeraria o cache de DNS"); return; }
            Core.Run("ipconfig.exe", "/flushdns", 15000);
            Core.Log("   cache de DNS zerado"); if (Est != null) Est.Resumo[id] = "DNS zerado em " + DateTime.Now.ToString("dd/MM HH:mm");
        }
        public static void LimparLixeiraThumbs(string id)
        {
            if (Core.Simular) { Core.Log("   [simulação] esvaziaria a lixeira e o cache de miniaturas"); return; }
            Core.PS("Clear-RecycleBin -Force -ErrorAction SilentlyContinue", 60000);
            long t = 0;
            string thumbs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
            if (Directory.Exists(thumbs)) foreach (var f in Directory.GetFiles(thumbs, "thumbcache_*.db")) { try { long s = new FileInfo(f).Length; File.Delete(f); t += s; } catch { } }
            Core.Log("   lixeira esvaziada e cache de miniaturas limpo (" + Core.MB(t) + ")"); Resumo(id, t);
        }

        // até 4 threads: a placa de rede continua juntando pacotes. Uma interrupção por pacote gasta o processador que o jogo precisa
        public static bool CpuPequena(Analise an) { return an.Threads > 0 && an.Threads <= 4; }
        public static void Rede(string id)
        {
            if (CpuPequena(An)) Core.Log("   processador de " + An.Threads + " threads: a placa de rede continua juntando pacotes, para não roubar CPU do jogo");
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastSendDatagramThreshold", "DWord", "1500", true);
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\AFD\Parameters", "FastCopyReceiveThreshold", "DWord", "1500", true);
            string sim = Core.Simular ? "$true" : "$false";
            string ps = @"
$sim = " + sim + @"
$alvo = [ordered]@{ " + (CpuPequena(An) ? "" : "'*InterruptModeration'='0';") + @" '*EEE'='0'; '*FlowControl'='0'; 'EnableGreenEthernet'='0'; 'PowerSavingMode'='0'; 'AdvancedEEE'='0'; 'GigaLite'='0'; '*ReceiveBuffers'='2048'; '*TransmitBuffers'='1024' }
foreach ($a in Get-NetAdapter -Physical | Where-Object { $_.Status -eq 'Up' -and $_.PhysicalMediaType -notmatch '802\.11|Wireless' -and $_.InterfaceDescription -notmatch 'Wi-?Fi|Wireless|WLAN|802\.11' }) {
  $mudou = $false
  foreach ($kw in $alvo.Keys) {
    # comparacao EXATA: no parametro -RegistryKeyword o '*' e curinga ('*EEE' pegaria tambem 'AdvancedEEE')
    $p = Get-NetAdapterAdvancedProperty -Name $a.Name -AllProperties -ErrorAction SilentlyContinue | Where-Object { $_.RegistryKeyword -eq $kw } | Select-Object -First 1
    if (-not $p) { continue }
    $old = ($p.RegistryValue -join ',')
    if ($kw -like '*Buffers') { $vv = @($p.ValidRegistryValues); $max = 0; if ($p.NumericParameterMaxValue) { $max = [int]$p.NumericParameterMaxValue }; $quer = [int]$alvo[$kw]; if ($max -gt 0 -and $quer -gt $max) { $quer = $max }; $tinha = 0; if ([int]::TryParse($old, [ref]$tinha) -and $tinha -ge $quer) { $quer = $tinha }; $novo = [string]$quer } else { $novo = $alvo[$kw] } # buffer so aumenta
    if ($old -eq $novo) { 'IGUAL|' + $a.Name + '|' + $kw + '|' + $old; continue }
    if (-not $sim) { try { $p | Set-NetAdapterAdvancedProperty -RegistryValue $novo -NoRestart -ErrorAction Stop; $mudou = $true } catch { 'RECUSOU|' + $a.Name + '|' + $kw; continue } }
    'MUDA|' + $a.Name + '|' + $kw + '|' + $old + '|' + $novo + '|' + $a.InterfaceGuid
  }
  if ($mudou) { Restart-NetAdapter -Name $a.Name -Confirm:$false }
}
$t = Get-NetTCPSetting -SettingName Internet -ErrorAction SilentlyContinue
'TCP|timestamps|' + [string]$t.Timestamps; 'TCP|ecncapability|' + [string]$t.EcnCapability; 'TCP|autotuninglevel|' + [string]$t.AutoTuningLevelLocal; 'TCP|rsc|' + [string](Get-NetOffloadGlobalSetting).ReceiveSegmentCoalescing
";
            foreach (var line in Core.PS(ps, 120000).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                var p = line.Split('|');
                if (p[0] == "MUDA" && p.Length >= 5)
                {
                    string guid = p.Length > 5 && p[5].StartsWith("{") ? p[5] : null;
                    if (guid != null) foreach (var x in Core.Backup.Where(x => x.Tipo == "nic" && x.Kind == guid)) x.Alvo = p[1]; // a conexão foi renomeada: continua sendo a mesma placa
                    Core.Registrar(new Mudanca { Item = id, Tipo = "nic", Alvo = p[1], Nome = p[2], Kind = guid, Antes = p[3], Depois = p[4] });
                    Core.Log(string.Format("   {0}rede {1} {2}: {3} -> {4}", Core.Simular ? "[simulação] " : "", p[1], p[2], p[3], p[4]));
                }
                else if (p[0] == "RECUSOU" && p.Length == 3) Core.Log("   rede " + p[1] + ": o driver não aceitou mudar " + p[2]);
                else if (p[0] == "IGUAL" && p.Length == 4) Core.Log("   = rede " + p[2] + " já estava " + p[3]);
                else if (p[0] == "TCP" && p.Length == 3)
                {
                    string want = p[1] == "autotuninglevel" ? "normal" : "disabled";
                    if (p[2].Length == 0) { Core.Log("   tcp " + p[1] + ": o Windows não informou o valor atual; não mexi"); continue; }
                    if (p[1] == "rsc" && CpuPequena(An)) { Core.Log("   tcp rsc fica como está: juntar pacotes poupa o processador"); continue; }
                    bool primeira = Core.Find("tcp", "global", p[1]) == null;
                    Core.Registrar(new Mudanca { Item = id, Tipo = "tcp", Alvo = "global", Nome = p[1], Antes = p[2].ToLowerInvariant(), Depois = want });
                    if (p[2].Equals(want, StringComparison.OrdinalIgnoreCase)) { Core.Log("   = tcp " + p[1] + " já estava " + want); continue; }
                    if (Core.Simular) { Core.Log("   [simulação] tcp " + p[1] + ": " + p[2] + " -> " + want); continue; }
                    Core.Run("netsh.exe", "int tcp set global " + p[1] + "=" + want, 15000);
                    if (Core.Codigo != 0) { Core.Log("   tcp " + p[1] + ": o Windows não aceitou a mudança"); Core.NaoEntrou("tcp", "global", p[1], primeira); continue; }
                    Core.Log("   tcp " + p[1] + ": " + p[2] + " -> " + want);
                }
            }
        }

        public static void Msi(string id)
        {
            string path = @"SYSTEM\CurrentControlSet\Enum\" + An.GpuPnp + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
            Core.SetReg(id, "HKLM", path, "MSISupported", "DWord", "1", true);
        }

        static readonly string[][] DRS = { new[] { "0x007BA09E", "0x1" }, new[] { "0x10835000", "0x1" }, new[] { "0x0005F543", "0x2" }, new[] { "0x00AC8497", "0xFFFFFFFF" }, new[] { "0x20C1221E", "0x0" } }; // baixa latência Ultra + cache ilimitado + otimização encadeada no automático (forçar ligada piorou o 1% low em 3,9% no CS2)
        public static void Nvidia(string id)
        {
            string[] nomes = { "Baixa latência ligada", "Baixa latência Ultra", "Baixa latência Ultra no painel NVIDIA", "Cache de shaders ilimitado", "Otimização encadeada: automática" };
            NvidiaExtra.AplicarDrs(id, DRS.Select((x, n) => new[] { x[0], x[1], nomes[n] }).ToList());
        }

        // Medido em 22/12/2026 no CS2 preso em 4 núcleos. Com a placa no limite, em prioridade Alta o 1% low caía de uns 145 para 128 em 11 de 36 medições (Normal ou Acima do normal: 1 de 48).
        // Com programas pesando no fundo e o ajustador parado, duas sessões, Normal contra Alta: +2,1% de FPS (19 de 19 blocos); o 1% low subiu na média, mas varia demais para dar número.
        // Empate com 6 e 8 núcleos e com 4 núcleos e 8 threads. Falta um processador de 4 threads de verdade.
        // No FiveM, no mesmo aperto, foi o contrário (Alta 60 FPS, Normal 57). Por isso a escolha é por jogo.
        internal static string Prioridade(string exe, Analise an) { return "cs2.exe".Equals(exe, StringComparison.OrdinalIgnoreCase) && an != null && an.Threads > 0 && an.Threads <= CS2_NORMAL_ATE ? "2" : "3"; }
        internal const int CS2_NORMAL_ATE = 4; // threads
        static string NomePrioridade(string exe) { return Prioridade(exe, An) == "2" ? "normal" : "high"; }
        // quem ligou numa versão antiga, ou trocou de processador: o valor do CS2 passa a ser o deste PC
        internal static bool RenovarPrioridade()
        {
            var m = Core.Backup.FirstOrDefault(x => x.Tipo == "reg" && x.Nome == "CpuPriorityClass" && (x.Alvo ?? "").EndsWith(@"\cs2.exe\PerfOptions", StringComparison.OrdinalIgnoreCase));
            if (An == null || An.Threads <= 0 || m == null || m.DaPessoa || m.Depois == Prioridade("cs2.exe", An)) return false;
            Core.Log("prioridade do CS2 neste processador (" + An.Threads + " threads): " + (Prioridade("cs2.exe", An) == "2" ? "normal, porque a alta derruba o 1% low" : "alta"));
            string p = m.Alvo.Substring(5), era = m.Depois, novo = Prioridade("cs2.exe", An), k, v;
            if (!Core.Simular)
            {
                bool ex = Core.RegGet("HKLM", p, "CpuPriorityClass", out k, out v);
                if (ex && Reverter.MesmoValor(k, v, novo)) { m.Depois = novo; Core.SalvarBackup(); return true; }
                if (!ex || !Reverter.MesmoValor(k, v, era)) return false; // mudado ou apagado fora do app: quem decide é o Guardião
            }
            Core.SetReg(m.Item, "HKLM", p, "CpuPriorityClass", "DWord", novo, false); if (Core.Simular) return true;
            // o Windows recusou: o valor anotado continua sendo o que está lá, senão o desfazer acharia que foi a pessoa
            if (!Core.RegGet("HKLM", p, "CpuPriorityClass", out k, out v) || !Reverter.MesmoValor(k, v, novo)) { m.Depois = era; Core.SalvarBackup(); Core.Log("aviso: o Windows não deixou trocar a prioridade do CS2; tento de novo na próxima vez"); return false; }
            return true;
        }

        public static void Jogo(string id)
        {
            string exe = Path.GetFileName(Est.JogoExe);
            Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe + @"\PerfOptions", "CpuPriorityClass", "DWord", Prioridade(exe, An), false);
            // a prioridade já vem do Windows (linha acima); em jogo com anti-cheat de kernel o ajustador não encosta no processo
            bool longe = exe.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase) || JOGOS.Any(g => g[0].Equals(exe, StringComparison.OrdinalIgnoreCase) && !EMULADORES.Contains(g[1])) && !SEM_ANTICHEAT_KERNEL.Contains(exe);
            string pri = exe + ";priority=" + NomePrioridade(exe), regra = pri;
            if (UsaAfinidade()) regra += string.Format(";affinity=0x{0:X}", MascaraTotal() & ~(1L << Est.GpuIrqCpu));
            if (!longe && !string.IsNullOrEmpty(An.HwinfoExe))
            {
                Core.Tarefa(id, "OtimizadorGabriel_HWiNFO", @"C:\Windows\System32\cmd.exe", "/c start \"\" /min \"" + An.HwinfoExe + "\"", 10, "Reabre o HWiNFO depois do jogo", true, false); // só quando o ajustador pede: sem isso quem nem usava o HWiNFO passava a ver ele abrir com o Windows
                regra += ";pause=HWiNFO64.exe;resume_task=OtimizadorGabriel_HWiNFO";
            }
            if (longe) Core.Log("   " + exe + " pode ter anti-cheat: só a prioridade do Windows e a rede, sem mexer no processo");
            else if (regra == pri) Core.Log("   " + exe + ": a prioridade já vem do Windows; o ajustador não precisa abrir o processo");
            else { Regra(id, regra); Core.Log("   regra do jogo: " + regra); }
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip\QoS", "Do not use NLA", "String", "1", true); // sem isso o Windows fora de domínio ignora a política
            string q = Core.PS("if (Get-NetQosPolicy -Name 'OtimizadorGabriel_Jogo_" + Regex.Replace(exe, "[^a-zA-Z0-9]", "") + "' -ErrorAction SilentlyContinue) { 'EXISTE' } elseif (-not $" + (Core.Simular ? "true" : "false") + ") { New-NetQosPolicy -Name 'OtimizadorGabriel_Jogo_" + Regex.Replace(exe, "[^a-zA-Z0-9]", "") + "' -AppPathNameMatchCondition '" + exe.Replace("'", "''") + "' -DSCPAction 46 -NetworkProfile All | Out-Null; 'CRIADA' } else { 'SIM' }", 30000).Trim();
            if (q.Contains("CRIADA") || (q.Contains("EXISTE") && !Core.Simular)) Core.Registrar(new Mudanca { Item = id, Tipo = "qos", Alvo = "OtimizadorGabriel_Jogo_" + Regex.Replace(exe, "[^a-zA-Z0-9]", ""), Nome = "qos" });
            Core.Log("   QoS de rede (DSCP 46) para " + exe + ": " + q);
            // PC ou notebook com duas placas: este jogo também roda sempre na dedicada
            if (An.Gpus >= 2 && Path.IsPathRooted(Est.JogoExe ?? "")) { Jogos.UmNaDedicada(id, Est.JogoExe); Core.Log("   " + exe + " na placa de vídeo dedicada"); }
        }

        // o Windows anota quem está com o microfone aberto: fim = 0 enquanto usa. Chamada em andamento não é derrubada
        internal static bool DiscordEmChamada()
        {
            if (Process.GetProcessesByName("Discord").Length == 0) return false;
            try
            {
                using (var r = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged"))
                    if (r != null) foreach (var n in r.GetSubKeyNames().Where(x => x.EndsWith("#Discord.exe", StringComparison.OrdinalIgnoreCase)))
                        using (var k = r.OpenSubKey(n)) if (k != null && Convert.ToInt64(k.GetValue("LastUsedTimeStart") ?? 0L) > 0 && Convert.ToInt64(k.GetValue("LastUsedTimeStop") ?? 1L) == 0) return true;
            }
            catch { }
            return false;
        }
        static void FecharDiscord() { foreach (var p in Process.GetProcessesByName("Discord")) try { p.Kill(); } catch { } Thread.Sleep(2500); }
        static void AbrirDiscord()
        {
            // reabre pelo Explorer: aberto direto daqui, o Discord herdaria o modo administrador do app
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
            var app = Directory.Exists(dir) ? Directory.GetDirectories(dir, "app-*").OrderByDescending(x => Directory.GetLastWriteTimeUtc(x)).Select(x => Path.Combine(x, "Discord.exe")).FirstOrDefault(File.Exists) : null;
            if (app != null) Process.Start("explorer.exe", "\"" + app + "\"");
        }
        // só a opção que o app mudou volta; o resto do arquivo é do Discord e da pessoa
        internal static string DiscordVolta(string hoje, string original)
        {
            var h = Core.Json.Deserialize<Dictionary<string, object>>(hoje); var o = Core.Json.Deserialize<Dictionary<string, object>>(original) ?? new Dictionary<string, object>(); if (h == null) return original;
            object v; if (o.TryGetValue("enableHardwareAcceleration", out v)) h["enableHardwareAcceleration"] = v; else h.Remove("enableHardwareAcceleration");
            return Core.Json.Serialize(h);
        }
        internal static void DiscordDesfazer(Mudanca m)
        {
            bool semCopia = !File.Exists(m.Antes ?? ""); if (semCopia && !File.Exists(m.Alvo)) return; // sem a cópia, a opção volta ao padrão do Discord (ligada)
            bool rodando = Process.GetProcessesByName("Discord").Length > 0; if (rodando && DiscordEmChamada()) throw new Exception("você está em chamada no Discord; saia dela e desligue de novo"); if (rodando) FecharDiscord();
            try
            {
                string o = semCopia ? "{}" : File.ReadAllText(m.Antes), s; try { s = DiscordVolta(File.ReadAllText(m.Alvo), o); } catch { if (semCopia) return; s = o; } // arquivo de agora sumiu ou está quebrado
                Core.Trocar(m.Alvo, new UTF8Encoding(false).GetBytes(s)); if (!semCopia) try { File.Delete(m.Antes); } catch { }
            }
            finally { if (rodando) AbrirDiscord(); }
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
                if (rodando && DiscordEmChamada()) throw new Exception("você está em chamada no Discord, e ele precisa fechar e abrir. Saia da chamada e ligue de novo");
                FecharDiscord();
                string bk = Path.Combine(Core.Base, "discord_settings_original.json");
                // cópia nova sempre que ainda não há desfazer pendente (uma cópia velha apagaria as mudanças feitas depois)
                if (!Core.Backup.Any(m => m.Tipo == "arquivo" && m.Alvo == f) || !File.Exists(bk)) File.Copy(f, bk, true);
                Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = f, Nome = "discord", Antes = bk });
                d["enableHardwareAcceleration"] = false;
                Core.Trocar(f, new UTF8Encoding(false).GetBytes(Core.Json.Serialize(d)));
                Core.Log("   Discord: aceleração de hardware desligada");
                if (rodando) AbrirDiscord();
            }
            string regra = RegraDiscord(); Regra(id, regra);
            Core.Log("   regra do Discord: " + regra);
        }

        static string RegraDiscord() { return "Discord.exe;priority=belownormal" + (UsaAfinidade() ? string.Format(";affinity=0x{0:X}", MascaraTotal() & ~MascaraNucleoGpu()) : ""); }

        public static void Residentes(string id)
        {
            // timer 0,5 ms (Gemini) — sempre
            if (Catalogo.Build() < 22000 || An.Notebook) Core.Log("   timer residente pulado: " + (An.Notebook ? "em notebook gasta bateria" : "no Windows 10 ele não chega ao jogo"));
            else if (CpuPequena(An)) Core.Log("   timer residente pulado: com até 4 threads as interrupções a mais fazem falta ao jogo");
            else if (Core.TemTool("REI_Timer05.exe"))
            {
                Core.Tarefa(id, "OtimizadorGabriel_Timer", Core.Tool("REI_Timer05.exe"), "", 5, "Timer do Windows em 0,5 ms");
                Core.RodarTarefa("OtimizadorGabriel_Timer");
            }
            Core.Tarefa(id, "OtimizadorGabriel_Guardiao", Path.Combine(Core.Base, "OtimizadorGabriel.exe"), "--guardiao", 60, "Reaplica as otimizações a cada logon");
            string k, v;
            if (Catalogo.Build() >= 22000 && !An.Notebook && !CpuPequena(An) && !(Core.RegGet("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", out k, out v) && v == "1"))
                Core.Log("   o timer residente só chega aos jogos com 'Timer do sistema em 0,5 ms' ligado (Energia & CPU)");
        }

        // ===== Periféricos =====
        public static void Teclado(string id)
        {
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
            if (An.Notebook) { Core.Log("   notebook: a economia dos aparelhos USB fica como o Windows usa (bateria)"); return; }
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\USB", "DisableSelectiveSuspend", "DWord", "1", true); // mouse/teclado/fone não "dormem"
            // "Permitir que o computador desligue este dispositivo para economizar energia" (Gerenciador de Dispositivos), só nos que estão ligados
            string lig = Core.PS("Get-CimInstance -Namespace root\\wmi -ClassName MSPower_DeviceEnable -ErrorAction SilentlyContinue | Where-Object { $_.Enable -and $_.InstanceName -match '^(USB\\\\ROOT_HUB|USB\\\\VID_|HID\\\\)' } | ForEach-Object { $_.InstanceName }", 30000);
            var nomes = lig.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && !x.Contains("'")).ToList();
            if (nomes.Count == 0) { Core.Log("   = economia dos aparelhos USB já está desligada"); return; }
            Func<bool, string> cmd = on => "-NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(
                "$n=@('" + string.Join("','", nomes) + "'); Get-CimInstance -Namespace root\\wmi -ClassName MSPower_DeviceEnable | Where-Object { $n -contains $_.InstanceName } | ForEach-Object { $_.Enable=$" + (on ? "true" : "false") + "; Set-CimInstance -InputObject $_ -ErrorAction SilentlyContinue }" + (on ? "; $r=@(Get-CimInstance -Namespace root\\wmi -ClassName MSPower_DeviceEnable | Where-Object { $n -contains $_.InstanceName }); if ($r.Count -gt 0 -and @($r | Where-Object { $_.Enable }).Count -eq 0) { exit 3 }" : "") + "; exit 0"));
            Core.Comando(id, "powershell.exe", cmd(false), cmd(true), nomes.Count + (nomes.Count == 1 ? " aparelho" : " aparelhos") + " USB sem 'desligar para economizar energia'");
        }
        public static void SemFth(string id)
        {
            Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\FTH", "Enabled", "DWord", "0", true);
            // zera a lista de programas já marcados (sem volta e sem necessidade de voltar: o Windows remarca se o programa voltar a falhar)
            if (!Core.Simular) Core.Run("rundll32.exe", "fthsvc.dll,FthSysprepSpecialize", 20000);
        }
        // ===== Rede =====
        public static void RedeNagle(string id)
        {
            // desliga o algoritmo de Nagle (junta pacotes) nas interfaces ativas -> menos atraso em jogo
            string guids = Core.PS(@"
$r = @()
# a placa acabou de reiniciar pelo ajuste de rede: espera o roteador devolver o endereco
for ($t = 0; $t -lt 12 -and $r.Count -eq 0; $t++) {
  if ($t) { Start-Sleep -Seconds 2 }
  foreach ($i in Get-NetIPConfiguration | Where-Object { $_.IPv4DefaultGateway }) {
    $g = (Get-NetAdapter -InterfaceIndex $i.InterfaceIndex).InterfaceGuid
    if ($g) { $r += $g }
  }
}
$r -join ','", 70000).Trim();
            int n = 0;
            foreach (var g in guids.Split(',').Where(x => x.Trim().Length > 10))
            {
                string p = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + g.Trim();
                Core.SetReg(id, "HKLM", p, "TcpAckFrequency", "DWord", "1", false);
                Core.SetReg(id, "HKLM", p, "TCPNoDelay", "DWord", "1", false);
                n++;
            }
            if (n == 0) throw new Exception("nenhuma rede conectada agora: conecte-se a uma rede e ligue de novo");
            Core.Log("   Nagle desligado em " + n + (n == 1 ? " interface ativa" : " interfaces ativas"));
        }
        // ===== GPU =====
        public static void NvidiaMax(string id)
        {
            if (!Core.TemTool("REI_NvDrs.exe")) throw new Exception("a ferramenta do driver NVIDIA não está disponível (o antivírus pode ter apagado)");
            string antes = Regex.Match(Core.Run(Core.Tool("REI_NvDrs.exe"), "get 0x1057EB71", 20000), @"0x1057EB71=(\S+)").Groups[1].Value;
            if (!antes.StartsWith("0x") && antes != "PADRAO_DO_DRIVER") throw new Exception("o driver NVIDIA não respondeu; nada foi mudado");
            if (Core.Simular) { Core.Registrar(new Mudanca { Item = id, Tipo = "drs", Alvo = "global", Nome = "0x1057EB71", Antes = antes, Depois = "0x1" }); Core.Log("   [simulação] NVIDIA energia -> Preferir Desempenho Máximo"); return; }
            string r = Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure 0x1057EB71=0x1", 20000);
            if (Core.Codigo != 0) throw new Exception("o driver NVIDIA não aceitou a mudança (" + r.Trim() + ")");
            Core.Registrar(new Mudanca { Item = id, Tipo = "drs", Alvo = "global", Nome = "0x1057EB71", Antes = antes, Depois = "0x1" });
            Core.Log("   NVIDIA energia: " + r.Replace("\r\n", " ").Trim());
        }
        // ===== Jogos =====
        static readonly string[][] JOGOS = {
            new[]{"cs2.exe","CS2"}, new[]{"GTA5.exe","GTA V"}, new[]{"GTA5_Enhanced.exe","GTA V"}, new[]{"PlayGTAV.exe","GTA V"},
            new[]{"VALORANT-Win64-Shipping.exe","Valorant"}, new[]{"FortniteClient-Win64-Shipping.exe","Fortnite"},
            new[]{"Minecraft.Windows.exe","Minecraft"}, new[]{"r5apex.exe","Apex"}, new[]{"League of Legends.exe","LoL"},
            new[]{"RainbowSix.exe","R6"}, new[]{"eldenring.exe","Elden Ring"}, new[]{"dota2.exe","Dota 2"},
            new[]{"RocketLeague.exe","Rocket League"}, new[]{"Overwatch.exe","Overwatch"}, new[]{"TslGame.exe","PUBG"}, new[]{"deadlock.exe","Deadlock"},
            new[]{"RobloxPlayerBeta.exe","Roblox"}, new[]{"cod.exe","Call of Duty"}, new[]{"RustClient.exe","Rust"}, new[]{"Marvel-Win64-Shipping.exe","Marvel Rivals"},
            new[]{"bf6.exe","Battlefield 6"}, new[]{"Warframe.x64.exe","Warframe"}, new[]{"RDR2.exe","Red Dead 2"}, new[]{"witcher3.exe","Witcher 3"},
            new[]{"Cyberpunk2077.exe","Cyberpunk"}, new[]{"ForzaHorizon5.exe","Forza Horizon 5"}, new[]{"helldivers2.exe","Helldivers 2"}, new[]{"Palworld-Win64-Shipping.exe","Palworld"},
            // nomes conferidos na lista pública de jogos do Discord; o Apex, o R6 e o Call of Duty trocaram de executável
            new[]{"r5apex_dx12.exe","Apex"}, new[]{"RainbowSix_DX11.exe","R6"}, new[]{"RainbowSix_Vulkan.exe","R6"},
            new[]{"cod24-cod.exe","Call of Duty"}, new[]{"cod25-cod.exe","Call of Duty"}, new[]{"cod26-cod.exe","Call of Duty"}, new[]{"BlackOps3.exe","Black Ops 3"},
            new[]{"FC24.exe","EA FC"}, new[]{"FC25.exe","EA FC"}, new[]{"FC26.exe","EA FC"}, new[]{"DeltaForceClient-Win64-Shipping.exe","Delta Force"},
            new[]{"PioneerGame.exe","ARC Raiders"}, new[]{"Discovery.exe","The Finals"}, new[]{"EscapeFromTarkov.exe","Tarkov"}, new[]{"DayZ_x64.exe","DayZ"},
            new[]{"DeadByDaylight-Win64-Shipping.exe","Dead by Daylight"}, new[]{"DeadByDaylight-EGS-Shipping.exe","Dead by Daylight"}, new[]{"aces.exe","War Thunder"},
            new[]{"GenshinImpact.exe","Genshin Impact"}, new[]{"eurotrucks2.exe","Euro Truck 2"}, new[]{"amtrucks.exe","American Truck"},
            new[]{"ForzaHorizon6.exe","Forza Horizon 6"}, new[]{"ForzaHorizon4.exe","Forza Horizon 4"}, new[]{"left4dead2.exe","Left 4 Dead 2"}, new[]{"crossfire.exe","CrossFire"},
            new[]{"gta_sa.exe","GTA San Andreas"}, new[]{"BeamNG.drive.x64.exe","BeamNG"}, new[]{"FarmingSimulator2019Game.exe","Farming Simulator"}, new[]{"FarmingSimulator2022Game.exe","Farming Simulator"}, new[]{"FarmingSimulator2025Game.exe","Farming Simulator"},
            // só nomes próprios: executável genérico (game.exe, client.exe) pegaria programa errado
            new[]{"ProjectZomboid64.exe","Project Zomboid"}, new[]{"acs.exe","Assetto Corsa"}, new[]{"AC2-Win64-Shipping.exe","Assetto Corsa Competizione"}, new[]{"SkyrimSE.exe","Skyrim"}, new[]{"Fallout4.exe","Fallout 4"}, new[]{"valheim.exe","Valheim"},
            new[]{"ArkAscended.exe","ARK Ascended"}, new[]{"ShooterGame.exe","ARK"}, new[]{"7DaysToDie.exe","7 Days to Die"}, new[]{"HogwartsLegacy.exe","Hogwarts Legacy"}, new[]{"GoW.exe","God of War"}, new[]{"nightreign.exe","Elden Ring Nightreign"}, new[]{"MonsterHunterWilds.exe","Monster Hunter Wilds"},
            new[]{"PathOfExile.exe","Path of Exile"}, new[]{"PathOfExileSteam.exe","Path of Exile"}, new[]{"PathOfExile_x64.exe","Path of Exile"}, new[]{"PathOfExile_x64Steam.exe","Path of Exile"}, new[]{"Diablo IV.exe","Diablo IV"}, new[]{"Wow.exe","World of Warcraft"}, new[]{"WowClassic.exe","World of Warcraft"}, new[]{"SoTGame.exe","Sea of Thieves"},
            new[]{"Phasmophobia.exe","Phasmophobia"}, new[]{"TS4_x64.exe","The Sims 4"}, new[]{"GTAIV.exe","GTA IV"}, new[]{"HLL-Win64-Shipping.exe","Hell Let Loose"}, new[]{"SquadGame.exe","Squad"}, new[]{"ArmaReforgerSteam.exe","Arma Reforger"}, new[]{"arma3_x64.exe","Arma 3"},
            new[]{"enlisted.exe","Enlisted"}, new[]{"WorldOfTanks.exe","World of Tanks"}, new[]{"Polaris-Win64-Shipping.exe","Tekken 8"}, new[]{"StreetFighter6.exe","Street Fighter 6"}, new[]{"Stalker2-Win64-Shipping.exe","Stalker 2"}, new[]{"b1-Win64-Shipping.exe","Black Myth: Wukong"},
            new[]{"bg3.exe","Baldur's Gate 3"}, new[]{"bg3_dx11.exe","Baldur's Gate 3"}, new[]{"tlou-i.exe","The Last of Us"}, new[]{"Spider-Man.exe","Spider-Man"}, new[]{"TheForest.exe","The Forest"}, new[]{"StarRail.exe","Honkai: Star Rail"}, new[]{"ZenlessZoneZero.exe","Zenless Zone Zero"},
            new[]{"F1_25.exe","F1 25"}, new[]{"bf1.exe","Battlefield 1"}, new[]{"bfv.exe","Battlefield V"}, new[]{"BF2042.exe","Battlefield 2042"}, new[]{"bf4.exe","Battlefield 4"}, new[]{"Once_Human.exe","Once Human"}, new[]{"wwm.exe","Where Winds Meet"}, new[]{"FallGuys_client_game.exe","Fall Guys"},
            new[]{"HuntGame.exe","Hunt: Showdown"}, new[]{"csgo.exe","CS:GO"}, new[]{"VRChat.exe","VRChat"}, new[]{"ReadyOrNot-Win64-Shipping.exe","Ready or Not"}, new[]{"HaloInfinite.exe","Halo Infinite"}, new[]{"SonsOfTheForest.exe","Sons of the Forest"},
            new[]{"ACOdyssey.exe","Assassin's Creed Odyssey"}, new[]{"ACValhalla.exe","Assassin's Creed Valhalla"}, new[]{"ACOrigins.exe","Assassin's Creed Origins"}, new[]{"ACMirage.exe","Assassin's Creed Mirage"}, new[]{"ACShadows.exe","Assassin's Creed Shadows"}, new[]{"ACBlackFlag.exe","Assassin's Creed Black Flag"}, new[]{"FarCry5.exe","Far Cry 5"}, new[]{"FarCry6.exe","Far Cry 6"}, new[]{"FarCryNewDawn.exe","Far Cry New Dawn"},
            // emuladores: no PC fraco o processador é o gargalo deles, então ganham a mesma prioridade alta (Android: a janela e a máquina virtual)
            new[]{"retroarch.exe","RetroArch"}, new[]{"pcsx2-qt.exe","PCSX2"}, new[]{"pcsx2-qtx64.exe","PCSX2"}, new[]{"pcsx2-qtx64-avx2.exe","PCSX2"}, new[]{"rpcs3.exe","RPCS3"}, new[]{"Dolphin.exe","Dolphin"},
            new[]{"Ryujinx.exe","Ryujinx"}, new[]{"yuzu.exe","Yuzu"}, new[]{"suyu.exe","Yuzu"}, new[]{"sudachi.exe","Yuzu"}, new[]{"citron.exe","Yuzu"}, new[]{"citra-qt.exe","Citra"}, new[]{"azahar.exe","Citra"},
            new[]{"Cemu.exe","Cemu"}, new[]{"PPSSPPWindows64.exe","PPSSPP"}, new[]{"duckstation-qt-x64-ReleaseLTCG.exe","DuckStation"}, new[]{"xemu.exe","xemu"}, new[]{"xenia_canary.exe","Xenia"}, new[]{"shadPS4.exe","shadPS4"}, new[]{"Vita3K.exe","Vita3K"},
            new[]{"HD-Player.exe","BlueStacks"}, new[]{"dnplayer.exe","LDPlayer"}, new[]{"Ld9BoxHeadless.exe","LDPlayer"}, new[]{"MuMuPlayer.exe","MuMu"}, new[]{"MuMuNxDevice.exe","MuMu"}, new[]{"MuMuVMMHeadless.exe","MuMu"},
            new[]{"NoxVMHandle.exe","Nox"}, new[]{"MEmuHeadless.exe","MEmu"}, new[]{"AndroidEmulatorEn.exe","GameLoop"}, new[]{"AndroidEmulatorEx.exe","GameLoop"}, new[]{"aow_exe.exe","GameLoop"},
        };
        // emulador não tem anti-cheat: no "jogo específico" ele pode ter a regra completa do ajustador
        static readonly HashSet<string> EMULADORES = new HashSet<string> { "RetroArch", "PCSX2", "RPCS3", "Dolphin", "Ryujinx", "Yuzu", "Citra", "Cemu", "PPSSPP", "DuckStation", "xemu", "Xenia", "shadPS4", "Vita3K", "BlueStacks", "LDPlayer", "MuMu", "Nox", "MEmu" }; // o GameLoop roda PUBG Mobile e Free Fire com o anti-cheat da Tencent: fica como jogo
        // jogos que o gravador de quedas espera abrir. O anticheat do Valorant é o mais desconfiado: fica de fora
        public static IEnumerable<string> ExesParaGravar() { return JOGOS.Where(g => !EMULADORES.Contains(g[1]) && g[0].IndexOf("valorant", StringComparison.OrdinalIgnoreCase) < 0).Select(g => g[0]).Concat(ExesFiveM().Select(g => g[0])).Concat(new[] { "javaw.exe", "java.exe" }); } // Minecraft Java: o gravador confere a janela, para não pegar o launcher
        public static string NomeDoJogo(string exe) { var g = JOGOS.FirstOrDefault(x => x[0].Equals(exe, StringComparison.OrdinalIgnoreCase)); return g != null ? g[1] : System.Text.RegularExpressions.Regex.IsMatch(exe, @"(?i)^javaw?(\.exe)?$") ? "Minecraft" : exe.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase) ? "FiveM" : null; }
        public static string NomesDosJogos { get { return string.Join(", ", JOGOS.Select(g => g[1]).Distinct()) + ", FiveM"; } }
        static readonly HashSet<string> SEM_ANTICHEAT_KERNEL = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "cs2.exe", "dota2.exe", "deadlock.exe", "Minecraft.Windows.exe" };
        static readonly HashSet<string> JOGOS_QOS = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "cs2.exe","VALORANT-Win64-Shipping.exe","FortniteClient-Win64-Shipping.exe","r5apex.exe","League of Legends.exe","RainbowSix.exe","Overwatch.exe","dota2.exe",
            "RobloxPlayerBeta.exe","cod.exe","RustClient.exe","Marvel-Win64-Shipping.exe","bf6.exe",
            "r5apex_dx12.exe","RainbowSix_DX11.exe","RainbowSix_Vulkan.exe","cod24-cod.exe","cod25-cod.exe","cod26-cod.exe","FC24.exe","FC25.exe","FC26.exe","DeltaForceClient-Win64-Shipping.exe","PioneerGame.exe","Discovery.exe","EscapeFromTarkov.exe"
        };
        // o FiveM usa um executável por versão do GTA que o servidor pede
        internal static bool PareceJogo(string caminho)
        {
            string n; try { n = Path.GetFileName(caminho ?? ""); } catch { return false; } if (n == "") return false;
            return JOGOS.Any(g => g[0].Equals(n, StringComparison.OrdinalIgnoreCase)) || n.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)
                || Regex.IsMatch(caminho, @"(?i)\\(steamapps\\common|Epic Games|Riot Games|Rockstar Games|GOG Games|GOG Galaxy\\Games|EA Games|Ubisoft Game Launcher\\games|XboxGames|Battle\.net\\Games|Roblox)\\");
        }
        static IEnumerable<string[]> ExesFiveM() { return new[] { "", "b2060_", "b2189_", "b2372_", "b2545_", "b2612_", "b2699_", "b2802_", "b2944_", "b3095_", "b3258_", "b3323_", "b3407_", "b3570_", "b3751_", "b3788_", "b3889_" }.Select(b => new[] { "FiveM_" + b + "GTAProcess.exe", "FiveM" }); }
        static bool FaltaConhecido()
        {
            string t, v;
            if (Core.Simular || ConfigJogos.Visto("jogosconhecidos", JOGOS.Length.ToString())) return false; // esta lista já foi aplicada ou dispensada
            return JOGOS.Any(g => !Core.RegGet("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + g[0] + @"\PerfOptions", "CpuPriorityClass", out t, out v));
        }
        // frase para a faixa do topo; null = tudo que está ligado já vale para todos os jogos
        public static string Novidades()
        {
            var ativos = Est.Ativos.ToList(); var n = ConfigJogos.NomesNovos(ativos);
            string q = n.Count == 0 ? null : n.Count == 1 ? n[0] : n.Count <= 3 ? string.Join(", ", n.Take(n.Count - 1)) + " e " + n.Last() : string.Join(", ", n.Take(2)) + " e mais " + (n.Count - 2);
            if (q != null) return (n.Count == 1 ? "Jogo novo" : "Jogos novos") + " sem os seus ajustes: " + q + ".";
            return ativos.Contains("jogosconhecidos") && FaltaConhecido() ? "\"Jogos conhecidos turbinados\" ganhou jogos novos nesta versão." : null;
        }
        public static void Dispensar() { ConfigJogos.Dispensar(Est.Ativos.ToList()); if (Est.Ativos.Contains("jogosconhecidos")) ConfigJogos.Ver("jogosconhecidos", JOGOS.Length.ToString()); }
        public static void AplicarNovidades(Analise an, List<Item> itens)
        {
            ConfigJogos.AplicarNovos(Est.Ativos.ToList(), an);
            var it = itens.FirstOrDefault(x => x.Id == "jogosconhecidos");
            if (it != null && Est.Ativos.Contains(it.Id) && !Piora.Tem(it.Id) && FaltaConhecido()) Ativar(it);
            Core.SalvarEstado(Est);
        }
        public static void JogosConhecidos(string id)
        {
            long aff = UsaAfinidade() ? (MascaraTotal() & ~(1L << Est.GpuIrqCpu)) : 0;
            Core.SetReg(id, "HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip\QoS", "Do not use NLA", "String", "1", true); // sem isso o Windows fora de domínio ignora a política
            var qos = new List<string>();
            foreach (var g in JOGOS.Concat(ExesFiveM()))
            {
                string exe = g[0];
                if (JOGOS_QOS.Contains(exe)) qos.Add(exe);
                Core.SetReg(id, "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe + @"\PerfOptions", "CpuPriorityClass", "DWord", Prioridade(exe, An), false);
                // a prioridade alta já vem do Windows (IFEO acima); o GameTuner só entra para a afinidade e nunca em jogo com anti-cheat de kernel
                if (aff != 0 && SEM_ANTICHEAT_KERNEL.Contains(exe)) Regra(id, exe + ";priority=high" + string.Format(";affinity=0x{0:X}", aff));
            }
            // um PowerShell só para todas: abrir um por jogo levava a maior parte do tempo. A linha sai antes do próximo, então o que foi criado fica anotado mesmo se parar no meio
            string feito = Core.PS("$tem=@(Get-NetQosPolicy -ErrorAction SilentlyContinue | ForEach-Object {$_.Name}); foreach($e in '" + string.Join("','", qos) + "'){ $n='OtimizadorGabriel_Jogo_'+($e -replace '[^a-zA-Z0-9]',''); if($tem -contains $n){\"EXISTE $n\"} elseif($" + (Core.Simular ? "true" : "false") + "){\"SIM $n\"} else { try { New-NetQosPolicy -Name $n -AppPathNameMatchCondition $e -DSCPAction 46 -NetworkProfile All -ErrorAction Stop | Out-Null; \"CRIADA $n\" } catch { \"ERRO $n $($_.Exception.Message)\" } } }; 'FIM'", 120000);
            foreach (Match m in Regex.Matches(feito, @"(?m)^(CRIADA|ERRO|EXISTE) (OtimizadorGabriel_Jogo_\w+)(.*)$"))
                if (m.Groups[1].Value == "EXISTE") { if (!Core.Simular) Core.Registrar(new Mudanca { Item = id, Tipo = "qos", Alvo = m.Groups[2].Value, Nome = "qos" }); } // nossa, de uma vez que parou no meio: passa a sair no desfazer
                else if (m.Groups[1].Value == "CRIADA") Core.Registrar(new Mudanca { Item = id, Tipo = "qos", Alvo = m.Groups[2].Value, Nome = "qos" });
                else Core.Log("   aviso: " + m.Groups[2].Value + m.Groups[3].Value.TrimEnd());
            if (!Regex.IsMatch(feito, @"(?m)^FIM\s*$")) Core.Log("   aviso: o Windows não terminou de criar as regras de rede dos jogos; a prioridade entrou, mas ligue de novo depois para completar a rede");
            if (!Core.Simular) ConfigJogos.Ver(id, JOGOS.Length.ToString());
            Core.Log("   " + (JOGOS.Select(g => g[1]).Distinct().Count() + 1) + " jogos conhecidos otimizados (prioridade alta" + (aff != 0 ? ", fora do núcleo da GPU" : "") + ", QoS nos competitivos)");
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
        // ===== otimizações da 4.3 que precisam conferir o PC antes =====

        // NVIDIA: serviço e tarefas de telemetria do driver (drivers novos já não têm; o que não existir é pulado)
        public static void AmdTelemetria(string id) { AmdExtra.Telemetria(id); }
        public static void NvidiaTelemetria(string id)
        {
            Core.SetServico(id, "NvTelemetryContainer", 4);
            Core.SetReg(id, "HKLM", @"SOFTWARE\NVIDIA Corporation\NvControlPanel2\Client", "OptInOrOutPreference", "DWord", "0", false);
            foreach (var t in Core.PS("Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -like 'NvTm*' } | ForEach-Object { $_.TaskPath + $_.TaskName }", 30000)
                .Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("\\")))
                Core.DesligarTarefaSistema(id, t);
        }

        // AMD: ULPS (desliga a placa em ociosidade profunda; causa travadinhas e tela preta em alguns PCs)
        public const string CLASSE_VIDEO = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        public static List<string> ChavesUlps()
        {
            var r = new List<string>();
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(CLASSE_VIDEO))
                    if (k != null) foreach (var n in k.GetSubKeyNames())
                        {
                            if (!Regex.IsMatch(n, @"^\d{4}$")) continue;
                            using (var s = k.OpenSubKey(n)) if (s != null && s.GetValue("EnableUlps") != null) r.Add(CLASSE_VIDEO + "\\" + n);
                        }
            }
            catch (Exception e) { Core.Log("   aviso: não leu as chaves da placa de vídeo (" + e.Message + ")"); }
            return r;
        }
        public static void AmdUlps(string id)
        {
            var ks = ChavesUlps();
            if (ks.Count == 0) { Core.Log("   o driver AMD deste PC não usa ULPS: nada a mudar"); return; }
            foreach (var k in ks) Core.SetReg(id, "HKLM", k, "EnableUlps", "DWord", "0", true);
        }

        // Windows 11: menu do botão direito completo (o clássico), sem o "Mostrar mais opções"
        public const string MENU_CLASSICO = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
        public static void MenuClassico(string id)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(MENU_CLASSICO + @"\InprocServer32"))
                if (k != null) { Core.Log("   = o menu clássico já estava ligado"); return; } // foi o usuário (ou outro programa): não registra, senão o desfazer apagaria
            Core.Comando(id, "reg.exe", "add \"HKCU\\" + MENU_CLASSICO + "\\InprocServer32\" /ve /d \"\" /f", "delete \"HKCU\\" + MENU_CLASSICO + "\" /f", "menu de contexto clássico");
        }

        // armazenamento reservado (~7 GB que o Windows guarda para atualizações); só Windows 10 1903+ e 11
        public static void ArmazenamentoReservado(string id)
        {
            string st = Core.PS("try { (Get-WindowsReservedStorageState -ErrorAction Stop).ReservedStorageState } catch { 'SEM' }", 60000).Trim();
            if (st.Contains("Disabled")) { Core.Log("   = armazenamento reservado já estava desligado"); return; }
            if (!st.Contains("Enabled")) { Core.Log("   este Windows não tem armazenamento reservado: nada a mudar"); return; }
            Core.Comando(id, "dism.exe", "/Online /Set-ReservedStorageState /State:Disabled /NoRestart", "/Online /Set-ReservedStorageState /State:Enabled /NoRestart", "armazenamento reservado desligado");
            if (!Core.Simular && Core.Codigo != 0) throw new Exception("o Windows não deixou agora (costuma ser atualização pendente); reinicie e tente de novo");
        }

        public static void TarefasTelemetria(string id)
        {
            foreach (var t in new[] {
                @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
                @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
                Win10 ? null : @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
                Win10 ? null : @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser Exp", // o nome novo, nos Windows 11 recentes
                @"\Microsoft\Windows\Application Experience\MareBackup",
                @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
                @"\Microsoft\Windows\Autochk\Proxy",
                @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
                @"\Microsoft\Windows\Feedback\Siuf\DmClient",
                @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload" }.Where(x => x != null))
                Core.DesligarTarefaSistema(id, t);
        }
        public static void Hibernacao(string id)
        {
            // já desligada: não registra (o desfazer ligaria a hibernação e criaria um hiberfil.sys de vários GB)
            string k, v;
            if (Core.RegGet("HKLM", @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", out k, out v) && v == "0") { Core.Log("   = hibernação já estava desligada"); return; }
            Core.Comando(id, "powercfg.exe", "/hibernate off", "/hibernate on", "Desligar hibernação (libera disco)");
        }

        // ===== CS2: aplica a config competitiva (autoexec) em quem tiver o jogo =====
        public static List<string> CS2CfgDirs()
        {
            var dirs = new List<string>(); var libs = new List<string>();
            string sp = An != null ? An.SteamPath : null;
            if (string.IsNullOrEmpty(sp)) try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) sp = k == null ? null : k.GetValue("SteamPath") as string; } catch { }
            string steam = string.IsNullOrEmpty(sp) ? null : sp.Replace('/', '\\');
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

        // a parte do app no autoexec fica entre estas marcas: o resto do arquivo é da pessoa
        const string CS2_INI = "// >>> Otimizador Gabriel", CS2_FIM = "// <<< Otimizador Gabriel", CS2_ANTIGO = "[Otimizador Gabriel] autoexec CS2 carregado";
        static string ConteudoCs2() { using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cs2_autoexec.cfg"))) { string c = r.ReadToEnd(); return An != null && CpuPequena(An) ? c.Replace("snd_mixahead 0.001", "snd_mixahead 0.02").Replace("snd_autodetect_latency true", "snd_autodetect_latency false") : c; } } // até 4 threads: 1 ms de folga no som faz ele estalar quando a CPU está no limite
        // tira do texto as linhas idênticas às do app; o que sobrar foi a pessoa que escreveu
        static string SemLinhasDoApp(string s, string conteudo)
        {
            var nossas = new HashSet<string>(conteudo.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0)) { CS2_INI, CS2_FIM,
                "fps_max_ui 180", "cq_netgraph_problem_show_auto true", "snd_autodetect_latency false", "snd_mixahead 0.005", "snd_mixahead 0.001", "snd_mixahead 0.02", "cl_playerspray_auto_apply 0", "host_writeconfig", "cl_net_buffer_ticks 0", "cl_predict_body_shot_fx 0", "cl_predict_head_shot_fx 0", "snd_spatialize_lerp 0.0", "r_drawtracers_firstperson 1", "cl_predict_kill_ragdolls 0", "cl_predict_kill_ragdolls 1" }; // linhas de versões anteriores
            string r = string.Join("\n", s.Split('\n').Where(x => !nossas.Contains(x.Trim())));
            return r.Trim().Length == 0 ? "" : r.TrimStart('\r', '\n');
        }
        // só o que é da pessoa. guardado = o original que a versão antiga (até a 5.7.1) tirou do lugar ao trocar o arquivo inteiro
        internal static string ParteDaPessoaCs2(string s, string guardado)
        {
            string c = ConteudoCs2();
            s = Regex.Replace(s, @"(^|\r?\n)// >>> Otimizador Gabriel[\s\S]*?// <<< Otimizador Gabriel(\r?\n)?", m => m.Index > 0 && m.Index + m.Length < s.Length ? "\r\n" : ""); // a pessoa escreveu depois: não cola uma linha na outra
            int i = s.IndexOf(CS2_INI, StringComparison.Ordinal);
            if (i >= 0) return s.Substring(0, i) + SemLinhasDoApp(s.Substring(i), c); // a marca do fim foi apagada
            if (!s.Contains(CS2_ANTIGO) && !s.Contains("Frametime Config (Otimizador Gabriel)")) return s;
            string sobra = SemLinhasDoApp(s, c), dela = guardado == null ? "" : ParteDaPessoaCs2(guardado, null);
            return sobra.Length == 0 ? dela : dela.Length == 0 ? sobra : dela.TrimEnd('\r', '\n') + "\r\n" + sobra;
        }
        // ---- o CS2 guarda quase tudo o que o autoexec muda na config de cada conta: sem devolver isso, desligar o cartão não mudava nada
        static string ArqValoresCs2 { get { return Path.Combine(Core.Base, "cs2_valores.json"); } }
        static List<string> ConfigsCs2()
        {
            string sp = An != null ? An.SteamPath : null; if (string.IsNullOrEmpty(sp)) try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) sp = k == null ? null : k.GetValue("SteamPath") as string; } catch { }
            var r = new List<string>(); if (string.IsNullOrEmpty(sp)) return r;
            try { foreach (var u in Directory.GetDirectories(Path.Combine(sp.Replace('/', '\\'), "userdata"))) { string f = Path.Combine(u, @"730\local\cfg\cs2_machine_convars.vcfg"); if (File.Exists(f)) r.Add(f); } } catch { }
            return r;
        }
        internal static Dictionary<string, string> CvarsCs2(string s)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(s ?? "", @"(?m)^[ \t]*""?(\w+)""?[ \t]+""?([^""\s;/]+)""?")) if (!Regex.IsMatch(m.Groups[1].Value, "(?i)^(echo|exec|bind|alias|unbind)$")) r[m.Groups[1].Value] = m.Groups[2].Value;
            return r;
        }
        static Regex LinhaCs2(string nome) { return new Regex("(?im)^([ \\t]*\"" + Regex.Escape(nome) + "\"[ \\t]+\")([^\"\\r\\n]*)(\")"); }
        static bool MesmoCvar(string a, string b)
        {
            Func<string, string> n = x => { x = (x ?? "").Trim().ToLowerInvariant(); if (x == "true") return "1"; if (x == "false") return "0"; double v; return double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) : x; };
            return n(a) == n(b);
        }
        internal static void GuardarValoresCs2(List<string> arquivos, Dictionary<string, string> nossos)
        {
            if (Core.Simular) return; var t = new Dictionary<string, Dictionary<string, string>>(); t["__app"] = nossos;
            foreach (var f in arquivos) try { string s = File.ReadAllText(f); var d = new Dictionary<string, string>(); foreach (var n in nossos.Keys) { var m = LinhaCs2(n).Match(s); if (m.Success) d[n] = m.Groups[2].Value; } t[f] = d; } catch (Exception e) { Core.Log("   aviso: CS2: " + e.Message); }
            Core.GravarSeguro(ArqValoresCs2, Core.Json.Serialize(t));
        }
        // só volta o que ainda está com o valor do app; o que a pessoa mudou depois, ou escreveu no autoexec dela, fica
        internal static bool VoltarValoresCs2(Dictionary<string, string> dela)
        {
            if (!File.Exists(ArqValoresCs2)) return true;
            if (Process.GetProcessesByName("cs2").Length > 0) { Core.Log("   o CS2 está aberto: feche o jogo e tente de novo (ele regrava a config ao sair)"); return false; }
            var t = Core.LerJson<Dictionary<string, Dictionary<string, string>>>(ArqValoresCs2); Dictionary<string, string> app; int n = 0;
            if (t != null && t.TryGetValue("__app", out app))
                foreach (var par in t.Where(x => x.Key != "__app" && File.Exists(x.Key)))
                {
                    Encoding enc; string s = ConfigJogos.Ler(par.Key, out enc), o = s;
                    foreach (var v in par.Value)
                    {
                        string a; if (dela.ContainsKey(v.Key) || !app.TryGetValue(v.Key, out a) || MesmoCvar(a, v.Value)) continue; string volta = v.Value;
                        s = LinhaCs2(v.Key).Replace(s, m => { if (!MesmoCvar(m.Groups[2].Value, a)) return m.Value; n++; return m.Groups[1].Value + volta + m.Groups[3].Value; });
                    }
                    if (s != o) ConfigJogos.Gravar(par.Key, s, enc);
                }
            if (n > 0) Core.Log("   CS2: " + n + (n == 1 ? " valor que o jogo tinha guardado voltou ao que era" : " valores que o jogo tinha guardado voltaram ao que eram"));
            File.Delete(ArqValoresCs2); return true;
        }

        // até a 5.9.9 o autoexec ia com 1 ms de folga no som também em processador pequeno, e ele estalava
        internal static void RenovarCs2()
        {
            if (Core.Simular || An == null) return;
            foreach (var m in Core.Backup.Where(x => x.Tipo == "arquivo" && x.Nome == "cs2cfg").ToList())
                try
                {
                    if (!File.Exists(m.Alvo)) continue;
                    Encoding enc; string s = ConfigJogos.Ler(m.Alvo, out enc); int i = s.IndexOf(CS2_INI, StringComparison.Ordinal); if (i < 0) continue;
                    int fim = s.IndexOf(CS2_FIM, i, StringComparison.Ordinal); if (fim < 0) fim = s.Length; // depois da marca do fim é da pessoa
                    string bloco = s.Substring(i, fim - i).Replace("cl_predict_kill_ragdolls 0", "cl_predict_kill_ragdolls 1"); // com 0 o corpo só caía depois da resposta do servidor
                    bloco = Regex.Replace(bloco, @"(?m)^(cl_net_buffer_ticks 0|cl_predict_body_shot_fx 0|cl_predict_head_shot_fx 0|snd_spatialize_lerp 0\.0|r_drawtracers_firstperson 1)[ \t]*\r?\n", ""); // são o padrão do jogo: aqui só desfaziam, a cada abertura, o que a pessoa escolheu no menu
                    if (CpuPequena(An)) bloco = bloco.Replace("snd_mixahead 0.001", "snd_mixahead 0.02").Replace("snd_autodetect_latency true", "snd_autodetect_latency false");
                    string novo = s.Substring(0, i) + bloco + s.Substring(fim);
                    if (novo != s) { File.WriteAllText(m.Alvo, novo, enc); Core.Log("CS2: a parte do app no autoexec foi atualizada"); }
                }
                catch (Exception e) { Core.Log("aviso: CS2: " + e.Message); }
        }
        internal static bool DesfazerCs2(Mudanca m)
        {
            if (!File.Exists(m.Alvo))
            {
                if (Core.DiscoAusente(m.Alvo)) throw new Exception("o disco do CS2 não está ligado");
                return VoltarValoresCs2(new Dictionary<string, string>()); // a pessoa apagou: não recria
            }
            Encoding enc, e2; string s = ConfigJogos.Ler(m.Alvo, out enc), g = !string.IsNullOrEmpty(m.Antes) && File.Exists(m.Antes) ? ConfigJogos.Ler(m.Antes, out e2) : null;
            string r = ParteDaPessoaCs2(s, g); if (!VoltarValoresCs2(CvarsCs2(r))) return false;
            if (!m.Existia && r.Trim().Length == 0) File.Delete(m.Alvo); else if (r != s) File.WriteAllText(m.Alvo, r, enc);
            // a cópia só sai quando o arquivo voltou igual a ela; senão fica guardada
            if (g != null && r == g) try { File.Delete(m.Antes); } catch { }
            return true;
        }

        public static void ConfigCS2(string id)
        {
            string conteudo = "";
            try { conteudo = ConteudoCs2(); }
            catch (Exception e) { throw new Exception("não deu para ler a config do CS2 que vem no app: " + e.Message); }
            int certos = 0, errados = 0; string motivo = "";
            // primeira vez: guarda o que cada conta tinha. Quem já usava o cartão tem os valores do app lá, e eles não são o original
            if (!Core.Simular && !Core.Backup.Any(m => m.Tipo == "arquivo" && m.Nome == "cs2cfg") && !File.Exists(ArqValoresCs2)) GuardarValoresCs2(ConfigsCs2(), CvarsCs2(conteudo));
            foreach (var cfg in CS2CfgDirs())
            {
                string ae = Path.Combine(cfg, "autoexec.cfg");
                bool existia = File.Exists(ae);
                string bk = null;
                bool pendente = Core.Backup.Any(m => m.Tipo == "arquivo" && m.Alvo == ae);
                if (existia)
                {
                    bk = Path.Combine(Core.Base, "cs2_autoexec_orig_" + Math.Abs(cfg.ToLowerInvariant().GetHashCode()) + ".cfg");
                    if (!Core.Simular && (!pendente || !File.Exists(bk)))
                        try { File.Copy(ae, bk, true); }
                        catch (Exception e) { Core.Log("   CS2: não deu para guardar o autoexec original (" + e.Message + "); essa pasta foi pulada."); errados++; motivo = e.Message; continue; }
                }
                bool primeira = Core.Find("arquivo", ae, "cs2cfg") == null;
                Core.Registrar(new Mudanca { Item = id, Tipo = "arquivo", Alvo = ae, Nome = "cs2cfg", Antes = bk, Existia = existia });
                if (Core.Simular) { Core.Log("   [simulação] escreveria autoexec.cfg em " + cfg); continue; }
                try
                {
                    Encoding enc = new UTF8Encoding(false), e2;
                    string dela = !existia ? "" : ParteDaPessoaCs2(ConfigJogos.Ler(ae, out enc), pendente && File.Exists(bk) ? ConfigJogos.Ler(bk, out e2) : null);
                    // o que a pessoa já decidiu no autoexec dela vale: a parte do app vem depois e passaria por cima
                    var meus = CvarsCs2(dela); string bloco = string.Join("\n", conteudo.Trim().Split('\n').Where(l => { var c = CvarsCs2(l); return c.Count == 0 || !meus.ContainsKey(c.Keys.First()); }));
                    if (meus.Count > 0 && bloco.Length != conteudo.Trim().Length) Core.Log("   CS2: o que você já tinha definido no seu autoexec ficou como estava");
                    File.WriteAllText(ae, dela + "\r\n" + CS2_INI + "\r\n" + bloco.Trim() + "\r\n" + CS2_FIM + "\r\n", enc); Core.Log("   CS2 autoexec aplicado: " + ae + (existia ? " (o seu continua no arquivo)" : "")); certos++;
                }
                catch (Exception e) { Core.Log("   ERRO ao escrever autoexec: " + e.Message); errados++; motivo = e.Message; if (primeira && File.Exists(ae) == existia) { Core.Backup.Remove(Core.Find("arquivo", ae, "cs2cfg")); Core.SalvarBackup(); } }
            }
            if (errados > 0 && certos == 0) throw new Exception("não deu para gravar a config do CS2: " + motivo);
            if (errados > 0) Parcial = PARCIAL + "uma das pastas do CS2 não deixou gravar (" + motivo + ")";
            Core.Log("   dica: se não carregar sozinho, adicione  +exec autoexec  nas opções de inicialização do CS2 na Steam.");
        }
    }

    // ===================================================================== valer na hora
    // Mouse, teclado, menus e animações: o Windows só relê esses valores do registro ao entrar na conta. Aqui ele recebe o valor novo na hora.
    static class Vivo
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiV(uint a, uint u, int[] v, uint f);
        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiP(uint a, uint u, IntPtr v, uint f);
        static int N(string p, string n, int pad) { int v; using (var k = Registry.CurrentUser.OpenSubKey(p)) return k != null && int.TryParse(Convert.ToString(k.GetValue(n)), out v) ? v : pad; }
        // lê do registro o que está valendo: serve para ligar e para desligar. 2 = avisa os programas abertos, sem gravar nada
        public static void Empurrar(string id)
        {
            if (Core.Simular) return;
            const string M = @"Control Panel\Mouse", D = @"Control Panel\Desktop", T = @"Control Panel\Keyboard", A = @"Control Panel\Accessibility\";
            try
            {
                switch (id)
                {
                    case "mouse": SpiV(0x0004, 0, new[] { N(M, "MouseThreshold1", 6), N(M, "MouseThreshold2", 10), N(M, "MouseSpeed", 1) }, 2); break;
                    case "teclado": SpiP(0x0017, (uint)N(T, "KeyboardDelay", 1), IntPtr.Zero, 2); SpiP(0x000B, (uint)N(T, "KeyboardSpeed", 31), IntPtr.Zero, 2); break;
                    case "menurapido": SpiP(0x006B, (uint)N(D, "MenuShowDelay", 400), IntPtr.Zero, 2); break;
                    case "acessibilidade":
                        SpiV(0x003B, 8, new[] { 8, N(A + "StickyKeys", "Flags", 510) }, 2); SpiV(0x0035, 8, new[] { 8, N(A + "ToggleKeys", "Flags", 62) }, 2);
                        const string K = A + "Keyboard Response"; // FILTERKEYS: tamanho, flags e os quatro tempos
                        SpiV(0x0033, 24, new[] { 24, N(K, "Flags", 126), N(K, "DelayBeforeAcceptance", 1000), N(K, "AutoRepeatDelay", 1000), N(K, "AutoRepeatRate", 500), N(K, "BounceTime", 0) }, 2);
                        break;
                    case "visual": case "visualperf":
                        SpiV(0x0049, 8, new[] { 8, N(D + @"\WindowMetrics", "MinAnimate", 1) }, 2);
                        SpiP(0x0025, (uint)N(D, "DragFullWindows", 1), IntPtr.Zero, 2);
                        byte[] up; using (var k = Registry.CurrentUser.OpenSubKey(D)) up = k == null ? null : k.GetValue("UserPreferencesMask") as byte[];
                        if (id == "visualperf" && up != null && up.Length >= 5) // cada bit da máscara tem o seu código: menus, listas, dicas, sombra das janelas e animações
                            foreach (int b in new[] { 1, 2, 3, 9, 10, 11, 18, 33 }) SpiP((uint)(0x1001 + 2 * b), 0, new IntPtr((up[b / 8] >> (b % 8)) & 1), 2);
                        break;
                }
            }
            catch (Exception e) { Core.Log("   aviso: vale só depois de sair e entrar na conta (" + e.Message + ")"); }
        }
    }

    // ===================================================================== desfazer e guardião
    public static class Reverter
    {
        public static int UltimasFalhas; // do último "Desfazer tudo"
        // volta UMA mudança ao valor original. Devolve false se não deu para confirmar que voltou:
        // nesse caso o valor original continua no backup (dá para tentar de novo depois).
        const string OK = "<<DESFEITO_OK>>";
        public static bool TarefaExiste(string nome) { Core.Run("schtasks.exe", "/Query /TN \"" + nome + "\"", 10000); return Core.Codigo == 0; }

        // prioridade por jogo: cada executável ganha uma chave própria; ao desfazer, ela sai se não sobrou nada dentro
        // texto de opções do DirectX sem o que o app pôs: cada opção que ainda está como o app deixou volta ao valor original (ou sai)
        internal static string OpcoesDx(string hoje, string doApp, string original)
        {
            string r = hoje ?? "";
            foreach (string c in new[] { "SwapEffectUpgradeEnable", "VRROptimizeEnable", "GpuPreference" })
            {
                Func<string, string> valor = s => { var x = Regex.Match(s ?? "", "(?:^|;)" + c + "=(\\d+)"); return x.Success ? x.Groups[1].Value : null; };
                string app = valor(doApp), era = valor(original); if (app == null || app == era || valor(r) != app) continue;
                r = era != null ? Regex.Replace(r, "(^|;)" + c + "=\\d+", "${1}" + c + "=" + era) : Regex.Replace(r, "(^|;)" + c + "=\\d+;?", "$1");
            }
            return r;
        }
        static void SemChaveVazia(string h, string p)
        {
            const string RAIZ = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\";
            try
            {
                while (p.StartsWith(RAIZ, StringComparison.OrdinalIgnoreCase) && p.Length > RAIZ.Length)
                {
                    using (var k = Core.Root(h).OpenSubKey(p)) if (k != null && (k.ValueCount > 0 || k.SubKeyCount > 0)) return;
                    Core.Root(h).DeleteSubKey(p, false);
                    p = p.Substring(0, p.LastIndexOf('\\'));
                }
            }
            catch { } // chave vazia não faz diferença para o Windows
        }

        // a placa de rede só aplica ao reiniciar: uma vez no fim, e não uma queda de internet por opção
        static readonly HashSet<string> nicsReiniciar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void ReiniciarNics()
        {
            foreach (var n in nicsReiniciar) Core.PS("Restart-NetAdapter -Name '" + n + "' -Confirm:$false", 60000);
            nicsReiniciar.Clear();
        }
        public static bool Desfazer(Mudanca m)
        {
            if (!Core.DeOutra(m)) return DesfazerAqui(m);
            bool? r = Core.NaConta(m, () => DesfazerAqui(m)); if (r != null) return r.Value;
            string nome = Core.NomeDaConta(m.Conta);
            if (nome == null) { Core.Log("   " + m.Nome + " era de uma conta que não existe mais neste PC"); return true; }
            Core.Log("   " + m.Nome + " é da conta " + nome + ": entre nela, abra o app e desligue por lá"); OutraConta = nome; return false;
        }
        internal static string OutraConta; // conta em que falta desfazer alguma coisa
        static bool DesfazerAqui(Mudanca m)
        {
            switch (m.Tipo)
            {
                case "reg":
                    string h = m.Alvo.Substring(0, 4), p = m.Alvo.Substring(5), ka, va;
                    bool exA = Core.RegGet(h, p, m.Nome, out ka, out va);
                    if (exA == m.Existia && (!exA || (ka == m.Kind && va == m.Antes))) { if (!exA) SemChaveVazia(h, p); return true; } // já está como era antes (ex.: o Windows nem deixou mudar)
                    if (m.DaPessoa && exA && !MesmoValor(ka, va, m.Depois)) { Core.Log("   " + m.Nome + " foi mudado fora do app: fica como está"); return true; }
                    if (exA && p.EndsWith("UserGpuPreferences", StringComparison.OrdinalIgnoreCase))
                    {
                        // "k=v;k=v;": volta só o que o app pôs; HDR Automático e o resto que a pessoa ligou depois ficam
                        string volta = OpcoesDx(va, m.Depois, m.Antes);
                        if (volta == va) { Core.Log("   " + m.Nome + " foi mudado fora do app: fica como está"); return true; }
                        if (volta.Trim(';', ' ') == "" && !m.Existia) Core.RegDelete(h, p, m.Nome); else Core.RegSetRaw(h, p, m.Nome, ka, volta);
                        return true;
                    }
                    if (p == ConfigJogos.VALHEIM)
                    {
                        if (!exA || !MesmoValor(ka, va, m.Depois)) return true; // mudado depois no menu do jogo: fica como a pessoa deixou
                        if (Process.GetProcessesByName("valheim").Length > 0) { Core.Log("   Valheim está aberto: feche o jogo e desligue de novo"); return false; }
                    }
                    if (m.Existia) Core.RegSetRaw(h, p, m.Nome, m.Kind, m.Antes); else { Core.RegDelete(h, p, m.Nome); SemChaveVazia(h, p); }
                    return true; // erro no registro vira exceção
                case "power_ativo":
                    if (string.IsNullOrEmpty(m.Antes)) return true;
                    if (m.DaPessoa && !Core.Run("powercfg.exe", "/getactivescheme", 10000).ToLowerInvariant().Contains((m.Depois ?? "?").ToLowerInvariant())) return true; // a pessoa escolheu outro plano depois
                    Core.Run("powercfg.exe", "-setactive " + m.Antes, 10000);
                    if (Core.Codigo != 0) { Core.Log("   o plano de energia antigo não existe mais: fica o Equilibrado do Windows"); Core.Run("powercfg.exe", "-setactive 381b4222-f694-41f0-9685-ff5bb260df2e", 10000); }
                    return Core.Codigo == 0;
                case "power_criado":
                    // o Windows não exclui o plano ativo: reativa o plano original antes
                    var pa = Core.Backup.FirstOrDefault(x => x.Tipo == "power_ativo");
                    if ((pa == null || string.IsNullOrEmpty(pa.Antes) || pa.Antes.Equals(m.Alvo, StringComparison.OrdinalIgnoreCase)) && Core.Run("powercfg.exe", "/getactivescheme", 10000).ToLowerInvariant().Contains(m.Alvo.ToLowerInvariant())) Core.Run("powercfg.exe", "-setactive 381b4222-f694-41f0-9685-ff5bb260df2e", 10000); // sem original que preste: o Equilibrado do Windows
                    if (pa != null && !string.IsNullOrEmpty(pa.Antes) && Core.Run("powercfg.exe", "/getactivescheme", 10000).ToLowerInvariant().Contains(m.Alvo.ToLowerInvariant())) { Core.Run("powercfg.exe", "-setactive " + pa.Antes, 10000); if (Core.Codigo != 0) Core.Run("powercfg.exe", "-setactive 381b4222-f694-41f0-9685-ff5bb260df2e", 10000); }
                    Core.Run("powercfg.exe", "-delete " + m.Alvo, 10000);
                    if (Core.Codigo == 0) return true;
                    return !Core.Run("powercfg.exe", "/list", 10000).ToLowerInvariant().Contains(m.Alvo.ToLowerInvariant()); // já não existe = ok
                case "bcd":
                    if (m.DaPessoa && !string.Equals(Core.BcdGet(m.Nome), m.Depois, StringComparison.OrdinalIgnoreCase)) return true;
                    Core.Run("bcdedit.exe", m.Existia ? "/set {current} " + m.Nome + " " + m.Antes : "/deletevalue {current} " + m.Nome, 15000);
                    return Core.Codigo == 0 || !m.Existia; // apagar um valor que já não existe também é "voltou"
                case "nic":
                    m.Alvo = NomeDaRede(m);
                    string nn = m.Alvo.Replace("'", "''");
                    string rn = Core.PS("if (-not (Get-NetAdapter -Name '" + nn + "' -ErrorAction SilentlyContinue)) { 'SEMPLACA'; exit }; Get-NetAdapterAdvancedProperty -Name '" + nn + "' -AllProperties -ErrorAction Stop | Where-Object { $_.RegistryKeyword -eq '" + m.Nome + "' } | " + (string.IsNullOrEmpty(m.Antes) ? "ForEach-Object { Reset-NetAdapterAdvancedProperty -Name '" + nn + "' -DisplayName $_.DisplayName -NoRestart -ErrorAction Stop }" : "Set-NetAdapterAdvancedProperty -RegistryValue '" + m.Antes + "' -NoRestart -ErrorAction Stop") + "; '" + OK + "'", 60000);
                    if (rn.Contains("SEMPLACA") && PlacaDesligada(m)) { Core.Log("   a placa de rede " + m.Alvo + " está desconectada: o original voltou direto no registro dela"); return true; }
                    if (rn.Contains("SEMPLACA")) { Core.Log("   a placa de rede " + m.Alvo + " não está mais neste PC"); return true; }
                    if (rn.Contains(OK)) nicsReiniciar.Add(nn);
                    return rn.Contains(OK);
                case "tcp":
                    Core.Run("netsh.exe", "int tcp set global " + m.Nome + "=" + (string.IsNullOrEmpty(m.Antes) ? (m.Nome == "autotuninglevel" ? "normal" : "default") : m.Antes == "allowed" ? "default" : m.Antes), 15000); return Core.Codigo == 0;
                case "mmagent":
                    if (m.Antes != "True") return true;
                    // o MMAgent só aceita mudança com o SysMain rodando: liga ele um instante se precisar
                    return Core.PS("$s = Get-Service SysMain -ErrorAction SilentlyContinue; $parado = $s -and $s.Status -ne 'Running'; $tipo = if ($s) { [string]$s.StartType } else { 'Manual' }; if ($parado) { Set-Service SysMain -StartupType Manual -ErrorAction SilentlyContinue; Start-Service SysMain -ErrorAction SilentlyContinue }; " +
                        "Enable-MMAgent -" + m.Nome + " -ErrorAction Stop; if ($parado) { Stop-Service SysMain -Force -ErrorAction SilentlyContinue; Set-Service SysMain -StartupType $tipo -ErrorAction SilentlyContinue }; if ((Get-MMAgent)." + m.Nome + ") { '" + OK + "' }", 60000).Contains(OK);
                case "drs":
                    if (m.Kind == GSYNC_FORA) return true; // o guardião já devolveu, quando o G-SYNC foi desligado
                    if (!File.Exists(Core.Tool("REI_NvDrs.exe"))) return false;
                    if (m.DaPessoa) { string na = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + m.Nome, 20000); var mm = Regex.Match(na, @"=(0x[0-9A-Fa-f]+|PADRAO_DO_DRIVER)"); if (mm.Success && Num(mm.Groups[1].Value) != Num(m.Depois)) return true; } // mudado no painel depois: fica como a pessoa deixou
                    if (m.Antes != null && m.Antes.StartsWith("0x")) Core.Run(Core.Tool("REI_NvDrs.exe"), "ensure " + m.Nome + "=" + m.Antes, 20000);
                    else if (m.Antes == "PADRAO_DO_DRIVER") Core.Run(Core.Tool("REI_NvDrs.exe"), "reset " + m.Nome, 20000); // não estava definido: volta ao padrão do driver
                    else return true; // registro antigo sem valor lido: não há para onde voltar
                    return Core.Codigo == 0;
                case "qos":
                    // compara sem pontuação: versões antigas criavam a regra do "jogo específico" com o nome do exe com ponto (cs2.exe) e guardavam sem (cs2exe)
                    return Core.PS("Get-NetQosPolicy -ErrorAction SilentlyContinue | Where-Object { ($_.Name -replace '[^a-zA-Z0-9_]','') -eq ('" + m.Alvo + "' -replace '[^a-zA-Z0-9_]','') } | Remove-NetQosPolicy -Confirm:$false -ErrorAction Stop; '" + OK + "'", 30000).Contains(OK);
                case "comando":
                    if (string.IsNullOrEmpty(m.Antes)) return true;
                    if (m.Nome == Jogos.MODO_NOME && Jogos.NaBateria()) { Core.Log("   ligue o notebook na tomada e desligue a opção de novo: o modo de energia da tomada só volta com o notebook ligado nela"); return false; }
                    if (m.Nome == "desinstalar o MSI Afterburner" || m.Nome == "desinstalar o RivaTuner") { Afterburner.FabricaAgora(); Afterburner.Fechar(); }
                    Core.Run(m.Alvo, m.Antes, Core.Prazo(m.Alvo)); if (Core.Codigo == 0) return true;
                    if (m.Nome == "menu de contexto clássico") using (var mc = Registry.CurrentUser.OpenSubKey(Otim.MENU_CLASSICO)) return mc == null; // a pessoa já tinha tirado
                    // jogo desinstalado ou que mudou de pasta (o Roblox muda a cada versão): o powercfg dá erro, mas não há nada para voltar
                    var pt = Regex.Match(m.Antes, "^/powerthrottling reset /path \"([^\"]+)\"");
                    return pt.Success && !File.Exists(pt.Groups[1].Value) && !Core.DiscoAusente(pt.Groups[1].Value);
                case "schtask_off":
                    Core.Run("schtasks.exe", "/Change /TN \"" + m.Alvo + "\" /ENABLE", 10000);
                    return Core.Codigo == 0 || !TarefaExiste(m.Alvo); // a tarefa sumiu (atualização do Windows): nada a voltar
                case "arquivo":
                    if ((m.Nome ?? "").StartsWith("jogo:")) return ConfigJogos.Voltar(m, new List<string>());
                    if (m.Nome == "cs2cfg") return Otim.DesfazerCs2(m);
                    if (m.Nome == "discord" && !Directory.Exists(Path.GetDirectoryName(m.Alvo)) && !Core.DiscoAusente(m.Alvo)) return true; // o Discord foi desinstalado
                    if (m.Nome == "discord") { Otim.DiscordDesfazer(m); return true; }
                    if (!string.IsNullOrEmpty(m.Antes) && File.Exists(m.Antes))
                    {
                        File.Copy(m.Antes, m.Alvo, true);
                        try { File.Delete(m.Antes); } catch { } // a cópia do original já foi usada: a próxima vez guarda uma nova
                    }
                    else if (string.IsNullOrEmpty(m.Antes) && !m.Existia) { if (File.Exists(m.Alvo)) File.Delete(m.Alvo); } // não havia original: remove o que criamos
                    else Core.Log("   aviso: a cópia do original de " + m.Alvo + " não existe mais; o arquivo ficou como está.");
                    return true; // erro de arquivo vira exceção
                case "compactado":
                    return Compactar.Desfazer(m);
                case "radeon":
                    return Radeon.Desfazer(m);
                case "citizen":
                    return FiveM.Desfazer(m);
                case "fivemvisao":
                    return FiveM.DesfazerVisao(m);
                case "mcperfil":
                    return Minecraft.Desfazer(m);
                case "tela":
                    return Tela.Desfazer(m);
                case "ini":
                    bool ok = Afterburner.DesfazerIni(m);
                    Afterburner.ReabrirDepois();
                    return ok;
                case "tarefa":
                    if (m.Alvo == "OtimizadorGabriel_GameTuner") Core.FecharResidente("REI_GameTuner"); // sai com educação: solta o freio dos programas e reabre o HWiNFO
                    Core.Run("schtasks.exe", "/End /TN \"" + m.Alvo + "\"", 10000);
                    if (m.Existia && m.Antes != null && File.Exists(m.Antes)) { Core.Run("schtasks.exe", "/Create /F /TN \"" + m.Alvo + "\" /XML \"" + m.Antes + "\"", 20000); return Core.Codigo == 0; }
                    Core.Run("schtasks.exe", "/Delete /F /TN \"" + m.Alvo + "\"", 10000);
                    return Core.Codigo == 0 || !TarefaExiste(m.Alvo);
            }
            return true;
        }

        // desfaz SÓ uma otimização. Valor dividido com outra otimização ainda ativa fica como está (passa a ser dela).
        // devolve quantas mudanças NÃO voltaram (essas continuam no backup)
        public static int Item(string id)
        {
            Core.CarregarBackup();
            int falhas = 0;
            for (int i = Core.Backup.Count - 1; i >= 0; i--)
            {
                var m = Core.Backup[i];
                bool arqJogo = m.Tipo == "arquivo" && (m.Nome ?? "").StartsWith("jogo:") && !Core.Simular;
                if (m.Item != id)
                {
                    if (m.Tambem == null || !m.Tambem.Remove(id) || !arqJogo) continue;
                    bool fez; try { fez = ConfigJogos.Refazer(m); } catch (Exception e) { Core.Log("   ERRO ao refazer " + m.Nome + ": " + e.Message); fez = false; }
                    if (!fez) { m.Tambem.Add(id); falhas++; }
                    continue;
                }
                if (m.Tambem != null && m.Tambem.Count > 0)
                {
                    string era = m.Item; m.Item = m.Tambem[0]; m.Tambem.RemoveAt(0);
                    if (!arqJogo) continue;
                    bool fez; try { fez = ConfigJogos.Refazer(m); } catch (Exception e) { Core.Log("   ERRO ao refazer " + m.Nome + ": " + e.Message); fez = false; }
                    if (!fez) { m.Tambem.Insert(0, m.Item); m.Item = era; falhas++; }
                    continue;
                }
                bool ok;
                try { ok = Core.Simular || Desfazer(m); }
                catch (Exception e) { Core.Log("   ERRO ao desfazer " + m.Nome + ": " + e.Message); ok = false; }
                if (ok) { Core.Log("   desfeito: " + m.Nome); Core.Backup.RemoveAt(i); }
                else { falhas++; Core.Log("   NÃO voltou: " + m.Tipo + " " + m.Nome + " (o valor original continua guardado no backup)"); }
            }
            Core.SalvarBackup(); ReiniciarNics();
            return falhas;
        }

        public static void Tudo()
        {
            Core.CarregarBackup();
            Core.Log("=== DESFAZENDO " + Core.Backup.Count + (Core.Backup.Count == 1 ? " mudança" : " mudanças") + " ===");
            Core.FecharResidente("REI_GameTuner"); // antes de tudo: com ele vivo, o perfil da NVIDIA desfeito pareceria apagado e voltaria
            PcFraco.GtaLimiteFora(); if (Clipes.Cfg.Ligado) Clipes.Desligar(); SegundoPlano.Desligar("original");
            var falhas = new List<Mudanca>();
            for (int i = Core.Backup.Count - 1; i >= 0; i--)
            {
                var m = Core.Backup[i];
                bool ok;
                try { ok = Desfazer(m); }
                catch (Exception e) { Core.Log("   ERRO ao desfazer " + m.Tipo + " " + m.Nome + ": " + e.Message); ok = false; }
                if (ok) Core.Log("   desfeito: " + m.Tipo + " " + m.Nome);
                else { falhas.Insert(0, m); Core.Log("   NÃO voltou: " + m.Tipo + " " + m.Nome + " (continua no backup)"); }
            }
            ReiniciarNics();
            foreach (var n in new[] { "REI_GameTuner", "REI_Timer05" }) Core.FecharResidente(n);
            if (Otim.Est != null && Otim.Est.Pendentes.Count > 0) { Otim.Est.Pendentes.Clear(); Core.SalvarEstado(Otim.Est); }
            Core.Run("schtasks.exe", "/Delete /F /TN OtimizadorGabriel_Continuar", 10000); // não entra no backup: sem isto o app abriria sozinho no próximo logon
            string bf = Path.Combine(Core.Base, "backup.json");
            if (File.Exists(bf)) File.Move(bf, Path.Combine(Core.Base, "backup_desfeito_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json"));
            foreach (var f in new[] { bf + ".bak", bf + ".tmp" }) try { File.Delete(f); } catch { }
            if (falhas.Count == 0 && (File.Exists(bf + ".bak") || File.Exists(bf + ".tmp"))) Core.GravarSeguro(bf, "[]"); // cópia presa: vazio no lugar, senão o backup de antes voltaria sozinho
            // o que não voltou fica no backup, ligado ao item, para tentar de novo
            Core.Backup = falhas;
            if (falhas.Count > 0) Core.SalvarBackup();
            var est = Core.CarregarEstado(); est.Fase = "inicio"; est.TesteBoot = null; est.TesteRemovido = false; est.Data = null; est.Falhas.Clear(); est.Caca = null; if (falhas.Count == 0) { est.SistemaPrimeiro.Clear(); est.JogoPrimeiro.Clear(); est.PrimeiroJogo = est.PrimeiroData = est.PrimeiroPc = null; est.Travou = false; } // o ANTES guardado era do PC otimizado: a próxima otimização mede de novo
            est.Ativos = falhas.Select(m => m.Item).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
            Core.SalvarEstado(est);
            if (Otim.Est != null) Otim.Est.Ativos = est.Ativos;
            Core.Log(falhas.Count == 0 ? "=== Tudo desfeito. Reinicie o PC para concluir. ===" : "=== Desfeito, menos " + falhas.Count + (falhas.Count == 1 ? " mudança que não voltou (continua" : " mudanças que não voltaram (continuam") + " no backup; tente de novo depois de reiniciar). ===");
            UltimasFalhas = falhas.Count;
        }

        // adaptador USB ou de dock fora do PC: o Windows guarda o nome e os ajustes dele no registro, e é de lá que ele lê quando volta
        // a conexão pode ter sido renomeada depois: o código da placa não muda
        static string NomeDaRede(Mudanca m)
        {
            if (string.IsNullOrEmpty(m.Kind) || !m.Kind.StartsWith("{")) return m.Alvo;
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}\" + m.Kind + @"\Connection")) return (k == null ? null : k.GetValue("Name") as string) ?? m.Alvo; } catch { return m.Alvo; }
        }
        static bool PlacaDesligada(Mudanca m)
        {
            const string CLASSE = "{4D36E972-E325-11CE-BFC1-08002BE10318}";
            try
            {
                string guid = null;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Network\" + CLASSE))
                    if (k != null) foreach (var n in k.GetSubKeyNames().Where(x => x.StartsWith("{")))
                        using (var c = k.OpenSubKey(n + @"\Connection")) if (c != null && string.Equals(c.GetValue("Name") as string, m.Alvo, StringComparison.OrdinalIgnoreCase)) { guid = n; break; }
                if (guid == null) return false;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + CLASSE))
                    foreach (var n in k.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                        using (var c = k.OpenSubKey(n))
                        {
                            if (c == null || !guid.Equals(c.GetValue("NetCfgInstanceId") as string, StringComparison.OrdinalIgnoreCase)) continue;
                            string agora = c.GetValue(m.Nome) as string;
                            if (agora != null && agora == m.Depois && !string.IsNullOrEmpty(m.Antes)) using (var w = k.OpenSubKey(n, true)) w.SetValue(m.Nome, m.Antes, RegistryValueKind.String);
                            return true;
                        }
            }
            catch (Exception e) { Core.Log("   aviso: " + e.Message); }
            return false;
        }

        // DWORD gravado como 4294967295 volta do registro como -1: compara pelo número, não pelo texto
        public static bool MesmoValor(string kind, string atual, string desejado)
        {
            if (atual == desejado) return true;
            long a, b;
            if ((kind == "DWord" || kind == "QWord") && long.TryParse(atual, out a) && long.TryParse(desejado, out b))
                return kind == "DWord" ? (uint)a == (uint)b : a == b;
            return false;
        }

        internal static int ESPERA_VOLTAS = 40, ESPERA_MS = 15000; // 10 min (o teste encurta)

        // o arquivo de onde este guardião abriu foi trocado por uma versão mais nova enquanto ele esperava a janela fechar
        static bool VersaoTrocada()
        {
            try { string eu = Assembly.GetExecutingAssembly().Location; if (string.IsNullOrEmpty(eu) || !File.Exists(eu)) return false; var v = FileVersionInfo.GetVersionInfo(eu); return new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart) > Assembly.GetExecutingAssembly().GetName().Version; }
            catch { return false; }
        }
        public static void Guardiao()
        {
            if (Core.Simular) { Core.Log("guardião: em simulação não reaplica nada"); return; }
            int fix = 0; string nota = ""; bool desistiu = false;
            // a janela também mexe no backup (ligar, desfazer): com ela aberta, reaplicar poderia prender um valor que a pessoa acabou de desfazer
            // com o app aberto, espera ele fechar (confere a cada 15 s, até 10 min): quem abre o app logo no logon, olha e fecha não perde a conferência
            // (inclusive a do overclock seguro, que baixa o degrau quando o driver de vídeo caiu)
            try
            {
                for (int volta = 0; ; volta++)
                {
                    bool aberto = false, tem = false;
                    using (var mb = new Mutex(false, Jogos.MUTEX_BACKUP))
                    {
                        try { tem = mb.WaitOne(10000); } catch (AbandonedMutexException) { tem = true; }
                        try
                        {
                            Mutex jan;
                            if (!tem) { nota = " (o backup estava em uso; fica para o próximo logon)"; Core.Log("guardião: o backup estava em uso por outro processo do app; fica para o próximo logon"); }
                            else if (Mutex.TryOpenExisting(@"Global\OtimizadorGabriel_Janela", out jan)) { jan.Dispose(); aberto = true; }
                            else if (VersaoTrocada()) { Core.Log("guardião: o app foi atualizado enquanto eu esperava; o da versão nova cuida disso no próximo logon"); }
                            else fix = Reaplicar();
                        }
                        finally { if (tem) mb.ReleaseMutex(); }
                    }
                    if (!aberto) break;
                    if (volta == 0) Core.Log("guardião: o app está aberto; esperando que ele feche (até 10 min)");
                    if (volta >= ESPERA_VOLTAS) { desistiu = true; nota = " (app aberto; fica para o próximo logon)"; Core.Log("guardião: o app continuou aberto; a reaplicação fica para o próximo logon"); break; }
                    Thread.Sleep(ESPERA_MS);
                }
            }
            catch (Exception e) { Core.Log("guardião: " + e.Message); }
            if (desistiu) { File.WriteAllText(Path.Combine(Core.Base, "guardiao_ultimo.txt"), DateTime.Now.ToString("s") + " | corrigidos=0" + nota, Encoding.UTF8); return; } // a varredura de jogos novos também esperaria o app fechar
            // espera o Afterburner abrir (até 2 min): fora da trava, senão quem abre o app logo depois do logon ficaria esperando
            try { Mutex jan; if (Mutex.TryOpenExisting(@"Global\OtimizadorGabriel_Janela", out jan)) jan.Dispose(); else fix += OcSeguro.Vigiar(); } catch (Exception e) { Core.Log("guardião: overclock: " + e.Message); }
            // jogos novos: a varredura demora e fica fora da trava (ele pega a trava só para gravar)
            try { fix += Jogos.NovosNoLogon(); } catch (Exception e) { Core.Log("guardião: jogos novos: " + e.Message); }
            try { if (Otim.TotalRegras > 0 && !Otim.TunerVivo() && TarefaExiste("OtimizadorGabriel_GameTuner")) { Core.RodarTarefa("OtimizadorGabriel_GameTuner"); Thread.Sleep(3000); if (Otim.TunerVivo()) { fix++; Core.Log("guardião: a ferramenta que acompanha o jogo estava parada; aberta de novo"); } } } catch (Exception e) { Core.Log("guardião: ajustador: " + e.Message); }
            File.WriteAllText(Path.Combine(Core.Base, "guardiao_ultimo.txt"), DateTime.Now.ToString("s") + " | corrigidos=" + fix + nota, Encoding.UTF8);
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        // o Windows anota o desligamento errado logo depois de ligar
        internal static Func<bool> DesligouErrado = () => { int t, v, s; OcSeguro.Desligou(DateTime.Now.AddMilliseconds(-(double)GetTickCount64()).AddMinutes(-2), out t, out v, out s); return t > 0; };
        static string MarcaArq { get { return Path.Combine(Core.Base, "guardiao_sistema.txt"); } }
        // versão do Windows e dos drivers de vídeo
        static string MarcaDoSistema()
        {
            string t, b, u; Core.RegGet("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", out t, out b); Core.RegGet("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "UBR", out t, out u);
            var r = new List<string> { b + "." + u };
            for (int n = 0; n < 8; n++) { string v; try { if (Core.RegGet("HKLM", Otim.CLASSE_VIDEO + "\\" + n.ToString("0000"), "DriverVersion", out t, out v)) r.Add(v); } catch { } }
            return string.Join(" ", r);
        }
        static void AnotarSistema(string m) { try { File.WriteAllText(MarcaArq, m); } catch { } }
        public static void AnotarSistemaSeFalta() { if (!Core.Simular && !File.Exists(MarcaArq)) AnotarSistema(MarcaDoSistema()); }

        // Itens que saíram do app, ou que mudaram, porque faziam mais mal do que bem: quem já tinha ligado volta ao original, uma vez só.
        // semlaunchers: a Steam não abria mais com o Windows e parecia desinstalada. desligarrapido: 2 s para fechar cortava a Steam no meio de uma atualização.
        // steamleve: a janela da Steam passava a ser desenhada pelo processador, que em PC fraco é o que falta.
        // Wallpaper Engine vem da Steam mas não é jogo: na placa dedicada, o papel de parede disputava com o jogo
        static readonly Regex Papel = new Regex(@"(?i)\\steamapps\\common\\wallpaper_engine\\");
        internal static readonly string[] APOSENTADOS = { "desligarrapido", "steamleve", "indexacao", "focojogo", "throttling", "sysmain", "ndu" }; // a indexação continua no app, mas quem quiser liga de novo: sem ela (e sem os apps em segundo plano) a busca do Iniciar não achava a Steam
        static bool Aposentado(Mudanca x)
        {
            if (x.Tipo != "reg") return false; string a = x.Alvo ?? "", n = x.Nome ?? "";
            return APOSENTADOS.Contains(x.Item) || n == "GlobalUserDisabled"
                || (x.Item == "servicos" && a.EndsWith(@"\Spooler"))
                || (x.Item == "servicos2" && (a.EndsWith(@"\lfsvc") || a.EndsWith(@"\WpcMonSvc") || a.EndsWith(@"\PcaSvc")))
                || (x.Item == "servicos" && a.EndsWith(@"\DiagTrack")) // telagem e conquistas do Xbox
                || n == "ContentDeliveryAllowed" || n == "RotatingLockScreenOverlayEnabled" // paravam a foto do dia da tela de bloqueio
                || (x.Item == "jogosgpu" && Papel.IsMatch(n))
                || (x.Item == "semlaunchers" && Regex.IsMatch(n, @"(?i)^Steam(\.lnk)?$"))
                || (Otim.Win10 && (n == "AllowTelemetry" || n == "AITEnable" || n == "DisableInventory" || a.EndsWith(@"\DiagTrack")));
        }
        // AMDInstallLauncher: o instalador do driver da AMD cria e chama essa tarefa; desligada, a instalação seguinte falhava ou ficava sem o painel.
        static bool TarefaDevolvida(Mudanca x) { return x.Tipo == "schtask_off" && ((x.Nome ?? "").EndsWith("AMDInstallLauncher") || (Otim.Win10 && (x.Nome ?? "").EndsWith("Microsoft Compatibility Appraiser"))); }
        // até a 5.9.9 "Placa de rede sem economia" baixava o buffer de quem já tinha um maior
        internal static bool BufferRebaixado(Mudanca m) { int a, d; return m.Tipo == "nic" && (m.Nome ?? "").EndsWith("Buffers", StringComparison.OrdinalIgnoreCase) && int.TryParse(m.Antes, out a) && int.TryParse(m.Depois, out d) && a > d; }
        internal static int Devolvidos; // quantos ajustes antigos voltaram ao original agora: só valem por inteiro depois de reiniciar
        public static void Aposentar()
        {
            // depois da primeira vez, só o que não voltou tenta de novo: quem religar uma dessas opções fica com ela ligada
            string feito = Path.Combine(Core.Base, "aposentados_61.txt"); if (Core.Simular) return;
            HashSet<string> faltam = null; var ruins = new List<string>();
            string da6 = Path.Combine(Core.Base, "aposentados_6.txt"); bool soNovos = false; // quem já abriu a 6.0 pode ter religado algum: só o que entrou depois dela
            try { if (!File.Exists(feito) && File.Exists(da6)) soNovos = true; if (soNovos || File.Exists(feito)) faltam = new HashSet<string>(File.ReadAllLines(soNovos ? da6 : feito).Where(l => l.StartsWith("F|"))); } catch { return; }
            if (faltam != null && faltam.Count == 0 && !soNovos) return;
            Func<Mudanca, string> chave = m => "F|" + m.Tipo + "|" + m.Alvo + "|" + m.Nome;
            Func<Mudanca, bool> vale = m => faltam == null || faltam.Contains(chave(m)) || (soNovos && m.Item == "ndu");
            try
            {
                int n = 0, voltou = 0; bool mudou = false;
                foreach (var m in Core.Backup.Where(Aposentado).Where(vale).ToList())
                {
                    // outra opção que continua no app também usa este valor: passa a ser só dela
                    while (Aposentado(m) && m.Tambem != null && m.Tambem.Count > 0) { m.Item = m.Tambem[0]; m.Tambem.RemoveAt(0); mudou = true; }
                    if (!Aposentado(m)) continue;
                    if (Core.DeOutra(m)) { ruins.Add(chave(m)); continue; } // volta quando o app for aberto na conta dela
                    try
                    {
                        string k, v; bool ex = Core.RegGet(m.Alvo.Substring(0, 4), m.Alvo.Substring(5), m.Nome, out k, out v);
                        if (ex && MesmoValor(k, v, m.Depois)) // mudado depois pela pessoa: fica como ela deixou
                        {
                            if (!Desfazer(m)) { ruins.Add(chave(m)); continue; } voltou++;
                            // o Windows só relê o tipo de início ao ligar: assim a busca volta já
                            if (m.Item == "indexacao" && m.Nome == "Start" && (m.Antes == "2" || m.Antes == "3")) { Core.Run("sc.exe", "config WSearch start= " + (m.Antes == "2" ? "delayed-auto" : "demand"), 15000); Core.Run("sc.exe", "start WSearch", 15000); }
                        }
                        if (m.Item == "servicos" && m.Alvo.EndsWith(@"\Spooler") && m.Antes == "2") { Core.Run("sc.exe", "config Spooler start= auto", 15000); Core.Run("sc.exe", "start Spooler", 15000); }
                        Core.Backup.Remove(m); n++;
                    }
                    catch (Exception e) { ruins.Add(chave(m)); Core.Log("ajustes antigos: " + m.Nome + ": " + e.Message); }
                }
                foreach (var m in Core.Backup.Where(x => (x.Tipo == "comando" && x.Item == "throttlingjogos" && Papel.IsMatch(x.Depois ?? "")) || BufferRebaixado(x) || (x.Tipo == "nic" && (x.Nome ?? "").StartsWith("*LsoV2") && x.Depois == "0") /* a Microsoft manda deixar ligado */ || TarefaDevolvida(x)).Where(vale).ToList())
                    try { if (Desfazer(m)) { Core.Backup.Remove(m); n++; voltou++; } else ruins.Add(chave(m)); } catch (Exception e) { ruins.Add(chave(m)); Core.Log("ajustes antigos: " + m.Nome + ": " + e.Message); }
                nicsReiniciar.Clear(); // a placa de rede relê no próximo início do PC: não derruba a internet agora
                if (n > 0 || mudou) Core.SalvarBackup(); Devolvidos += voltou;
                var est = Otim.Est ?? Core.CarregarEstado(); int antes = est.Ativos.Count;
                est.Ativos.RemoveAll(a => APOSENTADOS.Contains(a) && !Core.Backup.Any(m => m.Item == a)); if (!Core.Backup.Any(m => m.Item == "semlaunchers")) est.Ativos.Remove("semlaunchers");
                if (est.Ativos.Count != antes) Core.SalvarEstado(est);
                File.WriteAllLines(feito, new[] { DateTime.Now.ToString("s") + " " + n }.Concat(ruins));
                if (n > 0) Core.Log("ajustes que saíram do app (Steam fora da inicialização, fechar em 2 s, busca do Iniciar, notificações, localização, Wallpaper Engine como jogo): " + n + (n == 1 ? " ajuste antigo voltou" : " ajustes antigos voltaram") + " ao original");
            }
            catch (Exception e) { Core.Log("ajustes antigos: " + e.Message); }
        }

        // Até a 5.9.9 estes ligavam em qualquer PC. Em processador de até 4 threads (e o timer, em notebook) eles tiram do jogo o processador que falta.
        // Uma vez só, depois da análise: quem ligar de novo à mão fica com eles.
        public static void AposentarPeloPc(Analise an)
        {
            string feito = Path.Combine(Core.Base, "aposentados_pc_61.txt"); if (Core.Simular || an == null || an.Threads <= 0) return;
            try
            {
                // o que já voltou não é mexido de novo: a pessoa pode ter religado. Quem já abriu a 6.0 só passa pelo Discord
                var faltam = !File.Exists(feito) ? (File.Exists(Path.Combine(Core.Base, "aposentados_pc_6.txt")) ? new HashSet<string> { "F|discord" } : null) : new HashSet<string>(File.ReadAllLines(feito).Where(l => l.StartsWith("F|")));
                if (faltam != null && faltam.Count == 0) return;
                var ruins = new List<string>(); Func<string, bool> vale = x => faltam == null || faltam.Contains("F|" + x); Func<Mudanca, string> chave = m => m.Tipo + "|" + m.Alvo + "|" + m.Nome;
                bool cpu = Otim.CpuPequena(an); var est = Otim.Est ?? Core.CarregarEstado(); int n = 0, voltou = 0;
                // Discord sem a placa de vídeo: com até 4 threads o vídeo e a tela compartilhada caíam no processador que o jogo precisa
                if (cpu && vale("discord") && est.Ativos.Contains("discord")) { if (!Otim.DiscordEmChamada() && Item("discord") == 0) { est.Ativos.Remove("discord"); n++; } else ruins.Add("F|discord"); } // vale na hora: não pede reinício
                foreach (var id in new[] { "timer", "nagle" })
                    if (vale(id) && est.Ativos.Contains(id) && (cpu || (id == "timer" && an.Notebook))) { if (Item(id) == 0) { est.Ativos.Remove(id); n++; voltou++; } else ruins.Add("F|" + id); }
                foreach (var m in Core.Backup.Where(x => (x.Tipo == "tarefa" && x.Alvo == "OtimizadorGabriel_Timer" && (cpu || an.Notebook)) || (x.Tipo == "tcp" && x.Nome == "rsc" && cpu && x.Antes != x.Depois) || (x.Tipo == "nic" && x.Nome == "*InterruptModeration" && cpu && x.Depois == "0" && x.Antes != "0") || (x.Tipo == "reg" && x.Nome == "StartupDelayInMSec" && an.Fraco)).Where(x => vale(chave(x))).ToList())
                    try { if (Desfazer(m)) { Core.Backup.Remove(m); n++; voltou++; } else ruins.Add("F|" + chave(m)); } catch (Exception e) { ruins.Add("F|" + chave(m)); Core.Log("ajustes antigos: " + m.Nome + ": " + e.Message); }
                nicsReiniciar.Clear(); // não derruba a internet agora
                if (n > 0) { Core.SalvarBackup(); Core.SalvarEstado(est); Core.Log("ajustes antigos que pesavam neste processador (timer de 0,5 ms, Nagle, pacotes um a um, programas todos juntos ao ligar, Discord sem a placa de vídeo): " + n + (n == 1 ? " voltou" : " voltaram") + " ao original"); Devolvidos += voltou; }
                File.WriteAllLines(feito, new[] { DateTime.Now.ToString("s") + " " + n }.Concat(ruins));
            }
            catch (Exception e) { Core.Log("ajustes antigos: " + e.Message); }
        }

        // "0xFFFFFFFF", "174" ou "0x1" -> número; null se não é um valor
        static uint? Num(string s)
        {
            uint n; s = (s ?? "").Trim();
            return s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? uint.TryParse(s.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out n) ? n : (uint?)null : uint.TryParse(s, out n) ? n : (uint?)null;
        }
        // o que cada opção do driver precisa: null = nada; "pessoa" = foi mudada no painel da NVIDIA; "repor" = a atualização ou outro programa desfez
        internal static List<KeyValuePair<Mudanca, string>> LerNvidia(List<Mudanca> ms, string saida, bool atualizou)
        {
            var lido = ms.Select(m => Regex.Match(saida ?? "", "(?im)^" + Regex.Escape(m.Nome) + @"=(0x[0-9A-F]+|PADRAO_DO_DRIVER)(.*)$")).ToList();
            // perfil inteiro no padrão: outro programa ou a instalação do driver apagou
            bool apagado = lido.Count(l => l.Success) > 1 && lido.All(l => !l.Success || l.Groups[1].Value == "PADRAO_DO_DRIVER" || l.Groups[2].Value.Contains("[predefinido]"));
            return ms.Select((m, i) =>
            {
                if (!lido[i].Success) return new KeyValuePair<Mudanca, string>(m, atualizou || m.Refazer ? "depois" : null);
                if (Num(lido[i].Groups[1].Value) != null && Num(lido[i].Groups[1].Value) == Num(m.Depois)) return new KeyValuePair<Mudanca, string>(m, null);
                return new KeyValuePair<Mudanca, string>(m, atualizou || apagado || m.Refazer ? "repor" : "pessoa");
            }).ToList();
        }
        static int VigiarNvidia(List<Mudanca> ms, bool atualizou)
        {
            if (ms.Count == 0 || !Core.TemTool("REI_NvDrs.exe")) return 0;
            int fix = 0; bool mudou = false; string exe = Core.Tool("REI_NvDrs.exe");
            foreach (var x in LerNvidia(ms, Core.Run(exe, "get " + string.Join(" ", ms.Select(m => m.Nome)), 20000), atualizou))
            {
                bool antes = x.Key.Refazer;
                if (x.Value == null) { if (Regex.IsMatch(x.Key.Nome, "^0x")) x.Key.Refazer = false; }
                else if (x.Value == "depois") x.Key.Refazer = true; // o driver não respondeu: confere de novo no próximo logon
                else if (x.Value == "pessoa") { x.Key.DaPessoa = mudou = true; Core.Log("guardião: NVIDIA: " + x.Key.Nome + " foi mudado no painel; ficou como está"); }
                else
                {
                    string o = Core.Run(exe, "ensure " + x.Key.Nome + "=" + x.Key.Depois, 20000); x.Key.Refazer = Core.Codigo != 0;
                    if (o.Contains("CORRIGIDO")) { fix++; Core.Log("guardião: NVIDIA " + o.Trim()); }
                }
                if (antes != x.Key.Refazer) mudou = true;
            }
            if (mudou) Core.SalvarBackup();
            return fix;
        }

        internal const string GSYNC_FORA = "gsync-desligado"; // o app já devolveu este valor porque o monitor está sem G-SYNC
        internal static bool SistemaMudou = true; // Windows ou driver de vídeo atualizado desde o último logon conferido
        internal static int Reaplicar()
        {
            Core.CarregarBackup(); int fix = 0; bool largou = false;
            try { fix += OcSeguro.BaixarSeCaiu(); } catch (Exception e) { Core.Log("guardião: overclock: " + e.Message); }
            Cs2Bench.DevolverPendente(); Prova.DevolverNoLogon();
            try { PcFraco.GtaLimiteSobrou(); } catch (Exception e) { Core.Log("guardião: limite do GTA V: " + e.Message); }
            Aposentar();
            // O guardião existe porque atualização do Windows e do driver desfaz ajuste. Fora isso, quem mudou um valor foi a pessoa, nas Configurações: fica como ela deixou.
            string marca = MarcaDoSistema(), antes = null; try { if (File.Exists(MarcaArq)) antes = File.ReadAllText(MarcaArq); } catch { }
            bool sistema = antes != marca; SistemaMudou = sistema;
            if (sistema) Core.Log("guardião: o Windows ou o driver de vídeo foi atualizado desde a última vez; conferindo tudo");
            // o PC desligou errado antes deste logon: o Windows guarda o registro com atraso, e o que o app tinha acabado de gravar pode ter voltado ao original sem ninguém mexer
            var caiu = new Lazy<bool>(() => { bool c = DesligouErrado(); if (c) Core.Log("guardião: o PC desligou errado antes deste logon; o que voltou ao original é reposto"); return c; });
            foreach (var m in Core.Backup)
            {
                bool atualizou = sistema || m.Refazer;
                try
                {
                    if (m.DaPessoa || Core.DeOutra(m)) continue;
                    if (Piora.Tem(m.Item) && (m.Tambem == null || m.Tambem.All(Piora.Tem))) continue; // piorou neste PC e parte não voltou: não põe de novo
                    if (m.Tipo == "radeon" || m.Tipo == "drs") continue; // têm conferência própria, com o driver respondendo
                    if (m.Refazer) { m.Refazer = false; largou = true; }
                    // VBS/Integridade de Memória e o hipervisor: religar foi decisão da pessoa (Valorant/FACEIT exigem, WSL2 e Docker precisam)
                    if (m.Item == "vbs") continue;
                    if (m.Tipo == "reg" && m.Nome == "DirectXUserGlobalSettings")
                    {
                        // lista "k=v;k=v;": garante só as chaves do app e mantém o que a pessoa ligou depois (Auto HDR etc.)
                        string h0 = m.Alvo.Substring(0, 4), p0 = m.Alvo.Substring(5), k0, v0;
                        Core.RegGet(h0, p0, m.Nome, out k0, out v0); string atual = v0 ?? "", novo = atual;
                        foreach (Match par in Regex.Matches(m.Depois ?? "", @"(SwapEffectUpgradeEnable|VRROptimizeEnable)=\d"))
                        {
                            string chave = par.Value.Substring(0, par.Value.IndexOf('='));
                            if (Regex.IsMatch(novo, chave + "=\\d")) novo = Regex.Replace(novo, chave + "=\\d", par.Value);
                            else novo = novo + (novo.Length > 0 && !novo.EndsWith(";") ? ";" : "") + par.Value + ";";
                        }
                        if (novo != atual && v0 != null && !atualizou) { m.DaPessoa = largou = true; Core.Log("guardião: " + m.Nome + " foi mudado fora do app; ficou como está"); continue; }
                        if (novo != atual) { Core.RegSetRaw(h0, p0, m.Nome, "String", novo); fix++; Core.Log("guardião: corrigido " + m.Alvo + "\\" + m.Nome); }
                        continue;
                    }
                    if (m.Tipo == "reg" && m.Alvo.EndsWith("\\UserGpuPreferences", StringComparison.OrdinalIgnoreCase))
                    {
                        // jogo na placa dedicada: confere só a placa; as outras opções do jogo (HDR, janela) são da pessoa
                        string p1 = m.Alvo.Substring(5), k1, v1; bool ex1 = Core.RegGet("HKCU", p1, m.Nome, out k1, out v1);
                        string quer = Regex.Match(m.Depois ?? "", @"GpuPreference=\d+").Value; if (quer == "" || (ex1 && Regex.IsMatch(v1 ?? "", "(^|;)" + quer + "(;|$)"))) continue;
                        if (!atualizou) { m.DaPessoa = largou = true; Core.Log("guardião: " + m.Nome + (ex1 ? " foi mudado" : " foi apagado") + " fora do app; ficou como está"); continue; }
                        Core.RegSetRaw("HKCU", p1, m.Nome, "String", quer + ";" + Regex.Replace(v1 ?? "", @"GpuPreference=\d+;?", "")); fix++; Core.Log("guardião: corrigido " + m.Nome);
                        continue;
                    }
                    if (m.Tipo == "reg")
                    {
                        if (m.Alvo.Contains("\\StartupApproved\\") || m.Alvo.Contains("\\AppModel\\SystemAppData\\")) continue; // quem religou um programa na Inicialização quis assim
                        // memória virtual e modo de compatibilidade: se mudou depois, foi a pessoa, e com motivo
                        if (m.Nome == "PagingFiles" || m.Alvo.EndsWith("\\AppCompatFlags\\Layers")) continue;
                        if (m.Alvo == "HKCU\\" + ConfigJogos.VALHEIM) continue; // ajuste de jogo: quem manda é o menu do jogo
                        string h = m.Alvo.Substring(0, 4), p = m.Alvo.Substring(5), k, v;
                        bool ex = Core.RegGet(h, p, m.Nome, out k, out v);
                        // serviço, placa ou Steam que não existe mais: gravar recriaria uma chave fantasma
                        if (!ex && Regex.IsMatch(p, @"(?i)^SYSTEM\\CurrentControlSet\\(Services\\[^\\]+$|Control\\Class\\|Enum\\)|^Software\\Valve\\Steam$"))
                            using (var pai = Core.Root(h).OpenSubKey(p)) if (pai == null) continue;
                        if (!ex && !atualizou && !caiu.Value && (p.EndsWith("UserGpuPreferences", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(p, @"(?i)(^|\\)Policies\\"))) { m.DaPessoa = largou = true; Core.Log("guardião: " + m.Nome + " foi apagado fora do app; ficou como está"); continue; }
                        // o valor não existia antes do app e sumiu sem o Windows nem o driver mudarem: alguém o apagou, e isso é voltar ao original. Nas chaves de placa e serviço quem apaga costuma ser a reinstalação do driver
                        if (!ex && !atualizou && !m.Existia && !Regex.IsMatch(p, @"(?i)^SYSTEM\\CurrentControlSet\\(Services|Control\\Class|Control\\GraphicsDrivers|Enum)(\\|$)") && !caiu.Value) { m.DaPessoa = largou = true; Core.Log("guardião: " + m.Alvo + "\\" + m.Nome + " foi apagado fora do app; ficou como está"); continue; }
                        if (ex && !atualizou && !MesmoValor(k, v, m.Depois) && !(m.Existia && MesmoValor(k, v, m.Antes) && caiu.Value)) { m.DaPessoa = largou = true; Core.Log("guardião: " + m.Alvo + "\\" + m.Nome + " foi mudado fora do app; ficou como está"); continue; }
                        if (!ex || !MesmoValor(k, v, m.Depois)) { Core.RegSetRaw(h, p, m.Nome, ex ? k : (m.Kind ?? "DWord"), m.Depois); fix++; Core.Log("guardião: corrigido " + m.Alvo + "\\" + m.Nome); }
                    }
                    else if (m.Tipo == "power_ativo")
                    {
                        string ativo = Regex.Match(Core.Run("powercfg.exe", "/getactivescheme", 10000), @"[0-9a-fA-F]{8}-[0-9a-fA-F-]{27}").Value;
                        if (ativo != "" && !atualizou && !ativo.Equals(m.Depois, StringComparison.OrdinalIgnoreCase)) { m.DaPessoa = largou = true; Core.Log("guardião: o plano de energia foi trocado fora do app; ficou como está"); continue; }
                        if (!ativo.Equals(m.Depois, StringComparison.OrdinalIgnoreCase)) 
                        {
                            Core.Run("powercfg.exe", "-setactive " + m.Depois, 10000);
                            if (Core.Codigo != 0 && File.Exists(Otim.PlanoArq)) { Core.Run("powercfg.exe", "-import \"" + Otim.PlanoArq + "\" " + m.Depois, 15000); Core.Run("powercfg.exe", "-setactive " + m.Depois, 10000); }
                            if (Core.Codigo == 0) { fix++; Core.Log("guardião: plano de energia reativado"); } else { if (atualizou) m.Refazer = largou = true; Core.Log("guardião: o plano de energia do app não voltou; nova tentativa no próximo logon"); }
                        }
                    }
                    else if (m.Tipo == "bcd")
                    {
                        string cur = Core.BcdGet(m.Nome);
                        if (Core.Codigo != 0) { if (atualizou) m.Refazer = largou = true; continue; } // o bcdedit não respondeu: não dá para saber se alguém mudou
                        if (!atualizou && !string.Equals(cur, m.Depois, StringComparison.OrdinalIgnoreCase)) { m.DaPessoa = largou = true; Core.Log("guardião: bcd " + m.Nome + " foi mudado fora do app; ficou como está"); continue; }
                        if (cur == null || !cur.Equals(m.Depois, StringComparison.OrdinalIgnoreCase)) { Core.Run("bcdedit.exe", "/set {current} " + m.Nome + " " + m.Depois, 15000); if (Core.Codigo == 0) { fix++; Core.Log("guardião: bcd " + m.Nome + " corrigido"); } else if (atualizou) m.Refazer = largou = true; }
                    }
                    else if (m.Tipo == "tarefa")
                    {
                        if (m.Alvo == "OtimizadorGabriel_Continuar") continue; // tarefa transitória: nunca recriar
                        Core.Run("schtasks.exe", "/Query /TN \"" + m.Alvo + "\"", 10000);
                        if (Core.Codigo != 0) { Core.Run("schtasks.exe", "/Create /F /TN \"" + m.Alvo + "\" /XML \"" + m.Depois + "\"", 20000); if (Core.Codigo == 0) { fix++; Core.Log("guardião: tarefa " + m.Alvo + " recriada"); } }
                    }
                }
                catch (Exception e) { Core.Log("guardião: erro em " + m.Nome + ": " + e.Message); if (atualizou) m.Refazer = largou = true; }
            }
            if (largou) Core.SalvarBackup();
            AnotarSistema(marca); // só depois de passar por tudo: PC desligado no meio confere de novo no próximo logon
            // monitor: atualização de driver às vezes volta para 60 Hz
            foreach (var m in Core.Backup.Where(x => x.Tipo == "tela"))
                try
                {
                    int hz; var t = Tela.DaMudanca(Tela.Listar(), m); string erro;
                    if (m.DaPessoa || t == null) continue; // outro monitor no lugar: a taxa dele não foi confirmada por ninguém
                    if (!sistema && int.TryParse(m.Depois, out hz) && t.Atual < hz && hz <= t.Maximo) { m.DaPessoa = true; Core.SalvarBackup(); Core.Log("guardião: " + t.Nome + " foi mudado para " + t.Atual + " Hz fora do app; ficou como está"); continue; }
                    if (int.TryParse(m.Depois, out hz) && t.Atual < hz && hz <= t.Maximo && Tela.Mudar(t.Device, hz, out erro)) { fix++; Core.Log("guardião: " + t.Nome + " de volta a " + hz + " Hz"); }
                }
                catch { }
            // G-SYNC: o limite segue a taxa ATUAL do monitor (trocou de monitor ou subiu os Hz: não fica preso no teto velho);
            // sem G-SYNC/VRR ligado, V-Sync + limite no driver só atrapalham: volta o que era antes
            var gs = Core.Backup.Where(m => m.Tipo == "drs" && m.Item == "gsync").ToList();
            if (gs.Count > 0)
                try
                {
                    var mons = Tela.Listar(); string prim = Screen.PrimaryScreen.DeviceName;
                    var tela = mons.FirstOrDefault(x => x.Device == prim) ?? mons.FirstOrDefault();
                    if (NvidiaExtra.VrrLigado() == false)
                    {
                        // uma vez só, e só o que ainda está como o app pôs: o que a pessoa escolher no painel sem o G-SYNC fica
                        var agora = gs.Where(m => m.Kind != GSYNC_FORA && !m.DaPessoa).ToList();
                        var certos = agora.Count == 0 ? agora : LerNvidia(agora, Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", agora.Select(m => m.Nome)), 20000), false).Where(x => x.Value != "pessoa").Select(x => x.Key).ToList();
                        foreach (var m in certos) if (Desfazer(m)) m.Kind = GSYNC_FORA;
                        if (certos.Count > 0) { Core.SalvarBackup(); Core.Log("guardião: G-SYNC desligado no monitor: V-Sync e limite do driver voltaram ao que eram"); }
                        gs.Clear();
                    }
                    // só com o monitor na taxa máxima dele: driver atualizado que voltou a tela para 60 Hz não prende os jogos em 57 FPS
                    else if (tela != null && tela.Atual >= 60 && tela.Atual >= tela.Maximo)
                    {
                        var cap = gs.FirstOrDefault(m => m.Nome.Equals("0x10835002", StringComparison.OrdinalIgnoreCase));
                        string lim = (tela.Atual - Math.Max(3, tela.Atual / 40)).ToString();
                        if (cap != null && cap.Depois != lim) { Core.Log("guardião: monitor a " + tela.Atual + " Hz: limite do G-SYNC de " + cap.Depois + " para " + lim + " FPS"); cap.Depois = lim; cap.Refazer = true; Core.SalvarBackup(); }
                    }
                }
                catch (Exception e) { Core.Log("guardião: G-SYNC: " + e.Message); }
            // religou o G-SYNC: os dois voltam, menos o que a pessoa mudou nesse meio-tempo
            var volta = gs.Where(m => m.Kind == GSYNC_FORA).ToList();
            if (volta.Count > 0 && NvidiaExtra.VrrLigado() == true)
                try
                {
                    string o = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", volta.Select(m => m.Nome)), 20000);
                    foreach (var m in volta)
                    {
                        var l = Regex.Match(o, "(?im)^" + Regex.Escape(m.Nome) + @"=(\S+)(.*)$"); if (!l.Success) continue;
                        m.Kind = null; if (l.Groups[1].Value == "PADRAO_DO_DRIVER" || l.Groups[2].Value.Contains("[predefinido]") || l.Groups[1].Value == m.Antes || Num(l.Groups[1].Value) == Num(m.Antes)) m.Refazer = true; else m.DaPessoa = true;
                    }
                    Core.SalvarBackup();
                }
                catch (Exception e) { Core.Log("guardião: G-SYNC: " + e.Message); }
            try { if (Otim.IniVelho()) Otim.AtualizarTuner(null); } catch (Exception e) { Core.Log("guardião: ajustador: " + e.Message); } // o limite do G-SYNC mudou: o ajustador vigia o valor novo
            try { fix += VigiarNvidia(Core.Backup.Where(m => m.Tipo == "drs" && !m.DaPessoa && (m.Item != "gsync" || (gs.Contains(m) && m.Kind != GSYNC_FORA))).ToList(), SistemaMudou); } catch (Exception e) { Core.Log("guardião: NVIDIA: " + e.Message); }
            try { fix += Radeon.Vigiar(); } catch (Exception e) { Core.Log("guardião: Radeon: " + e.Message); }
            return fix;
        }
    }

    static class Program
    {
        static bool EhAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; }
        }

        // Por padrão, qualquer usuário do PC pode criar arquivos em ProgramData. Como o app e as ferramentas
        // rodam como administrador no logon, uma DLL plantada ao lado deles rodaria como admin também.
        // Aqui só Administradores e o Sistema gravam; os outros usuários só leem. Feito uma vez (precisa ser admin).
        static void ProtegerPasta(string dir)
        {
            try
            {
                var acl = Directory.GetAccessControl(dir);
                if (acl.AreAccessRulesProtected) return;
                var herda = System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit;
                var nova = new System.Security.AccessControl.DirectorySecurity();
                nova.SetAccessRuleProtection(true, false);
                Func<WellKnownSidType, System.Security.AccessControl.FileSystemRights, System.Security.AccessControl.FileSystemAccessRule> regra = (sid, d) =>
                    new System.Security.AccessControl.FileSystemAccessRule(new SecurityIdentifier(sid, null), d, herda, System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow);
                nova.AddAccessRule(regra(WellKnownSidType.BuiltinAdministratorsSid, System.Security.AccessControl.FileSystemRights.FullControl));
                nova.AddAccessRule(regra(WellKnownSidType.LocalSystemSid, System.Security.AccessControl.FileSystemRights.FullControl));
                nova.AddAccessRule(regra(WellKnownSidType.BuiltinUsersSid, System.Security.AccessControl.FileSystemRights.ReadAndExecute));
                Directory.SetAccessControl(dir, nova);
                Core.Log("Pasta do app protegida: só administradores gravam nela.");
            }
            catch { } // sem permissão (ainda não elevado): tenta de novo na próxima abertura
        }

        [STAThread]
        static int Main(string[] args)
        {
            Core.Simular = args.Contains("--simular");
            var pt = args.FirstOrDefault(x => x.StartsWith("--pcteste=")); if (pt != null && Core.Simular) Analisador.PcTeste = pt.Substring(10);
            // a simulação usa uma pasta própria: senão o backup e as "ativas" simuladas apareceriam no modo real
            // --sim=nome: cada PC de teste na sua pasta, para vários autotestes rodarem ao mesmo tempo
            string sim = Regex.Replace((args.FirstOrDefault(x => x.StartsWith("--sim=")) ?? "").Replace("--sim=", ""), @"[^A-Za-z0-9_]", "");
            if (Core.Simular) { Core.Base = Path.Combine(Core.Base, "simulacao", sim); Core.Bin = Path.Combine(Core.Base, "bin"); }
            try { Directory.CreateDirectory(Core.Base); } catch { }
            if (!Core.Simular) ProtegerPasta(@"C:\ProgramData\OtimizadorGabriel");
            try { System.Runtime.ProfileOptimization.SetProfileRoot(Core.Base); System.Runtime.ProfileOptimization.StartProfile("abertura.perfil"); } catch { } // o .NET anota o que a abertura usa e, na próxima vez, prepara isso antes e em outro núcleo
            // nenhum erro inesperado vira a janela de exceção do .NET: vai para o log e o app segue
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Core.Log("ERRO inesperado: " + e.ExceptionObject);
            // teste da medição automática do CS2 sem interface: --cs2bench=arquivo.json
            var cb = args.FirstOrDefault(x => x.StartsWith("--cs2bench="));
            if (cb != null) { Core.ExtrairFerramentas(); var r = Cs2Bench.Medir("CLI", e => Core.Log(e), e => { if (e != "") Core.Log(e); }); File.WriteAllText(cb.Substring(11), r == null ? "null" : Core.Json.Serialize(r)); return r == null ? 1 : 0; }
            if (args.Contains("--guardiao")) { try { Core.ExtrairFerramentas(); Reverter.Guardiao(); } catch (Exception e) { Core.Log("guardião: " + e.Message); } return 0; }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Core.Log("ERRO na interface (ignorado): " + e.Exception.Message + " | " + e.Exception.StackTrace);
            int errosTela = 0; System.Windows.Threading.Dispatcher.CurrentDispatcher.UnhandledException += (s, e) => { e.Handled = true; if (errosTela++ < 50) Core.Log("ERRO na tela nova (ignorado): " + e.Exception.Message + " | " + e.Exception.StackTrace); };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!EhAdmin())
            {
                // aberto sem permissão de administrador (ex.: pelo atalho errado): pede elevação e sai
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, string.Join(" ", args)) { UseShellExecute = true, Verb = "runas" }); }
                catch { MessageBox.Show("O Otimizador Gabriel precisa ser aberto como administrador.\n\nClique com o botão direito no programa e escolha \"Executar como administrador\".", "Otimizador Gabriel", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                return 1;
            }
            var au = args.FirstOrDefault(x => x.StartsWith("--auditar="));
            if (au != null && !Core.Simular) return Auditoria.Rodar(au.Substring(10));
            if (args.Length == 0 && AbrirMaisNova()) return 0;
            // uma janela só: duas abertas ao mesmo tempo gravariam o mesmo backup uma por cima da outra
            bool nova;
            using (var unico = new Mutex(true, @"Global\OtimizadorGabriel_Janela" + (Core.Simular ? "_sim" + sim : ""), out nova))
            {
                if (!nova) { TrazerParaFrente(); return 0; }
                // o guardião pode estar pondo jogos novos no backup neste momento: espera ele gravar antes de a janela ler (até 2 min)
                if (!Core.Simular && !EsperarGuardiao()) return 0; // o aviso foi fechado à força (desligamento ou Gerenciador de Tarefas): não abre no meio
                var jan = new Janela(args);
                if (avisoMostrado) jan.Shown += (s, e) => { try { jan.Activate(); } catch { } }; // o aviso tinha o foco: a janela não pode abrir escondida atrás das outras
                Application.Run(jan);
                Afterburner.ConcluirComAviso();
            }
            return 0;
        }

        // espera o backup ficar livre; se o guardião estiver no meio (logo depois de ligar o PC, em HD pode levar meio minuto), mostra um aviso pequeno para ninguém achar que o app travou
        static bool avisoMostrado;
        static bool EsperarGuardiao()
        {
            try
            {
                using (var mb = new Mutex(false, Jogos.MUTEX_BACKUP))
                {
                    bool livre; try { livre = mb.WaitOne(0); } catch (AbandonedMutexException) { livre = true; }
                    if (livre) { mb.ReleaseMutex(); return true; }
                }
            }
            catch { return true; }
            bool pronto = false; avisoMostrado = true;
            using (var f = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.CenterScreen, Text = "Otimizador Gabriel", BackColor = Tema.Painel,
                AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96f, 96f), ClientSize = new Size(440, 96), TopMost = true })
            {
                f.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Tema.Texto, Font = new Font("Segoe UI", 10f),
                    Text = "Otimizador Gabriel\nO Guardião está terminando de conferir o PC.\nA janela abre sozinha em alguns segundos." });
                // só fecha quando o guardião terminar (ou o Windows estiver desligando)
                f.FormClosing += (s, e) => { if (!pronto && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.TaskManagerClosing) e.Cancel = true; };
                var t = new Thread(() =>
                {
                    try { using (var mb = new Mutex(false, Jogos.MUTEX_BACKUP)) { bool tem; try { tem = mb.WaitOne(120000); } catch (AbandonedMutexException) { tem = true; } if (tem) mb.ReleaseMutex(); else Core.Log("aviso: o Guardião ainda gravava o backup depois de 2 min; a janela abriu assim mesmo"); } } catch { }
                    pronto = true;
                    try { f.BeginInvoke((Action)f.Close); } catch { }
                }) { IsBackground = true };
                f.Shown += (s, e) => t.Start();
                f.ShowDialog(); // modal, e não Application.Run: um segundo Run perderia o tratador de erros (ThreadException) da janela principal
            }
            return pronto;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        static void TrazerParaFrente()
        {
            var eu = Process.GetCurrentProcess();
            foreach (var p in Process.GetProcesses()) // pelo título: baixado de novo, o exe se chama "OtimizadorGabriel (1).exe"
            {
                try { if (p.Id == eu.Id || p.SessionId != eu.SessionId || p.MainWindowHandle == IntPtr.Zero || (p.ProcessName != eu.ProcessName && !(p.MainWindowTitle.StartsWith("Otimizador Gabriel") && p.ProcessName.StartsWith("Otimizador", StringComparison.OrdinalIgnoreCase)))) continue; } catch { continue; }
                if (IsIconic(p.MainWindowHandle)) ShowWindow(p.MainWindowHandle, 9); // restaura se estiver minimizada
                SetForegroundWindow(p.MainWindowHandle);
                return;
            }
            MessageBox.Show("O Otimizador Gabriel já está aberto neste PC (pode estar terminando de abrir ou aberto na sessão de outra conta).", "Otimizador Gabriel", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // um exe antigo esquecido em Downloads trocaria a cópia fixa, as ferramentas e o guardião por versões velhas
        static bool AbrirMaisNova()
        {
            try
            {
                string me = Application.ExecutablePath, fixo = Path.Combine(Core.Base, "OtimizadorGabriel.exe");
                if (Core.Simular || !File.Exists(fixo) || string.Equals(me, fixo, StringComparison.OrdinalIgnoreCase)) return false;
                Version a, b;
                if (!Version.TryParse(FileVersionInfo.GetVersionInfo(me).FileVersion, out a) || !Version.TryParse(FileVersionInfo.GetVersionInfo(fixo).FileVersion, out b) || b <= a) return false;
                if (MessageBox.Show("Este arquivo é a versão " + a + ", mas neste PC já existe a " + b + ", mais nova.\n\nAbrir a mais nova?", "Otimizador Gabriel", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
                Core.Log("aberto um exe antigo (" + a + "); a versão " + b + " abriu no lugar");
                Process.Start(new ProcessStartInfo(fixo) { UseShellExecute = false });
                return true;
            }
            catch { return false; }
        }
    }
}
