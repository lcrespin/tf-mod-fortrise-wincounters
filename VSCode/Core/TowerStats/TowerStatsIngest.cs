using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les briques d'un envoi a towerstats (contrat d'ingestion, sections 3, 4, 6 et 9) :
  /// le corps, la requete signee, et ce qu'il faut faire de la reponse.
  ///
  /// Rien ici ne depend de FortRise ni ne fait de reseau : TowerStatsSender s'occupe
  /// de l'envoi, et tests/SignatureCheck reutilise ces memes briques hors du jeu.
  /// </summary>
  public static class TowerStatsIngest
  {
    public enum Outcome
    {
      /// <summary>200 : photo enregistree, doublon ou deja depassee. Rien a refaire.</summary>
      Done,
      /// <summary>Reseau, delai depasse, 429 ou 5xx : on reessaiera plus tard.</summary>
      Retry,
      /// <summary>Tout autre 4xx : la meme requete echouerait encore, on abandonne.</summary>
      GiveUp,
    }

    /// <summary>Nouveaux essais apres le premier envoi, dans l'ordre (section 9).</summary>
    public static readonly TimeSpan[] RetryDelays =
    {
      TimeSpan.FromSeconds(10),
      TimeSpan.FromSeconds(60),
      TimeSpan.FromSeconds(300),
    };

    /// <summary>Plafond de Retry-After : au-dela, on n'attend pas plus.</summary>
    public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Le corps : exactement id, date et value, en JSON compact UTF-8. Ce n'est pas
    /// le corps envoye a l'Apps Script (qui ajoute error et status, indente) ; seule
    /// la chaine value est la meme.
    /// </summary>
    public static byte[] BuildBody(string id, string date, string value)
    {
      using var stream = new MemoryStream();
      using (var writer = new Utf8JsonWriter(stream))
      {
        writer.WriteStartObject();
        writer.WriteString("id", id);
        writer.WriteString("date", date);
        writer.WriteString("value", value);
        writer.WriteEndObject();
      }
      return stream.ToArray();
    }

    /// <summary>
    /// Verifie l'adresse d'envoi : https (http seulement vers la machine locale, pour
    /// les essais), sans parametre, et de chemin /api/snapshots. Rend la raison du
    /// refus, ou null si l'adresse convient.
    /// </summary>
    public static string CheckUrl(string url, out Uri uri)
    {
      uri = null;
      if (string.IsNullOrWhiteSpace(url))
        return "url absente";

      if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri parsed))
        return "url illisible";

      bool local = parsed.IsLoopback;
      if (parsed.Scheme != Uri.UriSchemeHttps && !(local && parsed.Scheme == Uri.UriSchemeHttp))
        return "url sans https";

      if (!string.IsNullOrEmpty(parsed.Query) || !string.IsNullOrEmpty(parsed.Fragment))
        return "url avec parametres";

      if (parsed.AbsolutePath != TowerStatsSignature.SignedPath)
        return "le chemin doit etre " + TowerStatsSignature.SignedPath;

      uri = parsed;
      return null;
    }

    /// <summary>La requete signee. Chaque appel tire un nouveau nonce et un nouveau timestamp.</summary>
    public static HttpRequestMessage BuildRequest(Uri url, string keyId, string secret, byte[] body, DateTimeOffset now)
    {
      string timestamp = TowerStatsSignature.Timestamp(now);
      string nonce = TowerStatsSignature.NewNonce();

      var request = new HttpRequestMessage(HttpMethod.Post, url);
      request.Headers.Add("X-TS-Key", keyId);
      request.Headers.Add("X-TS-Timestamp", timestamp);
      request.Headers.Add("X-TS-Nonce", nonce);
      request.Headers.Add("X-TS-Signature", TowerStatsSignature.Sign(secret, timestamp, nonce, body));

      var content = new ByteArrayContent(body);
      content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
      request.Content = content;
      return request;
    }

    /// <summary>Que faire apres une reponse ? null = pas de reponse du tout (reseau, delai).</summary>
    public static Outcome Classify(HttpStatusCode? status)
    {
      if (status == null)
        return Outcome.Retry;

      int code = (int)status.Value;
      if (code == 200)
        return Outcome.Done;
      if (code == 429 || code >= 500)
        return Outcome.Retry;
      return Outcome.GiveUp;
    }

    /// <summary>
    /// Attente avant le nouvel essai numero <paramref name="retry"/> (0 pour le premier),
    /// avec un leger hasard (plus ou moins 20 %) pour que plusieurs PC ne reviennent pas
    /// ensemble. Un Retry-After plus long l'emporte, plafonne a 15 minutes.
    /// Rend null quand les essais sont epuises.
    /// </summary>
    public static TimeSpan? RetryDelay(int retry, TimeSpan? retryAfter, Random random)
    {
      if (retry < 0 || retry >= RetryDelays.Length)
        return null;

      double factor = 0.8 + 0.4 * random.NextDouble();
      TimeSpan delay = TimeSpan.FromSeconds(RetryDelays[retry].TotalSeconds * factor);

      if (retryAfter.HasValue && retryAfter.Value > delay)
        delay = retryAfter.Value;

      return delay > MaxRetryAfter ? MaxRetryAfter : delay;
    }

    /// <summary>Retry-After en secondes (ou en date), s'il est present.</summary>
    public static TimeSpan? ReadRetryAfter(HttpResponseMessage response)
    {
      RetryConditionHeaderValue header = response?.Headers?.RetryAfter;
      if (header == null)
        return null;
      if (header.Delta.HasValue)
        return header.Delta.Value;
      if (header.Date.HasValue)
      {
        TimeSpan wait = header.Date.Value - DateTimeOffset.UtcNow;
        return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
      }
      return null;
    }

    /// <summary>Lit la reponse JSON ; null si elle est illisible.</summary>
    public static TowerStatsIngestResponse ParseResponse(string json)
    {
      if (string.IsNullOrWhiteSpace(json))
        return null;
      try
      {
        return JsonSerializer.Deserialize<TowerStatsIngestResponse>(json);
      }
      catch (JsonException)
      {
        return null;
      }
    }
  }
}
