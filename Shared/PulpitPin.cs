using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Paker.Desktop;

/// <summary>PIN na wejście do Pulpitu. Tylko zasłona przed ciekawskimi: pliki leżą w zwykłym folderze, więc prawdziwą ochronę daje dopiero Sejf.</summary>
public sealed class PulpitPin
{
    private sealed record Saved(byte[] Salt, byte[] Hash);
    private readonly string file; private int wrong; private DateTime until;
    public PulpitPin(string file) { this.file = file; }

    public string File => file;
    public bool On => System.IO.File.Exists(file);
    public static bool Valid(string pin) => pin.Length is >= 4 and <= 12 && pin.All(StarszeNet.IsAsciiDigit);
    private static byte[] Hash(string pin, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(Encoding.ASCII.GetBytes(pin), salt, 200_000, HashAlgorithmName.SHA256, 32);

    public void Set(string pin)
    {
        if (!Valid(pin)) throw new IOException("Invalid PIN.");
        var salt = RandomNumberGenerator.GetBytes(16); System.IO.File.WriteAllText(file, JsonSerializer.Serialize(new Saved(salt, Hash(pin, salt)))); wrong = 0;
    }
    public void Clear() => System.IO.File.Delete(file);

    /// <summary>Po pięciu pomyłkach trzeba odczekać 30 sekund.</summary>
    public TimeSpan Wait(DateTime now) => until > now ? until - now : TimeSpan.Zero;

    public bool Check(string pin, DateTime now)
    {
        if (!On) return true; // PIN wyłączono, usuwając plik
        if (Wait(now) > TimeSpan.Zero) return false;
        try
        {
            if (JsonSerializer.Deserialize<Saved>(System.IO.File.ReadAllText(file)) is { Salt: not null, Hash: not null } s && Valid(pin) && CryptographicOperations.FixedTimeEquals(Hash(pin, s.Salt), s.Hash)) { wrong = 0; return true; }
        }
        catch (Exception e) when (e is JsonException or IOException) { }
        if (++wrong % 5 == 0) until = now.AddSeconds(30);
        return false;
    }
}
