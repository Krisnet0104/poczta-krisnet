using PocztaKrisNet.Core;

namespace PocztaKrisNet.App;

/// <summary>Główne okno jak Thunderbird: drzewo kont i folderów po lewej,
/// lista wiadomości pośrodku, duży podgląd treści po prawej.</summary>
public class MainForm : Form
{
    private readonly PocztaService _serwis = new();
    private Ustawienia _ustawienia = new();
    private readonly Dictionary<string, List<FolderInfo>> _folderyKont = new();
    private readonly HashSet<string> _kontaZablokowanePowiadomienia = new();
    private List<Naglowek> _wiadomosci = new();
    private PelnaWiadomosc? _biezaca;
    private KontoPoczty? _aktywneKonto;
    private FolderInfo? _aktywnyFolder;
    private bool _widokWspolny;
    private int _generacjaLadowania;
    private bool _zamykanieNaprawde;

    private readonly TreeView _drzewo = new() { HideSelection = false, ShowLines = true };
    private readonly ListView _lista = new()
    {
        View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, GridLines = false
    };
    private readonly Label _naglowekPodgladu = new() { AutoSize = false, Height = 74, Dock = DockStyle.Top };
    private readonly FlowLayoutPanel _zalacznikiPodgladu = new()
    {
        Dock = DockStyle.Top, AutoSize = true, WrapContents = true
    };
    private readonly RichTextBox _trescPodgladu = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = true,
        Font = new Font("Segoe UI", 11f), WordWrap = true
    };
    private readonly ToolStripStatusLabel _status = new() { Text = "Gotowe" };
    private readonly ToolStripTextBox _szukajPole = new() { Width = 220 };
    private readonly NotifyIcon _zasobnik = new();
    private readonly System.Windows.Forms.Timer _timerPowiadomien = new() { Interval = 15 * 60 * 1000 };

    public MainForm()
    {
        Text = "Poczta KrisNet";
        Width = 1280;
        Height = 800;
        MinimumSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterScreen;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { /* ikona domyślna */ }

        // Pasek narzędzi na górze, małe przyciski jak w Thunderbirdzie.
        var pasek = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden };
        ToolStripButton Przycisk(string tekst, EventHandler akcja)
        {
            var b = new ToolStripButton(tekst);
            b.Click += akcja;
            pasek.Items.Add(b);
            return b;
        }
        Przycisk("✉️ Napisz", (_, _) => Napisz());
        Przycisk("↻ Odśwież", async (_, _) => await OdswiezWszystkoAsync());
        pasek.Items.Add(new ToolStripSeparator());
        Przycisk("↩ Odpowiedz", (_, _) => Odpowiedz(false));
        Przycisk("👥 Wszystkim", (_, _) => Odpowiedz(true));
        Przycisk("➦ Prześlij", (_, _) => Przeslij());
        Przycisk("🗑 Usuń", async (_, _) => await UsunAsync());
        Przycisk("● Nieprzeczytana", async (_, _) => await OznaczNieprzeczytanaAsync());
        pasek.Items.Add(new ToolStripSeparator());
        Przycisk("➕ Dodaj konto", async (_, _) => await DodajKontoAsync());
        Przycisk("Usuń konto", (_, _) => UsunKonto());
        pasek.Items.Add(new ToolStripSeparator());
        pasek.Items.Add(new ToolStripLabel("Szukaj:"));
        pasek.Items.Add(_szukajPole);
        Przycisk("Szukaj", async (_, _) => await WczytajListeAsync());
        _szukajPole.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) await WczytajListeAsync();
        };
        Controls.Add(pasek);

        // Układ: drzewo | (lista / podgląd)
        var podzialGlowny = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 300,
            FixedPanel = FixedPanel.Panel1
        };
        _drzewo.Dock = DockStyle.Fill;
        _drzewo.Font = new Font("Segoe UI", 10.5f);
        podzialGlowny.Panel1.Controls.Add(_drzewo);

        var podzialPrawy = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 300
        };
        _lista.Dock = DockStyle.Fill;
        _lista.Columns.Add("Od", 240);
        _lista.Columns.Add("Temat", 460);
        _lista.Columns.Add("Data", 150);
        _lista.Columns.Add("Konto", 220);
        podzialPrawy.Panel1.Controls.Add(_lista);

        var panelPodgladu = new Panel { Dock = DockStyle.Fill };
        panelPodgladu.Controls.Add(_trescPodgladu);
        panelPodgladu.Controls.Add(_zalacznikiPodgladu);
        panelPodgladu.Controls.Add(_naglowekPodgladu);
        podzialPrawy.Panel2.Controls.Add(panelPodgladu);
        podzialGlowny.Panel2.Controls.Add(podzialPrawy);
        Controls.Add(podzialGlowny);
        podzialGlowny.BringToFront();
        pasek.Dock = DockStyle.Top;

        var pasekStatusu = new StatusStrip();
        pasekStatusu.Items.Add(_status);
        Controls.Add(pasekStatusu);

        _drzewo.AfterSelect += async (_, e) => await WybranoWezelAsync(e.Node);
        _lista.SelectedIndexChanged += async (_, _) => await WybranoWiadomoscAsync();
        _lista.DoubleClick += (_, _) => OtworzWOsobnymOknie();
        _trescPodgladu.LinkClicked += (_, e) =>
        {
            try
            {
                if (string.IsNullOrEmpty(e.LinkText)) return;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.LinkText)
                    { UseShellExecute = true });
            }
            catch { /* link nieotwarty */ }
        };

        // Zasobnik systemowy i powiadomienia.
        _zasobnik.Text = "Poczta KrisNet";
        try { _zasobnik.Icon = Icon; } catch { /* bez ikony */ }
        _zasobnik.Visible = true;
        var menuZasobnika = new ContextMenuStrip();
        menuZasobnika.Items.Add("Otwórz Pocztę KrisNet", null, (_, _) => PokazOkno());
        menuZasobnika.Items.Add("Sprawdź pocztę teraz", null, async (_, _) => await SprawdzPowiadomieniaAsync());
        menuZasobnika.Items.Add("Zamknij", null, (_, _) =>
        {
            _zamykanieNaprawde = true;
            Close();
        });
        _zasobnik.ContextMenuStrip = menuZasobnika;
        _zasobnik.DoubleClick += (_, _) => PokazOkno();
        _timerPowiadomien.Tick += async (_, _) => await SprawdzPowiadomieniaAsync();

        Motyw.Zastosuj(this);
        _naglowekPodgladu.ForeColor = Motyw.Szary;
        _naglowekPodgladu.Padding = new Padding(10, 6, 10, 6);
        _trescPodgladu.Text = "Wybierz wiadomość z listy, aby ją przeczytać.";

        Shown += async (_, _) => await StartAsync();
    }

    private void UstawStatus(string tekst)
    {
        if (InvokeRequired) { BeginInvoke(() => _status.Text = tekst); return; }
        _status.Text = tekst;
    }

    private async Task StartAsync()
    {
        _ustawienia = Ustawienia.Wczytaj();
        if (_ustawienia.Konta.Count == 0)
        {
            UstawStatus("Dodaj pierwsze konto poczty.");
            await DodajKontoAsync();
            if (_ustawienia.Konta.Count == 0)
            {
                BudujDrzewo();
                UstawStatus("Brak kont. Kliknij „Dodaj konto” na górze.");
                return;
            }
        }
        _aktywneKonto = _ustawienia.KontoPoId(_ustawienia.AktywneKontoId) ?? _ustawienia.Konta[0];
        await OdswiezWszystkoAsync();
        _timerPowiadomien.Start();
        // Pierwsze sprawdzenie ustala punkt odniesienia, bez powiadamiania o starych.
        _ = SprawdzPowiadomieniaAsync();
    }

    // ---------- drzewo kont i folderów ----------

    private void BudujDrzewo()
    {
        _drzewo.BeginUpdate();
        try
        {
            _drzewo.Nodes.Clear();
            var wspolna = new TreeNode("📬 Wszystkie konta")
            {
                Tag = ("wspolna", (KontoPoczty?)null, (FolderInfo?)null),
                NodeFont = new Font("Segoe UI", 10.5f, FontStyle.Bold)
            };
            _drzewo.Nodes.Add(wspolna);
            foreach (var konto in _ustawienia.Konta)
            {
                var wezelKonta = new TreeNode("👤 " + konto.Email)
                {
                    Tag = ("konto", konto, (FolderInfo?)null),
                    NodeFont = new Font("Segoe UI", 10.5f, FontStyle.Bold)
                };
                if (_folderyKont.TryGetValue(konto.Id, out var foldery))
                {
                    foreach (var folder in foldery)
                    {
                        string ikona = folder.Polska switch
                        {
                            "Odebrane" => "📥", "Wysłane" => "📤", "Robocze" => "📝",
                            "Spam" => "🚫", "Usunięte" => "🗑", "Archiwum" => "🗄", _ => "📁"
                        };
                        string tekst = ikona + " " + folder.Polska +
                            (folder.Nieprzeczytane > 0 ? $" ({folder.Nieprzeczytane})" : "");
                        wezelKonta.Nodes.Add(new TreeNode(tekst)
                        {
                            Tag = ("folder", konto, folder),
                            NodeFont = folder.Nieprzeczytane > 0
                                ? new Font("Segoe UI", 10.5f, FontStyle.Bold)
                                : new Font("Segoe UI", 10.5f)
                        });
                    }
                }
                _drzewo.Nodes.Add(wezelKonta);
                wezelKonta.Expand();
            }
        }
        finally { _drzewo.EndUpdate(); }
    }

    private async Task OdswiezWszystkoAsync()
    {
        if (_ustawienia.Konta.Count == 0) { BudujDrzewo(); return; }
        UstawStatus("Pobieranie folderów…");
        var bledy = new List<string>();
        foreach (var konto in _ustawienia.Konta)
        {
            try { _folderyKont[konto.Id] = await Task.Run(() => _serwis.FolderyAsync(konto)); }
            catch (Exception e) { bledy.Add(konto.Email + ": " + e.Message); }
        }
        BudujDrzewo();
        // Zaznacz folder Odebrane aktywnego konta, jak Thunderbird po starcie.
        if (_aktywneKonto != null && _folderyKont.TryGetValue(_aktywneKonto.Id, out var foldery))
        {
            _aktywnyFolder = foldery.FirstOrDefault(f => f.Odebrane) ?? foldery.FirstOrDefault();
            _widokWspolny = false;
            ZaznaczFolderWDrzewie(_aktywneKonto, _aktywnyFolder);
        }
        await WczytajListeAsync();
        if (bledy.Count > 0)
            UstawStatus("Błąd: " + string.Join(" | ", bledy));
    }

    private void ZaznaczFolderWDrzewie(KontoPoczty konto, FolderInfo? folder)
    {
        if (folder == null) return;
        foreach (TreeNode wezelKonta in _drzewo.Nodes)
        {
            foreach (TreeNode wezel in wezelKonta.Nodes)
            {
                if (wezel.Tag is ValueTuple<string, KontoPoczty?, FolderInfo?> (var rodzaj, var k, var f) &&
                    rodzaj == "folder" && k?.Id == konto.Id && f?.NazwaSerwer == folder.NazwaSerwer)
                {
                    _drzewo.SelectedNode = wezel;
                    return;
                }
            }
        }
    }

    private async Task WybranoWezelAsync(TreeNode? wezel)
    {
        if (wezel?.Tag is not ValueTuple<string, KontoPoczty?, FolderInfo?> (var rodzaj, var konto, var folder)) return;
        if (rodzaj == "wspolna")
        {
            _widokWspolny = true;
            _aktywnyFolder = null;
            await WczytajListeAsync();
        }
        else if (rodzaj == "folder" && konto != null && folder != null)
        {
            _widokWspolny = false;
            _aktywneKonto = konto;
            _aktywnyFolder = folder;
            _ustawienia.AktywneKontoId = konto.Id;
            _ustawienia.Zapisz();
            await WczytajListeAsync();
        }
        else if (rodzaj == "konto" && konto != null)
        {
            _aktywneKonto = konto;
            _ustawienia.AktywneKontoId = konto.Id;
            _ustawienia.Zapisz();
            wezel.Expand();
        }
    }

    // ---------- lista i podgląd ----------

    private async Task WczytajListeAsync()
    {
        int generacja = ++_generacjaLadowania;
        string szukaj = _szukajPole.Text.Trim();
        try
        {
            List<Naglowek> wynik;
            if (_widokWspolny)
            {
                UstawStatus("Pobieranie wspólnej skrzynki ze wszystkich kont…");
                var (wiadomosci, bledy) = await Task.Run(() =>
                    _serwis.WspolnaSkrzynkaAsync(_ustawienia.Konta, szukaj));
                if (generacja != _generacjaLadowania) return;
                wynik = wiadomosci;
                UstawStatus(bledy.Count > 0
                    ? "Wszystkie konta: " + wynik.Count + " wiadomości. Błąd: " + string.Join(" | ", bledy)
                    : "Wszystkie konta: " + wynik.Count + " wiadomości");
            }
            else if (_aktywneKonto != null && _aktywnyFolder != null)
            {
                UstawStatus($"Pobieranie: {_aktywneKonto.Email} / {_aktywnyFolder.Polska}…");
                wynik = await Task.Run(() => _serwis.NaglowkiAsync(
                    _aktywneKonto, _aktywnyFolder.NazwaSerwer, szukaj));
                if (generacja != _generacjaLadowania) return;
                UstawStatus($"{_aktywnyFolder.Polska}: {wynik.Count} wiadomości");
            }
            else
            {
                return;
            }
            _wiadomosci = wynik;
            PokazListe();
        }
        catch (Exception e)
        {
            if (generacja == _generacjaLadowania)
                UstawStatus("Błąd: " + e.Message);
        }
    }

    private void PokazListe()
    {
        _lista.BeginUpdate();
        try
        {
            _lista.Items.Clear();
            foreach (var w in _wiadomosci)
            {
                var item = new ListViewItem((w.Przeczytana ? "" : "● ") + w.Od);
                item.SubItems.Add(w.Temat);
                item.SubItems.Add(w.DataTekst);
                item.SubItems.Add(w.KontoEmail);
                item.Tag = w;
                if (!w.Przeczytana)
                {
                    item.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
                    item.ForeColor = Color.White;
                }
                else
                {
                    item.ForeColor = Motyw.Szary;
                }
                _lista.Items.Add(item);
            }
        }
        finally { _lista.EndUpdate(); }
    }

    private Naglowek? WybranyNaglowek =>
        _lista.SelectedItems.Count > 0 ? _lista.SelectedItems[0].Tag as Naglowek : null;

    private async Task WybranoWiadomoscAsync()
    {
        var naglowek = WybranyNaglowek;
        if (naglowek == null) return;
        var konto = _ustawienia.KontoPoId(naglowek.KontoId);
        if (konto == null) return;
        int generacja = ++_generacjaLadowania;
        UstawStatus("Pobieranie wiadomości…");
        try
        {
            var pelna = await Task.Run(() => _serwis.WiadomoscAsync(
                konto, naglowek.FolderSerwer, naglowek.Uid));
            if (generacja != _generacjaLadowania) return;
            _biezaca = pelna;
            naglowek.Przeczytana = true;
            PokazPodglad(pelna);
            PokazListe();
            UstawStatus("Gotowe");
        }
        catch (Exception e)
        {
            if (generacja == _generacjaLadowania)
                UstawStatus("Błąd: " + e.Message);
        }
    }

    private void PokazPodglad(PelnaWiadomosc w)
    {
        var n = w.Naglowek;
        _naglowekPodgladu.Text =
            n.Temat + "\nOd: " + n.Od +
            (n.Do.Length > 0 ? "\nDo: " + n.Do : "") +
            (n.Dw.Length > 0 ? "   DW: " + n.Dw : "") +
            "\n" + n.Data.LocalDateTime.ToString("dddd, dd.MM.yyyy HH:mm") +
            "   Konto: " + n.KontoEmail;
        _zalacznikiPodgladu.Controls.Clear();
        foreach (var z in w.Zalaczniki)
        {
            var przycisk = new Button
            {
                Text = $"📎 {z.Nazwa} ({z.RozmiarTekst}) — zapisz",
                AutoSize = true,
                Margin = new Padding(4)
            };
            var zalacznik = z;
            przycisk.Click += (_, _) => ZapiszZalacznik(zalacznik);
            _zalacznikiPodgladu.Controls.Add(przycisk);
            Motyw.Zastosuj(przycisk);
        }
        _zalacznikiPodgladu.Visible = w.Zalaczniki.Count > 0;
        string tresc = w.TrescDoPokazania;
        _trescPodgladu.Text = tresc.Length > 0 ? tresc : "(brak treści)";
        _trescPodgladu.SelectionStart = 0;
    }

    private void ZapiszZalacznik(Zalacznik z)
    {
        using var dialog = new SaveFileDialog
        {
            FileName = z.Nazwa,
            Title = "Zapisz załącznik",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, z.Dane);
            UstawStatus("Zapisano załącznik: " + dialog.FileName);
        }
        catch (Exception e)
        {
            MessageBox.Show(this, "Nie udało się zapisać załącznika: " + e.Message, "Poczta KrisNet");
        }
    }

    private void OtworzWOsobnymOknie()
    {
        if (_biezaca == null) return;
        var okno = new Form
        {
            Text = _biezaca.Naglowek.Temat + " — Poczta KrisNet",
            Width = 900, Height = 700,
            StartPosition = FormStartPosition.CenterParent
        };
        var tresc = new RichTextBox
        {
            Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = true,
            Font = new Font("Segoe UI", 11.5f),
            Text = _biezaca.TrescDoPokazania
        };
        okno.Controls.Add(tresc);
        Motyw.Zastosuj(okno);
        okno.Show(this);
    }

    // ---------- akcje ----------

    private KontoPoczty? KontoBiezacej =>
        _biezaca != null ? _ustawienia.KontoPoId(_biezaca.Naglowek.KontoId) : _aktywneKonto;

    private void Napisz()
    {
        var konto = _aktywneKonto ?? _ustawienia.Konta.FirstOrDefault();
        if (konto == null)
        {
            MessageBox.Show(this, "Najpierw dodaj konto poczty.", "Poczta KrisNet");
            return;
        }
        var okno = new ComposeForm(konto);
        okno.Wyslano += async () => await WczytajListeAsync();
        okno.Show(this);
    }

    private string Cytat(PelnaWiadomosc w)
    {
        var n = w.Naglowek;
        return "\n\n----- Oryginalna wiadomość -----\n" +
            "Od: " + n.Od + "\nData: " + n.Data.LocalDateTime.ToString("dd.MM.yyyy HH:mm") +
            "\nTemat: " + n.Temat + "\n\n" + w.TrescDoPokazania;
    }

    private void Odpowiedz(bool wszystkim)
    {
        if (_biezaca == null || KontoBiezacej == null)
        {
            UstawStatus("Najpierw wybierz wiadomość z listy.");
            return;
        }
        var n = _biezaca.Naglowek;
        var odbiorcy = new List<string>();
        odbiorcy.AddRange(PocztaService.Adresy(n.Od));
        if (wszystkim)
        {
            foreach (var a in PocztaService.Adresy(n.Do + "," + n.Dw))
            {
                if (!a.Equals(KontoBiezacej.Email, StringComparison.OrdinalIgnoreCase) &&
                    !odbiorcy.Contains(a, StringComparer.OrdinalIgnoreCase))
                    odbiorcy.Add(a);
            }
        }
        string temat = n.Temat.StartsWith("Re:", StringComparison.OrdinalIgnoreCase)
            ? n.Temat : "Re: " + n.Temat;
        var okno = new ComposeForm(KontoBiezacej, string.Join(", ", odbiorcy), "", temat, Cytat(_biezaca));
        okno.Wyslano += async () => await WczytajListeAsync();
        okno.Show(this);
    }

    private void Przeslij()
    {
        if (_biezaca == null || KontoBiezacej == null)
        {
            UstawStatus("Najpierw wybierz wiadomość z listy.");
            return;
        }
        var n = _biezaca.Naglowek;
        string temat = n.Temat.StartsWith("Fwd:", StringComparison.OrdinalIgnoreCase) ||
                       n.Temat.StartsWith("Fw:", StringComparison.OrdinalIgnoreCase)
            ? n.Temat : "Fwd: " + n.Temat;
        var okno = new ComposeForm(KontoBiezacej, "", "", temat, Cytat(_biezaca), _biezaca.Zalaczniki);
        okno.Wyslano += async () => await WczytajListeAsync();
        okno.Show(this);
    }

    private async Task UsunAsync()
    {
        var naglowek = WybranyNaglowek;
        if (naglowek == null) { UstawStatus("Najpierw wybierz wiadomość z listy."); return; }
        var konto = _ustawienia.KontoPoId(naglowek.KontoId);
        if (konto == null) return;
        if (MessageBox.Show(this, "Przenieść do Usuniętych?\n\n" + naglowek.Temat,
                "Poczta KrisNet", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try
        {
            UstawStatus("Usuwanie…");
            await Task.Run(() => _serwis.UsunAsync(konto, naglowek.FolderSerwer, naglowek.Uid));
            _biezaca = null;
            _trescPodgladu.Text = "";
            _naglowekPodgladu.Text = "";
            await WczytajListeAsync();
        }
        catch (Exception e) { UstawStatus("Błąd: " + e.Message); }
    }

    private async Task OznaczNieprzeczytanaAsync()
    {
        var naglowek = WybranyNaglowek;
        if (naglowek == null) { UstawStatus("Najpierw wybierz wiadomość z listy."); return; }
        var konto = _ustawienia.KontoPoId(naglowek.KontoId);
        if (konto == null) return;
        try
        {
            await Task.Run(() => _serwis.UstawPrzeczytanaAsync(
                konto, naglowek.FolderSerwer, naglowek.Uid, false));
            naglowek.Przeczytana = false;
            PokazListe();
            UstawStatus("Oznaczono jako nieprzeczytaną.");
        }
        catch (Exception e) { UstawStatus("Błąd: " + e.Message); }
    }

    private async Task DodajKontoAsync()
    {
        using var dialog = new KontoForm();
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Wynik == null) return;
        var nowe = dialog.Wynik;
        var istniejace = _ustawienia.Konta.FirstOrDefault(k =>
            k.Email.Equals(nowe.Email, StringComparison.OrdinalIgnoreCase));
        if (istniejace != null)
        {
            nowe.Id = istniejace.Id;
            _ustawienia.Konta.Remove(istniejace);
        }
        _ustawienia.Konta.Add(nowe);
        _aktywneKonto = nowe;
        _ustawienia.AktywneKontoId = nowe.Id;
        _kontaZablokowanePowiadomienia.Remove(nowe.Id);
        _ustawienia.Zapisz();
        _timerPowiadomien.Start();
        await OdswiezWszystkoAsync();
        UstawStatus("Dodano konto " + nowe.Email);
    }

    private void UsunKonto()
    {
        if (_ustawienia.Konta.Count == 0) return;
        using var dialog = new Form
        {
            Text = "Usuń konto", Width = 420, Height = 300,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false
        };
        var lista = new ListBox { Dock = DockStyle.Fill };
        foreach (var k in _ustawienia.Konta) lista.Items.Add(k.Email);
        if (lista.Items.Count > 0) lista.SelectedIndex = 0;
        var usun = new Button { Text = "Usuń wybrane konto", Dock = DockStyle.Bottom, Height = 40 };
        dialog.Controls.Add(lista);
        dialog.Controls.Add(usun);
        Motyw.Zastosuj(dialog);
        usun.Click += async (_, _) =>
        {
            if (lista.SelectedItem is not string email) return;
            if (MessageBox.Show(dialog, "Usunąć konto " + email + " z tej aplikacji?\n" +
                    "Skrzynka na serwerze zostanie, zniknie tylko z tego programu.",
                    "Poczta KrisNet", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            _ustawienia.Konta.RemoveAll(k => k.Email == email);
            _folderyKont.Clear();
            _aktywneKonto = _ustawienia.Konta.FirstOrDefault();
            _ustawienia.AktywneKontoId = _aktywneKonto?.Id ?? "";
            _ustawienia.Zapisz();
            dialog.Close();
            await OdswiezWszystkoAsync();
        };
        dialog.ShowDialog(this);
    }

    // ---------- powiadomienia i zasobnik ----------

    private async Task SprawdzPowiadomieniaAsync()
    {
        foreach (var konto in _ustawienia.Konta.ToList())
        {
            if (_kontaZablokowanePowiadomienia.Contains(konto.Id)) continue;
            try
            {
                var wynik = await Task.Run(() => _serwis.SprawdzNoweAsync(konto));
                konto.PowiadomieniaUidValidity = wynik.UidValidity;
                konto.PowiadomieniaOstatniUid = wynik.MaksUid;
                konto.PowiadomieniaUstalony = true;
                _ustawienia.Zapisz();
                if (!wynik.PierwszeSprawdzenie && wynik.Nowe.Count > 0)
                {
                    var pierwsza = wynik.Nowe[0];
                    string tytul = wynik.Nowe.Count == 1
                        ? "Nowa wiadomość — " + konto.Email
                        : wynik.Nowe.Count + " nowych wiadomości — " + konto.Email;
                    string tresc = pierwsza.Od + "\n" + pierwsza.Temat;
                    _zasobnik.ShowBalloonTip(8000, tytul, tresc, ToolTipIcon.Info);
                }
            }
            catch (BladLogowania e)
            {
                // Bez ponawiania w kółko: wstrzymaj to konto do ponownego dodania.
                _kontaZablokowanePowiadomienia.Add(konto.Id);
                _zasobnik.ShowBalloonTip(8000, "Poczta KrisNet — problem z logowaniem",
                    e.Message, ToolTipIcon.Warning);
            }
            catch
            {
                // Brak sieci itp.: spróbujemy przy następnym sprawdzeniu za 15 minut.
            }
        }
    }

    private void PokazOkno()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized)
        {
            Hide();
            _zasobnik.ShowBalloonTip(3000, "Poczta KrisNet",
                "Program działa w zasobniku i sprawdza pocztę co około 15 minut. " +
                "Kliknij ikonę, aby otworzyć.", ToolTipIcon.Info);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_zamykanieNaprawde && e.CloseReason == CloseReason.UserClosing)
        {
            // Zamknięcie krzyżykiem chowa do zasobnika, żeby powiadomienia działały.
            // Prawdziwe zamknięcie: prawy przycisk na ikonie w zasobniku -> Zamknij.
            e.Cancel = true;
            Hide();
            _zasobnik.ShowBalloonTip(3000, "Poczta KrisNet",
                "Program działa w zasobniku. Aby zamknąć naprawdę, kliknij ikonę " +
                "prawym przyciskiem i wybierz Zamknij.", ToolTipIcon.Info);
            return;
        }
        _zasobnik.Visible = false;
        base.OnFormClosing(e);
    }
}
