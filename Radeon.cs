// Placa AMD: opções do Radeon Software que prendem ou pesam no FPS, pela API oficial da AMD (ferramenta REI_Radeon, em tools/).
// O valor de antes de cada opção fica guardado e volta ao desligar; cada mudança é relida do driver.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class Radeon
    {
        const string EXE = "REI_Radeon.exe";
        public static string Motivo(Analise an)
        {
            if (!an.Amd) return "só para placas AMD";
            return File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll")) ? null : "o driver AMD deste PC não tem a interface que o app usa; instale o driver completo da AMD (com o Radeon Software)";
        }

        static readonly Dictionary<string, string> NOME = new Dictionary<string, string> {
            { "chill", "Radeon Chill (baixa o FPS quando você para)" }, { "teto", "limite de FPS do driver" }, { "vsync", "V-Sync forçado pelo driver" },
            { "aa", "suavização forçada pelo driver" }, { "mlaa", "suavização morfológica" }, { "aniso", "filtro anisotrópico forçado" }, { "tess", "tesselação no máximo 8x" },
            { "esync", "Enhanced Sync (um V-Sync da AMD)" }, { "antilag", "Radeon Anti-Lag" } };

        // o valor que interessa para cada opção; null = já está bom
        internal static string Alvo(string chave, int v, bool fraco)
        {
            switch (chave)
            {
                case "chill": case "teto": case "mlaa": case "esync": return v != 0 ? "0" : null;
                case "antilag": return v == 0 ? "1" : null; // menos atraso entre o comando e a tela (o mesmo da baixa latência da NVIDIA)
                case "aa": case "aniso": return v >= 100 ? "0" : null; // o resto do número é o nível guardado
                case "vsync": return v >= 2 ? "1" : null; // 1 = só quando o jogo pede (o padrão da AMD)
                case "tess": return fraco && !(v / 100 == 2 && v % 100 <= 8) ? "208" : null; // em PC fraco; no resto a AMD já escolhe
                default: return null;
            }
        }

        public static void Perfil(string id, Analise an)
        {
            if (Core.Simular) { Core.Log("   [simulação] tiraria os limites do Radeon Software"); return; }
            if (!Core.TemTool(EXE)) throw new Exception("a ferramenta do driver AMD não está disponível");
            string o = Core.Run(Core.Tool(EXE), "ler", 20000) ?? "";
            var linhas = o.Split('\n').Select(x => x.Trim().Split('|')).Where(x => x.Length == 4).ToList();
            if (Core.Codigo != 0 || linhas.Count == 0) throw new Exception("o driver AMD não respondeu (" + Regex.Replace(o, @"\s+", " ").Trim() + "); atualize o driver e tente de novo");
            int certos = 0, pedidos = 0;
            foreach (var x in linhas)
            {
                int v; if (!int.TryParse(x[3], out v) || !NOME.ContainsKey(x[2])) continue;
                string alvo = Alvo(x[2], v, an.Fraco); if (alvo == null) continue;
                pedidos++;
                bool novo = Core.Find("radeon", x[0], x[2]) == null;
                Core.Registrar(new Mudanca { Item = id, Tipo = "radeon", Alvo = x[0], Nome = x[2], Antes = x[3], Depois = alvo, Existia = true });
                Core.Run(Core.Tool(EXE), "por \"" + x[0] + "\" " + x[2] + " " + alvo, 20000);
                if (Core.Codigo == 0) { certos++; Core.Log("   " + x[1] + ": " + NOME[x[2]] + (x[2] == "tess" ? "" : x[2] == "antilag" ? " ligado" : " desligado")); continue; }
                Core.Log("   " + x[1] + ": o driver recusou " + NOME[x[2]]);
                // recusou: volta ao que era e tira do backup, para o interruptor não prometer o que não fez
                Core.Run(Core.Tool(EXE), "por \"" + x[0] + "\" " + x[2] + " " + x[3], 20000);
                if (novo) { Core.Backup.RemoveAll(b => b.Tipo == "radeon" && b.Alvo == x[0] && b.Nome == x[2]); Core.SalvarBackup(); }
            }
            if (pedidos == 0) Core.Log("   o Radeon Software já está sem limite de FPS nem efeito forçado");
            else if (certos == 0) throw new Exception("o driver AMD recusou as mudanças");
        }

        // Guardião: atualizar o driver da AMD pode voltar tudo ao padrão de fábrica
        public static int Vigiar()
        {
            var meus = Core.Backup.Where(m => m.Tipo == "radeon").ToList(); int fix = 0;
            if (meus.Count == 0 || !Core.TemTool(EXE)) return 0;
            string o = Core.Run(Core.Tool(EXE), "ler", 20000) ?? "";
            foreach (var m in meus)
            {
                var x = o.Split('\n').Select(l => l.Trim().Split('|')).FirstOrDefault(l => l.Length == 4 && l[0] == m.Alvo && l[2] == m.Nome);
                int v; if (x == null || !int.TryParse(x[3], out v) || Alvo(m.Nome, v, true) == null) continue; // só se voltou a prender: escolha melhor da pessoa fica
                Core.Run(Core.Tool(EXE), "por \"" + m.Alvo + "\" " + m.Nome + " " + m.Depois, 20000);
                if (Core.Codigo == 0) { fix++; Core.Log("guardião: Radeon: " + NOME[m.Nome] + " corrigido"); }
            }
            return fix;
        }

        public static bool Desfazer(Mudanca m)
        {
            if (!Core.TemTool(EXE)) return false;
            Core.Run(Core.Tool(EXE), "por \"" + m.Alvo + "\" " + m.Nome + " " + m.Antes, 20000);
            int cod = Core.Codigo; bool driver = File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll"));
            // "não achei" só vale se o driver listou alguma placa; lista vazia é o driver ainda acordando ou esperando reinício
            bool listou = cod == 3 && (Core.Run(Core.Tool(EXE), "ler", 20000) ?? "").IndexOf('|') >= 0;
            if (listou || (cod == 2 && !driver)) { Core.Log("   a placa AMD ou a opção não está mais neste PC; nada para voltar"); return true; }
            if (cod == 2 || cod == 3) Core.Log("   o driver AMD não respondeu agora; reinicie o PC e tente de novo (o valor de antes continua guardado)");
            return cod == 0;
        }
    }
}
