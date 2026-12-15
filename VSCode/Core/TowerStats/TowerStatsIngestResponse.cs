using System.Text.Json;
using System.Text.Json.Serialization;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// La reponse de towerstats a un envoi (contrat d'ingestion, section 6).
  ///
  /// 200 : <c>{"ok":true,"reason":"stored|duplicate|superseded","match_number":3,"evening":{...},"season":{...}}</c>.
  /// Echec : <c>{"ok":false,"reason":"...","detail":"..."}</c>.
  ///
  /// <see cref="Evening"/> reste du JSON brut : c'est la soiree telle que le site la
  /// calcule, que le panneau mettra en forme. Elle peut valoir null meme en 200,
  /// quand le serveur n'a pas retrouve la soiree.
  /// </summary>
  public class TowerStatsIngestResponse
  {
    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("reason")]
    public string Reason { get; set; }

    [JsonPropertyName("detail")]
    public string Detail { get; set; }

    [JsonPropertyName("match_number")]
    public int? MatchNumber { get; set; }

    [JsonPropertyName("evening")]
    public JsonElement? Evening { get; set; }

    [JsonPropertyName("season")]
    public TowerStatsSeason Season { get; set; }

    /// <summary>Echo de la photo recue : sert a verifier que la reponse est bien celle du match.</summary>
    [JsonPropertyName("snapshot")]
    public TowerStatsSnapshotEcho Snapshot { get; set; }

    /// <summary>Stats du groupe exact de la soiree, dans son mode (voir TowerStatsEndScreenData).</summary>
    [JsonPropertyName("group")]
    public JsonElement? Group { get; set; }

    /// <summary>Titres du soir par joueur (absent des serveurs plus anciens).</summary>
    [JsonPropertyName("titles")]
    public JsonElement? Titles { get; set; }
    /// <summary>Le bandeau qui defile : une phrase par joueur, parfois une sans nom (absent des serveurs plus anciens).</summary>
    [JsonPropertyName("ticker")]
    public JsonElement? Ticker { get; set; }

    /// <summary>Vrai si la reponse porte une soiree a afficher.</summary>
    [JsonIgnore]
    public bool HasEvening => Evening.HasValue && Evening.Value.ValueKind == JsonValueKind.Object;
  }

  public class TowerStatsSnapshotEcho
  {
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("date")]
    public string Date { get; set; }

    [JsonPropertyName("matches")]
    public int Matches { get; set; }
  }

  public class TowerStatsSeason
  {
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("label")]
    public string Label { get; set; }
  }
}
