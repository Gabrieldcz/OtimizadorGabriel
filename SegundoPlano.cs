// Segundo plano: ao fechar a janela fica só o tools/REI_Fundo.exe, um programa de 3 MB com ícone perto do relógio. Com um jogo na frente ele dá a vez ao jogo e à voz
// (GABCORD, Discord, TeamSpeak) e, com a memória quase cheia, tira dela o que os programas parados seguram. Volta com o Windows; desliga em Ajustes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace REIOtimizador
{
    static class SegundoPlano
    {
        public const string TAREFA = "OtimizadorGabriel_SegundoPlano", EXE = "REI_Fundo.exe"; public const int LIMITE = 85;
        static readonly string[] VOZ = { "gabcord.exe", "discord.exe", "discordptb.exe", "discordcanary.exe", "ts3client_win64.exe", "ts3client_win32.exe", "teamspeak.exe", "mumble.exe" };
        static string Ini { get { return Path.Combine(Core.Bin, "REI_Fundo.ini"); } }
        // existe = não fica em segundo plano. Dentro, quem desligou: "pessoa" ou "original" (o Voltar ao original tira tudo do app; otimizar de novo religa)
        static string Marca { get { return Path.Combine(Core.Base, "sem_segundo_plano.txt"); } }
        public static bool Ligado { get { try { return !File.Exists(Marca); } catch { return true; } } }
        public static bool Vivo { get { return NaMinhaPasta("REI_Fundo"); } }
        static bool NaMinhaPasta(string nome) { bool r = false; foreach (var p in Process.GetProcessesByName(nome)) { try { r |= p.MainModule.FileName.StartsWith(Core.Bin, StringComparison.OrdinalIgnoreCase); } catch { } p.Dispose(); } return r; }
        public static bool Sinal(string nome) { try { using (var e = EventWaitHandle.OpenExisting(@"Local\REI_Fundo_" + nome)) return e.Set(); } catch { return false; } }

        static string jogos = ""; static bool medindo; static readonly object fila = new object();
        // o freio dos programas de fundo mora no guardião quando o ajuste dele está ligado; os dois juntos se atrapalhariam
        internal static string Texto(bool comMedicao)
        {
            var s = new StringBuilder("# Gerado pelo Otimizador Gabriel\r\n@app=" + Path.Combine(Core.Base, "OtimizadorGabriel.exe") + "\r\n@voz=" + string.Join(",", VOZ) + "\r\n@memoria=" + LIMITE + "\r\n");
            if (Clipes.Cfg.Ligado) s.Append("@replay=1\r\n"); if (comMedicao && medindo) s.Append("@medindo=" + Process.GetCurrentProcess().Id + "\r\n");
            if (!Otim.FreioNoGuardiao) s.Append(PcFraco.LinhaFundo() + "\r\n"); return s.Append(jogos).ToString();
        }
        static void Procurar() { string[] js, ps; Otim.QuemEJogo(out js, out ps); jogos = "@jogos=" + string.Join(",", js) + "\r\n" + (ps.Length > 0 ? "@pastas=" + string.Join("|", ps) + "\r\n" : ""); }
        static void Gravar() { if (jogos == "") Procurar(); Directory.CreateDirectory(Core.Bin); File.WriteAllText(Ini, Texto(true), new UTF8Encoding(true)); }

        // o app acabou de abrir: a lista de jogos deste PC, pronta para quando fechar
        public static void Renovar() { if (Core.Simular || !Ligado) return; try { lock (fila) { Procurar(); if (!File.Exists(Ini) || File.ReadAllText(Ini, Encoding.UTF8) != Texto(true)) { Gravar(); Sinal("Mudou"); } } } catch (Exception e) { Core.Log("aviso: segundo plano: " + e.Message); } }
        // mudou algo que ele usa (o freio passou para o guardião, o replay ligou): só interessa se ele está aberto
        public static void Avisar() { if (Core.Simular || !Vivo) return; try { lock (fila) { Gravar(); Sinal("Mudou"); } } catch (Exception e) { Core.Log("aviso: segundo plano: " + e.Message); } }
        // o app vai medir FPS: ele solta tudo e não age, senão o antes e o depois não seriam justos
        public static void Pausar(bool sim) { if (sim == medindo) return; medindo = sim; Avisar(); }

        // a janela fechou. Roda numa linha própria: a janela some na hora e o processo termina assim que ele estiver de pé
        public static void Ficar()
        {
            if (Core.Simular || !Ligado) return;
            new Thread(() => { try { Abrir(); } catch (Exception e) { Core.Log("segundo plano: não abriu (" + e.Message + ")"); } }).Start();
        }
        static void Abrir()
        {
            if (!Core.TemTool(EXE)) { Core.Log("segundo plano: falta o programa (o antivírus pode ter apagado)"); return; }
            bool pronto = Otim.An != null && Otim.Est != null; if (!pronto && !File.Exists(Ini)) return; // fechou antes de o app terminar de abrir: vale o que já estava gravado
            lock (fila) { medindo = false; if (pronto) Gravar(); } if (Vivo) { Sinal("Mudou"); return; }
            Core.Tarefa("segundoplano", TAREFA, Core.Tool(EXE), "", 10, "Depois de fechar o Otimizador: dá a vez ao jogo e à voz e libera memória quando ela enche", false); Core.RodarTarefa(TAREFA); Core.Log("segundo plano: ligado");
        }
        public static void Ligar() { if (Core.Simular) return; File.Delete(Marca); Abrir(); }
        public static void Desligar(string quem)
        {
            if (Core.Simular) return; try { File.WriteAllText(Marca, quem); } catch { }
            Sinal("Sair"); Core.Run("schtasks.exe", "/Delete /F /TN " + TAREFA, 15000); Core.FecharResidente("REI_Fundo"); try { File.Delete(Ini); } catch { } Core.Log("segundo plano: desligado");
        }
        // otimizou de novo depois de voltar ao original
        public static void Otimizou() { try { if (!Core.Simular && !Ligado && File.ReadAllText(Marca).Trim() == "original") File.Delete(Marca); } catch { } }

        // o que ele fez hoje, para Ajustes
        public static string Hoje()
        {
            try { var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OtimizadorGabriel\fundo.estado"); if (!File.Exists(f)) return null; var p = File.ReadAllText(f).Trim().Split('|'); int n; long mb; if (p.Length < 3 || p[0] != DateTime.Now.ToString("yyyy-MM-dd") || !int.TryParse(p[1], out n) || !long.TryParse(p[2], out mb) || n < 1 || mb < 1) return null; return "Hoje liberou " + Clipes.Tamanho(mb) + " de memória em " + (n == 1 ? "uma vez." : n + " vezes."); }
            catch { return null; }
        }
    }
}
