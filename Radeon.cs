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
            if (File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll"))) return null;
            // o caminho muda conforme o item "AMD: driver mais novo" vale ou não neste PC
            if (AmdExtra.SemDriver(an)) return "a AMD não lança mais driver para esta placa, e o que está instalado não tem a interface que o app usa";
            if (an.Notebook) return "o driver AMD deste notebook é antigo e não tem a interface que o app usa: atualize pelo site do fabricante do notebook e abra o app de novo";
            return "o driver AMD deste PC é antigo e não tem a interface que o app usa: ative 'AMD: driver mais novo' (em Ajustes > Opções avançadas > GPU & Jogos), reinicie e abra o app de novo";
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
                // menos atraso entre o comando e a tela (como a baixa latência da NVIDIA), mas segura a CPU e custa FPS na placa que já está no limite:
                // em PC fraco fica como a pessoa deixou (mesmo critério do Reflex no CS2, que lá deu até +17% de FPS desligado)
                case "antilag": return !fraco && v == 0 ? "1" : null;
                case "aa": case "aniso": return v >= 100 ? "0" : null; // o resto do número é o nível guardado
                case "vsync": return v >= 2 ? "1" : null; // 1 = só quando o jogo pede (o padrão da AMD)
                case "tess": return fraco && !(v / 100 == 2 && v % 100 <= 8) ? "208" : null; // em PC fraco; no resto a AMD já escolhe
                default: return null;
            }
        }

        public static void Perfil(string id, Analise an)
        {
            lido = null;
            if (Core.Simular) { Core.Log("   [simulação] tiraria os limites do Radeon Software"); return; }
            if (!Core.TemTool(EXE)) throw new Exception("a ferramenta do driver AMD não está disponível");
            string o = Core.Run(Core.Tool(EXE), "ler", 20000) ?? "";
            var linhas = o.Split('\n').Select(x => x.Trim().Split('|')).Where(x => x.Length == 4).ToList();
            if (Core.Codigo != 0 || linhas.Count == 0) throw new Exception("o driver AMD não respondeu (" + Regex.Replace(o, @"\s+", " ").Trim() + "); se acabou de instalar o driver, reinicie o PC e tente de novo; se não, atualize o driver (nada foi mudado)");
            int certos = 0, pedidos = 0; bool esyncSaiu = false;
            Action<List<string[]>, Func<string, bool>> passo = (ls, quais) => { foreach (var x in ls)
            {
                if (!quais(x[2])) continue;
                int v; if (!int.TryParse(x[3], out v) || !NOME.ContainsKey(x[2])) continue;
                string alvo = Alvo(x[2], v, an.Fraco); if (alvo == null) continue;
                // "antes" é sempre o que a pessoa tinha na primeira leitura (o V-Sync relido depois do Enhanced Sync volta ao valor dela)
                string antes = linhas.Where(l => l[0] == x[0] && l[2] == x[2]).Select(l => l[3]).FirstOrDefault() ?? x[3];
                int a0; if (x[2] == "vsync" && ls != linhas && int.TryParse(antes, out a0) && a0 < 2) alvo = antes; // ela tinha "sempre desligado": volta a ele, não a "o jogo decide"
                pedidos++;
                bool novo = Core.Find("radeon", x[0], x[2]) == null;
                Core.Registrar(new Mudanca { Item = id, Tipo = "radeon", Alvo = x[0], Nome = x[2], Antes = antes, Depois = alvo, Existia = true });
                Core.Run(Core.Tool(EXE), "por \"" + x[0] + "\" " + x[2] + " " + alvo, 20000);
                if (Core.Codigo == 0) { certos++; if (x[2] == "esync") esyncSaiu = true; Core.Log("   " + x[1] + ": " + NOME[x[2]] + (x[2] == "tess" ? "" : x[2] == "antilag" ? " ligado" : x[2] == "aa" || x[2] == "mlaa" ? " desligada" : " desligado")); continue; }
                Core.Log("   " + x[1] + ": o driver recusou a mudança: " + NOME[x[2]]);
                // recusou: volta ao que era e tira do backup, para o interruptor não prometer o que não fez
                Core.Run(Core.Tool(EXE), "por \"" + x[0] + "\" " + x[2] + " " + x[3], 20000);
                if (novo) { Core.Backup.RemoveAll(b => b.Tipo == "radeon" && b.Alvo == x[0] && b.Nome == x[2]); Core.SalvarBackup(); }
            } };
            passo(linhas, k => true);
            // a AMD documenta que, ao desligar o Enhanced Sync, o driver religa o V-Sync que estava guardado: relê e confere o V-Sync de novo
            if (esyncSaiu)
            {
                string o2 = Core.Run(Core.Tool(EXE), "ler", 20000) ?? "";
                if (Core.Codigo == 0) passo(o2.Split('\n').Select(x => x.Trim().Split('|')).Where(x => x.Length == 4).ToList(), k => k == "vsync");
                else Core.Log("   aviso: não deu para reler o V-Sync depois do Enhanced Sync; confira no Radeon Software se ele ficou ligado");
            }
            // uma opção pode mexer em outra: o que ficou no driver, se já está bom, é o valor do app (o guardião e o desfazer comparam com ele)
            if (certos > 0)
            {
                var fim = (Core.Run(Core.Tool(EXE), "ler", 20000) ?? "").Split('\n').Select(x => x.Trim().Split('|')).Where(x => x.Length == 4).ToList(); bool trocou = false;
                foreach (var m in Core.Backup.Where(b => b.Tipo == "radeon"))
                {
                    var x = fim.FirstOrDefault(l => l[0] == m.Alvo && l[2] == m.Nome); int v;
                    if (x != null && x[3] != m.Depois && int.TryParse(x[3], out v) && Alvo(m.Nome, v, an.Fraco) == null) { m.Depois = x[3]; trocou = true; }
                }
                if (trocou) Core.SalvarBackup();
            }
            if (pedidos == 0) Core.Log("   o Radeon Software já está sem limite de FPS nem efeito forçado");
            else if (certos == 0) throw new Exception("o driver AMD recusou as mudanças");
        }

        // Guardião: atualizar o driver da AMD pode voltar tudo ao padrão de fábrica
        public static int Vigiar()
        {
            var meus = Core.Backup.Where(m => m.Tipo == "radeon").ToList(); int fix = 0; bool atualizou = Reverter.SistemaMudou, mudou = false;
            if (meus.Count == 0 || !Core.TemTool(EXE)) return 0;
            // duas voltas: desligar o Enhanced Sync faz o driver religar o V-Sync guardado
            for (int volta = 0; volta < 2; volta++)
            {
                string o = Core.Run(Core.Tool(EXE), "ler", 20000) ?? ""; bool esync = false;
                foreach (var m in meus.Where(x => !x.DaPessoa))
                {
                    var x = o.Split('\n').Select(l => l.Trim().Split('|')).FirstOrDefault(l => l.Length == 4 && l[0] == m.Alvo && l[2] == m.Nome);
                    int v; if (x == null) { if (atualizou && !m.Refazer) { m.Refazer = mudou = true; } continue; } // o driver ainda não respondeu: confere de novo no próximo logon
                    if ( !int.TryParse(x[3], out v) || Alvo(m.Nome, v, m.Nome != "antilag") == null) { if (m.Refazer) { m.Refazer = false; mudou = true; } continue; } // só se voltou a prender: escolha melhor da pessoa fica
                    if (!atualizou && !m.Refazer) { m.DaPessoa = mudou = true; Core.Log("guardião: Radeon: " + NOME[m.Nome] + (m.Nome == "aa" || m.Nome == "mlaa" || m.Nome == "tess" ? " foi mudada" : " foi mudado") + " no Radeon Software; ficou como está"); continue; } // sem atualização no meio, foi a pessoa
                    Core.Run(Core.Tool(EXE), "por \"" + m.Alvo + "\" " + m.Nome + " " + m.Depois, 20000);
                    if (Core.Codigo == 0) { fix++; if (m.Refazer) { m.Refazer = false; mudou = true; } if (m.Nome == "esync") esync = true; Core.Log("guardião: Radeon: " + NOME[m.Nome] + (m.Nome == "aa" || m.Nome == "mlaa" || m.Nome == "tess" ? " corrigida" : " corrigido")); }
                }
                if (!esync) break;
                atualizou = true; // o V-Sync que o driver religar agora foi por causa nossa
            }
            if (mudou) Core.SalvarBackup();
            return fix;
        }

        // o que o driver tinha quando o desfazer começou: voltar uma opção mexe em outra (Enhanced Sync e V-Sync), e isso não é escolha da pessoa
        static string lido; static int lidoEm;
        public static bool Desfazer(Mudanca m)
        {
            if (!Core.TemTool(EXE)) return false;
            if (lido == null || unchecked(Environment.TickCount - lidoEm) > 60000) { lido = Core.Run(Core.Tool(EXE), "ler", 20000) ?? ""; lidoEm = Environment.TickCount; }
            var agora = lido.Split('\n').Select(l => l.Trim().Split('|')).FirstOrDefault(l => l.Length == 4 && l[0] == m.Alvo && l[2] == m.Nome);
            if (agora != null && agora[3] != m.Depois && !m.Refazer) { Core.Log("   " + (NOME.ContainsKey(m.Nome) ? NOME[m.Nome] : m.Nome) + (m.Nome == "aa" || m.Nome == "mlaa" || m.Nome == "tess" ? " foi mudada" : " foi mudado") + " no Radeon Software: fica como está"); return true; }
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
