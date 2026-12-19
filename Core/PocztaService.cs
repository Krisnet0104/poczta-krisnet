using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace PocztaKrisNet.Core;

/// <summary>Operacje IMAP/SMTP na jednym koncie. Każda operacja to jedno logowanie;
/// przy błędzie hasła rzucamy BladLogowania i nie ponawiamy w kółko.</summary>
public class PocztaService
{
    private static SecureSocketOptions Opcje(string zabezpieczenie) =>
        zabezpieczenie == "starttls" ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect;

    private static async Task<ImapClient> PolaczImapAsync(KontoPoczty konto)
    {
        var klient = new ImapClient();
        klient.Timeout = 30000;
        try
        {
            await klient.ConnectAsync(konto.SerwerImap, konto.PortImap, Opcje(konto.ZabezpieczenieImap));
            await klient.AuthenticateAsync(konto.Email, konto.Haslo);
        }
        catch (AuthenticationException)
        {
            klient.Dispose();
            throw new BladLogowania("Logowanie nie udało się dla " + konto.Email +
                ". Sprawdź adres e-mail i hasło (u niektórych dostawców trzeba hasła aplikacji).");
        }
        catch (Exception e)
        {
            klient.Dispose();
            throw new IOException("Nie udało się połączyć z serwerem poczty " +
                konto.SerwerImap + ": " + e.Message, e);
        }
        return klient;
    }

    private static async Task RozlaczAsync(ImapClient klient)
    {
        try { await klient.DisconnectAsync(true); } catch { /* koniec */ }
        klient.Dispose();
    }

    /// <summary>Jedno logowanie testowe przy dodawaniu konta.</summary>
    public async Task TestujLogowanieAsync(KontoPoczty konto)
    {
        using var klient = await PolaczImapAsync(konto);
        await RozlaczAsync(klient);
    }

    public static string PolskaNazwa(string nazwa)
    {
        string ostatni = nazwa;
        int i = Math.Max(nazwa.LastIndexOf('.'), nazwa.LastIndexOf('/'));
        if (i >= 0) ostatni = nazwa.Substring(i + 1);
        string l = ostatni.ToLowerInvariant();
        if (nazwa.Equals("INBOX", StringComparison.OrdinalIgnoreCase)) return "Odebrane";
        return l switch
        {
            "sent" or "sent items" or "sent messages" or "wyslane" or "wysłane" => "Wysłane",
            "drafts" or "robocze" => "Robocze",
            "junk" or "spam" or "junk e-mail" => "Spam",
            "trash" or "deleted" or "deleted items" or "usuniete" or "usunięte" or "kosz" => "Usunięte",
            "archive" or "archiwum" => "Archiwum",
            _ => ostatni
        };
    }

    private static int Kolejnosc(string polska) => polska switch
    {
        "Odebrane" => 0, "Wysłane" => 1, "Robocze" => 2, "Spam" => 3,
        "Usunięte" => 4, "Archiwum" => 5, _ => 6
    };

    private static List<IMailFolder> WszystkieFoldery(ImapClient klient)
    {
        var wynik = new List<IMailFolder>();
        var widziane = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Dodaj(IMailFolder? f)
        {
            if (f == null) return;
            if (f.Attributes.HasFlag(FolderAttributes.NonExistent)) return;
            if (widziane.Add(f.FullName)) wynik.Add(f);
        }
        Dodaj(klient.Inbox);
        foreach (var ns in klient.PersonalNamespaces)
        {
            try
            {
                foreach (var f in klient.GetFolders(ns)) Dodaj(f);
            }
            catch { /* przestrzeń nazw bez folderów */ }
        }
        return wynik;
    }

    private static IMailFolder? FolderSpecjalny(ImapClient klient, SpecialFolder rodzaj)
    {
        try { return klient.GetFolder(rodzaj); }
        catch { return null; }
    }

    public async Task<List<FolderInfo>> FolderyAsync(KontoPoczty konto)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var wynik = new List<FolderInfo>();
            foreach (var f in WszystkieFoldery(klient))
            {
                if (f.Attributes.HasFlag(FolderAttributes.NoSelect)) continue;
                int nieprzeczytane = -1;
                try
                {
                    await f.StatusAsync(StatusItems.Unread);
                    nieprzeczytane = f.Unread;
                }
                catch { nieprzeczytane = -1; }
                wynik.Add(new FolderInfo
                {
                    KontoId = konto.Id,
                    NazwaSerwer = f.FullName,
                    Polska = PolskaNazwa(f.FullName),
                    Nieprzeczytane = nieprzeczytane,
                    Odebrane = f.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase)
                });
            }
            wynik.Sort((a, b) =>
            {
                int k = Kolejnosc(a.Polska) - Kolejnosc(b.Polska);
                return k != 0 ? k : string.Compare(a.Polska, b.Polska, StringComparison.CurrentCultureIgnoreCase);
            });
            return wynik;
        }
        finally { await RozlaczAsync(klient); }
    }

    private static Naglowek ZPodsumowania(KontoPoczty konto, string folder, IMessageSummary s)
    {
        var env = s.Envelope;
        return new Naglowek
        {
            KontoId = konto.Id,
            KontoEmail = konto.Email,
            FolderSerwer = folder,
            Uid = s.UniqueId.Id,
            Od = env?.From?.ToString() ?? "",
            Do = env?.To?.ToString() ?? "",
            Dw = env?.Cc?.ToString() ?? "",
            Temat = string.IsNullOrWhiteSpace(env?.Subject) ? "(bez tematu)" : env!.Subject,
            Data = env?.Date ?? s.InternalDate ?? default,
            Przeczytana = s.Flags?.HasFlag(MessageFlags.Seen) ?? false
        };
    }

    /// <summary>Ostatnie 50 nagłówków z folderu (albo wyniki wyszukiwania).</summary>
    public async Task<List<Naglowek>> NaglowkiAsync(KontoPoczty konto, string folderSerwer, string? szukaj)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var folder = await klient.GetFolderAsync(folderSerwer);
            await folder.OpenAsync(FolderAccess.ReadOnly);
            IList<UniqueId> uidy;
            if (string.IsNullOrWhiteSpace(szukaj))
            {
                uidy = await folder.SearchAsync(SearchQuery.All);
            }
            else
            {
                string q = szukaj.Trim();
                uidy = await folder.SearchAsync(
                    SearchQuery.SubjectContains(q)
                        .Or(SearchQuery.FromContains(q))
                        .Or(SearchQuery.BodyContains(q)));
            }
            if (uidy.Count > 50) uidy = uidy.Skip(uidy.Count - 50).ToList();
            if (uidy.Count == 0) return new List<Naglowek>();
            var podsumowania = await folder.FetchAsync(uidy,
                MessageSummaryItems.UniqueId | MessageSummaryItems.Flags |
                MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate);
            var wynik = podsumowania.Select(s => ZPodsumowania(konto, folderSerwer, s)).ToList();
            wynik.Sort((a, b) => b.Data.CompareTo(a.Data));
            return wynik;
        }
        finally { await RozlaczAsync(klient); }
    }

    /// <summary>Wspólna skrzynka: Odebrane ze wszystkich kont, jedno logowanie na konto.
    /// Błąd jednego konta trafia do listy błędów, pozostałe konta nadal się pokazują.</summary>
    public async Task<(List<Naglowek> Wiadomosci, List<string> Bledy)> WspolnaSkrzynkaAsync(
        IEnumerable<KontoPoczty> konta, string? szukaj)
    {
        var listy = new List<List<Naglowek>>();
        var bledy = new List<string>();
        foreach (var konto in konta)
        {
            try { listy.Add(await NaglowkiAsync(konto, "INBOX", szukaj)); }
            catch (Exception e) { bledy.Add(konto.Email + ": " + e.Message); }
        }
        return (Scalanie.Polacz(listy), bledy);
    }

    public async Task<PelnaWiadomosc> WiadomoscAsync(KontoPoczty konto, string folderSerwer, uint uid)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var folder = await klient.GetFolderAsync(folderSerwer);
            await folder.OpenAsync(FolderAccess.ReadWrite);
            var id = new UniqueId(uid);
            var wiadomosc = await folder.GetMessageAsync(id);
            var podsumowania = await folder.FetchAsync(new[] { id },
                MessageSummaryItems.UniqueId | MessageSummaryItems.Flags |
                MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate);
            var naglowek = podsumowania.Count > 0
                ? ZPodsumowania(konto, folderSerwer, podsumowania[0])
                : new Naglowek { KontoId = konto.Id, KontoEmail = konto.Email, FolderSerwer = folderSerwer, Uid = uid };
            if (!naglowek.Przeczytana)
            {
                try { await folder.AddFlagsAsync(id, MessageFlags.Seen, true); } catch { /* oznaczenie to dodatek */ }
                naglowek.Przeczytana = true;
            }
            var pelna = new PelnaWiadomosc
            {
                Naglowek = naglowek,
                TrescTekst = wiadomosc.TextBody ?? "",
                TrescHtml = wiadomosc.HtmlBody ?? ""
            };
            foreach (var czesc in wiadomosc.Attachments)
            {
                if (czesc is MimePart mp)
                {
                    using var ms = new MemoryStream();
                    if (mp.Content != null) await mp.Content.DecodeToAsync(ms);
                    pelna.Zalaczniki.Add(new Zalacznik
                    {
                        Nazwa = mp.FileName ?? "zalacznik",
                        Typ = mp.ContentType?.MimeType ?? "application/octet-stream",
                        Dane = ms.ToArray()
                    });
                }
                else if (czesc is MessagePart rfc822)
                {
                    using var ms = new MemoryStream();
                    if (rfc822.Message != null) await rfc822.Message.WriteToAsync(ms);
                    pelna.Zalaczniki.Add(new Zalacznik
                    {
                        Nazwa = (rfc822.Message?.Subject ?? "wiadomosc") + ".eml",
                        Typ = "message/rfc822",
                        Dane = ms.ToArray()
                    });
                }
            }
            return pelna;
        }
        finally { await RozlaczAsync(klient); }
    }

    public async Task UstawPrzeczytanaAsync(KontoPoczty konto, string folderSerwer, uint uid, bool przeczytana)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var folder = await klient.GetFolderAsync(folderSerwer);
            await folder.OpenAsync(FolderAccess.ReadWrite);
            if (przeczytana) await folder.AddFlagsAsync(new UniqueId(uid), MessageFlags.Seen, true);
            else await folder.RemoveFlagsAsync(new UniqueId(uid), MessageFlags.Seen, true);
        }
        finally { await RozlaczAsync(klient); }
    }

    /// <summary>Usuwa do kosza właściwego konta; w koszu usuwa trwale.</summary>
    public async Task UsunAsync(KontoPoczty konto, string folderSerwer, uint uid)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var folder = await klient.GetFolderAsync(folderSerwer);
            await folder.OpenAsync(FolderAccess.ReadWrite);
            var kosz = FolderSpecjalny(klient, SpecialFolder.Trash);
            bool juzKosz = kosz != null &&
                kosz.FullName.Equals(folderSerwer, StringComparison.OrdinalIgnoreCase);
            if (kosz != null && !juzKosz)
            {
                await folder.MoveToAsync(new UniqueId(uid), kosz);
            }
            else
            {
                await folder.AddFlagsAsync(new UniqueId(uid), MessageFlags.Deleted, true);
                await folder.ExpungeAsync();
            }
        }
        finally { await RozlaczAsync(klient); }
    }

    public static List<string> Adresy(string? tekst)
    {
        var wynik = new List<string>();
        if (string.IsNullOrWhiteSpace(tekst)) return wynik;
        foreach (var czesc in tekst.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string a = czesc.Trim();
            int lt = a.IndexOf('<'), gt = a.IndexOf('>');
            if (lt >= 0 && gt > lt) a = a.Substring(lt + 1, gt - lt - 1).Trim();
            if (a.Contains('@') && !wynik.Contains(a, StringComparer.OrdinalIgnoreCase)) wynik.Add(a);
        }
        return wynik;
    }

    /// <summary>Wysyła wiadomość i zapisuje kopię w Wysłanych. Zwraca ostrzeżenie
    /// o kopii albo pusty napis, gdy wszystko się udało.</summary>
    public async Task<string> WyslijAsync(KontoPoczty konto, string doAdresaci, string dw,
        string temat, string tresc, List<Zalacznik> zalaczniki)
    {
        var wiadomosc = new MimeMessage();
        wiadomosc.From.Add(MailboxAddress.Parse(konto.Email));
        foreach (var a in Adresy(doAdresaci)) wiadomosc.To.Add(MailboxAddress.Parse(a));
        foreach (var a in Adresy(dw)) wiadomosc.Cc.Add(MailboxAddress.Parse(a));
        wiadomosc.Subject = temat;
        var budowniczy = new BodyBuilder { TextBody = tresc };
        foreach (var z in zalaczniki)
            budowniczy.Attachments.Add(z.Nazwa, z.Dane, ContentType.Parse(z.Typ));
        wiadomosc.Body = budowniczy.ToMessageBody();

        using (var smtp = new SmtpClient())
        {
            smtp.Timeout = 30000;
            try
            {
                await smtp.ConnectAsync(konto.SerwerSmtp, konto.PortSmtp, Opcje(konto.ZabezpieczenieSmtp));
                await smtp.AuthenticateAsync(konto.Email, konto.Haslo);
            }
            catch (AuthenticationException)
            {
                throw new BladLogowania("Logowanie do wysyłki nie udało się dla " + konto.Email +
                    ". Sprawdź hasło (u niektórych dostawców trzeba hasła aplikacji).");
            }
            await smtp.SendAsync(wiadomosc);
            try { await smtp.DisconnectAsync(true); } catch { /* wysłane */ }
        }

        try
        {
            using var klient = await PolaczImapAsync(konto);
            try
            {
                var wyslane = FolderSpecjalny(klient, SpecialFolder.Sent);
                if (wyslane == null) return "Wysłano, ale nie znaleziono folderu Wysłane — kopia niezapisana.";
                await wyslane.OpenAsync(FolderAccess.ReadWrite);
                await wyslane.AppendAsync(wiadomosc, MessageFlags.Seen);
                return "";
            }
            finally { await RozlaczAsync(klient); }
        }
        catch
        {
            return "Wysłano, ale kopia w Wysłanych niezapisana.";
        }
    }

    public class WynikSprawdzenia
    {
        public uint UidValidity;
        public uint MaksUid;
        public List<Naglowek> Nowe = new();
        public bool PierwszeSprawdzenie;
    }

    /// <summary>Sprawdza Odebrane pod kątem nowych wiadomości względem punktu odniesienia konta.</summary>
    public async Task<WynikSprawdzenia> SprawdzNoweAsync(KontoPoczty konto)
    {
        using var klient = await PolaczImapAsync(konto);
        try
        {
            var inbox = klient.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadOnly);
            var wynik = new WynikSprawdzenia { UidValidity = inbox.UidValidity };
            var uidy = await inbox.SearchAsync(SearchQuery.All);
            wynik.MaksUid = uidy.Count > 0 ? uidy.Max(u => u.Id) : 0;

            bool ustalony = konto.PowiadomieniaUstalony &&
                konto.PowiadomieniaUidValidity == inbox.UidValidity;
            if (!ustalony)
            {
                wynik.PierwszeSprawdzenie = true;
                return wynik;
            }
            var noweUidy = uidy.Where(u => u.Id > konto.PowiadomieniaOstatniUid).ToList();
            if (noweUidy.Count > 0)
            {
                var podsumowania = await inbox.FetchAsync(noweUidy,
                    MessageSummaryItems.UniqueId | MessageSummaryItems.Flags |
                    MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate);
                wynik.Nowe = podsumowania
                    .Select(s => ZPodsumowania(konto, "INBOX", s))
                    .OrderByDescending(n => n.Data).ToList();
            }
            return wynik;
        }
        finally { await RozlaczAsync(klient); }
    }
}
