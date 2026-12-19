# Poczta KrisNet

Darmowy, otwartoźródłowy klient poczty na Windows, w układzie znanym z
Thunderbirda: po lewej konta i foldery, pośrodku lista wiadomości, duży
podgląd treści i małe przyciski na samej górze. Interfejs po polsku.

![Makieta ekranu głównego](docs/ekran-glowny-makieta.svg)

*Powyższy obraz jest makietą układu interfejsu, nie zrzutem z działającego
programu.*

## Funkcje

- Wiele kont pocztowych w jednym programie oraz wspólna skrzynka
  „Wszystkie konta” z kontem widocznym przy każdej wiadomości.
- Konto KrisNet ustawione wstępnie (`mail.krisnet.com.pl`, IMAP 993 SSL,
  SMTP 465 SSL, login to pełny adres e-mail).
- Inni dostawcy poczty z automatycznym wykrywaniem serwerów IMAP/SMTP po
  adresie e-mail (znane domeny oraz typowe nazwy `imap.`/`mail.` i
  `smtp.`/`mail.`). Wykrywanie nie wysyła hasła; ustawienia można poprawić
  ręcznie, a SSL/STARTTLS wybiera się osobno dla IMAP i SMTP.
- Foldery z polskimi nazwami i liczbą nieprzeczytanych wiadomości,
  wyszukiwarka, lista najnowszych wiadomości.
- Czytanie wiadomości tekstowych i HTML (HTML jako czytelny tekst, bez
  wykonywania skryptów), załączniki z zapisywaniem na dysk.
- Odpowiedz, odpowiedz wszystkim, prześlij dalej (z załącznikami), usuń do
  kosza właściwego konta, oznacz jako nieprzeczytaną.
- Pisanie wiadomości z załącznikami do 20 MB, kopia wysłanej wiadomości w
  folderze Wysłane.
- Powiadomienia Windows o nowej poczcie co około 15 minut, także po
  zminimalizowaniu do zasobnika systemowego.
- Hasła szyfrowane DPAPI dla bieżącego użytkownika Windows; ustawienia w
  `%AppData%\PocztaKrisNet`.

## Instalacja

Pobierz instalator `Poczta-KrisNet-Setup-*.exe` z zakładki
[Releases](../../releases) i uruchom go. Instalator zakłada skróty na
Pulpicie i w menu Start oraz wpis odinstalowania w ustawieniach Windows.
Nie trzeba instalować .NET ani Pythona — program jest samodzielny.

Po pierwszym uruchomieniu dodaj konto: adres e-mail i hasło wpisuje się
tylko w programie. Dla poczty KrisNet zostaw zaznaczone „KrisNet”, dla
innego dostawcy wybierz „Inny dostawca” i kliknij wykrywanie serwerów.

## Budowanie ze źródeł

Wymagany .NET 8 SDK oraz Python z biblioteką Pillow do wygenerowania
ikony z `App/poczta.svg` (pliki `App/poczta.ico` i `App/poczta.png`
nie są trzymane w repozytorium).

```powershell
# ikona aplikacji z SVG
python -m pip install Pillow
python tools/generuj-grafike.py

# testy logiki
dotnet run --project Testy -c Release

# samodzielna wersja Windows x64 (jeden plik .exe)
dotnet publish App/App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:DebugType=none -o publish
```

Instalator buduje skrypt Inno Setup `installer/poczta-krisnet.iss`.
Wydania publikowane na GitHubie są budowane automatycznie w GitHub Actions
z kodu tego repozytorium.

## Prywatność

Program łączy się tylko z serwerami poczty kont użytkownika, nie ma
telemetrii ani reklam, a hasła przechowuje wyłącznie lokalnie, zaszyfrowane
DPAPI. Szczegóły: [PRIVACY.md](PRIVACY.md).

## Licencja

MIT — zobacz [LICENSE](LICENSE). Program korzysta z biblioteki
[MailKit](https://github.com/jstedfast/MailKit) (licencja MIT).

## Code signing policy

Free code signing provided by SignPath.io, certificate by SignPath Foundation

- **Authors:** [@krisnet0104](https://github.com/krisnet0104)
  *(do uzupełnienia nazwą konta GitHub opiekuna projektu)*
- **Reviewers:** [@krisnet0104](https://github.com/krisnet0104)
- **Approvers:** [@krisnet0104](https://github.com/krisnet0104)

Zasady:

- Podpisywane są wyłącznie pliki zbudowane automatycznie w GitHub Actions
  z kodu źródłowego tego repozytorium.
- Każde wydanie wymaga ręcznego zatwierdzenia przez Approvera przed
  podpisaniem.
- Wszyscy członkowie zespołu używają uwierzytelniania dwuetapowego (MFA)
  na GitHubie i w SignPath.
- Wkład osób spoza zespołu jest przeglądany przez Reviewera przed
  połączeniem.

---

# Poczta KrisNet (English)

A free, open-source e-mail client for Windows with a Thunderbird-like
layout: accounts and folders on the left, message list in the middle, a
large reading pane, and compact toolbar buttons at the top. The user
interface is in Polish.

Features: multiple accounts with a unified “All accounts” inbox, KrisNet
account preset (`mail.krisnet.com.pl`, IMAP 993 SSL, SMTP 465 SSL), other
providers with automatic IMAP/SMTP server detection by e-mail address
(no password is sent during detection), Polish folder names with unread
counts, search, text and HTML mail (HTML shown as readable text, scripts
never executed), attachments, reply/reply-all/forward, delete to the
correct account's trash, compose with attachments up to 20 MB, a copy in
Sent, Windows notifications about every 15 minutes, and passwords
encrypted with DPAPI for the current Windows user.

Download the installer from [Releases](../../releases). No .NET or Python
installation is required. Build instructions are in the Polish section
above. Privacy details: [PRIVACY.md](PRIVACY.md). License: MIT, see
[LICENSE](LICENSE). Code signing policy: see the section above.
