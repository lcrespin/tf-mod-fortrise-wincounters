using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Envoie a towerstats la photo de fin de match, en plus de l'envoi a l'Apps Script.
  ///
  /// Desactive tant que <c>Saves/WinCounters/towerstats.json</c> n'existe pas : le mod
  /// se comporte alors exactement comme avant. Ce fichier, propre a chaque PC, n'est
  /// ni dans git ni dans la release (release.bat ne recopie que ModFile).
  ///
  /// <see cref="Submit"/> rend la main tout de suite et ne leve jamais : l'envoi se fait
  /// en arriere-plan, un a la fois. Pour une meme equipe et un meme jour, seule la
  /// photo la plus recente attend : elle contient toutes les precedentes.
  /// </summary>
  public static class TowerStatsSender
  {
    public const string ConfigFileName = "towerstats.json";

    public enum State { Disabled, Idle, Sending, Ready, Failed }

    private static readonly HttpClient http = new HttpClient(new SocketsHttpHandler
    {
      ConnectTimeout = TimeSpan.FromSeconds(5),
    })
    {
      Timeout = TimeSpan.FromSeconds(10),
    };

    private static readonly object gate = new object();
    private static readonly SemaphoreSlim wakeUp = new SemaphoreSlim(0);
    private static readonly Random random = new Random();

    private static Uri url;
    private static string keyId;
    private static string secret;

    /// <summary>Photos en attente, une par fil (id + date).</summary>
    private static readonly Dictionary<string, Pending> pending = new Dictionary<string, Pending>();
    private static bool running;
    private static int lastSubmitted;

    private static State state = State.Disabled;
    private static TowerStatsIngestResponse lastResponse;
    private static string lastError = "";
    private static TowerStatsExpected acceptedFor;
    private static TowerStatsEndScreenData accepted;

    public static bool Enabled { get { lock (gate) { return url != null; } } }

    /// <summary>Ou en est la derniere photo soumise.</summary>
    public static State Current { get { lock (gate) { return state; } } }

    /// <summary>La derniere reponse 200 recue pour la derniere photo soumise.</summary>
    public static TowerStatsIngestResponse LastResponse { get { lock (gate) { return lastResponse; } } }

    /// <summary>Pourquoi la derniere photo n'a pas abouti.</summary>
    public static string LastError { get { lock (gate) { return lastError; } } }

    /// <summary>
    /// Les donnees de l'ecran de fin, seulement si la derniere reponse acceptee par la
    /// regle stricte concerne exactement cette photo. Sinon null.
    /// </summary>
    public static TowerStatsEndScreenData AcceptedFor(TowerStatsExpected expected)
    {
      lock (gate)
      {
        return state == State.Ready && acceptedFor != null && acceptedFor.SameAs(expected) ? accepted : null;
      }
    }

    /// <summary>La derniere soiree acceptee, quelle que soit la photo (apercu F9).</summary>
    public static TowerStatsEndScreenData LastAccepted { get { lock (gate) { return accepted; } } }

    private class Pending
    {
      public string Fil;
      public string Id;
      public byte[] Body;
      public int Number;
      public int Retry;
      public DateTime NotBefore;
      public TowerStatsExpected Expected;
    }

    /// <summary>Lit towerstats.json dans l'espace de sauvegarde du mod. Appele une fois, au chargement.</summary>
    public static void Configure()
    {
      string path;
      try
      {
        path = Path.Combine(TFModFortRiseWinCountersModule.SavePath, ConfigFileName);
      }
      catch (Exception ex)
      {
        Logger.Info($"[TowerStats] envoi desactive : dossier de sauvegarde introuvable ({ex.Message})");
        return;
      }

      if (!File.Exists(path))
      {
        Logger.Info($"[TowerStats] envoi desactive : pas de {ConfigFileName}");
        return;
      }

      try
      {
        Config config = JsonSerializer.Deserialize<Config>(File.ReadAllText(path));
        if (config == null || string.IsNullOrWhiteSpace(config.KeyId) || string.IsNullOrEmpty(config.Secret))
        {
          Logger.Info($"[TowerStats] envoi desactive : {ConfigFileName} incomplet (url, keyId, secret)");
          return;
        }

        string problem = TowerStatsIngest.CheckUrl(config.Url, out Uri checkedUrl);
        if (problem != null)
        {
          Logger.Info($"[TowerStats] envoi desactive : {problem}");
          return;
        }

        lock (gate)
        {
          url = checkedUrl;
          keyId = config.KeyId.Trim();
          secret = config.Secret;
          state = State.Idle;
        }
        Logger.Info($"[TowerStats] envoi active vers {checkedUrl.Host} (cle {keyId})");
      }
      catch (Exception ex)
      {
        Logger.Info($"[TowerStats] envoi desactive : {ConfigFileName} illisible ({ex.Message})");
      }
    }

    /// <summary>
    /// Met la photo en file d'envoi. <paramref name="value"/> est la chaine JSON
    /// envoyee telle quelle a l'Apps Script.
    /// </summary>
    public static void Submit(string id, string date, string value)
    {
      try
      {
        if (!Enabled)
          return;

        byte[] body = TowerStatsIngest.BuildBody(id, date, value);
        string fil = id + "|" + date;

        lock (gate)
        {
          pending[fil] = new Pending
          {
            Fil = fil,
            Id = id,
            Body = body,
            Number = ++lastSubmitted,
            Retry = 0,
            NotBefore = DateTime.UtcNow,
            Expected = new TowerStatsExpected(id, date, TowerStatsExpected.CountMatches(value)),
          };
          state = State.Sending;
          lastError = "";

          if (!running)
          {
            running = true;
            Task.Run(Work);
          }
        }

        if (wakeUp.CurrentCount == 0)
          wakeUp.Release();
      }
      catch (Exception ex)
      {
        Logger.Info($"[TowerStats] envoi impossible : {ex.Message}");
      }
    }

    private static async Task Work()
    {
      while (true)
      {
        Pending next = null;
        TimeSpan wait = TimeSpan.Zero;

        lock (gate)
        {
          if (pending.Count == 0)
          {
            running = false;
            return;
          }

          foreach (Pending p in pending.Values)
            if (next == null || p.NotBefore < next.NotBefore)
              next = p;

          wait = next.NotBefore - DateTime.UtcNow;
          if (wait <= TimeSpan.Zero)
            pending.Remove(next.Fil);
        }

        if (wait > TimeSpan.Zero)
        {
          // Une nouvelle photo reveille la file : elle peut remplacer celle qui attend.
          await wakeUp.WaitAsync(wait).ConfigureAwait(false);
          continue;
        }

        try
        {
          await SendOnce(next).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
          Logger.Info($"[TowerStats] envoi interrompu : {ex.Message}");
          Finish(next, null, "erreur interne");
        }
      }
    }

    private static async Task SendOnce(Pending photo)
    {
      Uri target;
      string key, signingSecret;
      lock (gate)
      {
        target = url;
        key = keyId;
        signingSecret = secret;
      }

      System.Net.HttpStatusCode? status = null;
      TowerStatsIngestResponse response = null;
      TimeSpan? retryAfter = null;

      using (HttpRequestMessage request = TowerStatsIngest.BuildRequest(target, key, signingSecret, photo.Body, DateTimeOffset.UtcNow))
      {
        try
        {
          using HttpResponseMessage answer = await http.SendAsync(request).ConfigureAwait(false);
          status = answer.StatusCode;
          retryAfter = TowerStatsIngest.ReadRetryAfter(answer);
          response = TowerStatsIngest.ParseResponse(await answer.Content.ReadAsStringAsync().ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
        {
          Logger.Info($"[TowerStats] '{photo.Id}' : pas de reponse ({ex.Message})");
        }
      }

      string reason = response?.Reason ?? (status == null ? "reseau" : "reponse illisible");
      if (status != null)
        Logger.Info($"[TowerStats] '{photo.Id}' : HTTP {(int)status.Value} {reason}");

      switch (TowerStatsIngest.Classify(status))
      {
        case TowerStatsIngest.Outcome.Done:
          string refused = TowerStatsResult.Check(photo.Expected, response);
          if (refused != null)
            Logger.Info($"[TowerStats] '{photo.Id}' : reponse non retenue pour l'ecran de fin ({refused})");
          Finish(photo, response, refused);
          return;

        case TowerStatsIngest.Outcome.GiveUp:
          if (status == System.Net.HttpStatusCode.Unauthorized)
            Logger.Info("[TowerStats] refuse (401) : verifier la cle, le secret et l'heure du PC");
          Finish(photo, null, reason);
          return;
      }

      TimeSpan? delay = TowerStatsIngest.RetryDelay(photo.Retry, retryAfter, random);
      if (delay == null)
      {
        Logger.Info($"[TowerStats] '{photo.Id}' : abandon apres {photo.Retry + 1} essais");
        Finish(photo, null, reason);
        return;
      }

      lock (gate)
      {
        // Une photo plus recente du meme fil est arrivee entre-temps : elle la remplace.
        if (pending.ContainsKey(photo.Fil))
          return;

        photo.Retry++;
        photo.NotBefore = DateTime.UtcNow + delay.Value;
        pending[photo.Fil] = photo;
      }
      Logger.Info($"[TowerStats] '{photo.Id}' : nouvel essai dans {(int)delay.Value.TotalSeconds} s");
    }

    /// <summary>Range le resultat, seulement s'il concerne la derniere photo soumise.</summary>
    private static void Finish(Pending photo, TowerStatsIngestResponse response, string failure)
    {
      // Lecture hors verrou : la soiree et le groupe sont deserialises une seule fois ici.
      TowerStatsEndScreenData data = failure == null ? TowerStatsEndScreenData.From(response) : null;
      if (failure == null && data == null)
        failure = "soiree illisible";

      lock (gate)
      {
        if (photo.Number != lastSubmitted)
          return;

        if (response != null)
          lastResponse = response;

        if (failure == null)
        {
          acceptedFor = photo.Expected;
          accepted = data;
          lastError = "";
          state = State.Ready;
        }
        else
        {
          lastError = failure;
          state = State.Failed;
        }
      }
    }

    private class Config
    {
      [JsonPropertyName("url")]
      public string Url { get; set; }

      [JsonPropertyName("keyId")]
      public string KeyId { get; set; }

      [JsonPropertyName("secret")]
      public string Secret { get; set; }
    }
  }
}
