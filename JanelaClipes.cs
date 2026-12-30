// Clipes: os botões da página. O gravador é outro processo; aqui só se liga, desliga e acompanha.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace REIOtimizador
{
    partial class Janela
    {
        Timer relogioClipes; bool clipesMudando;
        void AbrirClipes()
        {
            nova.Ir("clipes"); nova.EstadoClipes(clipesMudando); nova.ListarClipes();
            if (relogioClipes == null) { relogioClipes = new Timer { Interval = 1000 }; relogioClipes.Tick += (s, e) => { if (nova.Pagina != "clipes") { relogioClipes.Stop(); return; } if (WindowState == FormWindowState.Minimized || GetForegroundWindow() != Handle) return; nova.EstadoClipes(clipesMudando); nova.ListarClipes(); }; }
            relogioClipes.Start();
        }
        void LigarClipes()
        {
            if (clipesMudando || !Livre()) return; bool liga = !Clipes.Cfg.Ligado; clipesMudando = true; nova.EstadoClipes(true);
            new System.Threading.Thread(() =>
            {
                string erro = null; try { if (liga) erro = Clipes.Ligar(); else Clipes.Desligar(); } catch (Exception e) { Core.Log("clipes: " + e); erro = "Não deu para " + (liga ? "ligar" : "desligar") + " o replay: " + e.Message; try { if (liga) Clipes.Desligar(); } catch { } }
                UI(() => { clipesMudando = false; nova.EstadoClipes(false); Notificar(erro ?? (liga ? "Replay ligado. Aperte " + Clipes.TeclaAtual + (Clipes.Cfg.Tela ? " quando quiser guardar o que passou." : " no jogo, depois da jogada.") : "Replay desligado. Os vídeos salvos continuam na pasta.")); });
            }) { IsBackground = true }.Start();
        }
        void PastaDosClipes(bool abrir)
        {
            string p = Clipes.Cfg.Pasta; if (abrir) { try { Directory.CreateDirectory(p); Abrir(p); } catch (Exception e) { Notificar("Não deu para abrir a pasta: " + e.Message); } return; }
            using (var d = new FolderBrowserDialog { Description = "Onde salvar os clipes", SelectedPath = Directory.Exists(p) ? p : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), ShowNewFolderButton = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return; string n = d.SelectedPath;
                // o gravador não é administrador: nestas pastas ele não consegue escrever
                if (new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData }.Select(Environment.GetFolderPath).Any(x => x != "" && (n + "\\").StartsWith(x + "\\", StringComparison.OrdinalIgnoreCase)) || n.Length <= 3 && n.StartsWith(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase)) { Notificar("Não deu para usar essa pasta: ela é do Windows. Escolha outra."); return; }
                Clipes.Mudar(x => x.Pasta = n); nova.EstadoClipes(false); nova.ListarClipes();
            }
        }
        void UmClipe(string que, string arq)
        {
            if (!File.Exists(arq)) { nova.ListarClipes(); return; }
            if (que == "clipever") Abrir(arq); else if (que == "clipeonde") { try { Process.Start("explorer.exe", "/select,\"" + arq + "\""); } catch { } }
            else { bool foi = Clipes.ParaLixeira(arq); nova.ListarClipes(); Notificar(foi ? "Clipe na Lixeira. Dá para recuperar por lá." : "Não deu para apagar: o vídeo pode estar aberto em outro programa."); }
        }
    }
}
