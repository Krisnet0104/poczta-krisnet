namespace PocztaKrisNet.App;

/// <summary>Ciemny granat/turkus KrisNet, jak w aplikacji telefonicznej.</summary>
public static class Motyw
{
    public static readonly Color Tlo = Color.FromArgb(5, 13, 29);
    public static readonly Color Karta = Color.FromArgb(13, 33, 61);
    public static readonly Color KartaJasna = Color.FromArgb(20, 48, 87);
    public static readonly Color Akcent = Color.FromArgb(103, 232, 249);
    public static readonly Color Tekst = Color.White;
    public static readonly Color Szary = Color.FromArgb(169, 190, 216);

    public static void Zastosuj(Control kontrolka)
    {
        kontrolka.BackColor = Tlo;
        kontrolka.ForeColor = Tekst;
        kontrolka.Font = new Font("Segoe UI", 10f);
        foreach (Control dziecko in kontrolka.Controls) ZastosujDziecko(dziecko);
    }

    private static void ZastosujDziecko(Control c)
    {
        switch (c)
        {
            case Button b:
                b.BackColor = KartaJasna;
                b.ForeColor = Akcent;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Color.FromArgb(30, 58, 95);
                b.Font = new Font("Segoe UI", 9.5f);
                break;
            case TextBox t:
                t.BackColor = Karta;
                t.ForeColor = Tekst;
                t.BorderStyle = BorderStyle.FixedSingle;
                break;
            case RichTextBox r:
                r.BackColor = Karta;
                r.ForeColor = Tekst;
                r.BorderStyle = BorderStyle.None;
                break;
            case ListView l:
                l.BackColor = Karta;
                l.ForeColor = Tekst;
                l.BorderStyle = BorderStyle.None;
                break;
            case TreeView t:
                t.BackColor = Karta;
                t.ForeColor = Tekst;
                t.BorderStyle = BorderStyle.None;
                t.LineColor = Szary;
                break;
            case ComboBox cb:
                cb.BackColor = Karta;
                cb.ForeColor = Tekst;
                cb.FlatStyle = FlatStyle.Flat;
                break;
            case StatusStrip ss:
                ss.BackColor = Karta;
                ss.ForeColor = Szary;
                foreach (ToolStripItem item in ss.Items) item.ForeColor = Szary;
                break;
            case ToolStrip ts:
                ts.BackColor = Karta;
                ts.ForeColor = Tekst;
                ts.Renderer = new ToolStripProfessionalRenderer(new KoloryPaska());
                foreach (ToolStripItem item in ts.Items)
                {
                    item.ForeColor = Tekst;
                    if (item is ToolStripTextBox tb)
                    {
                        tb.BackColor = KartaJasna;
                        tb.ForeColor = Tekst;
                    }
                }
                break;
            case SplitContainer sc:
                sc.BackColor = Tlo;
                break;
            case Panel p:
                p.BackColor = Tlo;
                break;
            case Label l:
                l.ForeColor = Tekst;
                break;
            case RadioButton rb:
                rb.ForeColor = Tekst;
                break;
            case CheckBox ch:
                ch.ForeColor = Tekst;
                break;
        }
        foreach (Control dziecko in c.Controls) ZastosujDziecko(dziecko);
    }

    private class KoloryPaska : ProfessionalColorTable
    {
        public override Color ToolStripGradientBegin => Karta;
        public override Color ToolStripGradientMiddle => Karta;
        public override Color ToolStripGradientEnd => Karta;
        public override Color MenuStripGradientBegin => Karta;
        public override Color MenuStripGradientEnd => Karta;
        public override Color ButtonSelectedHighlight => KartaJasna;
        public override Color ButtonPressedHighlight => KartaJasna;
        public override Color ButtonSelectedBorder => Akcent;
        public override Color SeparatorDark => Color.FromArgb(30, 58, 95);
        public override Color SeparatorLight => Color.FromArgb(30, 58, 95);
    }
}
