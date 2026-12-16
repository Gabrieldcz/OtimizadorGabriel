// Exame de saúde: problemas que seguram qualquer PC e que nenhum ajuste do Windows resolve (calor, disco com erro, memória instável,
// disco cheio). Só lê o registro de eventos e o espaço livre; não muda nada. Tudo que ele sugere é de graça.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;

namespace REIOtimizador
{
    public static class Saude
    {
        const int MAX = 600;
        // quantos eventos com esses ids, desse provedor, nos últimos dias (no máximo MAX, para não demorar)
        public static int Eventos(string provedor, int dias, params int[] ids)
        {
            string ms = ((long)dias * 86400000).ToString();
            string xp = "*[System[Provider[@Name='" + provedor + "'] and (" + string.Join(" or ", ids.Select(i => "EventID=" + i)) + ") and TimeCreated[timediff(@SystemTime) <= " + ms + "]]]";
            int n = 0;
            using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, xp)))
                for (EventRecord e = r.ReadEvent(); e != null && n < MAX; e = r.ReadEvent()) { e.Dispose(); n++; }
            return n;
        }

        public static List<string> Exame(Analise an)
        {
            var r = new List<string>();
            Action<string, Action> ver = (oque, f) => { try { f(); } catch (Exception e) { Core.Log("aviso: exame de " + oque + " não rodou (" + e.Message + ")"); } };
            ver("temperatura", () =>
            {
                // "a velocidade do processador está sendo limitada pelo firmware": o próprio Windows registra quando a placa-mãe puxa o freio
                int vezes = Eventos("Microsoft-Windows-Kernel-Processor-Power", 14, 37) / Math.Max(1, an.Threads); // sai um evento por núcleo lógico
                if (vezes >= 3) r.Add("O Windows registrou pelo menos " + vezes + " vezes nos últimos 14 dias que a placa-mãe FREOU o processador, quase sempre por calor" + (an.Notebook ? " ou por falta de energia do carregador" : "") + ". Limpe a poeira do cooler e das entradas de ar"
                    + (an.Notebook ? ", não tampe as saídas de ar e use o carregador original" : " e confira se a ventoinha gira e se o gabinete respira") + ". É de graça e nenhum ajuste de Windows compensa um processador quente.");
            });
            ver("disco", () =>
            {
                int ruins = Eventos("disk", 30, 7, 11, 51), lentos = Eventos("disk", 30, 153);
                if (ruins + lentos >= 3) r.Add("O Windows registrou " + (ruins + lentos) + " erros de leitura ou escrita em disco nos últimos 30 dias" + (ruins > 0 ? " (inclusive setor ruim ou falha do controlador)" : "") + ": o PC congela enquanto tenta de novo. Guarde uma cópia do que é importante e, com o PC desligado, encaixe de novo o cabo do disco nas duas pontas (cabo frouxo é a causa mais comum). Se foi um pen drive ou HD externo tirado sem ejetar, pode ignorar.");
            });
            ver("memória e processador", () =>
            {
                int n = Eventos("Microsoft-Windows-WHEA-Logger", 30, 18, 19, 47); // 17 é do PCIe e não derruba desempenho
                if (n >= 3) r.Add("O Windows registrou " + (n >= MAX ? "mais de " + MAX : n.ToString()) + " erros de hardware (WHEA) nos últimos 30 dias. Se o processador ou a memória estão com overclock, undervolt ou XMP no limite, diminua um pouco na BIOS: cada erro corrigido é uma travadinha, e pode virar tela azul.");
            });
            ver("espaço", () =>
            {
                var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
                double livre = c.AvailableFreeSpace / 1073741824.0, pct = 100.0 * c.AvailableFreeSpace / c.TotalSize;
                if (livre < 15 || pct < 8) r.Add("O disco do Windows (" + c.Name.Substring(0, 2) + ") está quase cheio: " + livre.ToString("0") + " GB livres. " + (an.DiscoSsd ? "SSD cheio fica bem mais lento para gravar" : "HD cheio espalha os arquivos e fica mais lento")
                    + ", e a memória virtual pode não ter para onde crescer (jogo fecha sozinho). Passe na página Limpeza e desinstale o que não usa, até sobrar uns 15%.");
            });
            return r;
        }
    }
}
