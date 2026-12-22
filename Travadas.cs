// Duas causas de travadinha que não aparecem no FPS médio: driver que segura o processador e rede que oscila até o roteador.
// Só lê: o driver vem da medição de interrupções que o teste já faz, e a rede conversa só com o roteador da própria pessoa.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading;

namespace REIOtimizador
{
    public static class Travadas
    {
        // começo do nome do arquivo do driver, de quem é, o que fazer. Só entra quem tem uma ação possível; dxgkrnl, Wdf01000 e ntoskrnl são do Windows e fazem o serviço dos outros
        static readonly string[][] DRIVERS = {
            new[] { "nvlddmkm", "driver da NVIDIA", "Atualize pelo cartão do driver de vídeo e tire o overclock se a placa tiver" },
            new[] { "amdkmdag atikmdag amdkmdap", "driver da Radeon", "Atualize pelo cartão do driver de vídeo e tire o overclock se a placa tiver" },
            new[] { "igdkmd", "driver do vídeo Intel", "Atualize o driver de vídeo no site do fabricante do PC" },
            new[] { "rt640 rt68 rtcx e1d e1r e2f i225 igc bcm57 l1c l2c", "driver da rede com fio", "Atualize o driver de rede no site da placa-mãe ou do notebook" },
            new[] { "netw netwtw rtwlan rtl8 mtkwl qcwlan athw bcmwl", "driver do Wi-Fi", "Atualize o driver de Wi-Fi no site do fabricante, ou jogue no cabo" },
            new[] { "hdaudbus portcls rtkvhd64 usbaudio ksthunk", "driver do som", "Atualize o driver de som no site da placa-mãe ou do notebook" },
            new[] { "storport stornvme storahci iastor rcraid", "driver do disco", "Veja a saúde do disco e troque o cabo SATA se for disco com cabo" },
            new[] { "usbxhci usbport usbehci", "controlador USB", "Tire um aparelho USB de cada vez para achar qual é, e teste outra porta" },
            new[] { "acpi", "controle de energia da placa-mãe", "Atualize a BIOS no site do fabricante" } };

        // mods: nome do módulo, maior tempo em microssegundos, quantas vezes passou de 1 ms. O teste dura 10 s com o PC parado.
        // Uma vez só acontece em PC bom; três ou mais, ou uma acima de 4 ms, a pessoa sente como tranco no som ou no mouse
        public static string DicaDriver(IEnumerable<Tuple<string, double, double>> mods)
        {
            var pior = (mods ?? new Tuple<string, double, double>[0]).Where(m => m.Item3 >= 3 || m.Item2 >= 4000).Select(m => new { m, d = DRIVERS.FirstOrDefault(x => x[0].Split(' ').Any(p => m.Item1.StartsWith(p, StringComparison.OrdinalIgnoreCase))) })
                .Where(x => x.d != null).OrderByDescending(x => x.m.Item3).ThenByDescending(x => x.m.Item2).FirstOrDefault();
            if (pior == null) return null;
            return "O " + pior.d[1] + " (" + pior.m.Item1 + ") segurou o processador por até " + (pior.m.Item2 / 1000).ToString("0.0") + " ms" + (pior.m.Item3 >= 2 ? ", " + pior.m.Item3.ToString("0") + " vezes em 10 s" : "") + ", com o PC parado. Isso vira tranco no jogo. " + pior.d[2] + ".";
        }
        public static List<Tuple<string, double, double>> Modulos(Dictionary<string, object> json)
        {
            var r = new List<Tuple<string, double, double>>(); object om; if (json == null || !json.TryGetValue("modules", out om)) return r; var l = om as System.Collections.IEnumerable; if (l == null || om is string) return r;
            foreach (var x in l)
            {
                var m = x as Dictionary<string, object>; object nome, s; if (m == null || !m.TryGetValue("module", out nome) || nome == null || !m.TryGetValue("stat", out s)) continue; var st = s as Dictionary<string, object>; if (st == null) continue;
                double max = Core.D(st, "max_us"), mil = Core.D(st, "over1000"); if (!double.IsNaN(max)) r.Add(Tuple.Create(nome.ToString(), max, double.IsNaN(mil) ? 0 : mil));
            }
            return r;
        }
        public static string Driver; // o que a última medição do sistema achou

        // tempos de ida e volta em ms; -1 = não voltou. Roteador na mesma casa responde em 1 a 5 ms
        public static string DicaRede(List<double> t, bool wifi)
        {
            if (t == null || t.Count < 40) return null; var ok = t.Where(x => x >= 0).OrderBy(x => x).ToList();
            if (ok.Count < t.Count / 2) return null; // roteador que não responde a esse teste: não dá para dizer nada
            int perdeu = t.Count - ok.Count; double meio = ok[ok.Count / 2], alto = ok[(int)(ok.Count * 0.95)]; bool perda = perdeu >= Math.Max(3, t.Count / 20), pula = alto >= 20 && alto >= meio * 4;
            if (!perda && !pula) return null;
            string o = "Entre este PC e o roteador, " + (perda ? perdeu + " de " + t.Count + " pacotes se perderam" : "") + (perda && pula ? " e " : "") + (pula ? "a resposta pulou de " + meio.ToString("0") + " para " + alto.ToString("0") + " ms" : "") + ". ";
            return o + (wifi ? "No jogo isso aparece como teleporte e tiro que não registra. Use a rede de 5 GHz, chegue mais perto do roteador ou jogue no cabo; o cartão \"Wi-Fi sem picos no jogo\" ajuda."
                : "No cabo isso não é normal: encaixe de novo as duas pontas, troque a porta do roteador e depois o cabo.");
        }
        // com cabo e Wi-Fi ligados ao mesmo tempo, quem leva o jogo é a placa que o Windows escolhe para a internet
        [System.Runtime.InteropServices.DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint destino, out uint indice);
        static bool Principal(NetworkInterface n) { try { uint i; return GetBestInterface(0x08080808, out i) == 0 && n.GetIPProperties().GetIPv4Properties().Index == (int)i; } catch { return false; } }
        public static string MedirRede(Func<bool> parar)
        {
            try
            {
                var placa = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet || n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet)
                        && !Regex.IsMatch(n.Description, @"(?i)virtual|hyper-v|vpn|tap-|wintun|wireguard|loopback|bluetooth|vmware"))
                    .Select(n => new { n, g = n.GetIPProperties().GatewayAddresses.Select(x => x.Address).FirstOrDefault(DeCasa) }).Where(x => x.g != null).OrderByDescending(x => Principal(x.n)).FirstOrDefault();
                if (placa == null) return null; bool wifi = placa.n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; var t = new List<double>();
                using (var p = new Ping()) for (int i = 0; i < 80; i++)
                {
                    if (parar()) return null; var r = p.Send(placa.g, 500); t.Add(r.Status == IPStatus.Success ? r.RoundtripTime : -1);
                    if (i == 9 && t.All(x => x < 0)) return null; Thread.Sleep(40);
                }
                var ok = t.Where(x => x >= 0).ToList(); Core.Log("rede até o roteador (" + (wifi ? "Wi-Fi" : "cabo") + "): " + ok.Count + " de " + t.Count + " respostas" + (ok.Count > 0 ? ", pior " + ok.Max().ToString("0") + " ms" : ""));
                return DicaRede(t, wifi);
            }
            catch (Exception e) { Core.Log("aviso: não deu para testar a rede até o roteador (" + e.Message + ")"); return null; }
        }
        // só endereço de dentro de casa (10., 172.16 a 31., 192.168.): modem que entrega IP da operadora fica de fora
        internal static bool DeCasa(System.Net.IPAddress a)
        {
            if (a == null || a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false; var b = a.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
        }
    }
}
