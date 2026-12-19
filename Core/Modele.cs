using System.Text.Json.Serialization;

namespace PocztaKrisNet.Core;

/// <summary>Jedno konto poczty. Hasło w postaci jawnej tylko w pamięci;
/// na dysku wyłącznie zaszyfrowane (DPAPI) w polu HasloZaszyfrowane.</summary>
public class KontoPoczty
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Email { get; set; } = "";
    [JsonIgnore] public string Haslo { get; set; } = "";
    public string HasloZaszyfrowane { get; set; } = "";
    public string Dostawca { get; set; } = "KrisNet";
    public string SerwerImap { get; set; } = "mail.krisnet.com.pl";
    public int PortImap { get; set; } = 993;
    public string ZabezpieczenieImap { get; set; } = "ssl"; // ssl | starttls
    public string SerwerSmtp { get; set; } = "mail.krisnet.com.pl";
    public int PortSmtp { get; set; } = 465;
    public string ZabezpieczenieSmtp { get; set; } = "ssl";
    // Punkt odniesienia powiadomień (osobny per konto).
    public uint PowiadomieniaUidValidity { get; set; }
    public uint PowiadomieniaOstatniUid { get; set; }
    public bool PowiadomieniaUstalony { get; set; }

    public KontoPoczty Klonuj() => new()
    {
        Id = Id, Email = Email, Haslo = Haslo, HasloZaszyfrowane = HasloZaszyfrowane,
        Dostawca = Dostawca, SerwerImap = SerwerImap, PortImap = PortImap,
        ZabezpieczenieImap = ZabezpieczenieImap, SerwerSmtp = SerwerSmtp,
        PortSmtp = PortSmtp, ZabezpieczenieSmtp = ZabezpieczenieSmtp,
        PowiadomieniaUidValidity = PowiadomieniaUidValidity,
        PowiadomieniaOstatniUid = PowiadomieniaOstatniUid,
        PowiadomieniaUstalony = PowiadomieniaUstalony
    };
}

public class FolderInfo
{
    public string KontoId { get; set; } = "";
    public string NazwaSerwer { get; set; } = ""; // pełna nazwa IMAP
    public string Polska { get; set; } = "";
    public int Nieprzeczytane { get; set; } = -1;
    public bool Odebrane { get; set; }
}

public class Naglowek
{
    public string KontoId { get; set; } = "";
    public string KontoEmail { get; set; } = "";
    public string FolderSerwer { get; set; } = "";
    public uint Uid { get; set; }
    public string Od { get; set; } = "";
    public string Do { get; set; } = "";
    public string Dw { get; set; } = "";
    public string Temat { get; set; } = "";
    public DateTimeOffset Data { get; set; }
    public bool Przeczytana { get; set; }
    public string DataTekst => Data == default ? "" :
        Data.LocalDateTime.Date == DateTime.Today
            ? Data.LocalDateTime.ToString("HH:mm")
            : Data.LocalDateTime.ToString("dd.MM.yyyy HH:mm");
}

public class Zalacznik
{
    public string Nazwa { get; set; } = "zalacznik";
    public string Typ { get; set; } = "application/octet-stream";
    public byte[] Dane { get; set; } = Array.Empty<byte>();
    public string RozmiarTekst => Dane.Length < 1024 ? Dane.Length + " B"
        : Dane.Length < 1024 * 1024 ? (Dane.Length / 1024) + " KB"
        : (Dane.Length / 1024.0 / 1024.0).ToString("0.0") + " MB";
}

public class PelnaWiadomosc
{
    public Naglowek Naglowek { get; set; } = new();
    public string TrescTekst { get; set; } = "";
    public string TrescHtml { get; set; } = "";
    public List<Zalacznik> Zalaczniki { get; set; } = new();
    public string TrescDoPokazania => !string.IsNullOrWhiteSpace(TrescTekst)
        ? TrescTekst
        : HtmlNaTekst.Konwertuj(TrescHtml);
}

public class BladLogowania : Exception
{
    public BladLogowania(string m) : base(m) { }
}

/// <summary>Wspólna skrzynka: łączenie nagłówków z wielu kont.</summary>
public static class Scalanie
{
    public static List<Naglowek> Polacz(IEnumerable<IEnumerable<Naglowek>> listy)
    {
        var wynik = new List<Naglowek>();
        foreach (var l in listy) wynik.AddRange(l);
        wynik.Sort((a, b) =>
        {
            int d = b.Data.CompareTo(a.Data);
            return d != 0 ? d : b.Uid.CompareTo(a.Uid);
        });
        return wynik;
    }
}

/// <summary>Bezpieczna zamiana HTML na czytelny tekst (bez wykonywania skryptów).</summary>
public static class HtmlNaTekst
{
    public static string Konwertuj(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        string s = html;
        s = System.Text.RegularExpressions.Regex.Replace(s,
            @"<(script|style|head)[^>]*>.*?</\1>", " ",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase |
            System.Text.RegularExpressions.RegexOptions.Singleline);
        s = System.Text.RegularExpressions.Regex.Replace(s,
            @"<a[^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>(.*?)</a>", "$2 ($1)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase |
            System.Text.RegularExpressions.RegexOptions.Singleline);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"<br\s*/?>", "\n",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"</(p|div|tr|li|h[1-6]|blockquote)>", "\n",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"<li[^>]*>", "• ",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"<[^>]+>", " ");
        s = System.Net.WebUtility.HtmlDecode(s);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[ \t]+", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\n\s*\n\s*\n+", "\n\n");
        return s.Trim();
    }
}
