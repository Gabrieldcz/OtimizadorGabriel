// PCs de mentira para o autoteste (--simular --pcteste=nome): mostram o que o app oferece em máquinas que não temos aqui.
// Só trocam o que a análise leu. O que o app lê direto do Windows continua sendo do PC de verdade.
using System;
using System.Collections.Generic;
using System.Linq;

namespace REIOtimizador
{
    static class PcsDeTeste
    {
        public static readonly string[] Nomes = { "fraco", "fracowin10", "fracoigpu", "medio", "notebook", "notebookantigo", "intelpe", "ryzen2ccd", "igpu" };

        public static void Aplicar(string nome, Dictionary<string, object> d)
        {
            if (!Nomes.Contains(nome)) { Core.Log("aviso: --pcteste=" + nome + " não existe; use " + string.Join(", ", Nomes)); return; }
            // base comum: PC de mesa com SSD, cabo de rede e nada de virtualização
            d["gpuPdo"] = ""; d["telaEm"] = ""; d["rebar"] = ""; d["igpu"] = ""; d["pistas"] = "16/16"; d["gpus"] = 1; d["vtx"] = true;
            d["notebook"] = false; d["chassis"] = "3"; d["discoSsd"] = true; d["discos"] = new object[] { "KINGSTON SA400S37480G (SSD, 447 GB)" };
            foreach (var k in new[] { "hypervisor", "wsl", "docker", "hyperv", "vmp", "sandbox" }) d[k] = false; d["vbs"] = 0; d["hvci"] = 0;
            d["redes"] = new object[] { "Ethernet - Realtek PCIe GbE Family Controller (1 Gbps)" }; d["ethernet"] = true; d["wifi"] = false; d["erroDispositivos"] = new object[0]; d["semDriver"] = new object[0];
            switch (nome)
            {
                case "fraco": case "fracowin10": case "fracoigpu":
                    Cpu(d, "Intel(R) Core(TM) i5-3330S CPU @ 2.70GHz", 4, 4, "Gigabyte H61M-S1", "F2"); Ram(d, 8, 1333, 1600, 24, 2, 1);
                    Gpu(d, "Radeon RX 580 Series", "1002", "67DF", "30.0.15021.11005");
                    d["discoSsd"] = false; d["discos"] = new object[] { "ST1000DM010 (HDD, 932 GB)" }; d["wifi"] = true; d["redes"] = new object[] { "Ethernet - Realtek PCIe GbE Family Controller (100 Mbps)" };
                    if (nome == "fracowin10") d["windows"] = "Windows 10 Pro"; // e Catalogo.Build() responde 19045
                    if (nome == "fracoigpu") { d["gpus"] = 2; d["igpu"] = "Intel(R) HD Graphics"; } // o mesmo PC com o vídeo do i5 ligado na BIOS
                    break;
                case "medio":
                    Cpu(d, "AMD Ryzen 5 5600 6-Core Processor", 6, 12, "ASUSTeK COMPUTER INC. PRIME B450M-GAMING II", "4604"); Ram(d, 16, 3200, 3200, 26, 2, 2);
                    Gpu(d, "NVIDIA GeForce GTX 1660 SUPER", "10DE", "21C4", "32.0.15.6094"); break;
                case "notebook": // híbrido, duas placas, Wi-Fi e um pente só
                    Cpu(d, "12th Gen Intel(R) Core(TM) i5-12450H", 8, 12, "Acer Nitro AN515-58", "V2.10"); Ram(d, 8, 3200, 3200, 26, 1, 1); Notebook(d);
                    Gpu(d, "NVIDIA GeForce RTX 3050 Laptop GPU", "10DE", "25A2", "32.0.15.6094"); d["gpus"] = 2; d["telaEm"] = "Intel(R) UHD Graphics"; d["vbs"] = 2; d["hvci"] = 1; d["hypervisor"] = true; break;
                case "notebookantigo": // 4 threads sem núcleo econômico
                    Cpu(d, "Intel(R) Core(TM) i5-7300HQ CPU @ 2.50GHz", 4, 4, "Dell Inc. 0FVK3N", "1.15.0"); Ram(d, 8, 2400, 2400, 26, 1, 1); Notebook(d);
                    Gpu(d, "NVIDIA GeForce GTX 1050", "10DE", "1C8D", "31.0.15.3742"); d["gpus"] = 2; d["telaEm"] = "Intel(R) HD Graphics 630"; break;
                case "intelpe": // 8 núcleos rápidos e 8 econômicos; PcFraco.Nucleos() responde a mesma divisão
                    Cpu(d, "13th Gen Intel(R) Core(TM) i7-13700K", 16, 24, "Micro-Star International Co., Ltd. PRO Z790-P WIFI", "A.80"); Ram(d, 32, 6000, 6000, 34, 2, 2);
                    Gpu(d, "NVIDIA GeForce RTX 4070", "10DE", "2786", "32.0.15.6094"); break;
                case "ryzen2ccd": // o jogo tem que ficar no bloco com o cache grande, escolhido pelo driver da AMD
                    Cpu(d, "AMD Ryzen 9 7950X3D 16-Core Processor", 16, 32, "ASUSTeK COMPUTER INC. ROG STRIX X670E-E GAMING WIFI", "2214"); Ram(d, 64, 6000, 6000, 34, 2, 2);
                    Gpu(d, "AMD Radeon RX 7900 XTX", "1002", "744C", "32.0.12033.1030"); break;
                case "igpu": // sem placa: o vídeo usa a memória e a energia do processador
                    Cpu(d, "AMD Ryzen 5 5600G with Radeon Graphics", 6, 12, "Gigabyte Technology Co., Ltd. A520M S2H", "F17"); Ram(d, 16, 3200, 3200, 26, 2, 2);
                    Gpu(d, "AMD Radeon(TM) Graphics", "1002", "1638", "31.0.21921.1000"); d["pistas"] = ""; break;
            }
        }
        static void Cpu(Dictionary<string, object> d, string nome, int nucleos, int threads, string placa, string bios) { d["cpu"] = nome; d["nucleos"] = nucleos; d["threads"] = threads; d["placa"] = placa; d["bios"] = bios; }
        static void Ram(Dictionary<string, object> d, int gb, int mhz, int vel, int tipo, int pentes, int canais) { d["ramGB"] = gb; d["ramMHz"] = mhz; d["ramVel"] = vel; d["ramTipo"] = tipo; d["ramPentes"] = pentes; d["ramCanais"] = canais; }
        static void Gpu(Dictionary<string, object> d, string nome, string ven, string dev, string driver) { d["gpu"] = nome; d["gpuPnp"] = @"PCI\VEN_" + ven + "&DEV_" + dev + @"&SUBSYS_00000000&REV_00\4&00000000&0&0008"; d["gpuDriver"] = driver; }
        static void Notebook(Dictionary<string, object> d) { d["notebook"] = true; d["chassis"] = "10"; d["wifi"] = true; d["ethernet"] = false; d["redes"] = new object[] { "Wi-Fi - Intel(R) Wi-Fi 6 AX201 160MHz (866 Mbps)" }; d["pistas"] = "8/8"; }

        // 13700K: 8 núcleos rápidos de 2 threads (CPUs 0 a 15) e 8 econômicos (16 a 23). null = perfil sem essa diferença
        public static List<KeyValuePair<int, long>> Nucleos(string nome)
        {
            if (nome != "intelpe" && nome != "notebook") return null; int p = nome == "intelpe" ? 8 : 4, e = p;
            var r = new List<KeyValuePair<int, long>>();
            for (int i = 0; i < p; i++) r.Add(new KeyValuePair<int, long>(1, 3L << (2 * i)));
            for (int i = 0; i < e; i++) r.Add(new KeyValuePair<int, long>(0, 1L << (2 * p + i)));
            return r;
        }
    }
}
