// Os números de um teste, prontos para mostrar, e o título de grupo do menu das opções avançadas.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace REIOtimizador
{
    // o que o teste mediu num jogo, pronto para mostrar
    public class DadosFps
    {
        public string Jogo = "", Data = "", Nota;
        public double FpsA = double.NaN, FpsD = double.NaN, LowA = double.NaN, LowD = double.NaN, Low01A = double.NaN, Low01D = double.NaN, LentoA = double.NaN, LentoD = double.NaN; // Lento = tempo dos quadros lentos (P99), em ms
        public double[] VooA, VooD; // o FPS ao longo do voo
        public string GanhoFps = "", GanhoLow = "", GanhoLow01 = "", GanhoLento = ""; // o mesmo texto da tabela: "+5.7%", "≈ +0.4% (ruído)"
        public string No { get { return (Jogo == "CS2" ? "no " : "em ") + Jogo; } }
        public bool TemAntes { get { return !double.IsNaN(FpsA); } }
        public bool TemDepois { get { return !double.IsNaN(FpsD); } }
    }

    // título de grupo no menu ("OTIMIZAÇÕES"); sem altura para o texto vira só um risco
    public class TituloMenu : Desenhado
    {
        public TituloMenu(string t) { Text = t; TabStop = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Preparar(e);
            if (Height < Tema.P(18)) { using (var pen = new Pen(Tema.Linha)) g.DrawLine(pen, Tema.P(22), Height / 2, Width - Tema.P(22), Height / 2); return; }
            Tema.Texto1(g, Text, Tema.PequenaB, new Rectangle(Tema.P(22), 0, Width - Tema.P(40), Height - Tema.P(3)), Tema.Misturar(Tema.Lateral, Tema.Suave, 0.75f), TextFormatFlags.Bottom);
        }
    }
}
