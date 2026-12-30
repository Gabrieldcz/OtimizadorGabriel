// Quem gasta processador com o PC parado, inclusive serviço do Windows e programa protegido (indexador, antivírus, atualização), que o exame normal não consegue abrir.
// Lê a tabela de processos do próprio Windows, a mesma do Gerenciador de Tarefas. Não abre, não fecha e não muda nada.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace REIOtimizador
{
    public static class Parado
    {
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int classe, IntPtr buf, int tam, out int precisa);
        public struct Proc { public string Nome; public long Criado, Tempo; } // Tempo em 100 ns (usuário + sistema)
        // todos os processos, sem abrir nenhum. Vazio = o Windows não respondeu
        public static Dictionary<long, Proc> Foto()
        {
            var r = new Dictionary<long, Proc>(); if (IntPtr.Size != 8) return r; int tam = 1 << 20;
            for (int vez = 0; vez < 6; vez++)
            {
                IntPtr b = Marshal.AllocHGlobal(tam);
                try
                {
                    int precisa, st = NtQuerySystemInformation(5, b, tam, out precisa);
                    if (st == unchecked((int)0xC0000004)) { tam = Math.Max(tam * 2, precisa + 65536); continue; }
                    if (st != 0) return r;
                    for (long p = b.ToInt64(); ; )
                    {
                        var q = new IntPtr(p); int prox = Marshal.ReadInt32(q, 0); short len = Marshal.ReadInt16(q, 0x38); IntPtr txt = Marshal.ReadIntPtr(q, 0x40); long id = Marshal.ReadInt64(q, 0x50);
                        if (id != 0) r[id] = new Proc { Nome = len > 0 && txt != IntPtr.Zero ? Marshal.PtrToStringUni(txt, len / 2) : "System", Criado = Marshal.ReadInt64(q, 0x20), Tempo = Marshal.ReadInt64(q, 0x28) + Marshal.ReadInt64(q, 0x30) };
                        if (prox == 0) return r; p += prox;
                    }
                }
                finally { Marshal.FreeHGlobal(b); }
            }
            return r;
        }
        // % de um núcleo, por programa, entre duas fotos. Processo que nasceu no meio conta desde o começo dele
        internal static Dictionary<string, double> Gasto(Dictionary<long, Proc> a, Dictionary<long, Proc> b, double segundos)
        {
            var g = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); if (segundos <= 0) return g;
            foreach (var x in b) { Proc v; double d = x.Value.Tempo - (a.TryGetValue(x.Key, out v) && v.Criado == x.Value.Criado ? v.Tempo : 0), s; g.TryGetValue(x.Value.Nome, out s); g[x.Value.Nome] = s + Math.Max(0, d) / 1e7 / segundos * 100; }
            return g;
        }
        internal static bool DoApp(string nome) { return nome.StartsWith("REI_", StringComparison.OrdinalIgnoreCase) || nome.StartsWith("OtimizadorGabriel", StringComparison.OrdinalIgnoreCase); }

        // nome do arquivo, o que é, o que fazer, cartão do app que resolve (ou null)
        static readonly string[][] CONHECE = {
            new[] { "SearchIndexer.exe SearchProtocolHost.exe SearchFilterHost.exe", "o indexador de arquivos do Windows", "ele para quando termina; se nunca terminar, tire pastas grandes em Configurações > Privacidade e segurança > Pesquisa no Windows", "indexacao" },
            new[] { "MsMpEng.exe MpDefenderCoreService.exe", "o antivírus do Windows", "costuma ser uma varredura, que acaba sozinha", "defender" },
            new[] { "TiWorker.exe TrustedInstaller.exe MoUsoCoreWorker.exe wuauclt.exe", "uma atualização do Windows sendo instalada", "deixe terminar e reinicie antes de jogar", null },
            new[] { "CompatTelRunner.exe", "a coleta de dados da Microsoft", "acaba sozinha", "telemetria" },
            new[] { "OneDrive.exe", "o OneDrive sincronizando", "pause pelo ícone da nuvem antes de jogar", null },
            new[] { "steam.exe steamwebhelper.exe", "a Steam", "veja se há download ou atualização de jogo", null },
            new[] { "msedge.exe chrome.exe brave.exe firefox.exe opera.exe", "o navegador", "feche as abas com vídeo ou anúncio antes de jogar", null } };
        // com o PC parado, 10% de um núcleo o tempo todo já é trabalho de verdade. null = ninguém pesando
        internal static string Frase(Dictionary<string, double> g, Func<string, string> cartaoDesligado)
        {
            var l = new List<string>(); var vistos = new HashSet<string>();
            foreach (var x in g.Where(v => v.Value >= 5 && !DoApp(v.Key) && v.Key != "System" && !v.Key.Equals("dwm.exe", StringComparison.OrdinalIgnoreCase)).OrderByDescending(v => v.Value))
            {
                var c = CONHECE.FirstOrDefault(k => k[0].Split(' ').Contains(x.Key, StringComparer.OrdinalIgnoreCase)); string nome = c == null ? x.Key : c[0]; if (!vistos.Add(nome)) continue;
                double soma = c == null ? x.Value : g.Where(v => c[0].Split(' ').Contains(v.Key, StringComparer.OrdinalIgnoreCase)).Sum(v => v.Value); if (soma < 10) continue;
                string card = c == null || c[3] == null ? null : cartaoDesligado(c[3]);
                l.Add((c == null ? x.Key : c[1] + " (" + x.Key + ")") + " gasta " + soma.ToString("0") + "% de um núcleo" + (c == null ? "" : ": " + c[2]) + (card == null ? "" : ". O cartão \"" + card + "\" ajuda"));
                if (l.Count == 3) break;
            }
            return l.Count == 0 ? null : "Com o PC parado, " + string.Join("; ", l) + ".";
        }
        public static string Medir(int segundos, Func<bool> parar, List<Item> itens)
        {
            var a = Foto(); var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < segundos) { if (parar()) return null; Thread.Sleep(500); }
            var g = Gasto(a, Foto(), t.Elapsed.TotalSeconds); if (g.Count == 0) return null;
            Core.Log("PC parado, quem gastou mais em " + segundos + " s: " + string.Join(", ", g.OrderByDescending(x => x.Value).Take(4).Select(x => x.Key + " " + x.Value.ToString("0.0") + "%")) + " (de um núcleo)");
            return Frase(g, id => { var it = itens.FirstOrDefault(i => i.Id == id); return it != null && it.Motivo == null && !Otim.Est.Ativos.Contains(id) ? it.Titulo : null; });
        }
    }
}
