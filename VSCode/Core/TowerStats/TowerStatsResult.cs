using System;
using System.Text.Json;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// La photo qu'on attend : equipe (cle du mod), jour, et nombre de matchs qu'elle contient.
  /// </summary>
  public sealed class TowerStatsExpected
  {
    public string Id { get; }
    public string Date { get; }
    public int Matches { get; }

    public TowerStatsExpected(string id, string date, int matches)
    {
      Id = id ?? "";
      Date = date ?? "";
      Matches = matches;
    }

    public bool SameAs(TowerStatsExpected other)
    {
      return other != null && other.Id == Id && other.Date == Date && other.Matches == Matches;
    }

    /// <summary>Nombre d'elements de matchsResults dans la chaine value envoyee ; -1 si illisible.</summary>
    public static int CountMatches(string value)
    {
      try
      {
        using JsonDocument doc = JsonDocument.Parse(value);
        return doc.RootElement.TryGetProperty("matchsResults", out JsonElement list) && list.ValueKind == JsonValueKind.Array
            ? list.GetArrayLength()
            : 0;
      }
      catch (JsonException)
      {
        return -1;
      }
    }

    public override string ToString() => $"{Id} {Date} {Matches} match(s)";
  }

  /// <summary>
  /// La regle stricte : l'ecran de fin ne montre une reponse que si elle concerne
  /// exactement la photo envoyee pour ce match.
  ///
  /// Le seul <c>reason</c> ne suffit pas : renvoyer une photo deja recue repond
  /// <c>duplicate</c> avec la soiree ACTUELLE, qui peut compter plus de matchs.
  /// L'echo <c>snapshot</c> et <c>match_number</c> tranchent.
  /// </summary>
  public static class TowerStatsResult
  {
    /// <summary>Rend null si la reponse convient, sinon la raison du refus.</summary>
    public static string Check(TowerStatsExpected expected, TowerStatsIngestResponse response)
    {
      if (expected == null)
        return "pas de photo attendue";
      if (response == null)
        return "pas de reponse";
      if (!response.Ok)
        return "refus : " + (response.Reason ?? "?");
      if (response.Reason != "stored" && response.Reason != "duplicate")
        return "photo depassee (" + (response.Reason ?? "?") + ")";
      if (!response.HasEvening)
        return "pas de soiree";

      TowerStatsSnapshotEcho echo = response.Snapshot;
      if (echo == null)
        return "pas d'echo snapshot";
      if (echo.Id != expected.Id || echo.Date != expected.Date || echo.Matches != expected.Matches)
        return $"echo different ({echo.Id} {echo.Date} {echo.Matches})";
      if (response.MatchNumber != expected.Matches)
        return $"match_number {response.MatchNumber} au lieu de {expected.Matches}";

      return null;
    }
  }
}
