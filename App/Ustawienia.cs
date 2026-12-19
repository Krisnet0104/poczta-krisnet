using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using PocztaKrisNet.Core;

namespace PocztaKrisNet.App;

/// <summary>Ustawienia w %AppData%\PocztaKrisNet\ustawienia.json.
/// Hasła wyłącznie zaszyfrowane DPAPI dla bieżącego użytkownika Windows.</summary>
public class Ustawienia
{
    public List<KontoPoczty> Konta { get; set; } = new();
    public string AktywneKontoId { get; set; } = "";

    private static string Katalog => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PocztaKrisNet");
    private static string Plik => Path.Combine(Katalog, "ustawienia.json");

    public static Ustawienia Wczytaj()
    {
        try
        {
            if (!File.Exists(Plik)) return new Ustawienia();
            var u = JsonSerializer.Deserialize<Ustawienia>(File.ReadAllText(Plik)) ?? new Ustawienia();
            foreach (var konto in u.Konta)
            {
                try { konto.Haslo = Dpapi.Odszyfruj(konto.HasloZaszyfrowane); }
                catch { konto.Haslo = ""; }
            }
            return u;
        }
        catch
        {
            return new Ustawienia();
        }
    }

    public void Zapisz()
    {
        Directory.CreateDirectory(Katalog);
        foreach (var konto in Konta)
        {
            if (konto.Haslo.Length > 0)
                konto.HasloZaszyfrowane = Dpapi.Zaszyfruj(konto.Haslo);
        }
        var opcje = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(Plik, JsonSerializer.Serialize(this, opcje), Encoding.UTF8);
    }

    public KontoPoczty? KontoPoId(string id) =>
        Konta.FirstOrDefault(k => k.Id == id);
}

/// <summary>Szyfrowanie DPAPI (CryptProtectData, bieżący użytkownik Windows).</summary>
public static class Dpapi
{
    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DATA_BLOB pDataIn, string? szDataDescr,
        IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags,
        ref DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags,
        ref DATA_BLOB pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    private static byte[] Przetworz(byte[] dane, bool szyfruj)
    {
        var wejscie = new DATA_BLOB { cbData = dane.Length };
        wejscie.pbData = Marshal.AllocHGlobal(dane.Length);
        try
        {
            Marshal.Copy(dane, 0, wejscie.pbData, dane.Length);
            var wyjscie = new DATA_BLOB();
            bool ok = szyfruj
                ? CryptProtectData(ref wejscie, "Poczta KrisNet", IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref wyjscie)
                : CryptUnprotectData(ref wejscie, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, ref wyjscie);
            if (!ok) throw new InvalidOperationException("DPAPI: błąd " + Marshal.GetLastWin32Error());
            try
            {
                byte[] wynik = new byte[wyjscie.cbData];
                Marshal.Copy(wyjscie.pbData, wynik, 0, wynik.Length);
                return wynik;
            }
            finally { LocalFree(wyjscie.pbData); }
        }
        finally { Marshal.FreeHGlobal(wejscie.pbData); }
    }

    public static string Zaszyfruj(string tekst) =>
        Convert.ToBase64String(Przetworz(Encoding.UTF8.GetBytes(tekst), true));

    public static string Odszyfruj(string base64) =>
        string.IsNullOrEmpty(base64) ? "" :
        Encoding.UTF8.GetString(Przetworz(Convert.FromBase64String(base64), false));
}
