// "118 de 120 valendo": relê o que o app mudou, sem consertar nada, e diz o que o Windows desfez. O que não dá para ler nunca conta como certo.
// Aqui também: o texto de "Copiar resultado", sem nome, pasta pessoal, e-mail, número de série nem endereço de rede.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace REIOtimizador
{
    public static class Valendo
    {
        public enum Situacao { Certo, Desfeito, DaPessoa, NaoConferido }
        public class Linha { public string Id, Motivo; public Situacao S; }

        // ler: "" = está como o app deixou; null = não dá para ler; outro texto = o que está diferente
        public static List<Linha> Conferir(IEnumerable<string> ativos, List<Mudanca> backup, Func<Mudanca, string> ler)
        {
            var r = new List<Linha>(); var lido = new Dictionary<Mudanca, string>();
            foreach (var id in ativos)
            {
                var ms = backup.Where(m => m.Item == id || (m.Tambem != null && m.Tambem.Contains(id))).ToList();
                var l = new Linha { Id = id, S = Situacao.NaoConferido, Motivo = ms.Count == 0 ? "o PC já estava assim antes do app" : null }; r.Add(l); if (ms.Count == 0) continue;
                var meus = ms.Where(m => !m.DaPessoa).ToList(); if (meus.Count == 0) { l.S = Situacao.DaPessoa; l.Motivo = "você mudou depois, fora do app"; continue; }
                var dif = new List<string>(); bool cego = false;
                foreach (var m in meus) { string v; if (!lido.TryGetValue(m, out v)) { try { v = ler(m); } catch { v = null; } lido[m] = v; } if (v == null) cego = true; else if (v != "") dif.Add(v); }
                if (dif.Count > 0) { l.S = Situacao.Desfeito; l.Motivo = dif[0] + (dif.Count > 1 ? " e mais " + (dif.Count - 1) : ""); }
                else if (cego) l.Motivo = "parte dela não dá para reler"; else l.S = Situacao.Certo;
            }
            return r;
        }
        public static string Frase(List<Linha> l)
        {
            if (l.Count == 0) return "Nenhuma opção ligada."; int c = l.Count(x => x.S == Situacao.Certo), d = l.Count(x => x.S == Situacao.Desfeito), n = l.Count(x => x.S == Situacao.NaoConferido), p = l.Count(x => x.S == Situacao.DaPessoa);
            return c + " de " + l.Count + (l.Count == 1 ? " opção conferida" : " opções conferidas") + " e valendo" + (d > 0 ? ", " + d + (d == 1 ? " diferente" : " diferentes") + " do que o app deixou (mudou por fora: o Windows, outro programa ou você)" : "") + (p > 0 ? ", " + p + " que você mudou depois" : "") + (n > 0 ? ", " + n + " que não dá para conferir" : "") + ".";
        }

        public static List<Linha> Agora(Estado est)
        {
            var bk = Core.Backup.ToList(); var drs = bk.Where(m => m.Tipo == "drs" && !m.DaPessoa).ToList(); var nv = new Dictionary<Mudanca, string>();
            if (drs.Count > 0 && Core.TemTool("REI_NvDrs.exe"))
            {
                string s = Core.Run(Core.Tool("REI_NvDrs.exe"), "get " + string.Join(" ", drs.Select(m => m.Nome).Distinct()), 20000) ?? "";
                foreach (var x in Reverter.LerNvidia(drs, s, false)) nv[x.Key] = !Regex.IsMatch(s, "(?im)^" + Regex.Escape(x.Key.Nome) + "=") ? null : x.Value == null ? "" : "opção " + x.Key.Nome + " do painel da NVIDIA";
            }
            string plano = null; List<Tela.Monitor> telas = null;
            return Conferir(est.Ativos.ToList(), bk, m =>
            {
                if (Core.DeOutra(m)) return null;
                switch (m.Tipo)
                {
                    case "drs": { string v; return nv.TryGetValue(m, out v) ? v : null; }
                    case "reg": return Registro(m);
                    case "power_ativo": plano = plano ?? Regex.Match(Core.Run("powercfg.exe", "/getactivescheme", 10000) ?? "", @"[0-9a-fA-F]{8}-[0-9a-fA-F-]{27}").Value; return plano == "" ? null : plano.Equals(m.Depois, StringComparison.OrdinalIgnoreCase) ? "" : "outro plano de energia está ativo";
                    case "bcd": { string v = Core.BcdGet(m.Nome); return Core.Codigo != 0 ? null : string.Equals(v, m.Depois, StringComparison.OrdinalIgnoreCase) ? "" : m.Nome + " na inicialização do Windows"; }
                    case "tarefa": if (m.Alvo == "OtimizadorGabriel_Continuar") return ""; Core.Run("schtasks.exe", "/Query /TN \"" + m.Alvo + "\"", 10000); return Core.Codigo == 0 ? "" : Core.Codigo == 1 ? "a tarefa " + m.Alvo + " sumiu" : null;
                    case "tela": { int hz; telas = telas ?? Tela.Listar(); var t = Tela.DaMudanca(telas, m); return t == null || !int.TryParse(m.Depois, out hz) ? null : t.Atual >= hz ? "" : t.Nome + " em " + t.Atual + " Hz"; }
                    default: return null; // arquivos, rede e driver AMD têm conferência própria ao ligar
                }
            });
        }
        static string Registro(Mudanca m)
        {
            string h = m.Alvo.Substring(0, 4), p = m.Alvo.Substring(5), k, v; bool ex = Core.RegGet(h, p, m.Nome, out k, out v);
            if (m.Nome == "PagingFiles" || m.Alvo.EndsWith("\\AppCompatFlags\\Layers") || m.Alvo.Contains("\\StartupApproved\\") || m.Alvo.Contains("\\AppModel\\SystemAppData\\")) return null; // o Windows ou a pessoa reescrevem de outro jeito
            if (m.Nome == "DirectXUserGlobalSettings") return Regex.Matches(m.Depois ?? "", @"(SwapEffectUpgradeEnable|VRROptimizeEnable)=\d").Cast<Match>().All(x => (v ?? "").Contains(x.Value)) ? "" : m.Nome;
            if (p.EndsWith("\\UserGpuPreferences", StringComparison.OrdinalIgnoreCase)) { string q = Regex.Match(m.Depois ?? "", @"GpuPreference=\d+").Value; return q == "" ? null : Regex.IsMatch(v ?? "", "(^|;)" + q + "(;|$)") ? "" : System.IO.Path.GetFileName(m.Nome) + " na placa dedicada"; }
            return ex && Reverter.MesmoValor(k, v, m.Depois) ? "" : !ex && string.IsNullOrEmpty(m.Depois) ? "" : m.Nome;
        }

        // ------------------------------------------------------------ copiar resultado
        // tira o que identifica a pessoa, venha de onde vier
        public static string Limpar(string s, string usuario, string maquina)
        {
            s = s ?? "";
            s = Regex.Replace(s, @"(?i)[a-z]:\\(users|usu[aá]rios|documents and settings)\\[^\\\r\n""]+", @"C:\...");
            s = Regex.Replace(s, @"(?i)[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}", "(e-mail)");
            s = Regex.Replace(s, @"(?i)\b([0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b", "(endereço)");
            s = Regex.Replace(s, @"(?<![\d.])(?!0\.)(\d{1,3}\.){3}\d{1,3}(?![\d.])", x => EhIp(x.Value) ? "(endereço)" : x.Value);
            s = Regex.Replace(s, @"(?i)\bS-1-5-21(-\d+){3,4}\b", "(conta)");
            s = Regex.Replace(s, @"\b7656119\d{10}\b", "(conta Steam)");
            foreach (var n in new[] { maquina, usuario }) if (!string.IsNullOrEmpty(n) && n.Length >= 3) s = Regex.Replace(s, @"(?i)(?<![\p{L}\d])" + Regex.Escape(n) + @"(?![\p{L}\d])", "(nome)");
            return s;
        }
        // quem mais usa este PC: o nome das outras contas também é dado pessoal
        public static List<string> Contas()
        {
            var r = new List<string>(); try { foreach (var d in System.IO.Directory.GetDirectories(System.IO.Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)))) r.Add(System.IO.Path.GetFileName(d)); } catch { }
            return r.Where(x => x.Length >= 3 && !new[] { "Public", "Default", "All Users", "Default User" }.Contains(x, StringComparer.OrdinalIgnoreCase)).ToList();
        }
        public static string Limpar(string s, IEnumerable<string> nomes)
        {
            s = Regex.Replace(s ?? "", @"(?i)\bda conta .+? deste PC", "de outra conta deste PC");
            foreach (var n in nomes.Where(x => !string.IsNullOrEmpty(x) && x.Length >= 3).OrderByDescending(x => x.Length)) s = Regex.Replace(s, @"(?i)(?<![\p{L}\d])" + Regex.Escape(n) + @"(?![\p{L}\d])", "(nome)");
            return s;
        }
        // versão de driver tem 4 números como um endereço: endereço é só 1 a 255, e driver passa disso
        static bool EhIp(string s) { return s.Split('.').All(x => { int n; return int.TryParse(x, out n) && n <= 255; }); }

        public static string Resultado(string versao, Analise an, Estado est, List<Item> itens, string tabela, List<Linha> conf, string usuario, string maquina)
        {
            var sb = new StringBuilder(); Func<string, string> t = id => { var i = itens.FirstOrDefault(x => x.Id == id); return i == null ? id : i.Titulo; };
            sb.AppendLine("OTIMIZADOR GABRIEL " + versao + " - RESULTADO");
            sb.AppendLine("Processador: " + an.Cpu + " (" + an.Nucleos + " núcleos, " + an.Threads + " threads)"); sb.AppendLine("Placa de vídeo: " + an.GpuNome + ", driver " + an.GpuDriver); sb.AppendLine("Memória: " + an.RamTexto);
            sb.AppendLine("Placa-mãe: " + an.Placa); sb.AppendLine("Disco do Windows: " + (an.Incerto.Contains("discoSsd") ? "não lido" : an.DiscoSsd ? "SSD" : "HD")); sb.AppendLine("Windows: " + an.Windows + (an.Notebook ? " (notebook)" : ""));
            sb.AppendLine().AppendLine(string.IsNullOrWhiteSpace(tabela) ? "Ainda sem teste de antes e depois." : "ANTES E DEPOIS\r\n" + tabela.TrimEnd());
            if (conf != null) { sb.AppendLine().AppendLine(Frase(conf)); foreach (var x in conf.Where(x => x.S == Situacao.Desfeito)) sb.AppendLine("  desfeita: " + t(x.Id) + " (" + x.Motivo + ")"); }
            if (est.Piorou != null && est.Piorou.Count > 0) { sb.AppendLine().AppendLine("NÃO AJUDOU NESTE PC"); foreach (var x in est.Piorou.Keys) sb.AppendLine("  " + (x == Piora.PACOTE ? "o conjunto" : t(x)) + ": " + Piora.Motivo(x)); }
            if (est.Falhas.Count > 0) { sb.AppendLine().AppendLine("NÃO APLICOU"); foreach (var x in est.Falhas) sb.AppendLine("  " + t(x.Key) + ": " + x.Value); }
            sb.AppendLine().AppendLine("LIGADAS (" + est.Ativos.Count + "): " + string.Join(", ", est.Ativos));
            return Limpar(sb.ToString(), usuario, maquina);
        }
    }
}
