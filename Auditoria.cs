// Conferência de verdade (--auditar=arquivo.txt): liga cada otimização no Windows, relê o valor, desfaz e confere se voltou igual.
// Entra só o que muda apenas valores do registro; serviços, rede, drivers, tela, energia e limpeza ficam de fora.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace REIOtimizador
{
    public static class Auditoria
    {
        static string Ler(Mudanca m)
        {
            int b = m.Alvo.IndexOf('\\'); string tipo, valor;
            return Core.RegGet(m.Alvo.Substring(0, b), m.Alvo.Substring(b + 1), m.Nome, out tipo, out valor) ? tipo + ":" + valor : null;
        }
        static string Ver(string v) { return v == null ? "(não existe)" : v.Length > 60 ? v.Substring(0, 60) + "…" : v; }

        // o que não é registro, mas tem um estado que dá para fotografar: antes, ligado e depois de desfazer
        static string Foto(string id)
        {
            switch (id)
            {
                case "energia": return Core.Run("powercfg.exe", "/list", 10000);
                case "timerestavel": return Core.Run("bcdedit.exe", "/enum {current}", 15000);
                case "defender": return Core.PS("Get-MpPreference | Select-Object EnableLowCpuPriority, ScanAvgCPULoadFactor, ScanOnlyIfIdleEnabled | ConvertTo-Json -Compress", 30000);
                case "horadojogo": string l = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Hora do jogo.lnk"); return "atalho: " + File.Exists(l);
                case "fpslivre": case "cs2leve": case "cs2res": case "cs2reflex": case "cs2hz": case "cs2hud": case "configjogos": case "gtafivem": case "unrealleve":
                    return string.Join("\n", Core.Backup.Where(m => m.Tipo == "arquivo").Select(m => m.Alvo).Concat(alvos).Distinct().OrderBy(x => x).Select(f => f + " " + (File.Exists(f) ? Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(File.ReadAllBytes(f))) : "-")));
            }
            return null;
        }
        static List<string> alvos = new List<string>();

        public static int Rodar(string saida)
        {
            var rel = new StringBuilder(); int certos = 0, errados = 0, fora = 0;
            Core.Base = Path.Combine(Core.Base, "auditoria"); Core.Bin = Path.Combine(Core.Base, "bin"); // não encosta no backup de verdade
            Directory.CreateDirectory(Core.Base); Core.ExtrairFerramentas();
            Otim.An = Analisador.Rodar(); Otim.Est = new Estado(); Core.Backup.Clear();
            foreach (var it in Catalogo.Montar(Otim.An))
            {
                if (it.Acao || it.Id == "jogo") continue;
                if (it.Id == "horadojogo" && Foto(it.Id) == "atalho: True") { fora++; rel.AppendLine("--     " + it.Id.PadRight(18) + " já está ligado; não mexi no atalho"); continue; }
                if (it.Motivo != null) { fora++; rel.AppendLine("--     " + it.Id.PadRight(18) + " não se aplica: " + it.Motivo); continue; }
                try
                {
                    Core.Simular = true; Core.Backup.Clear(); it.Aplicar();
                    var plano = Core.Backup.ToList(); Core.Backup.Clear(); Core.Simular = false;
                    alvos = plano.Where(m => m.Tipo == "arquivo").Select(m => m.Alvo).ToList();
                    string foto = plano.Count == 0 ? null : Foto(it.Id);
                    if (foto != null)
                    {
                        it.Aplicar(); string ligado = Foto(it.Id); int f2 = Reverter.Item(it.Id); string depois = Foto(it.Id);
                        string erro = (ligado == foto ? " | ligar não mudou nada" : "") + (depois != foto ? " | NÃO VOLTOU ao que era" : "") + (f2 > 0 ? " | " + f2 + " não desfez" : "");
                        if (erro == "") certos++; else errados++;
                        rel.AppendLine((erro == "" ? "OK     " : "FALHOU ") + it.Id.PadRight(18) + " estado do Windows mudou e voltou igual" + erro);
                        continue;
                    }
                    if (plano.Count == 0 || plano.Any(m => m.Tipo != "reg")) { fora++; rel.AppendLine("--     " + it.Id.PadRight(18) + " " + (plano.Count == 0 ? "nada a mudar neste PC" : "de fora: mexe em " + string.Join(", ", plano.Select(m => m.Tipo).Distinct()))); continue; }
                    var antes = plano.Select(Ler).ToList(); var erros = new List<string>();
                    it.Aplicar();
                    foreach (var m in Core.Backup.Where(x => x.Tipo == "reg")) if (!Reverter.MesmoValor(m.Kind, ValorDe(Ler(m)), m.Depois)) erros.Add("NÃO ENTROU " + m.Alvo + "\\" + m.Nome + ": queria " + Ver(m.Depois) + ", está " + Ver(Ler(m)));
                    int n = Core.Backup.Count, falhas = Reverter.Item(it.Id);
                    if (n == 0) erros.Add("o Windows não deixou mudar nada");
                    if (falhas > 0) erros.Add(falhas + " não desfez");
                    for (int i = 0; i < plano.Count; i++) { string agora = Ler(plano[i]); if (agora != antes[i]) erros.Add("NÃO VOLTOU " + plano[i].Alvo + "\\" + plano[i].Nome + ": era " + Ver(antes[i]) + ", está " + Ver(agora)); }
                    if (erros.Count == 0) certos++; else errados++;
                    rel.AppendLine((erros.Count == 0 ? "OK     " : "FALHOU ") + it.Id.PadRight(18) + " " + n + " valor(es) entraram e voltaram" + (erros.Count == 0 ? "" : " | " + string.Join(" | ", erros)));
                }
                catch (Exception e) { errados++; Core.Simular = false; rel.AppendLine("FALHOU " + it.Id.PadRight(18) + " " + e.Message); try { Reverter.Item(it.Id); } catch { } }
            }
            rel.AppendLine("total: " + certos + " certos, " + errados + " com problema, " + fora + " de fora | sobrou no backup: " + Core.Backup.Count);
            File.WriteAllText(saida, rel.ToString(), Encoding.UTF8);
            return errados;
        }
        static string ValorDe(string v) { return v == null ? null : v.Substring(v.IndexOf(':') + 1); }
    }
}
