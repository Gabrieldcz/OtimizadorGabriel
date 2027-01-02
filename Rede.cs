using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace REIOtimizador
{
    // Rede de segurança: o app não pode deixar nenhum PC pior do que encontrou.
    // Julga o teste do jogo, repete quando sai pior, procura o culpado desligando um grupo por vez e deixa desligado só o que piorou.
    // A decisão não toca no PC: recebe quem mede, liga e desliga. Por isso dá para provar todos os casos com medição de mentira.
    public enum Veredito { SemJogo, NaoCompara, Melhorou, Empatou, Piorou }

    public class Caca // procura em andamento, gravada antes de cada passo: se o app fechar no meio, a próxima abertura continua daqui
    {
        public string Etapa = "repetir"; // repetir | grupo | confirmar | devolver | apertar | contraprova | marcar | tudo
        public int Grupo, Volta, Medidas, Retomadas;
        public List<string> Desligadas = new List<string>(), Soltas = new List<string>(); // Soltas: religadas neste passo, para voltar a desligar se piorar
        public Dictionary<string, double> Ruim = new Dictionary<string, double>(), Boa = new Dictionary<string, double>();
        public List<string> Perdidas = new List<string>(); // religar falhou: a pessoa precisa saber
        public bool Parada; public string Calor; // Parada: a pessoa mandou parar, só continua pelo botão. Calor: o que o DEPOIS viu da placa quente, que as repetições não medem
        public string Data; // do ANTES em que a procura começou: teste novo, procura nova
    }

    // o que não ajudou neste PC: fica fora do 1 clique e do Guardião até a pessoa religar no cartão, ou até trocar placa, processador ou driver
    public static class Piora
    {
        public const string PACOTE = "*"; // o conjunto piorou e o culpado não apareceu
        public static string Assinatura(Analise an) { return an == null ? "" : (OcSeguro.CodigoDaPlaca(an.GpuPnp) ?? an.GpuNome ?? "") + ";" + (an.GpuDriver ?? "") + ";" + (an.Cpu ?? ""); }
        public static void Marcar(string id, string motivo) { Marcar(Otim.Est, id, motivo, Assinatura(Otim.An), DateTime.Now); if (Otim.Est != null) Core.SalvarEstado(Otim.Est); }
        internal static void Marcar(Estado e, string id, string motivo, string pc, DateTime agora) { if (e == null) return; if (e.Piorou == null) e.Piorou = new Dictionary<string, string>(); e.Piorou[id] = agora.ToString("yyyy-MM-dd") + "|" + (pc ?? "").Replace("|", " ") + "|" + motivo; }
        public static bool Tem(string id) { return Otim.Est != null && Otim.Est.Piorou != null && Otim.Est.Piorou.ContainsKey(id); }
        static string[] Partes(string v) { var p = (v ?? "").Split(new[] { '|' }, 3); return p.Length == 3 ? p : new[] { "", "", v ?? "" }; }
        public static string Motivo(string id) { return Tem(id) ? Partes(Otim.Est.Piorou[id])[2] : null; }
        public static string Quando(string id) { DateTime d; return Tem(id) && DateTime.TryParseExact(Partes(Otim.Est.Piorou[id])[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.ToString("dd/MM/yyyy") : ""; }
        // peça ou driver trocado: o resultado antigo não vale mais. Marca feita sem saber as peças (Guardião) recebe as de agora
        internal static List<string> Soltar(Estado e, string pc)
        {
            var fora = new List<string>(); if (e == null || e.Piorou == null || string.IsNullOrEmpty(pc)) return fora;
            foreach (var k in e.Piorou.Keys.ToList())
            {
                var p = Partes(e.Piorou[k]);
                if (p[1] == "") e.Piorou[k] = p[0] + "|" + pc.Replace("|", " ") + "|" + p[2];
                else if (p[1] != pc.Replace("|", " ")) { e.Piorou.Remove(k); fora.Add(k); }
            }
            return fora;
        }
    }

    public static class Rede
    {
        // chave, maior é melhor, piora mínima em % que conta (o ruído do próprio teste vale quando for maior), nome na frase
        class Metrica { public string K, Nome; public bool Maior; public double Min; public Metrica(string k, bool maior, double min, string nome) { K = k; Maior = maior; Min = min; Nome = nome; } }
        static readonly Metrica[] METRICAS = {
            new Metrica("avg_fps", true, 4, "FPS médio"), new Metrica("one_pct_low_fps", true, 5, "1% low"),
            new Metrica("point_one_pct_low_fps", true, 10, "0,1% low"), new Metrica("p99_frametime_ms", false, 8, "tempo dos quadros lentos") };
        static double N(Dictionary<string, double> d, string k) { double v; return d != null && d.TryGetValue(k, out v) ? v : double.NaN; }
        static bool Bom(double v) { return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0; }

        // Teste automático do CS2 com a cena nova. Abrindo o jogo 4 vezes sem mudar nada (22/12/2026), o FPS médio variou 1,4% e o 1% low, 11,5% (medido com os bots lutando):
        // o FPS pode ser cobrado mais de perto, e as quedas precisam de mais folga
        static double Minimo(Dictionary<string, double> a, Dictionary<string, double> d, Metrica m)
        {
            if (!Cs2Bench.CenaParada(a) || !Cs2Bench.CenaParada(d)) return m.Min;
            return m.K == "avg_fps" ? 3 : m.K == "one_pct_low_fps" ? 8 : m.K == "point_one_pct_low_fps" ? 12 : 10;
        }
        // ganho em %, positivo = melhorou; NaN = não dá para saber
        static double Ganho(Dictionary<string, double> a, Dictionary<string, double> d, Metrica m) { Cs2Bench.MesmaCena(ref a, ref d); double x = N(a, m.K), y = N(d, m.K); return !Bom(x) || !Bom(y) ? double.NaN : (m.Maior ? y - x : x - y) / x * 100; }
        static double Limite(Dictionary<string, double> a, Dictionary<string, double> d, Metrica m, double min)
        {
            Cs2Bench.MesmaCena(ref a, ref d);
            double r = Math.Max(Bom(N(a, m.K + "__r")) ? N(a, m.K + "__r") : 0, Bom(N(d, m.K + "__r")) ? N(d, m.K + "__r") : 0);
            return Math.Max(min, r / N(a, m.K) * 100);
        }

        public static Veredito Julgar(Dictionary<string, double> antes, Dictionary<string, double> depois) { string f; return Julgar(antes, depois, out f); }
        // Média maior com queda pior conta como piora. frase = o que piorou (ou melhorou) mais
        public static Veredito Julgar(Dictionary<string, double> antes, Dictionary<string, double> depois, out string frase)
        {
            frase = null;
            if (!Bom(N(antes, "avg_fps")) || !Bom(N(depois, "avg_fps"))) return Veredito.SemJogo;
            if ((N(antes, "auto_cs2") == 1) != (N(depois, "auto_cs2") == 1)) return Veredito.NaoCompara;
            double pior = 0, quanto = 0; Metrica qual = null;
            foreach (var m in METRICAS)
            {
                double g = Ganho(antes, depois, m); if (double.IsNaN(g)) continue;
                double passou = -g / Limite(antes, depois, m, Minimo(antes, depois, m));
                if (passou > 1 && passou > pior) { pior = passou; quanto = -g; qual = m; }
            }
            if (qual != null) { frase = Pct(quanto) + " pior no " + qual.Nome; return Veredito.Piorou; }
            // um quadro só engasgado é sorte ou azar: precisa ser bem maior que o de antes e que a variação do teste
            double qa = N(antes, "max_frametime_ms"), qd = N(depois, "max_frametime_ms"), rr = Math.Max(Bom(N(antes, "max_frametime_ms__r")) ? N(antes, "max_frametime_ms__r") : 0, Bom(N(depois, "max_frametime_ms__r")) ? N(depois, "max_frametime_ms__r") : 0);
            if (Bom(qa) && Bom(qd) && qd > qa * 1.5 && qd - qa > 10 + rr) { frase = "com travadas maiores: o pior quadro foi de " + qa.ToString("F0") + " para " + qd.ToString("F0") + " ms"; return Veredito.Piorou; }
            double medio = Ganho(antes, depois, METRICAS[0]);
            foreach (var m in METRICAS.Take(2))
            {
                double g = Ganho(antes, depois, m), min = Minimo(antes, depois, m); if (m.K != "avg_fps" && medio < -1) continue; // quedas melhores com o FPS médio caindo não é "melhorou"
                if (!double.IsNaN(g) && g > Limite(antes, depois, m, m.K != "avg_fps" && min > m.Min ? min : Math.Max(2, min / 2))) { frase = Pct(g) + " melhor no " + m.Nome; return Veredito.Melhorou; }
            }
            return Veredito.Empatou;
        }
        // quantas vezes a pior queda passou do limite (1 = bem no limite)
        internal static double Passou(Dictionary<string, double> antes, Dictionary<string, double> d)
        {
            double p = 0; foreach (var m in METRICAS) { double g = Ganho(antes, d, m); if (!double.IsNaN(g)) p = Math.Max(p, -g / Limite(antes, d, m, Minimo(antes, d, m))); }
            return p;
        }
        static Dictionary<string, double> Media(Dictionary<string, double> x, Dictionary<string, double> y) { Cs2Bench.MesmaCena(ref x, ref y); return x.Where(k => y.ContainsKey(k.Key)).ToDictionary(k => k.Key, k => (k.Value + y[k.Key]) / 2); }
        static string Pct(double v) { return v.ToString(v < 10 ? "0.#" : "0", CultureInfo.GetCultureInfo("pt-BR")) + "%"; }

        // deixou de estar pior E recuperou pelo menos metade do que tinha perdido: só sair da linha por pouco não aponta culpado
        internal static bool Resolveu(Dictionary<string, double> antes, Dictionary<string, double> ruim, Dictionary<string, double> agora)
        {
            var v = Julgar(antes, agora); if (v != Veredito.Melhorou && v != Veredito.Empatou) return false;
            foreach (var m in METRICAS)
            {
                double g = Ganho(antes, ruim, m), n = Ganho(antes, agora, m);
                if (!double.IsNaN(g) && -g > Limite(antes, ruim, m, Minimo(antes, ruim, m)) && !(n >= g / 2)) return false;
            }
            double qa = N(antes, "max_frametime_ms"), qr = N(ruim, "max_frametime_ms"), qn = N(agora, "max_frametime_ms");
            return !(Bom(qa) && Bom(qr) && Bom(qn) && qr > qa * 1.5 && qr - qa > 10 && qn > (qa + qr) / 2);
        }

        // Suspeitos que valem sem reiniciar, do mais provável para o menos. Em cada grupo, o primeiro é o suspeito principal.
        // Ficam juntos os que gravam o mesmo valor: separados, desligar um só não mudaria nada.
        public static readonly string[][] GRUPOS = {
            new[] { "afterburneroc", "afterburner" },
            new[] { "jogosconhecidos", "jogo" },
            new[] { "freiofundo", "medirjogo" },
            new[] { "radeonperfil", "nvidia", "nvidiaperfil" },
            new[] { "cs2leve", "cs2cfg", "cs2hud", "fpslivre", "configjogos" },
            new[] { "energia", "modoenergia", "mmcss", "prioridade" } };

        // quem mexe no PC. Medir: null = a pessoa cancelou ou o app está fechando; vazio = o teste não rodou
        public class Meios
        {
            public Func<string, Dictionary<string, double>> Medir;
            public Func<string, bool> Ativa, Ligar, Desligar;
            public Func<string, string> Nome;
            public Func<bool> Fechando, DesfazerTudo, Desligar_tudo; // Desligar_tudo: a pessoa parou no meio; true = sai tudo que é suspeito, false = continua outra hora
            public Action Salvar;
        }
        public class Fim { public string Texto; public bool Terminou; public List<string> Culpados = new List<string>(); } // Terminou = false: continua depois; com texto, parou por um motivo que a pessoa precisa saber

        static List<string> DoGrupo(Caca c, Meios m, int g) { return GRUPOS[g].Where(x => c.Desligadas.Contains(x) || m.Ativa(x)).ToList(); }
        static bool Desliga(Caca c, Meios m, IEnumerable<string> ids)
        {
            var l = ids.ToList(); bool fez = false;
            foreach (var x in l) if (!c.Desligadas.Contains(x)) c.Desligadas.Add(x);
            m.Salvar(); // anota antes de mexer
            foreach (var x in l) { if (m.Ativa(x) && !m.Desligar(x)) c.Desligadas.Remove(x); else fez = true; }
            m.Salvar(); return fez;
        }
        static void Liga(Caca c, Meios m, IEnumerable<string> ids)
        {
            foreach (var x in ids.ToList()) { if (!m.Ativa(x) && !m.Ligar(x)) { if (!c.Perdidas.Contains(x)) c.Perdidas.Add(x); } else c.Perdidas.Remove(x); c.Desligadas.Remove(x); m.Salvar(); }
        }

        // Continua a procura de onde parou. e.JogoAntes = referência; o DEPOIS só muda para uma medição do estado em que o PC ficou.
        public static Fim Seguir(Estado e, Meios m, string pc)
        {
            var c = e.Caca; var fim = new Fim(); if (c == null) { fim.Terminou = true; return fim; }
            string ruim; Julgar(e.JogoAntes, c.Ruim, out ruim);
            if (c.Retomadas > 3) return Desistir(e, m, "o teste não terminou em 3 tentativas", ruim);
            for (; ; )
            {
                if (m.Fechando()) { m.Salvar(); return fim; }
                m.Salvar();
                if (c.Etapa == "marcar" && c.Desligadas.Count == 0) c.Etapa = "tudo"; // a culpada não quis desligar: volta tudo
                if (c.Etapa == "marcar")
                {
                    foreach (var x in c.Desligadas) { Piora.Marcar(e, x, "o teste do jogo ficou " + (ruim ?? "pior") + " com ela ligada", pc, DateTime.Now); fim.Culpados.Add(x); }
                    e.JogoDepois = c.Boa; e.Caca = null; m.Salvar(); fim.Terminou = true;
                    string agora; var v = Julgar(e.JogoAntes, e.JogoDepois, out agora);
                    fim.Texto = "Ficou " + (ruim ?? "pior") + " por causa de " + Juntar(c.Desligadas.Select(m.Nome)) + ". Já desliguei, e " + (c.Desligadas.Count == 1 ? "ela não volta" : "elas não voltam") + " na otimização automática deste PC. " + (v == Veredito.Melhorou ? "O resto ficou ligado: " + agora + " que antes." : "O resto ficou ligado e o jogo voltou ao normal.") + Faltou(c, m, c.Desligadas);
                    return fim;
                }
                if (c.Etapa == "tudo")
                {
                    Piora.Marcar(e, Piora.PACOTE, "o jogo ficou " + (ruim ?? "pior") + " e o culpado não apareceu", pc, DateTime.Now); m.Salvar();
                    bool ok = m.DesfazerTudo(); e.Caca = null; m.Salvar(); fim.Terminou = true; // só depois: PC desligado no meio do desfazer continua daqui
                    fim.Texto = "O jogo ficou " + (ruim ?? "pior") + " e não achei qual opção causou isso. " + (ok ? "Voltei tudo ao original. Reinicie o PC para valer." : "Voltei quase tudo ao original; o que faltou está em \"O que o app fez\". Reinicie o PC.");
                    return fim;
                }
                if (c.Etapa == "grupo")
                {
                    if (c.Grupo >= GRUPOS.Length) { c.Etapa = "tudo"; continue; }
                    var ids = DoGrupo(c, m, c.Grupo); if (ids.Count == 0 || !Desliga(c, m, ids)) { c.Grupo++; continue; }
                }
                else if (c.Etapa == "devolver")
                {
                    // mais de um culpado: os grupos de antes voltam um por vez, e só fica fora o que piora
                    if (c.Volta >= c.Grupo) { c.Soltas.Clear(); c.Etapa = "contraprova"; continue; }
                    var voltam = GRUPOS[c.Volta].Where(x => c.Desligadas.Contains(x) || c.Soltas.Contains(x)).ToList(); if (voltam.Count == 0) { c.Volta++; continue; }
                    c.Soltas = voltam; Liga(c, m, voltam);
                }
                else if (c.Etapa == "confirmar" || c.Etapa == "apertar") Liga(c, m, c.Soltas);
                else if (c.Etapa == "contraprova")
                {
                    // melhorou sem ela, mas o PC pode ter melhorado sozinho nesse tempo: liga de novo e só acusa se piorar outra vez
                    c.Soltas = c.Soltas.Union(c.Desligadas).ToList(); m.Salvar(); Liga(c, m, c.Soltas);
                    if (c.Soltas.Any(x => !m.Ativa(x))) { Desliga(c, m, c.Soltas); foreach (var x in c.Soltas) c.Perdidas.Remove(x); c.Soltas.Clear(); c.Etapa = "marcar"; continue; } // não ligou de novo: não dá para tirar a dúvida
                }
                var antes = c.Desligadas.ToList(); string oque = c.Etapa == "repetir" ? "repetindo o teste para ter certeza" : c.Etapa == "grupo" ? "testando sem " + Juntar(antes.Select(m.Nome)) : c.Etapa == "confirmar" || c.Etapa == "devolver" ? "confirmando" : c.Etapa == "contraprova" ? "ligando de novo para tirar a dúvida" : "vendo se é só \"" + m.Nome(antes[0]) + "\"";
                var d = m.Medir(oque); c.Medidas++;
                // resultado em cima do muro: mede de novo, no mesmo estado, e vale a média das duas
                if (d != null && Bom(N(d, "avg_fps")) && !m.Fechando() && Duvida(e.JogoAntes, c, d)) { var d2 = m.Medir(oque + " (de novo, ficou em dúvida)"); c.Medidas++; d = d2 == null || !Bom(N(d2, "avg_fps")) ? d2 : Media(d, d2); }
                if (d == null) { m.Salvar(); if (m.Fechando()) return fim; if (c.Etapa != "repetir" && m.Desligar_tudo != null && !m.Desligar_tudo()) return Pausar(c, m, true, ruim); return Desistir(e, m, "você cancelou a procura", ruim); }
                var ver = Julgar(e.JogoAntes, d);
                if (ver == Veredito.SemJogo || ver == Veredito.NaoCompara) return c.Etapa == "repetir" || c.Retomadas >= 3 ? Desistir(e, m, "o teste do jogo não rodou", ruim) : Pausar(c, m, false, ruim);
                if (c.Etapa == "repetir")
                {
                    if (ver != Veredito.Piorou) { e.JogoDepois = d; e.Caca = null; m.Salvar(); fim.Terminou = true; fim.Texto = "O primeiro teste saiu pior, mas não se repetiu: era variação do momento. " + (ver == Veredito.Melhorou ? "O jogo ficou melhor que antes." : "O jogo ficou igual a antes."); return fim; }
                    c.Ruim = d; Julgar(e.JogoAntes, d, out ruim); c.Etapa = "grupo"; c.Grupo = 0; continue;
                }
                bool bom = Resolveu(e.JogoAntes, c.Ruim, d);
                if (c.Etapa == "grupo") { if (bom) { c.Boa = d; c.Soltas = c.Desligadas.Where(x => !GRUPOS[c.Grupo].Contains(x)).ToList(); c.Etapa = "confirmar"; } else c.Grupo++; }
                else if (c.Etapa == "confirmar")
                {
                    if (bom) { c.Boa = d; c.Soltas = c.Desligadas.Skip(1).ToList(); c.Etapa = c.Soltas.Count == 0 ? "contraprova" : "apertar"; }
                    else if (c.Soltas.Count == 0) { c.Etapa = "grupo"; c.Grupo++; } // só o mesmo grupo, medido de novo, e desta vez ruim: não era ele
                    else { Desliga(c, m, c.Soltas); c.Soltas.Clear(); c.Etapa = "devolver"; c.Volta = 0; }
                }
                else if (c.Etapa == "devolver") { if (bom) c.Boa = d; else Desliga(c, m, c.Soltas); c.Soltas.Clear(); c.Volta++; }
                else if (c.Etapa == "apertar") { if (bom) c.Boa = d; else Desliga(c, m, c.Soltas); c.Soltas.Clear(); c.Etapa = "contraprova"; }
                else if (c.Etapa == "contraprova")
                {
                    if (!bom) { Desliga(c, m, c.Soltas); c.Soltas.Clear(); c.Etapa = "marcar"; continue; }
                    e.JogoDepois = d; e.Caca = null; m.Salvar(); fim.Terminou = true;
                    fim.Texto = "O jogo saiu pior em dois testes, mas voltou ao normal com tudo ligado de novo: não era nenhuma opção, e sim alguma coisa daquele momento." + Faltou(c, m, new List<string>()); return fim;
                }
            }
        }
        static string Juntar(IEnumerable<string> l) { var x = l.Select(s => "\"" + s + "\"").ToList(); return x.Count == 0 ? "nada" : x.Count == 1 ? x[0] : string.Join(", ", x.Take(x.Count - 1)) + " e " + x.Last(); }

        static bool Duvida(Dictionary<string, double> antes, Caca c, Dictionary<string, double> d)
        {
            double p = Passou(antes, d);
            if (c.Etapa == "contraprova") return Resolveu(antes, c.Ruim, d); // para inocentar, precisa sair bom duas vezes
            return c.Etapa == "repetir" ? p <= 1 : // saiu pior uma vez e agora não: desempata com mais uma
                !Resolveu(antes, c.Ruim, d) && p < Passou(antes, c.Ruim) * 0.6;
        }

        static string Faltou(Caca c, Meios m, List<string> culpadas) { var l = c.Perdidas.Where(x => !culpadas.Contains(x) && !m.Ativa(x)).ToList(); return l.Count == 0 ? "" : " Não consegui ligar de novo " + Juntar(l.Select(m.Nome)) + ": ligue no cartão."; }

        // parou no meio, mas dá para continuar: guarda onde estava. O que está desligado agora continua desligado até lá
        static Fim Pausar(Caca c, Meios m, bool pessoa, string ruim)
        {
            c.Parada = pessoa; m.Salvar(); var fora = c.Desligadas.Where(x => !m.Ativa(x)).ToList();
            return new Fim { Texto = "O jogo ficou " + (ruim ?? "pior") + " e a procura parou no meio, " + (pessoa ? "a seu pedido" : "porque o teste do jogo não rodou") + "." + (fora.Count > 0 ? " Por enquanto, " + Juntar(fora.Select(m.Nome)) + (fora.Count == 1 ? " fica desligada." : " ficam desligadas.") : "") + (pessoa ? " Para continuar, clique em \"Achar o que piorou\"." : " O app continua quando abrir de novo, ou clique em \"Achar o que piorou\".") };
        }

        // Sem prova de quem foi, o PC não fica como estava: sai tudo que pode ter piorado, sem culpar ninguém
        static Fim Desistir(Estado e, Meios m, string porque, string ruim)
        {
            var c = e.Caca; if (c.Etapa == "repetir") { e.Caca = null; m.Salvar(); return new Fim { Terminou = true, Texto = "O jogo ficou " + (ruim ?? "pior") + ", mas " + porque + " antes de confirmar. Para procurar o que causou, use \"Achar o que piorou\" em Resultados." }; }
            // já tinha achado um estado bom: volta para ele. Senão, sai tudo que é suspeito
            if (c.Boa.Count > 0 && (c.Etapa == "confirmar" || c.Etapa == "devolver" || c.Etapa == "apertar" || c.Etapa == "contraprova")) { Desliga(c, m, c.Soltas); e.JogoDepois = c.Boa; }
            else foreach (var g in GRUPOS) Desliga(c, m, g.Where(m.Ativa));
            var l = c.Desligadas.ToList(); e.Caca = null; m.Salvar();
            return new Fim { Terminou = true, Texto = "O jogo ficou " + (ruim ?? "pior") + " e " + porque + " antes de achar o culpado. Por segurança, desliguei " + (l.Count == 1 ? "a opção que pode" : "as " + l.Count + " opções que podem") + " ter causado isso." };
        }
    }
}
