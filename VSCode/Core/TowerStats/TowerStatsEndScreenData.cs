using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Ce que l'ecran de fin affiche, lu dans la reponse 200 de towerstats : la soiree
  /// (<c>evening</c>), la saison en cours (<c>season</c>) et les stats du groupe
  /// (<c>group</c>, meme groupe exact et meme mode que la soiree).
  ///
  /// Lecture tolerante : un champ absent vaut null ou zero, un champ inconnu est
  /// ignore. Ne depend ni de FortRise ni du jeu (teste par tests/SignatureCheck).
  /// </summary>
  public class TowerStatsEndScreenData
  {
    public TowerStatsEvening Evening { get; set; }
    public TowerStatsGroup Group { get; set; }
    public TowerStatsSeason Season { get; set; }
    public int MatchNumber { get; set; }
    /// <summary>Les titres du soir par joueur ; null si le serveur ne les envoie pas encore.</summary>
    public Dictionary<string, List<TowerStatsTitle>> Titles { get; set; }
    public List<TowerStatsTickerItem> Ticker { get; set; }

    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
      NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Rend null si la reponse ne porte pas de soiree lisible.</summary>
    public static TowerStatsEndScreenData From(TowerStatsIngestResponse response)
    {
      if (response == null || !response.HasEvening)
        return null;

      try
      {
        var data = new TowerStatsEndScreenData
        {
          Evening = response.Evening.Value.Deserialize<TowerStatsEvening>(Options),
          Season = response.Season,
          MatchNumber = response.MatchNumber ?? 0,
        };

        if (response.Group.HasValue && response.Group.Value.ValueKind == JsonValueKind.Object)
          data.Group = response.Group.Value.Deserialize<TowerStatsGroup>(Options);

        if (response.Titles.HasValue && response.Titles.Value.ValueKind == JsonValueKind.Object)
          data.Titles = response.Titles.Value.Deserialize<Dictionary<string, List<TowerStatsTitle>>>(Options);

        if (response.Ticker.HasValue && response.Ticker.Value.ValueKind == JsonValueKind.Array)
          data.Ticker = response.Ticker.Value.Deserialize<List<TowerStatsTickerItem>>(Options);

        return data.Evening == null ? null : data;
      }
      catch (JsonException)
      {
        return null;
      }
    }

    /// <summary>Lit directement une reponse JSON complete (exemple de l'apercu, tests).</summary>
    public static TowerStatsEndScreenData FromJson(string json)
    {
      return From(TowerStatsIngest.ParseResponse(json));
    }
  }

  public class TowerStatsEvening
  {
    [JsonPropertyName("id")] public string Id { get; set; }
    [JsonPropertyName("date")] public string Date { get; set; }
    [JsonPropertyName("formatted_date")] public string FormattedDate { get; set; }
    [JsonPropertyName("game_mode")] public string GameMode { get; set; }
    [JsonPropertyName("game_mode_label")] public string GameModeLabel { get; set; }
    [JsonPropertyName("players")] public List<TowerStatsEveningPlayer> Players { get; set; } = new();
    [JsonPropertyName("details")] public TowerStatsEveningDetails Details { get; set; } = new();
  }

  public class TowerStatsEveningPlayer
  {
    [JsonPropertyName("name")] public string Name { get; set; }
    [JsonPropertyName("rank")] public int Rank { get; set; }
    /// <summary>Victoires de la soiree.</summary>
    [JsonPropertyName("today")] public int Today { get; set; }
  }

  public class TowerStatsEveningDetails
  {
    [JsonPropertyName("match_count")] public int MatchCount { get; set; }
    [JsonPropertyName("combat")] public Dictionary<string, TowerStatsCombat> Combat { get; set; } = new();
    [JsonPropertyName("awards")] public List<TowerStatsAward> Awards { get; set; } = new();
  }

  public class TowerStatsCombat
  {
    [JsonPropertyName("kill")] public int Kill { get; set; }
    [JsonPropertyName("death")] public int Death { get; set; }
    [JsonPropertyName("self")] public int Self { get; set; }
    /// <summary>Morts de ce joueur, par tueur.</summary>
    [JsonPropertyName("killBy")] public Dictionary<string, int> KillBy { get; set; } = new();
  }

  /// <summary>Une phrase du bandeau : <see cref="Player"/> vaut null pour une phrase sans nom.</summary>
  public class TowerStatsTickerItem
  {
    [JsonPropertyName("player")] public string Player { get; set; }
    [JsonPropertyName("text")] public string Text { get; set; }
  }

  /// <summary>Un titre pret a afficher : "BOURREAU" et "ERIC x41".</summary>
  public class TowerStatsTitle
  {
    [JsonPropertyName("title")] public string Title { get; set; }
    [JsonPropertyName("text")] public string Text { get; set; }
  }

  /// <summary>
  /// Un titre de la soiree. <see cref="Holders"/> est une liste de GROUPES :
  /// <c>[["DAVID"],["LOUIS"]]</c> est une egalite, <c>[["LOUIS","DAVID"]]</c> un seul
  /// detenteur fait de deux noms (le bourreau et sa cible).
  /// </summary>
  public class TowerStatsAward
  {
    [JsonPropertyName("title")] public string Title { get; set; }
    [JsonPropertyName("holders")] public List<List<string>> Holders { get; set; } = new();
    [JsonPropertyName("value")] public double Value { get; set; }
    [JsonPropertyName("unit")] public string Unit { get; set; }
  }

  public class TowerStatsGroup
  {
    [JsonPropertyName("id")] public string Id { get; set; }
    [JsonPropertyName("mode")] public string Mode { get; set; }
    [JsonPropertyName("mode_label")] public string ModeLabel { get; set; }
    [JsonPropertyName("players")] public List<string> Players { get; set; } = new();
    [JsonPropertyName("current_season")] public string CurrentSeason { get; set; }
    [JsonPropertyName("seasons")] public List<TowerStatsGroupSeason> Seasons { get; set; } = new();
    [JsonPropertyName("all_time")] public TowerStatsGroupPeriod AllTime { get; set; }
    [JsonPropertyName("history")] public List<TowerStatsHistoryEvening> History { get; set; } = new();
    [JsonPropertyName("history_truncated")] public bool HistoryTruncated { get; set; }
  }

  public class TowerStatsGroupPeriod
  {
    [JsonPropertyName("first_evening")] public string FirstEvening { get; set; }
    [JsonPropertyName("last_evening")] public string LastEvening { get; set; }
    [JsonPropertyName("evenings")] public int Evenings { get; set; }
    [JsonPropertyName("matches")] public int Matches { get; set; }
    /// <summary>Matchs avec stats detaillees : K/M et AUTO ne portent que sur eux.</summary>
    [JsonPropertyName("detailed_matches")] public int? DetailedMatches { get; set; }
    [JsonPropertyName("players")] public Dictionary<string, TowerStatsGroupPlayer> Players { get; set; } = new();
  }

  public class TowerStatsGroupSeason : TowerStatsGroupPeriod
  {
    [JsonPropertyName("id")] public string Id { get; set; }
    [JsonPropertyName("label")] public string Label { get; set; }
    [JsonPropertyName("start")] public string Start { get; set; }
    [JsonPropertyName("end")] public string End { get; set; }
  }

  public class TowerStatsGroupPlayer
  {
    [JsonPropertyName("wins")] public int Wins { get; set; }
    [JsonPropertyName("evenings_won")] public int EveningsWon { get; set; }
    [JsonPropertyName("kills")] public int Kills { get; set; }
    [JsonPropertyName("deaths")] public int Deaths { get; set; }
    [JsonPropertyName("self_kills")] public int SelfKills { get; set; }
  }

  public class TowerStatsHistoryEvening
  {
    [JsonPropertyName("date")] public string Date { get; set; }
    [JsonPropertyName("matches")] public int Matches { get; set; }
    [JsonPropertyName("wins")] public Dictionary<string, int> Wins { get; set; } = new();
    [JsonPropertyName("winners")] public List<string> Winners { get; set; } = new();
  }
}
