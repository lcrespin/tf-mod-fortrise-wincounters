using System;
using System.Security.Cryptography;
using System.Text;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Signature HMAC-SHA256 des envois a towerstats (contrat d'ingestion, section 4).
  ///
  /// Chaine signee, lignes separees par \n, sans \n final :
  /// <code>
  /// TS1
  /// timestamp
  /// nonce
  /// POST
  /// /api/snapshots
  /// sha256 hexadecimal minuscule des octets exacts du corps
  /// </code>
  ///
  /// Ce fichier ne depend ni de FortRise ni du jeu : tests/SignatureCheck le compile
  /// tel quel pour verifier le vecteur de test du contrat.
  /// </summary>
  public static class TowerStatsSignature
  {
    /// <summary>Toujours ce chemin, quel que soit l'hote : le serveur signe avec la meme chaine fixe.</summary>
    public const string SignedPath = "/api/snapshots";

    public static string Sha256Hex(byte[] data)
    {
      return Convert.ToHexStringLower(SHA256.HashData(data));
    }

    public static string StringToSign(string timestamp, string nonce, byte[] body)
    {
      return string.Join("\n", "TS1", timestamp, nonce, "POST", SignedPath, Sha256Hex(body));
    }

    public static string Sign(string secret, string timestamp, string nonce, byte[] body)
    {
      byte[] key = Encoding.UTF8.GetBytes(secret);
      byte[] message = Encoding.UTF8.GetBytes(StringToSign(timestamp, nonce, body));
      return Convert.ToHexStringLower(HMACSHA256.HashData(key, message));
    }

    /// <summary>16 octets aleatoires, en 32 caracteres hexadecimaux : un nouveau a chaque envoi.</summary>
    public static string NewNonce()
    {
      return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    }

    /// <summary>Secondes Unix, en texte : la valeur de X-TS-Timestamp.</summary>
    public static string Timestamp(DateTimeOffset now)
    {
      return now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
  }
}
