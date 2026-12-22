// Motor de prova: uma opção ajuda, atrapalha ou não muda nada NESTE PC? Compara "sem" e "com" intercalados, no mesmo jogo aberto.
// Regra (a mesma dos testes do Otimizador): ordem A B B A B A A B, 4 pares; vale se passar de 2 vezes o erro, de 2% e for na mesma direção em todos os pares.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace REIOtimizador
{
    public static class Prova
    {
        public enum R { SemDados, Ajuda, Atrapalha, Igual }
        public class Medida { public double Fps, Low, Low01, Fundo; public string Quem; public bool Valeu = true; }
        public class Par { public Medida A, B; }
        public class Laudo { public R Resultado; public double Ganho, Erro, Low; public int Pares, Descartados; public string Culpado; internal List<Par> Bons = new List<Par>(); }

        public const int PARES = 4; public const double MINIMO = 2;          // abaixo de 2% o mesmo ajuste já deu diferença contra ele mesmo
        const double FUNDO_A_MAIS = 25;                                       // % de um núcleo acima do normal da sessão: outro programa acordou no meio
        public static readonly bool[] ORDEM = { false, true, true, false, true, false, false, true }; // true = com a opção

        static double Mediana(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l.Count == 0 ? 0 : l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
        // média maior que 'vezes' o erro dela, maior que o mínimo, e com no máximo 'contra' pares indo para o outro lado
        static bool Provado(List<double> d, double minimo, double vezes, int contra, out double media, out double erro)
        {
            double m = media = d.Average(); double e = Math.Sqrt(d.Sum(x => (x - m) * (x - m)) / (d.Count - 1) / d.Count); erro = 2 * e;
            return Math.Abs(m) > vezes * e && Math.Abs(m) > minimo && d.Count(x => Math.Sign(x) != Math.Sign(m)) <= contra;
        }
        static bool Serve(double a, double b) { return a > 0 && b > 0 && !double.IsNaN(a) && !double.IsNaN(b) && !double.IsInfinity(a) && !double.IsInfinity(b); }

        public static Laudo Julgar(List<Par> pares)
        {
            var l = new Laudo(); var todas = pares.SelectMany(p => new[] { p.A, p.B }).Where(x => x != null && x.Valeu).ToList(); double normal = Mediana(todas.Select(x => x.Fundo));
            var bons = new List<Par>();
            foreach (var p in pares)
            {
                var sujo = new[] { p.A, p.B }.FirstOrDefault(x => x != null && x.Valeu && x.Fundo > normal + FUNDO_A_MAIS);
                if (p.A != null && p.B != null && p.A.Valeu && p.B.Valeu && sujo == null && Serve(p.A.Fps, p.B.Fps)) bons.Add(p); else { l.Descartados++; if (sujo != null) l.Culpado = sujo.Quem; }
            }
            return Conta(l, bons, 2, 3.2, 0);
        }
        // o 1% low balança bem mais que a média e são duas contas a mais: exige mais folga para acusar
        static Laudo Conta(Laudo l, List<Par> bons, double vezes, double vezesLow, int contra)
        {
            l.Bons = bons; l.Pares = bons.Count; if (bons.Count < PARES) return l;
            Func<Func<Medida, double>, List<double>> dif = f => bons.Where(p => Serve(f(p.A), f(p.B))).Select(p => (f(p.B) - f(p.A)) / f(p.A) * 100).ToList();
            double m, e; bool fps = Provado(dif(x => x.Fps), MINIMO, vezes, contra, out m, out e); l.Ganho = m; l.Erro = e;
            bool cai = false; foreach (var f in new Func<Medida, double>[] { x => x.Low, x => x.Low01 }) { var d = dif(f); if (d.Count < PARES) continue; double ml, el; bool p = Provado(d, 4, vezesLow, contra, out ml, out el); if (l.Low == 0) l.Low = ml; if (p && ml < 0) cai = true; }
            // média maior com queda pior conta como piora
            l.Resultado = cai || (fps && m < 0) ? R.Atrapalha : fps ? R.Ajuda : R.Igual;
            return l;
        }
        // duas sessões do jogo: só "ajuda" quem passou nas duas. Sorte passa em uma, dificilmente nas duas
        // Duas aberturas do jogo: os pares das duas entram na mesma conta, com uma folga maior (3,5 vezes o erro na média, 4 nas quedas).
        // As duas precisam apontar para o mesmo lado; uma dizendo que ajuda e a outra que atrapalha vale como "não fez diferença".
        public static Laudo Confirmar(Laudo um, Laudo dois)
        {
            var l = new Laudo { Descartados = um.Descartados + dois.Descartados, Culpado = dois.Culpado ?? um.Culpado };
            if (um.Pares < PARES || dois.Pares < PARES) { l.Pares = um.Pares + dois.Pares; return l; }
            Conta(l, um.Bons.Concat(dois.Bons).ToList(), 3.5, 4, 1);
            if (l.Resultado == R.Ajuda && !(um.Ganho > 0 && dois.Ganho > 0 && um.Resultado != R.Atrapalha && dois.Resultado != R.Atrapalha)) l.Resultado = R.Igual;
            if (l.Resultado == R.Atrapalha && !(um.Ganho < 0 && dois.Ganho < 0) && !(um.Low < 0 && dois.Low < 0)) l.Resultado = R.Igual;
            return l;
        }
        public static string Frase(string nome, Laudo l, bool confirmado)
        {
            string g = Math.Abs(l.Ganho).ToString("0.0") + "%";
            switch (l.Resultado)
            {
                case R.Ajuda: return nome + (confirmado ? " ajuda neste PC: +" : " parece ajudar neste PC: +") + g + " de FPS no teste do CS2" + (confirmado ? ", em duas sessões do jogo." : ". Falta repetir em outra sessão.");
                case R.Atrapalha: return nome + (confirmado ? " atrapalha neste PC: " : " parece atrapalhar neste PC: ") + (l.Ganho < 0 ? "-" + g + " de FPS" : "o FPS médio subiu " + g + ", mas as quedas pioraram") + " no teste do CS2" + (confirmado ? ", em duas sessões do jogo." : ". Falta repetir em outra sessão.");
                case R.Igual: return nome + " não fez diferença no teste do CS2 (" + (l.Ganho >= 0 ? "+" : "-") + g + ", dentro do ruído).";
                default: return "Não deu para medir " + nome + ": " + (l.Culpado != null ? l.Culpado + " trabalhou no meio do teste. Feche e tente de novo." : "sobraram poucas medições boas.");
            }
        }

        // ------------------------------------------------ quanto os outros programas gastaram durante uma medição
        internal class Fundo
        {
            readonly Dictionary<long, Parado.Proc> ini = Parado.Foto(); readonly Stopwatch t = Stopwatch.StartNew(); readonly string jogo;
            public Fundo(string jogo) { this.jogo = jogo + ".exe"; }
            public void Fim(Medida m)
            {
                var g = Parado.Gasto(ini, Parado.Foto(), t.Elapsed.TotalSeconds).Where(x => !x.Key.Equals(jogo, StringComparison.OrdinalIgnoreCase) && !Parado.DoApp(x.Key)).ToList();
                m.Fundo = g.Sum(x => x.Value); m.Quem = g.Count == 0 ? null : g.OrderByDescending(x => x.Value).First().Key;
            }
        }

        // ------------------------------------------------ uma opção, com o jogo já aberto
        public class Candidato { public string Id, Nome; public Func<bool> Com, Sem; public bool ComNoFim; } // Com/Sem: false = não deu para trocar
        // Mede uma opção numa sessão. No fim deixa como estava (ComNoFim). null = cancelado ou não trocou
        public static Laudo Medir(Candidato c, Func<Medida> medir, Func<bool> parar, Action<string> etapa)
        {
            var pares = new List<Par>(); Laudo l = null; bool trocou = true;
            try
            {
                for (int volta = 0; volta < 2; volta++) // sobrou par sujo: mais uma volta, só do que falta
                {
                    int falta = volta == 0 ? PARES : Math.Min(PARES, PARES - l.Pares);
                    for (int i = 0; i < falta; i++)
                    {
                        var par = new Par(); pares.Add(par);
                        for (int k = 0; k < 2; k++)
                        {
                            if (parar()) return null;
                            bool com = ORDEM[2 * i + k]; etapa(c.Nome + ": medição " + (2 * i + k + 1) + " de " + 2 * falta + (volta > 0 ? " (repetindo)" : ""));
                            if (!(com ? c.Com() : c.Sem())) { trocou = false; return null; }
                            var m = medir(); if (com) par.B = m; else par.A = m;
                        }
                    }
                    l = Julgar(pares); if (l.Pares >= PARES) break;
                }
                return l;
            }
            finally { if (!(c.ComNoFim ? c.Com() : c.Sem()) && trocou) Core.Log("prova: " + c.Nome + " não voltou ao que estava; tente ligar ou desligar no cartão"); }
        }

        // ------------------------------------------------ diário: PC desligado no meio volta ao que era na próxima abertura
        static string Arq { get { return Path.Combine(Core.Base, "prova.json"); } }
        internal static void Anotar(string id, bool ligada) { Core.GravarSeguro(Arq, Core.Json.Serialize(new Dictionary<string, string> { { "id", id }, { "ligada", ligada ? "1" : "0" }, { "quando", DateTime.Now.ToString("s") } })); }
        internal static void Limpar() { try { File.Delete(Arq); } catch { } }
        public static void DevolverPendente(List<Item> itens)
        {
            try
            {
                if (Core.Simular || !File.Exists(Arq)) return;
                var d = Core.LerJson<Dictionary<string, string>>(Arq); string id, on; if (d == null || !d.TryGetValue("id", out id) || !d.TryGetValue("ligada", out on)) { Limpar(); return; }
                var it = itens.FirstOrDefault(x => x.Id == id); bool quer = on == "1"; if (it == null) { Limpar(); return; }
                // não confia na lista de ligadas: o app pode ter morrido com os valores já trocados e a lista ainda velha. Ligar ou desligar de novo não faz mal
                if (!quer && !Otim.Est.Ativos.Contains(id) && !Core.Backup.Any(m => m.Item == id || (m.Tambem != null && m.Tambem.Contains(id)))) { Limpar(); return; }
                Core.Log("prova interrompida: \"" + it.Titulo + "\" volta a ficar " + (quer ? "ligada" : "desligada")); if (quer ? Otim.Ativar(it) : Otim.Desativar(it)) Limpar();
            }
            catch (Exception e) { Core.Log("aviso: prova interrompida: " + e.Message); }
        }
    }
}
