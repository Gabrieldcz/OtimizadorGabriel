// O que a pessoa sente fora do jogo: quanto o Windows demora para ligar. Quem mede é o próprio Windows (evento 100 do diagnóstico de desempenho), nos dois lados do mesmo jeito.
// Memória livre fica fora: o ANTES roda com o PC ligado há horas e o DEPOIS logo depois de ligar, e a diferença seria só isso.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class DiaADia
    {
        public class Boot { public DateTime Quando; public double Total, Mesa; public int Programas; } // segundos; Mesa = até a área de trabalho
        // um evento em XML. null = não serve (primeira vez depois de instalar o Windows, ou sem os números)
        internal static Boot DoXml(string xml)
        {
            Func<string, string> v = k => { var m = Regex.Match(xml, "<Data Name=['\"]" + k + "['\"]>([^<]*)</Data>"); return m.Success ? m.Groups[1].Value : null; };
            double t, p; int n; DateTime q; // vale a hora em que o PC ligou: o evento só é gravado de 4 a 111 minutos depois
            if (v("BootIsRebootAfterInstall") == "true" || !double.TryParse(v("BootTime"), out t) || !double.TryParse(v("MainPathBootTime"), out p) || t <= 0 || !DateTime.TryParse(v("BootStartTime"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out q)) return null;
            int.TryParse(v("BootNumStartupApps"), out n); return new Boot { Quando = q, Total = t / 1000, Mesa = p / 1000, Programas = n };
        }
        public static List<Boot> Ler()
        {
            var l = new List<Boot>();
            try
            {
                using (var r = new EventLogReader(new EventLogQuery("Microsoft-Windows-Diagnostics-Performance/Operational", PathType.LogName, "*[System[EventID=100]]") { ReverseDirection = true }))
                    for (int i = 0; i < 40; i++) using (var e = r.ReadEvent()) { if (e == null) break; var b = DoXml(e.ToXml()); if (b != null) l.Add(b); }
            }
            catch { } // registro desligado (o Windows grava só com o diagnóstico ligado): sem número, sem linha
            return l;
        }
        static double Meio(IEnumerable<double> v) { var o = v.OrderBy(x => x).ToList(); return o[o.Count / 2]; }
        // até 3 inicializações de cada lado do ANTES, a do meio. null = falta um dos lados
        internal static string Comparar(List<Boot> l, DateTime antes, bool semRapida, bool semHibernar = false)
        {
            var a = l.Where(b => b.Quando < antes && b.Quando > antes.AddDays(-30)).OrderByDescending(b => b.Quando).Take(3).ToList(); var d = l.Where(b => b.Quando > antes).OrderByDescending(b => b.Quando).Take(3).ToList();
            if (a.Count == 0 || d.Count == 0) return null;
            double ta = Meio(a.Select(x => x.Total)), td = Meio(d.Select(x => x.Total)), dif = td - ta;
            // a mesma máquina varia uns 5 s sem mudar nada: só conta se todas as de agora ficaram para o mesmo lado de todas as de antes
            bool mudou = Math.Abs(dif) > 2 && (dif > 0 ? d.Min(x => x.Total) > a.Max(x => x.Total) : d.Max(x => x.Total) < a.Min(x => x.Total));
            string s = "Ligar o Windows: " + ta.ToString("0") + " s antes, " + td.ToString("0") + " s agora (até a área de trabalho: " + Meio(a.Select(x => x.Mesa)).ToString("0") + " e " + Meio(d.Select(x => x.Mesa)).ToString("0") + " s)";
            if (!mudou) s += ". Praticamente igual"; else if (dif > 0) s += ". Ficou mais lento" + (semRapida ? ": o app desligou a Inicialização Rápida. Para voltar, desligue \"Sem Inicialização Rápida\" em Sistema" : semHibernar ? ": sem hibernação, a Inicialização Rápida sai junto. Para voltar, desligue \"Sem hibernação\" em Sistema" : "");
            if (d.Count == 1) s += ". Só uma inicialização medida: a primeira depois de mudanças costuma ser mais lenta";
            return s + ".";
        }
        public static string Frase(string dataAntes)
        {
            DateTime q; if (string.IsNullOrEmpty(dataAntes) || !DateTime.TryParse(dataAntes, out q)) return null;
            try { return Comparar(Ler(), q, Otim.Est != null && Otim.Est.Ativos.Contains("fastboot"), Otim.Est != null && Otim.Est.Ativos.Contains("hibernacao")); } catch { return null; }
        }
    }
}
