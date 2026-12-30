// Quem está pesando: consumo médio de cada programa desde que foi aberto. Só lê e conta; não fecha nada.
// Usa a média (tempo de processador / tempo aberto) em vez de uma olhada de um segundo, que pega pico à toa e perde quem pesa o dia todo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace REIOtimizador
{
    public static class Pesados
    {
        public class Uso { public string Nome, Pasta; public double Nucleos, MB; }

        // junta os vários processos do mesmo programa (navegador, Discord); quem abriu há menos de 10 min ainda está carregando e não entra na conta do processador
        public static List<Uso> Medir()
        {
            var r = new List<Uso>(); int eu = Process.GetCurrentProcess().Id; string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        if (p.Id == eu) continue;
                        string exe = p.MainModule.FileName; // protegido (antivírus, anti-cheat) lança e fica de fora
                        if (exe.StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                        double aberto = (DateTime.Now - p.StartTime).TotalSeconds;
                        r.Add(new Uso { Nome = Amigavel(p), Pasta = Path.GetDirectoryName(exe), Nucleos = aberto >= 600 ? p.TotalProcessorTime.TotalSeconds / aberto : 0, MB = p.WorkingSet64 / 1048576.0 });
                    }
                    catch { }
            return r.GroupBy(u => u.Nome, StringComparer.OrdinalIgnoreCase).Select(g => new Uso { Nome = g.Key, Pasta = g.First().Pasta, Nucleos = g.Sum(x => x.Nucleos), MB = g.Sum(x => x.MB) }).ToList();
        }
        static string Amigavel(Process p)
        {
            string d = null; try { d = p.MainModule.FileVersionInfo.FileDescription; } catch { }
            return string.IsNullOrWhiteSpace(d) || d.Length > 40 ? p.ProcessName : d.Trim();
        }

        // processador: 4% do total ou mais, em média, o tempo todo. Memória: 12% da RAM ou mais, e só onde ela falta (até 16 GB)
        public static string Dica(List<Uso> usos, int threads, double ramGB, IEnumerable<string> pastasDeJogo)
        {
            var jogos = pastasDeJogo.Select(x => x.TrimEnd('\\') + "\\").ToList();
            var fora = usos.Where(u => !jogos.Any(j => ((u.Pasta ?? "") + "\\").StartsWith(j, StringComparison.OrdinalIgnoreCase))).ToList();
            var linhas = new List<string>();
            foreach (var u in fora.OrderByDescending(x => x.Nucleos / Math.Max(1, threads) + (ramGB > 0 ? x.MB / 1024 / ramGB : 0)))
            {
                double cpu = 100 * u.Nucleos / Math.Max(1, threads); bool pc = cpu >= 4, pm = ramGB > 0 && ramGB <= 16.5 && u.MB / 1024 >= ramGB * 0.12;
                if (!pc && !pm) continue;
                linhas.Add(u.Nome + " (" + (pc ? cpu.ToString("0") + "% do processador em média" : "") + (pc && pm ? " e " : "") + (pm ? (u.MB / 1024).ToString("0.0") + " GB de memória" : "") + ")");
                if (linhas.Count == 4) break;
            }
            return linhas.Count == 0 ? null : "Pesando por trás dos jogos agora: " + string.Join("; ", linhas) + ". Feche antes de jogar o que não for usar. A medição é deste PC e conta desde que cada programa abriu.";
        }
    }
}
