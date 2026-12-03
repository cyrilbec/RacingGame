using System.Runtime.InteropServices;
using System.Text;

namespace RacingGame.Host.Native;

/// <summary>Codes de retour de l'API C et dernier message d'erreur du thread appelant (contrat-api-c.md).</summary>
internal static class ExportErrors
{
    internal const int Ok = 0, Argument = -1, State = -2, Data = -3, Internal = -4;

    [ThreadStatic] private static string? _lastError;

    /// <summary>Mémorise le message de <paramref name="e"/> et rend le code correspondant ; ne lève jamais.</summary>
    internal static int Fail(Exception e)
    {
        _lastError = e.Message;
        return e switch
        {
            ArgumentException => Argument,
            InvalidOperationException => State,
            InvalidDataException or FileNotFoundException or DirectoryNotFoundException => Data,
            _ => Internal,
        };
    }

    internal static int Fail(int code, string message)
    {
        _lastError = message;
        return code;
    }

    /// <summary>Copie le dernier message (UTF-8, tronqué, terminé par 0) ; rend sa longueur complète en octets.</summary>
    internal static unsafe int CopyLast(byte* buffer, int capacity)
    {
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(_lastError ?? string.Empty);
            if (buffer != null && capacity > 0)
            {
                int n = Math.Min(bytes.Length, capacity - 1);
                // Ne coupe pas un caractère UTF-8 en deux.
                while (n > 0 && n < bytes.Length && (bytes[n] & 0xC0) == 0x80) n--;
                Marshal.Copy(bytes, 0, (nint)buffer, n);
                buffer[n] = 0;
            }
            return bytes.Length;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
