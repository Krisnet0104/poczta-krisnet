using PocztaKrisNet.Core;

namespace PocztaKrisNet.App;

/// <summary>Dodawanie konta: KrisNet albo inny dostawca z wykrywaniem serwerów.</summary>
public class KontoForm : Form
{
    private readonly TextBox _email = new();
    private readonly TextBox _haslo = new() { UseSystemPasswordChar = true };
    private readonly RadioButton _krisnet = new() { Text = "KrisNet (mail.krisnet.com.pl)", Checked = true, AutoSize = true };
    private readonly RadioButton _inny = new() { Text = "Inny dostawca poczty", AutoSize = true };
    private readonly TextBox _serwerImap = new();
    private readonly NumericUpDown _portImap = new() { Minimum = 1, Maximum = 65535, Value = 993 };
    private readonly ComboBox _zabImap = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _serwerSmtp = new();
    private readonly NumericUpDown _portSmtp = new() { Minimum = 1, Maximum = 65535, Value = 465 };
    private readonly ComboBox _zabSmtp = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _status = new() { AutoSize = false, Height = 64 };
    private readonly Button _wykryj = new() { Text = "Wykryj serwery automatycznie", AutoSize = true };
    private readonly Button _zapisz = new() { Text = "Sprawdź logowanie i zapisz", AutoSize = true };
    private readonly PocztaService _serwis = new();

    public KontoPoczty? Wynik { get; private set; }

    public KontoForm()
    {
        Text = "Dodaj konto poczty";
        Width = 560;
        Height = 640;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        _zabImap.Items.AddRange(new object[] { "SSL/TLS", "STARTTLS" });
        _zabImap.SelectedIndex = 0;
        _zabSmtp.Items.AddRange(new object[] { "SSL/TLS", "STARTTLS" });
        _zabSmtp.SelectedIndex = 0;

        var uklad = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(16),
            AutoScroll = true
        };
        uklad.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        uklad.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void Wiersz(string etykieta, Control kontrolka)
        {
            uklad.Controls.Add(new Label { Text = etykieta, AutoSize = true, Anchor = AnchorStyles.Left });
            kontrolka.Dock = DockStyle.Fill;
            kontrolka.Margin = new Padding(3, 4, 3, 4);
            uklad.Controls.Add(kontrolka);
        }

        var tytul = new Label { Text = "✉️ Nowe konto poczty", Font = new Font("Segoe UI", 16, FontStyle.Bold), AutoSize = true };
        uklad.Controls.Add(tytul);
        uklad.SetColumnSpan(tytul, 2);
        Wiersz("Adres e-mail:", _email);
        Wiersz("Hasło do skrzynki:", _haslo);
        var dostawca = new FlowLayoutPanel { AutoSize = true };
        dostawca.Controls.Add(_krisnet);
        dostawca.Controls.Add(_inny);
        Wiersz("Dostawca:", dostawca);
        Wiersz("", _wykryj);
        Wiersz("Serwer IMAP:", _serwerImap);
        Wiersz("Port IMAP:", _portImap);
        Wiersz("Zabezpieczenie IMAP:", _zabImap);
        Wiersz("Serwer SMTP:", _serwerSmtp);
        Wiersz("Port SMTP:", _portSmtp);
        Wiersz("Zabezpieczenie SMTP:", _zabSmtp);
        _status.Dock = DockStyle.Fill;
        uklad.Controls.Add(_status);
        uklad.SetColumnSpan(_status, 2);
        var przyciski = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var anuluj = new Button { Text = "Anuluj", AutoSize = true, DialogResult = DialogResult.Cancel };
        przyciski.Controls.Add(_zapisz);
        przyciski.Controls.Add(anuluj);
        uklad.Controls.Add(przyciski);
        uklad.SetColumnSpan(przyciski, 2);
        Controls.Add(uklad);
        CancelButton = anuluj;

        _krisnet.CheckedChanged += (_, _) => OdswiezDostawce();
        _inny.CheckedChanged += (_, _) => OdswiezDostawce();
        _wykryj.Click += async (_, _) => await WykryjAsync();
        _zapisz.Click += async (_, _) => await ZapiszAsync();
        OdswiezDostawce();
        Motyw.Zastosuj(this);
        _status.ForeColor = Motyw.Akcent;
    }

    private void OdswiezDostawce()
    {
        bool inny = _inny.Checked;
        _serwerImap.Enabled = _portImap.Enabled = _zabImap.Enabled = inny;
        _serwerSmtp.Enabled = _portSmtp.Enabled = _zabSmtp.Enabled = inny;
        _wykryj.Enabled = inny;
        if (!inny)
        {
            _serwerImap.Text = "mail.krisnet.com.pl";
            _portImap.Value = 993;
            _zabImap.SelectedIndex = 0;
            _serwerSmtp.Text = "mail.krisnet.com.pl";
            _portSmtp.Value = 465;
            _zabSmtp.SelectedIndex = 0;
            _status.Text = "KrisNet: IMAP 993 SSL · SMTP 465 SSL · login to pełny adres e-mail.";
        }
        else if (_status.Text.StartsWith("KrisNet"))
        {
            _status.Text = "Wpisz adres e-mail i kliknij „Wykryj serwery automatycznie”, " +
                "albo wpisz serwery ręcznie. Hasło nie jest wysyłane podczas wykrywania.";
        }
    }

    private void UstawUstawienia(Wykrywanie.Ustawienia u)
    {
        _serwerImap.Text = u.SerwerImap;
        _portImap.Value = u.PortImap;
        _zabImap.SelectedIndex = u.ZabezpieczenieImap == "starttls" ? 1 : 0;
        _serwerSmtp.Text = u.SerwerSmtp;
        _portSmtp.Value = u.PortSmtp;
        _zabSmtp.SelectedIndex = u.ZabezpieczenieSmtp == "starttls" ? 1 : 0;
        _status.Text = "Wykryte ustawienia — sprawdź je przed zapisaniem:\n" + u.Opis();
    }

    private async Task WykryjAsync()
    {
        string email = _email.Text.Trim();
        if (!email.Contains('@'))
        {
            _status.Text = "Najpierw wpisz poprawny adres e-mail.";
            return;
        }
        _wykryj.Enabled = false;
        _status.Text = "Wykrywanie serwerów… (bez wysyłania hasła)";
        try
        {
            var u = await Task.Run(() => Wykrywanie.WykryjAsync(email));
            if (u == null)
            {
                _status.Text = "Nie udało się wykryć serwerów dla tej domeny. " +
                    "Wpisz serwery IMAP i SMTP ręcznie (znajdziesz je u dostawcy poczty).";
            }
            else
            {
                UstawUstawienia(u);
            }
        }
        catch (Exception e)
        {
            _status.Text = "Wykrywanie nie udało się: " + e.Message;
        }
        finally { _wykryj.Enabled = _inny.Checked; }
    }

    private KontoPoczty ZbudujKonto() => new()
    {
        Email = _email.Text.Trim(),
        Haslo = _haslo.Text,
        Dostawca = _krisnet.Checked ? "KrisNet" : "Inny",
        SerwerImap = _serwerImap.Text.Trim(),
        PortImap = (int)_portImap.Value,
        ZabezpieczenieImap = _zabImap.SelectedIndex == 1 ? "starttls" : "ssl",
        SerwerSmtp = _serwerSmtp.Text.Trim(),
        PortSmtp = (int)_portSmtp.Value,
        ZabezpieczenieSmtp = _zabSmtp.SelectedIndex == 1 ? "starttls" : "ssl"
    };

    private async Task ZapiszAsync()
    {
        var konto = ZbudujKonto();
        if (!konto.Email.Contains('@') || konto.Haslo.Length == 0 ||
            konto.SerwerImap.Length == 0 || konto.SerwerSmtp.Length == 0)
        {
            _status.Text = "Wpisz adres e-mail, hasło i serwery poczty.";
            return;
        }
        if (_inny.Checked && konto.SerwerImap.Length == 0)
        {
            await WykryjAsync();
            return;
        }
        _zapisz.Enabled = false;
        _status.Text = "Łączenie i sprawdzanie logowania…";
        try
        {
            await Task.Run(() => _serwis.TestujLogowanieAsync(konto));
            Wynik = konto;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception e)
        {
            _status.Text = e.Message;
        }
        finally { _zapisz.Enabled = true; }
    }
}
