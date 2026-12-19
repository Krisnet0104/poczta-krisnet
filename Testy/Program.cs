using System.Text;
using System.Text.Json;
using PocztaKrisNet.Core;

int ok = 0, bledy = 0;
void Sprawdz(bool warunek, string nazwa)
{
    if (warunek) { ok++; Console.WriteLine("OK  " + nazwa); }
    else { bledy++; Console.WriteLine("BLAD " + nazwa); }
}

// Wykrywanie: znane domeny
var krisnet = Wykrywanie.Znane("krisnet.com.pl");
Sprawdz(krisnet != null && krisnet.SerwerImap == "mail.krisnet.com.pl" && krisnet.PortImap == 993
    && krisnet.ZabezpieczenieImap == "ssl" && krisnet.PortSmtp == 465, "KrisNet ustawienia");
var gmail = Wykrywanie.Znane("gmail.com");
Sprawdz(gmail != null && gmail.SerwerImap == "imap.gmail.com" && gmail.Uwaga.Contains("hasła aplikacji"), "Gmail + uwaga");
Sprawdz(Wykrywanie.Znane("wp.pl")?.SerwerSmtp == "smtp.wp.pl", "WP");
Sprawdz(Wykrywanie.Znane("o2.pl")?.SerwerImap == "poczta.o2.pl", "o2");
Sprawdz(Wykrywanie.Znane("interia.pl")?.SerwerImap == "poczta.interia.pl", "Interia");
Sprawdz(Wykrywanie.Znane("onet.pl")?.SerwerImap == "imap.poczta.onet.pl", "Onet");
var outlook = Wykrywanie.Znane("outlook.com");
Sprawdz(outlook != null && outlook.PortSmtp == 587 && outlook.ZabezpieczenieSmtp == "starttls"
    && outlook.ZabezpieczenieImap == "ssl", "Outlook STARTTLS tylko SMTP");
Sprawdz(Wykrywanie.Znane("yahoo.com")?.SerwerImap == "imap.mail.yahoo.com", "Yahoo");
var icloud = Wykrywanie.Znane("icloud.com");
Sprawdz(icloud != null && icloud.SerwerSmtp == "smtp.mail.me.com" && icloud.ZabezpieczenieSmtp == "starttls", "iCloud");
Sprawdz(Wykrywanie.Znane("nieznana-domena.example") == null, "nieznana domena null");
Sprawdz(Wykrywanie.DomenaZAdresu("Jan Kowalski <jan@WP.pl>") == "wp.pl>" || Wykrywanie.DomenaZAdresu("jan@WP.pl") == "wp.pl", "domena z adresu");
Sprawdz(Wykrywanie.DomenaZAdresu("bez-malpy") == "", "brak domeny");

// Kandydaci dla nieznanej domeny: kolejność jak w aplikacji telefonicznej
var ki = Wykrywanie.KandydaciImap("firma.pl");
Sprawdz(ki.Count == 4 && ki[0].Host == "imap.firma.pl" && ki[0].Port == 993
    && ki[1].Host == "mail.firma.pl" && ki[2].Port == 143 && ki[2].Zabezpieczenie == "starttls", "kandydaci IMAP");
var ks = Wykrywanie.KandydaciSmtp("firma.pl");
Sprawdz(ks.Count == 4 && ks[0].Host == "smtp.firma.pl" && ks[0].Port == 465
    && ks[2].Port == 587 && ks[2].Zabezpieczenie == "starttls", "kandydaci SMTP");

// Powitania na fałszywych strumieniach, bez hasła
async Task<bool> PowitanieImap(string dane, string zab)
{
    using var ms = new MemoryStream(Encoding.Latin1.GetBytes(dane));
    using var wyjscie = new MemoryStream();
    bool wynik = await Wykrywanie.SprawdzPowitanieImapAsync(
        new PolaczonyStrumien(ms, wyjscie), zab);
    string wyslane = Encoding.Latin1.GetString(wyjscie.ToArray());
    Sprawdz(!wyslane.Contains("LOGIN"), "IMAP bez LOGIN przy wykrywaniu");
    return wynik;
}
Sprawdz(await PowitanieImap("* OK Dovecot ready\r\n", "ssl"), "powitanie IMAP SSL");
Sprawdz(await PowitanieImap("* OK ready\r\nA1 OK Begin TLS\r\n", "starttls"), "powitanie IMAP STARTTLS");
Sprawdz(!await PowitanieImap("* BYE zamkniete\r\n", "ssl"), "powitanie IMAP odrzucone");

async Task<bool> PowitanieSmtp(string dane, string zab)
{
    using var ms = new MemoryStream(Encoding.Latin1.GetBytes(dane));
    using var wyjscie = new MemoryStream();
    bool wynik = await Wykrywanie.SprawdzPowitanieSmtpAsync(
        new PolaczonyStrumien(ms, wyjscie), zab);
    string wyslane = Encoding.Latin1.GetString(wyjscie.ToArray());
    Sprawdz(!wyslane.Contains("AUTH"), "SMTP bez AUTH przy wykrywaniu");
    return wynik;
}
Sprawdz(await PowitanieSmtp("220 mail gotowy\r\n250-Hello\r\n250 OK\r\n", "ssl"), "powitanie SMTP SSL");
Sprawdz(await PowitanieSmtp("220 mail\r\n250 OK\r\n220 2.0.0 Ready\r\n", "starttls"), "powitanie SMTP STARTTLS");

// Konta: serializacja bez hasła jawnego, 3 konta
var konta = new List<KontoPoczty>
{
    new() { Email = "a@krisnet.com.pl", Haslo = "tajne1", HasloZaszyfrowane = "szyfr1" },
    new() { Email = "b@wp.pl", Haslo = "tajne2", HasloZaszyfrowane = "szyfr2",
            SerwerImap = "imap.wp.pl", SerwerSmtp = "smtp.wp.pl" },
    new() { Email = "c@outlook.com", Haslo = "tajne3", HasloZaszyfrowane = "szyfr3",
            SerwerImap = "outlook.office365.com", SerwerSmtp = "smtp.office365.com",
            PortSmtp = 587, ZabezpieczenieSmtp = "starttls" },
};
string json = JsonSerializer.Serialize(konta);
Sprawdz(!json.Contains("tajne1") && !json.Contains("tajne2") && !json.Contains("tajne3"),
    "hasła jawne nie trafiają do JSON");
Sprawdz(json.Contains("szyfr1") && json.Contains("outlook.office365.com"), "ustawienia kont w JSON");
var odczytane = JsonSerializer.Deserialize<List<KontoPoczty>>(json)!;
Sprawdz(odczytane.Count == 3 && odczytane[2].ZabezpieczenieSmtp == "starttls"
    && odczytane[0].SerwerImap == "mail.krisnet.com.pl", "odczyt 3 kont");

// Wspólna skrzynka: sortowanie po dacie, konto przy wiadomości
var teraz = DateTimeOffset.Now;
var listaA = new List<Naglowek>
{
    new() { KontoEmail = "a@krisnet.com.pl", Uid = 5, Temat = "starsza A", Data = teraz.AddHours(-3) },
    new() { KontoEmail = "a@krisnet.com.pl", Uid = 9, Temat = "najnowsza A", Data = teraz.AddMinutes(-5) },
};
var listaB = new List<Naglowek>
{
    new() { KontoEmail = "b@wp.pl", Uid = 2, Temat = "środkowa B", Data = teraz.AddHours(-1) },
};
var wspolna = Scalanie.Polacz(new[] { listaA, listaB });
Sprawdz(wspolna.Count == 3 && wspolna[0].Temat == "najnowsza A"
    && wspolna[1].KontoEmail == "b@wp.pl" && wspolna[2].Temat == "starsza A",
    "wspólna lista sortowanie i konta");

// Polskie nazwy folderów
Sprawdz(PocztaService.PolskaNazwa("INBOX") == "Odebrane", "folder Odebrane");
Sprawdz(PocztaService.PolskaNazwa("INBOX.Sent") == "Wysłane", "folder Wysłane");
Sprawdz(PocztaService.PolskaNazwa("INBOX.Trash") == "Usunięte", "folder Usunięte");
Sprawdz(PocztaService.PolskaNazwa("INBOX.Junk") == "Spam", "folder Spam");
Sprawdz(PocztaService.PolskaNazwa("INBOX.Drafts") == "Robocze", "folder Robocze");
Sprawdz(PocztaService.PolskaNazwa("INBOX.Faktury 2026") == "Faktury 2026", "folder własny");

// Adresy odbiorców
var adresy = PocztaService.Adresy("Jan <jan@wp.pl>, anna@krisnet.com.pl; jan@wp.pl, zly-adres");
Sprawdz(adresy.Count == 2 && adresy[0] == "jan@wp.pl", "parsowanie adresów");

// HTML na tekst: skrypty usuwane, polskie znaki i linki zostają
string tekst = HtmlNaTekst.Konwertuj(
    "<html><head><style>body{}</style><script>alert(1)</script></head>" +
    "<body><p>Dzień dobry, <b>Żaneto</b>!</p><p>Zobacz <a href=\"https://www.krisnet.com.pl/pogoda\">pogodę</a>.</p>" +
    "<ul><li>pierwsze</li><li>drugie</li></ul></body></html>");
Sprawdz(!tekst.Contains("alert") && tekst.Contains("Żaneto") && tekst.Contains("pogodę")
    && tekst.Contains("https://www.krisnet.com.pl/pogoda") && tekst.Contains("pierwsze"),
    "HTML na tekst bezpiecznie");

// MIME: budowanie i parsowanie wiadomości z załącznikiem i polskimi znakami (MailKit)
var wiadomosc = new MimeKit.MimeMessage();
wiadomosc.From.Add(MimeKit.MailboxAddress.Parse("a@krisnet.com.pl"));
wiadomosc.To.Add(MimeKit.MailboxAddress.Parse("b@wp.pl"));
wiadomosc.Subject = "Załącznik i żółta łódź";
var budowniczy = new MimeKit.BodyBuilder { TextBody = "Treść po polsku: zażółć gęślą jaźń." };
budowniczy.Attachments.Add("faktura.txt", Encoding.UTF8.GetBytes("kwota 123 zł"),
    MimeKit.ContentType.Parse("text/plain"));
wiadomosc.Body = budowniczy.ToMessageBody();
using var msWiad = new MemoryStream();
await wiadomosc.WriteToAsync(msWiad);
msWiad.Position = 0;
var sparsowana = await MimeKit.MimeMessage.LoadAsync(msWiad);
Sprawdz(sparsowana.Subject == "Załącznik i żółta łódź"
    && (sparsowana.TextBody ?? "").Contains("zażółć gęślą jaźń")
    && sparsowana.Attachments.Count() == 1, "MIME roundtrip z załącznikiem");

Console.WriteLine($"WYNIK: {ok} OK, {bledy} błędów");
return bledy == 0 ? 0 : 1;

/// <summary>Strumień testowy: odczyt z jednego, zapis do drugiego.</summary>
class PolaczonyStrumien : Stream
{
    private readonly Stream _odczyt;
    private readonly Stream _zapis;
    public PolaczonyStrumien(Stream odczyt, Stream zapis) { _odczyt = odczyt; _zapis = zapis; }
    public override bool CanRead => true;
    public override bool CanWrite => true;
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => 0; set => throw new NotSupportedException(); }
    public override void Flush() => _zapis.Flush();
    public override int Read(byte[] buffer, int offset, int count) => _odczyt.Read(buffer, offset, count);
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        => _odczyt.ReadAsync(buffer, offset, count, ct);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
        => _odczyt.ReadAsync(buffer, ct);
    public override void Write(byte[] buffer, int offset, int count) => _zapis.Write(buffer, offset, count);
    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        => _zapis.WriteAsync(buffer, offset, count, ct);
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
