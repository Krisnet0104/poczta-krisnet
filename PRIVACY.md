# Prywatność / Privacy

Poczta KrisNet jest klientem poczty działającym lokalnie na komputerze
użytkownika.

- Program łączy się wyłącznie z serwerami poczty (IMAP/SMTP) kont dodanych
  przez użytkownika.
- Hasła do skrzynek są przechowywane tylko na komputerze użytkownika,
  zaszyfrowane mechanizmem DPAPI dla bieżącego konta Windows. Hasło w postaci
  jawnej nigdy nie jest zapisywane w pliku ustawień.
- Ustawienia kont znajdują się w `%AppData%\PocztaKrisNet\ustawienia.json`.
- Program nie zawiera telemetrii, reklam ani analityki i nie wysyła danych
  do autora ani do osób trzecich.
- Wykrywanie serwerów innego dostawcy sprawdza jedynie powitanie serwera
  IMAP/SMTP i obsługę STARTTLS. Hasło nie jest wysyłane podczas wykrywania.
- Treść wiadomości HTML jest pokazywana jako czytelny tekst; skrypty z
  wiadomości nie są wykonywane.

## English summary

Poczta KrisNet is a local desktop e-mail client. It connects only to the
IMAP/SMTP servers of accounts added by the user. Mailbox passwords are stored
only on the user's computer, encrypted with Windows DPAPI for the current
Windows user, and are never written to the settings file in plain text. The
app contains no telemetry, advertising, or analytics and sends no data to the
author or third parties. Server auto-detection only reads the IMAP/SMTP
greeting and STARTTLS support; no password is sent during detection. HTML
mail is displayed as readable text and message scripts are never executed.
