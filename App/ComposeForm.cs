using PocztaKrisNet.Core;

namespace PocztaKrisNet.App;

/// <summary>Pisanie wiadomości w osobnym oknie, jak w Thunderbirdzie.</summary>
public class ComposeForm : Form
{
    private readonly KontoPoczty _konto;
    private readonly PocztaService _serwis = new();
    private readonly TextBox _do = new();
    private readonly TextBox _dw = new();
    private readonly TextBox _temat = new();
    private readonly TextBox _tresc = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
    private readonly Label _etykietaZalacznikow = new() { AutoSize = true };
    private readonly Label _status = new() { AutoSize = true };
    private readonly List<Zalacznik> _zalaczniki = new();
    public event Action? Wyslano;

    public ComposeForm(KontoPoczty konto, string doAdresaci = "", string dw = "",
        string temat = "", string tresc = "", IEnumerable<Zalacznik>? zalaczniki = null)
    {
        _konto = konto;
        Text = "Nowa wiadomość — Poczta KrisNet";
        Width = 900;
        Height = 700;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(560, 420);

        _do.Text = doAdresaci;
        _dw.Text = dw;
        _temat.Text = temat;
        _tresc.Text = tresc;
        if (zalaczniki != null) _zalaczniki.AddRange(zalaczniki);

        var pasek = new ToolStrip();
        var wyslij = new ToolStripButton("➤ Wyślij");
        var dodajZalacznik = new ToolStripButton("📎 Dodaj załącznik");
        pasek.Items.Add(wyslij);
        pasek.Items.Add(dodajZalacznik);
        Controls.Add(pasek);

        var uklad = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(12)
        };
        uklad.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        uklad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        uklad.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        uklad.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        void Wiersz(int wiersz, string etykieta, Control kontrolka)
        {
            uklad.Controls.Add(new Label { Text = etykieta, AutoSize = true, Anchor = AnchorStyles.Left }, 0, wiersz);
            kontrolka.Dock = DockStyle.Fill;
            kontrolka.Margin = new Padding(3, 3, 3, 3);
            uklad.Controls.Add(kontrolka, 1, wiersz);
        }

        Wiersz(0, "Z konta:", new Label { Text = konto.Email, AutoSize = true });
        Wiersz(1, "Do:", _do);
        Wiersz(2, "DW:", _dw);
        Wiersz(3, "Temat:", _temat);
        _tresc.Dock = DockStyle.Fill;
        uklad.Controls.Add(_tresc, 0, 4);
        uklad.SetColumnSpan(_tresc, 2);
        uklad.Controls.Add(_etykietaZalacznikow, 0, 5);
        uklad.SetColumnSpan(_etykietaZalacznikow, 2);
        uklad.Controls.Add(_status, 0, 6);
        uklad.SetColumnSpan(_status, 2);
        Controls.Add(uklad);
        uklad.BringToFront();
        pasek.Dock = DockStyle.Top;

        dodajZalacznik.Click += (_, _) => DodajZalacznik();
        wyslij.Click += async (_, _) => await WyslijAsync(wyslij);
        OdswiezZalaczniki();
        Motyw.Zastosuj(this);
        _status.ForeColor = Motyw.Akcent;
        _etykietaZalacznikow.ForeColor = Motyw.Szary;
    }

    private void OdswiezZalaczniki()
    {
        _etykietaZalacznikow.Text = _zalaczniki.Count == 0
            ? "Załączniki: brak"
            : "Załączniki: " + string.Join(", ",
                _zalaczniki.Select(z => $"📎 {z.Nazwa} ({z.RozmiarTekst})"));
    }

    private void DodajZalacznik()
    {
        using var dialog = new OpenFileDialog { Multiselect = true, Title = "Wybierz załączniki" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        long razem = _zalaczniki.Sum(z => (long)z.Dane.Length);
        foreach (string sciezka in dialog.FileNames)
        {
            try
            {
                byte[] dane = File.ReadAllBytes(sciezka);
                razem += dane.Length;
                if (razem > 20 * 1024 * 1024)
                {
                    MessageBox.Show(this, "Załączniki przekraczają 20 MB — nie dodano: " +
                        Path.GetFileName(sciezka), "Poczta KrisNet");
                    continue;
                }
                _zalaczniki.Add(new Zalacznik
                {
                    Nazwa = Path.GetFileName(sciezka),
                    Typ = TypPliku(sciezka),
                    Dane = dane
                });
            }
            catch (Exception e)
            {
                MessageBox.Show(this, "Nie udało się dodać pliku: " + e.Message, "Poczta KrisNet");
            }
        }
        OdswiezZalaczniki();
    }

    private static string TypPliku(string sciezka) =>
        Path.GetExtension(sciezka).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".txt" => "text/plain",
            ".zip" => "application/zip",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/octet-stream"
        };

    private async Task WyslijAsync(ToolStripButton przycisk)
    {
        if (PocztaService.Adresy(_do.Text + "," + _dw.Text).Count == 0)
        {
            _status.Text = "Wpisz poprawny adres odbiorcy.";
            return;
        }
        przycisk.Enabled = false;
        _status.Text = "Wysyłanie…";
        try
        {
            string ostrzezenie = await Task.Run(() => _serwis.WyslijAsync(
                _konto, _do.Text.Trim(), _dw.Text.Trim(), _temat.Text.Trim(),
                _tresc.Text, new List<Zalacznik>(_zalaczniki)));
            Wyslano?.Invoke();
            if (ostrzezenie.Length > 0)
                MessageBox.Show(this, ostrzezenie, "Poczta KrisNet");
            Close();
        }
        catch (Exception e)
        {
            _status.Text = e.Message;
            przycisk.Enabled = true;
        }
    }
}
