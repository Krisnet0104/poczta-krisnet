using System.Net.Security;
using System.Net.Sockets;
using System.Text;

namespace PocztaKrisNet.Core;

/// <summary>
/// Automatyczne wykrywanie serwerów IMAP/SMTP po domenie adresu e-mail.
/// Znane domeny: gotowe ustawienia. Pozostałe: próby typowych nazw,
/// sprawdzane tylko powitanie i STARTTLS — hasło nigdy nie jest wysyłane.
/// </summary>
public static class Wykrywanie
{
    public class Ustawienia
    {
        public string SerwerImap = "";
        public int PortImap;
        public string ZabezpieczenieImap = "ssl";
        public string SerwerSmtp = "";
        public int PortSmtp;
        public string ZabezpieczenieSmtp = "ssl";
        public string Zrodlo = "";
        public string Uwaga = "";

        public Ustawienia() { }
        public Ustawienia(string imap, int portImap, string zabImap,
                          string smtp, int portSmtp, string zabSmtp, string zrodlo)
        {
            SerwerImap = imap; PortImap = portImap; ZabezpieczenieImap = zabImap;
            SerwerSmtp = smtp; PortSmtp = portSmtp; ZabezpieczenieSmtp = zabSmtp;
            Zrodlo = zrodlo;
        }

        public string Opis() =>
            $"IMAP: {SerwerImap} port {PortImap} ({NazwaZab(ZabezpieczenieImap)})\n" +
            $"SMTP: {SerwerSmtp} port {PortSmtp} ({NazwaZab(ZabezpieczenieSmtp)})" +
            (Zrodlo.Length > 0 ? "\nŹródło: " + Zrodlo : "") +
            (Uwaga.Length > 0 ? "\n" + Uwaga : "");

        private static string NazwaZab(string z) => z == "starttls" ? "STARTTLS" : "SSL/TLS";
    }

    public static string DomenaZAdresu(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "";
        string e = email.Trim();
        int at = e.LastIndexOf('@');
        if (at < 0 || at == e.Length - 1) return "";
        return e.Substring(at + 1).ToLowerInvariant();
    }

    public static Ustawienia? Znane(string? domena)
    {
        if (domena == null) return null;
        string d = domena.Trim().ToLowerInvariant();
        Ustawienia? u = null;
        if (d == "krisnet.com.pl")
            u = new Ustawienia("mail.krisnet.com.pl", 993, "ssl", "mail.krisnet.com.pl", 465, "ssl", "KrisNet");
        else if (d is "gmail.com" or "googlemail.com")
        {
            u = new Ustawienia("imap.gmail.com", 993, "ssl", "smtp.gmail.com", 465, "ssl", "znany dostawca: Gmail");
            u.Uwaga = "Gmail zwykle wymaga hasła aplikacji (nie zwykłego hasła do konta) i włączonego IMAP.";
        }
        else if (d == "wp.pl")
            u = new Ustawienia("imap.wp.pl", 993, "ssl", "smtp.wp.pl", 465, "ssl", "znany dostawca: WP Poczta");
        else if (d is "o2.pl" or "tlen.pl")
            u = new Ustawienia("poczta.o2.pl", 993, "ssl", "poczta.o2.pl", 465, "ssl", "znany dostawca: o2 Poczta");
        else if (d is "interia.pl" or "poczta.fm" or "interia.eu")
            u = new Ustawienia("poczta.interia.pl", 993, "ssl", "poczta.interia.pl", 465, "ssl", "znany dostawca: Interia");
        else if (d is "onet.pl" or "onet.eu" or "op.pl")
            u = new Ustawienia("imap.poczta.onet.pl", 993, "ssl", "smtp.poczta.onet.pl", 465, "ssl", "znany dostawca: Onet Poczta");
        else if (d is "outlook.com" or "hotmail.com" or "hotmail.pl" or "live.com" or "msn.com")
        {
            u = new Ustawienia("outlook.office365.com", 993, "ssl", "smtp.office365.com", 587, "starttls", "znany dostawca: Outlook");
            u.Uwaga = "Outlook może wymagać hasła aplikacji.";
        }
        else if (d is "yahoo.com" or "yahoo.pl")
        {
            u = new Ustawienia("imap.mail.yahoo.com", 993, "ssl", "smtp.mail.yahoo.com", 465, "ssl", "znany dostawca: Yahoo");
            u.Uwaga = "Yahoo zwykle wymaga hasła aplikacji.";
        }
        else if (d is "icloud.com" or "me.com" or "mac.com")
        {
            u = new Ustawienia("imap.mail.me.com", 993, "ssl", "smtp.mail.me.com", 587, "starttls", "znany dostawca: iCloud");
            u.Uwaga = "iCloud wymaga hasła aplikacji (app-specific password).";
        }
        return u;
    }

    public record Kandydat(string Host, int Port, string Zabezpieczenie);

    public static List<Kandydat> KandydaciImap(string domena) => new()
    {
        new("imap." + domena, 993, "ssl"),
        new("mail." + domena, 993, "ssl"),
        new("imap." + domena, 143, "starttls"),
        new("mail." + domena, 143, "starttls"),
    };

    public static List<Kandydat> KandydaciSmtp(string domena) => new()
    {
        new("smtp." + domena, 465, "ssl"),
        new("mail." + domena, 465, "ssl"),
        new("smtp." + domena, 587, "starttls"),
        new("mail." + domena, 587, "starttls"),
    };

    /// <summary>Wykrywa ustawienia. Zwraca null, gdy nic nie odpowiada.</summary>
    public static async Task<Ustawienia?> WykryjAsync(string email)
    {
        string domena = DomenaZAdresu(email);
        if (domena.Length == 0 || !domena.Contains('.')) return null;
        var znane = Znane(domena);
        if (znane != null) return znane;

        Kandydat? imap = null;
        foreach (var k in KandydaciImap(domena))
            if (await SprawdzImapAsync(k.Host, k.Port, k.Zabezpieczenie)) { imap = k; break; }
        Kandydat? smtp = null;
        foreach (var k in KandydaciSmtp(domena))
            if (await SprawdzSmtpAsync(k.Host, k.Port, k.Zabezpieczenie)) { smtp = k; break; }

        if (imap == null && smtp == null) return null;
        imap ??= new Kandydat("imap." + domena, 993, "ssl");
        smtp ??= new Kandydat("smtp." + domena, 465, "ssl");
        return new Ustawienia(imap.Host, imap.Port, imap.Zabezpieczenie,
            smtp.Host, smtp.Port, smtp.Zabezpieczenie,
            "wykryte automatycznie dla domeny " + domena);
    }

    private static async Task<Stream?> PolaczAsync(string host, int port, string zabezpieczenie, TcpClient klient)
    {
        using var cts = new CancellationTokenSource(4000);
        await klient.ConnectAsync(host, port, cts.Token);
        klient.ReceiveTimeout = 4000;
        klient.SendTimeout = 4000;
        Stream strumien = klient.GetStream();
        if (zabezpieczenie == "ssl")
        {
            var ssl = new SslStream(strumien, false);
            await ssl.AuthenticateAsClientAsync(host);
            strumien = ssl;
        }
        return strumien;
    }

    public static async Task<bool> SprawdzImapAsync(string host, int port, string zabezpieczenie)
    {
        try
        {
            using var klient = new TcpClient();
            using var strumien = await PolaczAsync(host, port, zabezpieczenie, klient);
            if (strumien == null) return false;
            return await SprawdzPowitanieImapAsync(strumien, zabezpieczenie);
        }
        catch { return false; }
    }

    public static async Task<bool> SprawdzSmtpAsync(string host, int port, string zabezpieczenie)
    {
        try
        {
            using var klient = new TcpClient();
            using var strumien = await PolaczAsync(host, port, zabezpieczenie, klient);
            if (strumien == null) return false;
            return await SprawdzPowitanieSmtpAsync(strumien, zabezpieczenie);
        }
        catch { return false; }
    }

    /// <summary>Tylko powitanie i ewentualnie STARTTLS. Żadnego LOGIN ani hasła.</summary>
    public static async Task<bool> SprawdzPowitanieImapAsync(Stream strumien, string zabezpieczenie)
    {
        try
        {
            using var r = new StreamReader(strumien, Encoding.Latin1, false, 1024, leaveOpen: true);
            string? powitanie = await CzytajLinieAsync(r);
            if (powitanie == null || !powitanie.StartsWith("* OK")) return false;
            if (zabezpieczenie == "starttls")
            {
                await WyslijAsync(strumien, "A1 STARTTLS\r\n");
                string? linia;
                while ((linia = await CzytajLinieAsync(r)) != null)
                {
                    if (linia.StartsWith("A1 OK")) return true;
                    if (linia.StartsWith("A1 ")) return false;
                }
                return false;
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>Tylko powitanie, EHLO i ewentualnie STARTTLS. Żadnego AUTH ani hasła.</summary>
    public static async Task<bool> SprawdzPowitanieSmtpAsync(Stream strumien, string zabezpieczenie)
    {
        try
        {
            using var r = new StreamReader(strumien, Encoding.Latin1, false, 1024, leaveOpen: true);
            string? powitanie = await CzytajLinieAsync(r);
            if (powitanie == null || !powitanie.StartsWith("220")) return false;
            await WyslijAsync(strumien, "EHLO [127.0.0.1]\r\n");
            if (await CzytajKodSmtpAsync(r) != "250") return false;
            if (zabezpieczenie == "starttls")
            {
                await WyslijAsync(strumien, "STARTTLS\r\n");
                return await CzytajKodSmtpAsync(r) == "220";
            }
            return true;
        }
        catch { return false; }
    }

    private static async Task<string?> CzytajLinieAsync(StreamReader r)
    {
        using var cts = new CancellationTokenSource(4000);
        return await r.ReadLineAsync(cts.Token);
    }

    private static async Task WyslijAsync(Stream s, string tekst)
    {
        byte[] bajty = Encoding.Latin1.GetBytes(tekst);
        await s.WriteAsync(bajty, 0, bajty.Length);
        await s.FlushAsync();
    }

    private static async Task<string> CzytajKodSmtpAsync(StreamReader r)
    {
        string? linia = await CzytajLinieAsync(r);
        if (linia == null) return "";
        string kod = linia.Length >= 3 ? linia.Substring(0, 3) : linia;
        while (linia.Length > 3 && linia[3] == '-')
        {
            linia = await CzytajLinieAsync(r);
            if (linia == null) break;
        }
        return kod;
    }
}
