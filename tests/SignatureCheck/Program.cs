using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

    ok &= CheckStrictRule();
    ok &= CheckView();

    Console.WriteLine(ok ? "\nTOUT EST BON" : "\nECHEC");
    return ok ? 0 : 1;
  }

  /// <summary>
  /// La regle stricte contre les reponses reelles du serveur de test (captured/),
  /// envoyees dans cet ordre : 1 match, le meme, 2 matchs, 1 match plus ancien,
  /// faux secret, puis de nouveau le 1er.
  /// </summary>
  private static bool CheckStrictRule()
  {
    Console.WriteLine("\n-- regle stricte (reponses capturees)");
    string dir = Path.Combine(AppContext.BaseDirectory, "captured");
    TowerStatsIngestResponse Load(string name) =>
        TowerStatsIngest.ParseResponse(File.ReadAllText(Path.Combine(dir, "response-" + name + ".json")));

    TowerStatsIngestResponse first = Load("01-stored");
    string id = first?.Snapshot?.Id ?? "?";
    string date = first?.Snapshot?.Date ?? "?";
    var one = new TowerStatsExpected(id, date, 1);
    var two = new TowerStatsExpected(id, date, 2);

    bool ok = true;
    ok &= Expect("01 stored, 1 match -> accepte", "", TowerStatsResult.Check(one, first) ?? "");
    ok &= Expect("02 duplicate, 1 match -> accepte", "", TowerStatsResult.Check(one, Load("02-duplicate")) ?? "");
    ok &= Expect("03 stored, 2 matchs -> accepte", "", TowerStatsResult.Check(two, Load("03-stored")) ?? "");
    ok &= Refused("03 pour une photo a 1 match -> refuse", TowerStatsResult.Check(one, Load("03-stored")));
    ok &= Refused("04 superseded -> refuse", TowerStatsResult.Check(one, Load("04-superseded")));
    ok &= Refused("05 401 -> refuse", TowerStatsResult.Check(two, Load("05-unauthorized")));
    ok &= Refused("06 duplicate d'une photo plus ancienne -> refuse", TowerStatsResult.Check(one, Load("06-duplicate-of-older")));
    ok &= Refused("autre equipe -> refuse", TowerStatsResult.Check(new TowerStatsExpected(id + "-X", date, 1), first));
    ok &= Refused("autre jour -> refuse", TowerStatsResult.Check(new TowerStatsExpected(id, "2000-01-01", 1), first));
    ok &= Expect("nombre de matchs relu dans value", "2",
        TowerStatsExpected.CountMatches("{\"matchsResults\":[{\"A\":1},{\"A\":2}]}").ToString());
    ok &= Expect("lecture de la soiree capturee", "True", (TowerStatsEndScreenData.From(first) != null).ToString());
    return ok;
  }

  /// <summary>Les calculs de l'ecran de fin, sur l'exemple livre avec le mod.</summary>
  private static bool CheckView()
  {
    Console.WriteLine("\n-- ecran de fin (exemple)");
    bool ok = true;

    ok &= Expect("K/M 3/2", "1.50", TowerStatsView.KillDeath(3, 2, true).Text);
    ok &= Expect("K/M < 1 en rouge", "False", TowerStatsView.KillDeath(1, 2, true).Good.ToString());
    ok &= Expect("K/M sans mort", "-", TowerStatsView.KillDeath(5, 0, true).Text);
    ok &= Expect("date courte", "09/12", TowerStatsView.ShortDate("09/12/2026", "2026-12-09"));
    ok &= Expect("titre court", "SERIE", TowerStatsView.ShortTitle("Meilleure série"));

    ok &= Expect("accents : serie", "MEILLEURE SERIE", TowerStatsView.StripAccents("Meilleure série"));
    ok &= Expect("accents : d'affilee", "VICTOIRES D'AFFILEE", TowerStatsView.StripAccents("victoires d’affilée"));
    ok &= Expect("accents : e e e a c u i o", "E E E A C U I O", TowerStatsView.StripAccents("é è ê à ç ù î ô"));
    ok &= Expect("accents : ligatures", "COEUR AE", TowerStatsView.StripAccents("cœur æ"));

    string sampleText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "towerstats-sample.json"));
    ok &= Expect("exemple : aucun accent abime (Ã)", "False", sampleText.Contains('Ã').ToString());
    ok &= Expect("exemple : accents reels presents", "True", sampleText.Contains("série").ToString());

    using JsonDocument sample = JsonDocument.Parse(sampleText);
    foreach ((string variant, int players) in new[] { ("two", 2), ("three", 3), ("four", 4), ("eight", 8) })
    {
      TowerStatsEndScreenData data = TowerStatsEndScreenData.FromJson(sample.RootElement.GetProperty(variant).GetRawText());
      TowerStatsView view = TowerStatsView.Build(data);
      ok &= Expect($"{variant} : {players} joueurs, noms de 6 lettres au plus", "True",
          (view.Players.Count == players && view.Players.All(p => p.Name.Length <= 6)).ToString());
      ok &= Expect($"{variant} : pages", "Tonight Details Rankings History", string.Join(" ", view.Pages));
      ok &= Expect($"{variant} : periodes", "Saison 2, Saison 1, TOUS LES TEMPS", string.Join(", ", view.Periods.Select(p => p.Label)));
      ok &= Expect($"{variant} : 1 a 3 titres par joueur, 8 lettres au plus", "True",
          view.Players.All(p => p.Titles.Count is >= 1 and <= 3 && p.Titles.All(t => t.Title.Length <= 8)).ToString());
      ok &= Expect($"{variant} : bandeau, une phrase par joueur et une sans nom", $"{players + 1} 1",
          $"{view.Ticker.Count} {view.Ticker.Count(t => t.Player == null)}");
      ok &= Expect($"{variant} : classements tries", "True",
          view.Periods.All(p => p.Rows.Zip(p.Rows.Skip(1), (a, b) => a.Wins >= b.Wins && a.Rank <= b.Rank).All(x => x)).ToString());
      ok &= Expect($"{variant} : total = classement tous les temps", "True",
          view.Players.All(p => p.Total == view.Periods.Last().Rows.First(r => r.Name == p.Name).Wins
              && p.LeadsTotal == (view.Periods.Last().Rows.First(r => r.Name == p.Name).Rank == 1)).ToString());
      ok &= Expect($"{variant} : un meneur du soir au moins", "True", view.Players.Any(p => p.LeadsTonight).ToString());
      ok &= Expect($"{variant} : une cible et un tueur pour chacun", "True",
          view.Players.All(p => p.Victim != null && p.Killer != null && p.Victim.Name != p.Name && p.Killer.Name != p.Name).ToString());

      ok &= Expect($"{variant} : chaque titre a une forme de 7 lettres au plus", "True",
          view.Players.All(p => p.Titles.All(t => t.Title.Length <= 7
              || (TowerStatsView.NarrowTitles.TryGetValue(t.Title, out string n) && n.Length <= 7))).ToString());

      // L'ordre de l'ecran du jeu est garde, et un joueur inconnu du jeu passe apres.
      List<string> order = view.Players.Select(p => p.Name).Reverse().ToList();
      ok &= Expect($"{variant} : ordre du jeu", string.Join(" ", order),
          string.Join(" ", TowerStatsView.Build(data, order.Select(n => n.ToLowerInvariant())).Players.Select(p => p.Name)));
      ok &= Expect($"{variant} : joueur absent du jeu en dernier", order[0],
          TowerStatsView.Build(data, order.Skip(1)).Players.Last().Name);
    }

    // Une "saison 0" envoyee par un serveur est ecartee (soirees d'avant la S1).
    ok &= Expect("saison 0 ecartee", "True", TowerStatsView.IsPreSeason(new TowerStatsGroupSeason { Id = "0", Label = "Saison 0" }).ToString());
    ok &= Expect("saison 1 gardee", "False", TowerStatsView.IsPreSeason(new TowerStatsGroupSeason { Id = "1", Label = "Saison 1" }).ToString());

    // La vraie reponse du serveur de test, avec son bloc group.
    TowerStatsIngestResponse real = TowerStatsIngest.ParseResponse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "captured", "response-03-stored.json")));
    TowerStatsEndScreenData realData = TowerStatsEndScreenData.From(real);
    ok &= Expect("reponse reelle : bloc group lu", "True", (realData?.Group != null).ToString());
    TowerStatsView realView = TowerStatsView.Build(realData);
    ok &= Expect("reponse reelle : saison en cours trouvee", "True",
        (realData?.Group?.Seasons.Any(s => s.Id == realData.Group.CurrentSeason) ?? false).ToString());
    ok &= Expect("reponse reelle : saison affichee", "True", realView.HasSeason.ToString());
    ok &= Expect("reponse reelle : pages", "Tonight Details Rankings History", string.Join(" ", realView.Pages));
    ok &= Expect("serveur sans bloc ticker : pas de bandeau", "0", realView.Ticker.Count.ToString());
    ok &= Expect("serveur sans bloc titles : titres du site gardes", "True",
        (realData.Titles == null && realView.Players.Any(p => p.Titles.Count > 0)).ToString());

    // Sans bloc group (serveur plus ancien) : les pages du soir seules.
    real.Group = null;
    TowerStatsView bareView = TowerStatsView.Build(TowerStatsEndScreenData.From(real));
    ok &= Expect("sans group : pages", "Tonight Details", string.Join(" ", bareView.Pages));
    ok &= Expect("sans group : ni saison ni total", "False", (bareView.HasSeason || bareView.HasTotal).ToString());
    ok &= Expect("sans soiree : aucune page", "0", TowerStatsView.Build(null).Pages.Count.ToString());
    return ok;
  }

  private static bool Refused(string label, string reason)
  {
    bool ok = reason != null;
    Console.WriteLine($"{(ok ? "OK    " : "ECHEC ")} {label}" + (ok ? $" ({reason})" : " : accepte a tort"));
    return ok;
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
