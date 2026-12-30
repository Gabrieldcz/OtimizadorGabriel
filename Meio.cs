// Conferência no meio da otimização: depois de cada grupo, a internet, o som, a placa, o monitor e os serviços continuam funcionando?
// Deu problema, volta só aquele grupo. Só acusa o grupo se voltar resolver: roteador que caiu na mesma hora não é culpa de ninguém.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace REIOtimizador
{
    public static class Meio
    {
        public class Foto
        {
            public bool Leu;                      // false: o PowerShell não respondeu, então aparelhos e serviços ficam sem conferir
            public bool Internet;
            public bool SoBasico;                 // driver trocado neste grupo: até reiniciar, tela e placa podem estranhar sem ser defeito
            public HashSet<string> Defeitos = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // aparelhos de vídeo, som, rede e tela com erro
            public HashSet<string> Servicos = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // dos que importam, os que estão rodando
            public Dictionary<string, int> Hz = new Dictionary<string, int>();
            public double Dpc = double.NaN;       // ms de interrupção de driver em 5 s
        }
        // o que muda de propósito em cada grupo já é conferido por Reler(); aqui é o que não pode parar de jeito nenhum
        static readonly string[] SERVICOS = { "WinDefend", "MpsSvc", "BFE", "Audiosrv", "AudioEndpointBuilder", "Dhcp", "Dnscache", "nsi", "WlanSvc", "Winmgmt", "CryptSvc", "Schedule", "ProfSvc", "UserManager",
            "NVDisplay.ContainerLocalSystem", "AMD External Events Utility", "vgc", "avast! Antivirus", "AVG Antivirus", "bdservicehost", "ekrn", "AVP21.3", "MBAMService" };

        static bool Conecta(string host, int porta)
        {
            try { using (var c = new System.Net.Sockets.TcpClient()) { var r = c.BeginConnect(host, porta, null, null); if (!r.AsyncWaitHandle.WaitOne(2500)) return false; c.EndConnect(r); return true; } } catch { return false; }
        }
        // o mesmo endereço que o próprio Windows usa para dizer "sem internet". A placa de rede reinicia em alguns ajustes: espera até 20 s
        static bool TemInternet(int espera)
        {
            var fim = DateTime.Now.AddSeconds(espera);
            do { if (Conecta("www.msftconnecttest.com", 80) || Conecta("dns.msftncsi.com", 53)) return true; Thread.Sleep(1500); } while (DateTime.Now < fim);
            return false;
        }
        static double Interrupcoes()
        {
            if (!Core.TemTool("REI_DpcIsr.exe")) return double.NaN;
            string jf = System.IO.Path.Combine(Core.Base, "meio_dpc.json");
            try
            {
                if (System.IO.File.Exists(jf)) System.IO.File.Delete(jf);
                Testes.Gravador("REI_DpcIsr.exe", "--duration 5 --json \"" + jf + "\"", 30000); if (!System.IO.File.Exists(jf)) return double.NaN;
                var d = Core.Json.Deserialize<Dictionary<string, object>>(System.IO.File.ReadAllText(jf)); object a, b; d.TryGetValue("dpc", out a); d.TryGetValue("isr", out b);
                return Core.D(a as Dictionary<string, object>, "total_ms") + Core.D(b as Dictionary<string, object>, "total_ms");
            }
            catch { return double.NaN; }
        }
        public static Foto Tirar(int esperaRede, bool dpc)
        {
            var f = new Foto { Internet = TemInternet(esperaRede) };
            foreach (var m in Tela.Listar()) f.Hz[m.Device] = m.Atual;
            string s = Core.PS("$ErrorActionPreference='SilentlyContinue'\n'<<SVC'\nGet-Service " + string.Join(",", SERVICOS.Select(x => "'" + x + "'")) + " | Where-Object { $_.Status -eq 'Running' } | ForEach-Object { 'S=' + $_.Name }\n"
                + "Get-CimInstance Win32_PnPEntity -Filter \"ConfigManagerErrorCode<>0 AND ConfigManagerErrorCode<>22 AND ConfigManagerErrorCode<>45\" | Where-Object { $_.PNPClass -in 'Display','MEDIA','AudioEndpoint','Net','Monitor','HIDClass','Mouse','Keyboard' } | ForEach-Object { 'D=' + $_.Name }\n'FIM>>'", 60000) ?? "";
            f.Leu = s.Contains("<<SVC") && s.Contains("FIM>>");
            foreach (Match m in Regex.Matches(s, @"(?m)^([SD])=(.+?)\r?$")) (m.Groups[1].Value == "S" ? f.Servicos : f.Defeitos).Add(m.Groups[2].Value.Trim());
            if (dpc) f.Dpc = Interrupcoes();
            return f;
        }

        // o que quebrou entre as duas fotos; vazio = tudo funcionando. "deProposito" = serviço que o próprio app desligou
        public static List<string> Quebrou(Foto antes, Foto agora, Func<string, bool> deProposito)
        {
            var r = new List<string>();
            if (antes.Internet && !agora.Internet) r.Add("a internet parou de responder");
            if (antes.Leu && agora.Leu)
            {
                if (!antes.SoBasico) foreach (var d in agora.Defeitos.Where(x => !antes.Defeitos.Contains(x))) r.Add(d + " ficou com erro no Windows");
                foreach (var s in antes.Servicos.Where(x => !agora.Servicos.Contains(x) && !deProposito(x) && !(antes.SoBasico && (x.StartsWith("NVDisplay") || x.StartsWith("AMD External"))))) r.Add("o serviço " + s + " parou");
            }
            if (!antes.SoBasico) foreach (var h in antes.Hz) { int hz; if (agora.Hz.TryGetValue(h.Key, out hz) && hz > 0 && hz < h.Value - 1) r.Add("o monitor caiu de " + h.Value + " para " + hz + " Hz"); }
            return r;
        }
        // interrupções: uma medida só engana. Tem que dobrar, custar mais de 1% de um núcleo e repetir na hora
        public static bool Pesou(double antes, double agora) { return !double.IsNaN(antes) && !double.IsNaN(agora) && agora > antes * 2 && agora - antes > 50; }

        // ------------------------------------------------ a decisão, sem tela e sem Windows (o teste usa medidas de mentira)
        public enum Fim { Certo, Desfeito, NaoFoiOApp, Cancelado }
        public class Passos
        {
            public Func<Foto> Tirar; public Func<bool> Desfazer, Parar; public Func<string, bool> DeProposito; public Action<string> Log;
        }
        // confere um grupo que acabou de ser aplicado. "base" é a foto de antes dele; sai com a foto nova quando está tudo certo
        public static Fim Conferir(ref Foto foto, Passos p, out string motivo)
        {
            motivo = null; var agora = p.Tirar(); var q = Quebrou(foto, agora, p.DeProposito); if (foto.SoBasico) foto.Dpc = double.NaN; bool pesou = Pesou(foto.Dpc, agora.Dpc);
            if (q.Count == 0 && !pesou) { Herdar(foto, agora); foto = agora; return Fim.Certo; }
            if (p.Parar()) return Fim.Cancelado;
            agora = p.Tirar(); q = Quebrou(foto, agora, p.DeProposito); pesou = Pesou(foto.Dpc, agora.Dpc); // de novo, na hora: soluço não conta
            if (q.Count == 0 && !pesou) { Herdar(foto, agora); foto = agora; return Fim.Certo; }
            if (pesou) q.Add("os drivers passaram a interromper o processador muito mais (de " + foto.Dpc.ToString("F0") + " para " + agora.Dpc.ToString("F0") + " ms em 5 s)");
            motivo = string.Join("; ", q); p.Log("conferência: " + motivo + ". Voltando este grupo.");
            bool voltou = p.Desfazer(); var depois = p.Tirar();
            bool resolveu = Quebrou(foto, depois, p.DeProposito).Count == 0 && !Pesou(foto.Dpc, depois.Dpc);
            Herdar(foto, depois); if (resolveu) { foto = depois; return Fim.Desfeito; } // voltou a funcionar: a culpa é de alguém deste grupo, e Achar() descobre quem
            p.Log("conferência: voltar o grupo não resolveu" + (voltou ? "" : ", e parte dele não voltou") + ". O problema pode ser de fora do app, ou só sumir depois de reiniciar.");
            foto = depois; return Fim.NaoFoiOApp;
        }
        // o que não deu para ler agora continua valendo o da foto anterior: senão um serviço parado passaria a ser o normal
        static void Herdar(Foto velha, Foto nova)
        {
            if (double.IsNaN(nova.Dpc) && !velha.SoBasico) nova.Dpc = velha.Dpc; if (nova.Leu || !velha.Leu) return;
            nova.Leu = true; nova.Servicos = velha.Servicos; nova.Defeitos = velha.Defeitos;
        }
        // o PC continua como na foto? Na dúvida confere duas vezes
        static bool Bem(Foto foto, Passos p)
        {
            for (int i = 0; i < 2; i++) { var a = p.Tirar(); if (Quebrou(foto, a, p.DeProposito).Count == 0 && !Pesou(foto.Dpc, a.Dpc)) return true; }
            return false;
        }
        // o grupo já voltou e o PC funciona: liga de novo pela metade até sobrar só quem causou. O resto do grupo fica ligado
        public static void Achar(List<string> grupo, Foto foto, Passos p, Action<string> ligar, Action<string> desligar, Action<string> culpado, bool visto = false)
        {
            if (grupo.Count == 0) return;
            // uma opção só: liga de novo e só acusa se o defeito voltar (o roteador pode ter reiniciado bem nessa hora)
            if (grupo.Count == 1) { if (!visto) { if (p.Parar()) return; ligar(grupo[0]); if (Bem(foto, p)) return; desligar(grupo[0]); } culpado(grupo[0]); return; }
            int m = grupo.Count / 2;
            foreach (var parte in new[] { grupo.Take(m).ToList(), grupo.Skip(m).ToList() })
            {
                if (p.Parar()) return; // o que ficou para trás está desligado, que é o lado seguro
                foreach (var x in parte) ligar(x);
                if (Bem(foto, p)) continue;
                foreach (var x in Enumerable.Reverse(parte)) desligar(x);
                Achar(parte, foto, p, ligar, desligar, culpado, true);
            }
        }
    }
}
