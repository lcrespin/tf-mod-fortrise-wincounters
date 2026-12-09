using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using TFModFortRiseWinCounters;

// Verification de l'envoi a towerstats, sans lancer le jeu.
//
//   dotnet run --project tests\SignatureCheck
//       Refait le vecteur de test du contrat (section 4) avec le code du mod.
//
//   dotnet run --project tests\SignatureCheck -- --send <url> <fichier-cle.json> [corps.json]
//       Envoie une photo signee (par defaut le corps du vecteur) et affiche la
//       reponse, sans nouvel essai (--save-response <fichier> la garde telle quelle).
//       Le fichier de cle contient {"keyId":"...","secret":"..."} - towerstats.json convient :
//       le secret ne passe jamais en argument. Seulement vers la machine locale,
//       sauf avec --allow-remote.
internal static class Program
{
  private const string Secret = "test-secret-NOT-for-production-0123456789";
  private const string Timestamp = "1796760000";
  private const string Nonce = "0f1e2d3c4b5a69788796a5b4c3d2e1f0";
  private const string ExpectedSha = "1c8b1685dbec70eb4ca57ad4de0c618fd2732c0beda94d735030eef2a062be33";
  private const string ExpectedSignature = "a689f1b138504bd4550572e0702db6901683d385ce21bc6826f7d9d73c9f685d";
  private const string VectorFile = "ingest-test-vector-body.json";

  private static int Main(string[] args)
  {
    if (args.Length > 0 && args[0] == "--send")
      return Send(args);

    return CheckVector();
  }

  private static int CheckVector()
  {
    byte[] body = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, VectorFile));
    bool ok = true;

    ok &= Expect("taille du corps", "535", body.Length.ToString());
    ok &= Expect("sha256 du corps", ExpectedSha, TowerStatsSignature.Sha256Hex(body));
    ok &= Expect("signature", ExpectedSignature, TowerStatsSignature.Sign(Secret, Timestamp, Nonce, body));

    string a = TowerStatsSignature.NewNonce();
    string b = TowerStatsSignature.NewNonce();
    bool nonceShape = a.Length == 32 && IsLowerHex(a) && a != b;
    Console.WriteLine($"{(nonceShape ? "OK    " : "ECHEC ")} nonce : 32 hex minuscules, jamais le meme");
    ok &= nonceShape;

    // Le corps construit par le mod relu : exactement id, date, value, et la meme chaine value.
    using JsonDocument vector = JsonDocument.Parse(body);
    string id = vector.RootElement.GetProperty("id").GetString();
    string date = vector.RootElement.GetProperty("date").GetString();
    string value = vector.RootElement.GetProperty("value").GetString();
    using JsonDocument rebuilt = JsonDocument.Parse(TowerStatsIngest.BuildBody(id, date, value));
    int fields = 0;
    foreach (JsonProperty _ in rebuilt.RootElement.EnumerateObject()) fields++;
    bool sameBody = fields == 3
        && rebuilt.RootElement.GetProperty("id").GetString() == id
        && rebuilt.RootElement.GetProperty("date").GetString() == date
        && rebuilt.RootElement.GetProperty("value").GetString() == value;
    Console.WriteLine($"{(sameBody ? "OK    " : "ECHEC ")} corps du mod : id, date, value, rien d'autre");
    ok &= sameBody;

    ok &= Expect("url prod acceptee", "", TowerStatsIngest.CheckUrl("https://towerstats.cresma.fr/api/snapshots", out _) ?? "");
    ok &= Expect("url sans le bon chemin refusee", "le chemin doit etre /api/snapshots",
        TowerStatsIngest.CheckUrl("https://towerstats.cresma.fr/api/snapshots/", out _) ?? "");
    ok &= Expect("url http distante refusee", "url sans https",
        TowerStatsIngest.CheckUrl("http://towerstats.cresma.fr/api/snapshots", out _) ?? "");

    ok &= Expect("200 -> fini", "Done", TowerStatsIngest.Classify(HttpStatusCode.OK).ToString());
    ok &= Expect("429 -> reessayer", "Retry", TowerStatsIngest.Classify((HttpStatusCode)429).ToString());
    ok &= Expect("503 -> reessayer", "Retry", TowerStatsIngest.Classify(HttpStatusCode.ServiceUnavailable).ToString());
    ok &= Expect("reseau -> reessayer", "Retry", TowerStatsIngest.Classify(null).ToString());
    ok &= Expect("401 -> abandon", "GiveUp", TowerStatsIngest.Classify(HttpStatusCode.Unauthorized).ToString());
    ok &= Expect("422 -> abandon", "GiveUp", TowerStatsIngest.Classify((HttpStatusCode)422).ToString());
    ok &= Expect("4e nouvel essai -> aucun", "", TowerStatsIngest.RetryDelay(3, null, new Random(1))?.ToString() ?? "");
    ok &= Expect("Retry-After plafonne a 15 min", "00:15:00",
        TowerStatsIngest.RetryDelay(0, TimeSpan.FromHours(1), new Random(1))?.ToString() ?? "");

    Console.WriteLine(ok ? "\nTOUT EST BON" : "\nECHEC");
    return ok ? 0 : 1;
  }

  private static int Send(string[] args)
  {
    if (args.Length < 3)
    {
      Console.WriteLine("usage : --send <url> <fichier-cle.json> [corps.json] [--save-response <fichier>] [--allow-remote]");
      return 2;
    }

    string error = TowerStatsIngest.CheckUrl(args[1], out Uri url);
    if (error != null)
    {
      Console.WriteLine("adresse refusee : " + error);
      return 2;
    }

    bool allowRemote = Array.IndexOf(args, "--allow-remote") >= 0;
    if (!url.IsLoopback && !allowRemote)
    {
      Console.WriteLine("adresse distante refusee : ajoute --allow-remote si c'est voulu");
      return 2;
    }

    using JsonDocument key = JsonDocument.Parse(File.ReadAllText(args[2]));
    string keyId = key.RootElement.GetProperty("keyId").GetString();
    string secret = key.RootElement.GetProperty("secret").GetString();

    string bodyPath = args.Length > 3 && !args[3].StartsWith("-")
        ? args[3]
        : Path.Combine(AppContext.BaseDirectory, VectorFile);
    byte[] body = File.ReadAllBytes(bodyPath);

    using var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) })
    {
      Timeout = TimeSpan.FromSeconds(10),
    };
    using HttpRequestMessage request = TowerStatsIngest.BuildRequest(url, keyId, secret, body, DateTimeOffset.UtcNow);

    try
    {
      using HttpResponseMessage response = http.Send(request);
      string text = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
      int save = Array.IndexOf(args, "--save-response");
      if (save > 0 && save + 1 < args.Length)
      {
        File.WriteAllText(args[save + 1], text);
        Console.WriteLine($"reponse enregistree : {args[save + 1]}");
      }
      TowerStatsIngestResponse parsed = TowerStatsIngest.ParseResponse(text);
      Console.WriteLine($"HTTP {(int)response.StatusCode} -> {TowerStatsIngest.Classify(response.StatusCode)}");
      Console.WriteLine($"reason       : {parsed?.Reason}");
      Console.WriteLine($"detail       : {parsed?.Detail}");
      Console.WriteLine($"match_number : {parsed?.MatchNumber}");
      Console.WriteLine($"evening      : {(parsed?.HasEvening == true ? "presente" : "absente")}");
      Console.WriteLine($"season       : {parsed?.Season?.Label}");
      Console.WriteLine($"Retry-After  : {TowerStatsIngest.ReadRetryAfter(response)}");
      return response.StatusCode == HttpStatusCode.OK ? 0 : 1;
    }
    catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
    {
      Console.WriteLine($"pas de reponse ({ex.GetType().Name}) -> {TowerStatsIngest.Classify(null)}");
      return 1;
    }
  }

  private static bool Expect(string label, string expected, string actual)
  {
    bool ok = expected == actual;
    Console.WriteLine($"{(ok ? "OK    " : "ECHEC ")} {label}" + (ok ? "" : $" : attendu '{expected}', obtenu '{actual}'"));
    return ok;
  }

  private static bool IsLowerHex(string s)
  {
    foreach (char c in s)
      if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
    return true;
  }
}
