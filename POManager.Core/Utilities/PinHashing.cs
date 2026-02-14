using System.Security.Cryptography;
using System.Text;

namespace POManager.Core.Utilities;

public static class PinHashing
{
    public static string HashPin(string pin)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(pin));
        return Convert.ToHexString(bytes);
    }

    public static bool Verify(string pin, string hash)
    {
        if (string.IsNullOrWhiteSpace(pin) || string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        return string.Equals(HashPin(pin), hash, StringComparison.OrdinalIgnoreCase);
    }
}
