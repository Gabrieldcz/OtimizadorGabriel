// Overclock que se confere: (1) lê na placa se o valor entrou, (2) testa a estabilidade na hora e baixa se a placa errar,
// (3) a cada logon vê se o driver de vídeo caiu desde a última vez e, se caiu, baixa mais um degrau sozinho.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace REIOtimizador
{
    public static class OcSeguro
    {
        // ---------------------------------------------------------------- leitura na placa (NVIDIA)
        // O deslocamento que o driver informa vem zerado com o Afterburner novo; o que vale é o clock máximo do estado P0
        // menos o clock máximo de fábrica (conferido na RTX 5070 em 16/12/2026: fábrica 0/0, overclock +345/+1500).
        [DllImport("nvml.dll")] static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint n);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(IntPtr d, int tipo, out uint mhz);
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr NvApi(uint id);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FInit();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FEnum([Out] IntPtr[] h, out int n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FPstates(IntPtr h, byte[] b);

        // false = esta placa ou este driver não deixa ler (não quer dizer que não entrou)
        public static bool Ler(out int nucleo, out int memoria)
        {
            nucleo = memoria = 0;
            try
            {
                uint n, g, m; IntPtr d;
                if (nvmlInit_v2() != 0 || nvmlDeviceGetCount_v2(out n) != 0 || n != 1) return false; // duas NVIDIA: não dá para saber qual é qual
                if (nvmlDeviceGetHandleByIndex_v2(0, out d) != 0 || nvmlDeviceGetMaxClockInfo(d, 0, out g) != 0 || nvmlDeviceGetMaxClockInfo(d, 2, out m) != 0 || g == 0 || m == 0) return false;
                IntPtr p0 = NvApi(0x0150E828), p1 = NvApi(0xE5AC921F), p2 = NvApi(0x6FF81213);
                if (p0 == IntPtr.Zero || p1 == IntPtr.Zero || p2 == IntPtr.Zero) return false;
                ((FInit)Marshal.GetDelegateForFunctionPointer(p0, typeof(FInit)))();
                var h = new IntPtr[64]; int q;
                if (((FEnum)Marshal.GetDelegateForFunctionPointer(p1, typeof(FEnum)))(h, out q) != 0 || q < 1) return false;
                foreach (int v in new[] { 3, 2, 1 })
                {
                    var b = new byte[v == 1 ? 7316 : 7416];
                    BitConverter.GetBytes((uint)(b.Length | (v << 16))).CopyTo(b, 0);
                    if (((FPstates)Marshal.GetDelegateForFunctionPointer(p2, typeof(FPstates)))(h[0], b) != 0) continue;
                    int estados = BitConverter.ToInt32(b, 8), clocks = BitConverter.ToInt32(b, 12);
                    for (int s = 0; s < estados && s < 16; s++)
                    {
                        int o = 20 + s * 456;
                        if (BitConverter.ToInt32(b, o) != 0) continue; // só o P0 (desempenho máximo)
                        bool achouN = false, achouM = false;
                        for (int c = 0; c < clocks && c < 8; c++)
                        {
                            int k = o + 8 + c * 44, dom = BitConverter.ToInt32(b, k), delta = BitConverter.ToInt32(b, k + 12) / 1000;
                            bool faixa = BitConverter.ToInt32(b, k + 4) == 1; // 0 = clock único, 1 = faixa (mínimo e máximo)
                            int max = BitConverter.ToInt32(b, k + (faixa ? 28 : 24)) / 1000;
                            if (dom == 0) { nucleo = delta != 0 ? delta : max - (int)g; achouN = true; }
                            if (dom == 4) { memoria = delta != 0 ? delta : max - (int)m; achouM = true; }
                        }
                        return achouN && achouM;
                    }
                    return false;
                }
            }
            catch { } // sem nvml/nvapi (AMD, driver muito antigo)
            return false;
        }

        // Undervolt: o clock máximo não diz se a curva entrou. O driver informa o deslocamento de cada ponto dela (só leitura; conferido na RTX 5070 com o driver 621.47)
        public static int Tensao; // mV em que a curva gravada para de subir; 0 = sem undervolt
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FCurva(IntPtr h, byte[] b);
        static byte[] Tabela(uint id, int tam, IntPtr placa)
        {
            IntPtr p = NvApi(id); if (p == IntPtr.Zero) return null; var b = new byte[tam]; BitConverter.GetBytes((uint)(tam | (1 << 16))).CopyTo(b, 0);
            for (int i = 0; i < 4; i++) BitConverter.GetBytes(i == 3 ? 0x7FFFFFFFu : 0xFFFFFFFFu).CopyTo(b, 4 + i * 4);
            return ((FCurva)Marshal.GetDelegateForFunctionPointer(p, typeof(FCurva)))(placa, b) == 0 ? b : null;
        }
        static bool LerPonto(int mv, out int nucleo)
        {
            nucleo = 0;
            try
            {
                var h = new IntPtr[64]; int q; IntPtr p0 = NvApi(0x0150E828), p1 = NvApi(0xE5AC921F); if (p0 == IntPtr.Zero || p1 == IntPtr.Zero) return false; ((FInit)Marshal.GetDelegateForFunctionPointer(p0, typeof(FInit)))();
                if (((FEnum)Marshal.GetDelegateForFunctionPointer(p1, typeof(FEnum)))(h, out q) != 0 || q < 1) return false;
                byte[] estado = Tabela(0x21537AD4, 7208, h[0]), pontos = Tabela(0x23F1B133, 9248, h[0]); if (estado == null || pontos == null) return false; int melhor = -1, perto = 16;
                for (int i = 0; i < 127; i++) { int v = BitConverter.ToInt32(estado, 68 + 28 * i + 8) / 1000; if (Math.Abs(v - mv) < perto) { perto = Math.Abs(v - mv); melhor = i; } }
                if (melhor < 0) return false; nucleo = BitConverter.ToInt32(pontos, 68 + 36 * melhor + 20) / 1000; return true;
            }
            catch { return false; }
        }
        // o que está valendo na placa agora: com undervolt, o deslocamento no ponto mais alto da curva
        static bool Valendo(out int nucleo, out int memoria) { int c; if (!Ler(out nucleo, out memoria)) return false; if (Tensao > 0) { if (!LerPonto(Tensao, out c)) return false; nucleo = c; } return true; }

        // o núcleo anda em degraus de 15 MHz (às vezes dois); a memória é quase exata
        static bool Bate(int lido, int quer, int folga) { return Math.Abs(lido - quer) <= folga; }

        // espera o Afterburner aplicar; null = não deu para ler nesta placa
        public static bool? Entrou(int nucleo, int memoria, int segundos)
        {
            int n, m;
            if (!Valendo(out n, out m)) return null;
            for (int i = 0; i <= segundos; i++)
            {
                if (Valendo(out n, out m) && Bate(n, nucleo, 45) && Bate(m, memoria, 60)) return true;
                Thread.Sleep(1000);
            }
            return false;
        }

        // ---------------------------------------------------------------- teste de estabilidade
        // Calculo = ritmo do fim do teste, com a placa já quente; Pico = o melhor momento
        public class Teste { public int Codigo; public double Banda, Calculo, Pico; public string Texto; }
        public const int SEM_TESTE = -1, PAROU = -2; // Codigo de Teste: o valor não entrou ou falta a ferramenta; a pessoa fechou o app no meio

        public enum Juizo { Fica, Errou, Lenta, Igual, SemProva }
        // O overclock só fica se a placa provar que aguenta e que ficou mais rápida que de fábrica em pelo menos uma das contas.
        // Duas medições seguidas variam 0,7% no máximo. Na Radeon, perder mais que isso em qualquer uma das contas já reprova: lá a única prova é a velocidade.
        // Na NVIDIA o valor é lido na placa: uma conta pode cair até 1,5% (calor de um momento) se a outra subiu, e sem a ferramenta de teste ele fica, com o Guardião vigiando.
        public static Juizo Avaliar(bool amd, Teste fabrica, Teste t)
        {
            if (t.Codigo == 1 || t.Codigo == 2) return Juizo.Errou;
            if (t.Codigo != 0) return amd ? Juizo.SemProva : Juizo.Fica;
            if (fabrica == null || fabrica.Codigo != 0) return amd ? Juizo.SemProva : Juizo.Fica;
            double piso = amd ? 0.992 : 0.985;
            if ((fabrica.Calculo > 0 && t.Calculo > 0 && t.Calculo < fabrica.Calculo * piso) || (fabrica.Banda > 0 && t.Banda > 0 && t.Banda < fabrica.Banda * piso)) return Juizo.Lenta;
            return Subiu(fabrica, t) ? Juizo.Fica : Juizo.Igual;
        }
        // Sobe, mede e desce até a placa ficar firme e mais rápida. Devolve o degrau em que ficou (0 = fábrica) e o motivo.
        // medir(degrau, reabrir) põe o degrau na placa e testa; mudar(de, para) regrava o perfil. Codigo negativo encerra sem decidir.
        public static int Escada(bool amd, int degrau, Teste fabrica, Func<int, bool, Teste> medir, Action<int, int> mudar, Action<string> log, out string motivo, out int parou)
        {
            bool reaberto = false, reabrir = false; motivo = null; parou = 0;
            for (; ; )
            {
                var t = medir(degrau, reabrir); reabrir = false;
                if (t.Codigo < 0) { parou = t.Codigo; return degrau; }
                var n = Avaliar(amd, fabrica, t); bool compara = fabrica != null && fabrica.Codigo == 0 && t.Codigo == 0 && fabrica.Calculo > 0 && fabrica.Banda > 0;
                string dif = compara ? string.Format(CultureInfo.GetCultureInfo("pt-BR"), "cálculo {0:+0.0;-0.0}%, memória {1:+0.0;-0.0}%", (t.Calculo / fabrica.Calculo - 1) * 100, (t.Banda / fabrica.Banda - 1) * 100) : null;
                if (t.Codigo == 0 && t.Pico > 0 && t.Calculo < t.Pico * 0.95) log("a placa perdeu " + ((1 - t.Calculo / t.Pico) * 100).ToString("F0") + "% de velocidade ao esquentar durante o teste");
                if (n == Juizo.Fica) { log(t.Codigo == 0 ? "placa firme: nenhum erro" + (dif != null ? " (" + dif + " contra a fábrica)" : "") : "não deu para testar nesta placa; o Guardião vigia as quedas do driver"); return degrau; }
                if (n == Juizo.Igual && !reaberto) { reaberto = reabrir = true; log("a placa não ficou mais rápida (" + dif + "); abrindo o Afterburner de novo"); continue; }
                motivo = n == Juizo.Errou ? (t.Codigo == 2 ? "o driver de vídeo caiu no teste" : "a placa errou contas no teste") : n == Juizo.Lenta ? "a placa ficou mais lenta que de fábrica (" + dif + ")" : n == Juizo.Igual ? "a placa não ficou mais rápida (" + dif + ")" : "não deu para comparar com a velocidade de fábrica";
                int novo = n == Juizo.SemProva ? 0 : n == Juizo.Igual ? (degrau > 50 ? 50 : 0) : Abaixo(degrau); // sem ganho nenhum em 100%, um degrau só abaixo não muda nada
                log(motivo + ": baixando o overclock para " + novo + "%");
                mudar(degrau, novo); degrau = novo; if (degrau == 0) return 0;
            }
        }
        // a placa ficou mais rápida que de fábrica? serve para qualquer marca (duas medições seguidas variam 0,7% no máximo)
        public static bool Subiu(Teste antes, Teste depois)
        {
            return antes != null && depois != null && ((antes.Calculo > 0 && depois.Calculo > antes.Calculo * 1.012) || (antes.Banda > 0 && depois.Banda > antes.Banda * 1.012));
        }
        public static Teste Testar(int segundos)
        {
            string o = Core.Run(Core.Tool("REI_OcTeste.exe"), segundos.ToString(), (segundos + 60) * 1000) ?? "";
            var t = new Teste { Codigo = Core.Codigo, Texto = o.Trim() };
            var m = Regex.Match(o, @"banda=([\d.]+)"); if (m.Success) double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out t.Banda);
            m = Regex.Match(o, @"gcalc=([\d.]+)"); if (m.Success) double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out t.Pico); t.Calculo = t.Pico;
            m = Regex.Match(o, @"gfim=([\d.]+)"); double fim; if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out fim) && fim > 0) t.Calculo = fim;
            if (!o.Contains("ok=")) t.Codigo = 3;
            return t;
        }

        // NVIDIA: a velocidade de fábrica fica anotada, para o teste que sobrou para o logon também ter com o que comparar
        static string ArqFabrica { get { return Path.Combine(Core.Base, "overclock_fabrica.txt"); } }
        internal static void GuardarFabrica(Teste t) { try { File.WriteAllText(ArqFabrica, string.Join("|", new[] { Placa ?? "", t.Calculo.ToString("R", CultureInfo.InvariantCulture), t.Banda.ToString("R", CultureInfo.InvariantCulture), DateTime.Now.ToString("o") })); } catch { } }
        internal static Teste FabricaGuardada()
        {
            try
            {
                var p = File.ReadAllText(ArqFabrica).Split('|'); double c, b; DateTime q; string placa = Placa ?? PlacaDaNota();
                if (p.Length < 4 || p[0] == "" || p[0] != placa || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out c) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b) || !DateTime.TryParse(p[3], null, DateTimeStyles.RoundtripKind, out q) || (DateTime.Now - q).TotalDays > 7) return null;
                return new Teste { Codigo = 0, Calculo = c, Pico = c, Banda = b };
            }
            catch { return null; }
        }

        // ---------------------------------------------------------------- vigia
        static string Arq { get { return Path.Combine(Core.Base, "overclock.txt"); } } // "degrau|data": 100, 75, 50, 25 ou 0 (% do valor do modelo)
        // a nota leva o código da placa: trocou de placa, o degrau da antiga não vale para a nova
        public static string Placa;
        internal static string PlacaDaNota() { try { var p = File.ReadAllText(Arq).Trim().Split('|'); return p.Length > 2 && p[2].StartsWith("VEN_") ? p[2] : null; } catch { return null; } }
        static string Nota(int degrau) { string p = Placa ?? PlacaDaNota(); return degrau + "|" + DateTime.Now.ToString("o") + (p == null ? "" : "|" + p); }
        public static string CodigoDaPlaca(string pnp) { var m = Regex.Match(pnp ?? "", @"(?i)VEN_[0-9A-F]{4}&DEV_[0-9A-F]{4}(&SUBSYS_[0-9A-F]{8})?"); return m.Success ? m.Value.ToUpperInvariant() : null; }
        // desligar e ligar o overclock não apaga o que já se aprendeu: recomeça do degrau em que esta placa ficou firme (a nota vale 30 dias)
        public static int DegrauAprendido()
        {
            int d; DateTime q; string p = PlacaDaNota();
            return LerNota(out d, out q) && (p == null || Placa == null || p == Placa) && (DateTime.Now - q).TotalDays < 30 ? d : 100;
        }
        public static void Anotar(int degrau) { try { if (!Core.Simular) File.WriteAllText(Arq, Nota(degrau), Encoding.UTF8); } catch { } }
        // gravado antes de testar: se o PC travar ou apagar no meio do teste, o próximo logon fica sabendo e baixa o degrau
        static string ArqRegra { get { return Path.Combine(Core.Base, "overclock_regra.txt"); } }
        public static void AnotarRegra() { try { if (!Core.Simular && !File.Exists(ArqRegra)) File.WriteAllText(ArqRegra, "6.3"); } catch { } }
        public static void AnotarTeste(int degrau) { try { if (!Core.Simular) File.WriteAllText(Arq, Nota(degrau) + "|testando", Encoding.UTF8); } catch { } }
        // gravado no Afterburner sem ter passado pelo teste (a placa não aceitou na hora, ou a ferramenta faltou): o guardião testa quando o valor entrar
        public static void AnotarSemTeste(int degrau) { try { if (!Core.Simular) File.WriteAllText(Arq, Nota(degrau) + "|semteste", Encoding.UTF8); } catch { } }
        internal static bool SemTeste() { try { return File.Exists(Arq) && File.ReadAllText(Arq).Trim().EndsWith("|semteste", StringComparison.Ordinal); } catch { return false; } }
        // a placa de vídeo deste PC ainda é a da nota? Sem resposta do Windows, vale que sim
        internal static bool MesmaPlaca(string daNota, IEnumerable<string> noPc)
        {
            var l = noPc.Select(CodigoDaPlaca).Where(x => x != null).ToList();
            return daNota == null || l.Count == 0 || l.Any(x => x.StartsWith(daNota) || daNota.StartsWith(x));
        }
        static List<string> PlacasDoPc()
        {
            var r = new List<string>();
            try { using (var s = new System.Management.ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_VideoController")) foreach (System.Management.ManagementObject o in s.Get()) using (o) r.Add(Convert.ToString(o["PNPDeviceID"])); } catch { }
            return r;
        }
        static bool Trocada()
        {
            if (MesmaPlaca(PlacaDaNota(), PlacasDoPc())) return false;
            Core.Log("overclock: a placa de vídeo foi trocada; o overclock era da antiga e não vale para esta");
            var est = Otim.Est ?? Core.CarregarEstado(); const string M = "a placa de vídeo foi trocada: otimize de novo, ou desligue e ligue aqui, para calcular o overclock desta"; string v;
            if (est.Ativos.Contains("afterburneroc") && !(est.Falhas.TryGetValue("afterburneroc", out v) && v == M)) { est.Falhas["afterburneroc"] = M; Core.SalvarEstado(est); }
            return true;
        }
        static bool ParouNoTeste() { try { return File.Exists(Arq) && File.ReadAllText(Arq).Trim().EndsWith("|testando", StringComparison.Ordinal); } catch { return false; } }
        public static bool LerNota(out int degrau, out DateTime desde)
        {
            degrau = 100; desde = DateTime.MinValue;
            try
            {
                if (!File.Exists(Arq)) return false;
                var p = File.ReadAllText(Arq).Trim().Split('|');
                return p.Length >= 2 && int.TryParse(p[0], out degrau) && DateTime.TryParse(p[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out desde);
            }
            catch { return false; }
        }

        // Desligamentos errados (Kernel-Power 41). Nem toda tela azul vira evento 1001 (sem despejo de memória gravado, não vira): o código dela também fica aqui.
        // segurados = a pessoa segurou o botão de energia, que é o que se faz quando a tela trava. Queda de luz não conta como overclock.
        public static void Desligou(DateTime desde, out int total, out int video, out int segurados)
        {
            total = video = segurados = 0; string q = desde.ToUniversalTime().ToString("o");
            try
            {
                using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and TimeCreated[@SystemTime>'" + q + "']]]")))
                    for (EventRecord e = r.ReadEvent(); e != null; e = r.ReadEvent())
                        using (e) { total++; string x = e.ToXml(); if (TelaAzulDeVideo(x)) video++; else if (Regex.IsMatch(x, @"Name=['""]PowerButtonTimestamp['""]>(?!0<)\d+<")) segurados++; }
            }
            catch (Exception e) { Core.Log("overclock: não leu os desligamentos (" + e.Message + ")"); }
        }
        internal static bool TelaAzulDeVideo(string xml)
        {
            var m = Regex.Match(xml, @"Name=['""]BugcheckCode['""]>(\d+)<"); int c;
            return m.Success && int.TryParse(m.Groups[1].Value, out c) && new[] { 0x113, 0x116, 0x117, 0x119, 0x141 }.Contains(c);
        }

        // quedas do driver de vídeo no registro do Windows: 4101 (parou e foi recuperado), 153 da NVIDIA quando é TDR, e tela azul de vídeo
        public static int Quedas(DateTime desde) { return HorasDasQuedas(desde).Count; }
        public static List<DateTime> HorasDasQuedas(DateTime desde)
        {
            var n = new List<DateTime>(); string q = desde.ToUniversalTime().ToString("o");
            string xp = "*[System[TimeCreated[@SystemTime>'" + q + "'] and (EventID=4101 or EventID=153 or EventID=1001)]]";
            try
            {
                using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, xp)))
                    for (EventRecord e = r.ReadEvent(); e != null; e = r.ReadEvent())
                        using (e)
                        {
                            string texto = string.Join(" ", e.Properties.Select(p => Convert.ToString(p.Value)));
                            if (e.Id == 4101 && e.ProviderName == "Display" && !Regex.IsMatch(texto, @"(?i)\b(igfx\w*|iigd\w*|igdkmd\w*|ki\d+\w*|BasicDisplay)\b")) n.Add(e.TimeCreated ?? DateTime.Now); // queda do vídeo integrado da Intel não é culpa do overclock da dedicada
                            else if (e.Id == 153 && e.ProviderName == "nvlddmkm" && texto.IndexOf("TDR", StringComparison.OrdinalIgnoreCase) >= 0) n.Add(e.TimeCreated ?? DateTime.Now);
                            else if (e.Id == 1001 && e.ProviderName == "Microsoft-Windows-WER-SystemErrorReporting" && Regex.IsMatch(texto, @"(?i)0x0*(113|116|117|119|141)\b")) n.Add(e.TimeCreated ?? DateTime.Now);
                        }
            }
            catch (Exception e) { Core.Log("overclock: não leu o registro de eventos (" + e.Message + ")"); }
            return n;
        }

        public static int Abaixo(int degrau) { return degrau > 75 ? 75 : degrau > 50 ? 50 : degrau > 25 ? 25 : 0; }

        // Primeira coisa do Guardião, antes de o Afterburner abrir (ele espera 90 s): se o PC caiu, o degrau baixa antes de o overclock voltar para a placa.
        public static int BaixarSeCaiu()
        {
            int degrau; DateTime desde; Afterburner.PerfilInterrompido();
            if (!LerNota(out degrau, out desde) || !Core.Backup.Any(m => m.Tipo == "ini" && m.Item == "afterburneroc")) return 0;
            if (Trocada()) return 0;
            int quedas = Quedas(desde), fez = 0, total, video, segurados; Desligou(desde, out total, out video, out segurados);
            string porque = "o driver de vídeo caiu " + Math.Max(quedas, video) + (Math.Max(quedas, video) == 1 ? " vez" : " vezes");
            if (quedas == 0 && video == 0 && total > 0 && ParouNoTeste()) { quedas = 1; porque = "o PC desligou no meio do teste"; }
            else if (quedas == 0 && video == 0 && segurados >= 2) { quedas = 1; porque = "o PC travou e foi desligado no botão " + segurados + " vezes"; }
            else quedas = Math.Max(quedas, video);
            if (quedas > 0 && degrau > 0)
            {
                int novo = Abaixo(degrau);
                Core.Log("overclock: " + porque + " desde " + desde.ToString("dd/MM HH:mm") + "; baixando de " + degrau + "% para " + novo + "%");
                Afterburner.Fechar();
                Afterburner.MudarDegrau(degrau, novo); if (novo == 0) Afterburner.EnergiaDeFabrica();
                if (SemTeste() && novo > 0) AnotarSemTeste(novo); else Anotar(novo); Afterburner.Abrir(); fez++;
                if (novo == 0) NaoServe(porque + " com o overclock ligado");
            }
            else if (ParouNoTeste()) AnotarSemTeste(degrau); // o app foi fechado no meio do teste, sem queda nenhuma: falta testar
            return fez;
        }

        // o clock já voltou ao de fábrica; o app desliga o cartão na próxima vez que abrir
        static void NaoServe(string motivo) { if (Otim.Est == null) Otim.Est = Core.CarregarEstado(); Piora.Marcar("afterburneroc", motivo); }

        // no fim do Guardião. Devolve quantas correções fez.
        public static int Vigiar()
        {
            int degrau, fez = 0; DateTime desde;
            if (!LerNota(out degrau, out desde) || !Core.Backup.Any(m => m.Tipo == "ini" && m.Item == "afterburneroc")) return 0;
            if (degrau > 0 && MesmaPlaca(PlacaDaNota(), PlacasDoPc()))
            {
                // até a 6.2, a Radeon ficava com o overclock mesmo sem ficar mais rápida: quem veio de lá prova de novo, uma vez
                int vn, vm; if (!File.Exists(ArqRegra) && !SemTeste() && (!Afterburner.ValoresGravados(out vn, out vm) || (vn == 0 && vm == 0))) { AnotarSemTeste(degrau); Core.Log("overclock: conferindo de novo se a placa fica mesmo mais rápida"); }
                AnotarRegra();
                // a tarefa dele espera 90 s depois do logon e o Guardião chega antes: só é defeito se ele não abrir nem depois disso
                for (int t = 0; t < 75 && !Testes.Cancelado && !Afterburner.Rodando && Reverter.TarefaExiste("MSIAfterburner"); t += 5) Thread.Sleep(5000);
                // o Afterburner pode ter sido fechado antes de aplicar: abre de novo
                int n, m, qn, qm;
                if (Afterburner.ValoresGravados(out qn, out qm) && Valendo(out n, out m) && (qn != 0 || qm != 0) && !(Bate(n, qn, 45) && Bate(m, qm, 60)) && Entrou(qn, qm, 20) == false)
                {
                    Afterburner.Fechar(); Afterburner.Abrir(); fez++;
                    Core.Log("overclock: não estava valendo na placa; Afterburner reaberto" + (Entrou(qn, qm, 25) == true ? " e agora está" : ", mas ainda não entrou"));
                }
                else if (!Afterburner.Rodando && Afterburner.Instalado) { Afterburner.Abrir(); fez++; Core.Log("overclock: o Afterburner não estava aberto; aberto de novo"); } // Radeon: não há leitura do valor na placa
                fez += Provar(degrau);
            }
            return fez;
        }

        static int Adiadas() { int n = 0; try { string f = Path.Combine(Core.Base, "overclock_adiado.txt"); if (File.Exists(f)) int.TryParse(File.ReadAllText(f), out n); } catch { } return n; }
        // quantas vezes seguidas o teste foi adiado por ter algo em tela cheia
        static int Adiou(bool zerar = false)
        {
            string f = Path.Combine(Core.Base, "overclock_adiado.txt"); int n = 0; try { if (zerar) File.Delete(f); else { if (File.Exists(f)) int.TryParse(File.ReadAllText(f), out n); File.WriteAllText(f, (++n).ToString()); } } catch { } return n;
        }
        // overclock gravado sem teste: agora que está valendo na placa, testa; se errar, desce e testa de novo no próximo logon
        static int Provar(int degrau)
        {
            if (!SemTeste() || Testes.Cancelado) return 0;
            int qn, qm; bool gravou = Afterburner.ValoresGravados(out qn, out qm), amd = qn == 0 && qm == 0; // Radeon: não há leitura do valor na placa
            bool tem = Core.TemTool("REI_OcTeste.exe"), cheia = Calma.TelaCheia();
            // na Radeon, overclock sem prova não fica esperando para sempre
            string semProva = !amd ? null : !tem ? "a ferramenta que testa a placa não está no lugar" : (cheia ? Adiou() : Adiadas()) >= 3 ? "não deu para testar em 3 inicializações do Windows" : null;
            if (semProva != null)
            {
                Core.Log("overclock: " + semProva + "; sem prova ele não fica"); Afterburner.Fechar(); Afterburner.MudarDegrau(degrau, 0); Afterburner.EnergiaDeFabrica(); Anotar(0); Adiou(true); NaoServe(semProva + ", e sem prova o overclock não fica"); Afterburner.Abrir(); return 1;
            }
            if (!Afterburner.Rodando || cheia || !tem) return 0;
            if (gravou && Entrou(qn, qm, 5) == false) return 0; // ainda não entrou: testaria a placa de fábrica
            Teste fabrica = null;
            // a pessoa abriu um jogo no meio do teste: ele derrubaria o FPS dela e a conta sairia errada. Fica para o próximo logon; na Radeon, na terceira vez, o overclock sai
            Func<bool> largar = () =>
            {
                if (Testes.Cancelado) { AnotarSemTeste(degrau); return true; }
                if (!Calma.TelaCheia()) return false;
                AnotarSemTeste(degrau); Core.Log("overclock: um jogo abriu no meio do teste; fica para o próximo logon"); Adiou(); return true;
            };
            // de fábrica primeiro, com a placa mais fria: se ela perde velocidade ao esquentar, quem sai prejudicado é o overclock, nunca a fábrica
            if (amd) { fabrica = Afterburner.FabricaDaRadeon(); if (largar()) return 0; Thread.Sleep(9000); if (largar()) return 0; } else fabrica = FabricaGuardada();
            Core.Log("overclock: ficou sem teste da última vez; testando agora (30 s)");
            AnotarTeste(degrau); DateTime inicio = DateTime.Now; var t = Testar(30);
            if (Quedas(inicio) > 0) t.Codigo = 2;
            if ((Testes.Cancelado || (t.Codigo != 1 && t.Codigo != 2)) && largar()) return 0; // conta errada ou driver caído vale mesmo com jogo aberto
            Adiou(true);
            var n = Avaliar(amd, fabrica, t);
            // NVIDIA: a fábrica foi medida outro dia, com o PC quieto, e o logon tem programas abrindo. Uma medição só não tira um overclock bom
            if (!amd && (n == Juizo.Igual || n == Juizo.Lenta))
            {
                Core.Log("overclock: nesta medição a placa não ficou mais rápida que de fábrica; repetindo antes de decidir"); Thread.Sleep(20000); if (largar()) return 0;
                inicio = DateTime.Now; t = Testar(30); if (Quedas(inicio) > 0) t.Codigo = 2;
                if ((Testes.Cancelado || (t.Codigo != 1 && t.Codigo != 2)) && largar()) return 0; if (t.Codigo > 2) { AnotarSemTeste(degrau); return 0; } n = Avaliar(amd, fabrica, t);
            }
            if (n == Juizo.Fica) { Anotar(degrau); Core.Log(t.Codigo == 0 ? "overclock: placa firme" : "overclock: não deu para testar nesta placa; o Guardião vigia as quedas do driver"); return 0; }
            int novo = n == Juizo.SemProva ? 0 : n == Juizo.Igual ? (degrau > 50 ? 50 : 0) : Abaixo(degrau); Core.Log("overclock: " + (n == Juizo.Errou ? "a placa não ficou firme em " + degrau + "%" : n == Juizo.Lenta ? "a placa ficou mais lenta que de fábrica" : n == Juizo.Igual ? "a placa não ficou mais rápida que de fábrica" : "não deu para comparar com a velocidade de fábrica") + "; baixando para " + novo + "%");
            Thread.Sleep(5000); Afterburner.Fechar(); Afterburner.MudarDegrau(degrau, novo); if (novo == 0) Afterburner.EnergiaDeFabrica(); // sem overclock, a energia extra só esquenta
            if (novo > 0) AnotarSemTeste(novo); else { Anotar(0); NaoServe(n == Juizo.Errou ? "a placa não ficou firme" : n == Juizo.Lenta ? "a placa ficou mais lenta que de fábrica" : n == Juizo.Igual ? "a placa não ficou mais rápida que de fábrica" : "não deu para comparar com a velocidade de fábrica"); }
            Afterburner.Abrir(); return 1;
        }
    }
}
