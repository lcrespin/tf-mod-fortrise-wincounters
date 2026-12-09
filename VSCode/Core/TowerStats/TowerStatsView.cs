using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les chiffres de l'ecran de fin, deja tries et mis en forme, page par page.
  ///
  /// Aucun dessin ici, et aucune dependance au jeu : tests/SignatureCheck verifie
  /// ces calculs (%, K/M, tri, pages retirees). Les textes restent en casse
  /// d'origine ; le dessin les passe en majuscules sans accents.
  /// </summary>
  public class TowerStatsView
  {
    public enum PageKind { Tonight, Seasons, History }

    public List<PageKind> Pages { get; } = new();
    public TonightView Tonight { get; private set; }
    public List<SeasonView> Seasons { get; } = new();
    public HistoryView History { get; private set; }

    /// <summary>Les joueurs de la soiree, du meilleur au moins bon ce soir.</summary>
    public List<string> Players { get; } = new();

    public class Entry
    {
      public string Name;
      public int Value;
    }

    public class Podium
    {
      public string Title;
      public List<Entry> Top = new();
    }

    public class TonightRow
    {
      public string Name;
      public int Tonight;
      public int Kills;
      public int Deaths;
      public string KillDeath;
      public bool KillDeathGood;
      public string SeasonWins;
      public string SeasonPercent;
      public string TotalWins;
      public string TotalPercent;
      public string Titles;
    }

    public class AwardView
    {
      public string Title;
      public string Short;
      /// <summary>Le joueur dont on montre l'avatar (premier detenteur).</summary>
      public string Holder;
      public string Holders;
      public string Value;
    }

    public class TonightView
    {
      public string Header;
      public List<Podium> Podiums = new();
      public List<TonightRow> Rows = new();
      public List<AwardView> Awards = new();
      public bool HasGroupColumns;
    }

    public class SeasonRow
    {
      public string Name;
      public int Wins;
      public string Percent;
      public int EveningsWon;
      public string KillDeath;
      public bool KillDeathGood;
      public int SelfKills;
    }

    public class SeasonView
    {
      public string Label;
      public string Dates;
      public string Summary;
      public string Note;
      public Podium Podium = new();
      public List<SeasonRow> Rows = new();
    }

    public class HistoryRow
    {
      public string Date;
      public List<int> Wins = new();
      public HashSet<string> Winners = new();
    }

    public class HistoryView
    {
      public List<Entry> EveningsWon = new();
      /// <summary>L'ordre des colonnes : du plus de soirees gagnees au moins.</summary>
      public List<string> Columns = new();
      public List<HistoryRow> Rows = new();
      public bool Truncated;
    }

    /// <summary>Noms courts des titres du site, pour la colonne TITRES.</summary>
    private static readonly Dictionary<string, string> ShortTitles = new(StringComparer.OrdinalIgnoreCase)
    {
      ["Meilleur tueur"] = "TUEUR",
      ["Meilleure série"] = "SERIE",
      ["Meilleure serie"] = "SERIE",
      ["Bourreau"] = "BOURREAU",
      ["Kamikaze"] = "KAMIKAZE",
      ["Clutch"] = "CLUTCH",
      ["Comeback"] = "COMEBACK",
    };

    public static TowerStatsView Build(TowerStatsEndScreenData data)
    {
      var view = new TowerStatsView();
      if (data?.Evening == null)
        return view;

      TowerStatsEvening evening = data.Evening;
      TowerStatsGroup group = data.Group;

      foreach (TowerStatsEveningPlayer p in (evening.Players ?? new()).Where(p => p?.Name != null)
          .OrderByDescending(p => p.Today).ThenBy(p => p.Name, StringComparer.Ordinal))
        view.Players.Add(p.Name);

      view.Tonight = BuildTonight(data, view.Players);
      view.Pages.Add(PageKind.Tonight);

      if (group?.Seasons != null)
      {
        foreach (TowerStatsGroupSeason season in group.Seasons.Where(s => s != null))
          view.Seasons.Add(BuildSeason(season, view.Players));
      }
      if (view.Seasons.Count > 0)
        view.Pages.Add(PageKind.Seasons);

      if (group?.History != null && group.History.Count > 0)
      {
        view.History = BuildHistory(group, view.Players);
        view.Pages.Add(PageKind.History);
      }

      return view;
    }

    private static TonightView BuildTonight(TowerStatsEndScreenData data, List<string> players)
    {
      TowerStatsEvening evening = data.Evening;
      TowerStatsGroup group = data.Group;
      var tonight = new TonightView();

      int matches = evening.Details?.MatchCount ?? 0;
      var header = new List<string> { "CE SOIR", ShortDate(evening.FormattedDate, evening.Date) };
      if (matches > 0)
        header.Add(matches + (matches > 1 ? " MATCHS" : " MATCH"));
      header.Add(evening.GameModeLabel ?? group?.ModeLabel ?? evening.GameMode);
      tonight.Header = string.Join(" - ", header.Where(h => !string.IsNullOrWhiteSpace(h)));

      Dictionary<string, int> todays = (evening.Players ?? new())
          .Where(p => p?.Name != null)
          .GroupBy(p => p.Name)
          .ToDictionary(g => g.Key, g => g.First().Today);

      tonight.Podiums.Add(MakePodium("CE SOIR", players, n => todays.TryGetValue(n, out int v) ? v : 0));

      TowerStatsGroupSeason current = CurrentSeason(group);
      TowerStatsGroupPeriod allTime = group?.AllTime;
      tonight.HasGroupColumns = current != null || allTime != null;

      if (current != null)
      {
        string title = data.Season?.Label ?? current.Label ?? "SAISON";
        tonight.Podiums.Add(MakePodium(title, players, n => Wins(current, n)));
      }
      if (allTime != null)
        tonight.Podiums.Add(MakePodium("TOUS LES TEMPS", players, n => Wins(allTime, n)));

      Dictionary<string, TowerStatsCombat> combat = evening.Details?.Combat ?? new();
      List<TowerStatsAward> awards = evening.Details?.Awards ?? new();

      foreach (string name in players)
      {
        combat.TryGetValue(name, out TowerStatsCombat c);
        var row = new TonightRow
        {
          Name = name,
          Tonight = todays.TryGetValue(name, out int t) ? t : 0,
          Kills = c?.Kill ?? 0,
          Deaths = c?.Death ?? 0,
        };
        (row.KillDeath, row.KillDeathGood) = KillDeath(c?.Kill ?? 0, c?.Death ?? 0, c != null);

        row.SeasonWins = current != null ? Wins(current, name).ToString(CultureInfo.InvariantCulture) : "";
        row.SeasonPercent = current != null ? Percent(Wins(current, name), current.Matches) : "";
        row.TotalWins = allTime != null ? Wins(allTime, name).ToString(CultureInfo.InvariantCulture) : "";
        row.TotalPercent = allTime != null ? Percent(Wins(allTime, name), allTime.Matches) : "";

        row.Titles = string.Join(" ", awards
            .Where(a => a?.Holders != null && a.Holders.Any(h => h != null && h.Count > 0 && h[0] == name))
            .Select(a => ShortTitle(a.Title)));

        tonight.Rows.Add(row);
      }

      foreach (TowerStatsAward award in awards.Where(a => a != null))
      {
        List<List<string>> holders = award.Holders ?? new();
        tonight.Awards.Add(new AwardView
        {
          Title = award.Title ?? "",
          Short = ShortTitle(award.Title),
          Holder = holders.FirstOrDefault(h => h != null && h.Count > 0)?[0],
          Holders = string.Join(", ", holders.Where(h => h != null).Select(h => string.Join(" > ", h))),
          Value = (FormatNumber(award.Value) + " " + (award.Unit ?? "")).Trim(),
        });
      }

      return tonight;
    }

    private static SeasonView BuildSeason(TowerStatsGroupSeason season, List<string> players)
    {
      var view = new SeasonView
      {
        Label = season.Label ?? ("SAISON " + season.Id),
        Dates = ShortDate(null, season.Start) + " - " + (string.IsNullOrEmpty(season.End) ? "EN COURS" : ShortDate(null, season.End)),
        Summary = $"{season.Evenings} {(season.Evenings > 1 ? "SOIREES" : "SOIREE")} - {season.Matches} {(season.Matches > 1 ? "MATCHS" : "MATCH")}",
      };

      if (season.DetailedMatches.HasValue && season.DetailedMatches.Value < season.Matches)
        view.Note = $"K/M SUR {season.DetailedMatches.Value} MATCHS";

      view.Podium = MakePodium(view.Label, players, n => Wins(season, n));

      foreach (string name in Sorted(players, n => Wins(season, n)))
      {
        TowerStatsGroupPlayer p = Player(season, name);
        var row = new SeasonRow
        {
          Name = name,
          Wins = p?.Wins ?? 0,
          Percent = Percent(p?.Wins ?? 0, season.Matches),
          EveningsWon = p?.EveningsWon ?? 0,
          SelfKills = p?.SelfKills ?? 0,
        };
        (row.KillDeath, row.KillDeathGood) = KillDeath(p?.Kills ?? 0, p?.Deaths ?? 0, p != null);
        view.Rows.Add(row);
      }

      return view;
    }

    private static HistoryView BuildHistory(TowerStatsGroup group, List<string> players)
    {
      var view = new HistoryView { Truncated = group.HistoryTruncated };
      Func<string, int> won = n => Player(group.AllTime, n)?.EveningsWon ?? 0;

      view.Columns = Sorted(players, won);
      view.EveningsWon = view.Columns.Select(n => new Entry { Name = n, Value = won(n) }).ToList();

      foreach (TowerStatsHistoryEvening evening in group.History.Where(e => e != null))
      {
        var row = new HistoryRow
        {
          Date = ShortDate(null, evening.Date, withYear: true),
          Winners = new HashSet<string>(evening.Winners ?? new List<string>()),
        };
        foreach (string name in view.Columns)
          row.Wins.Add(evening.Wins != null && evening.Wins.TryGetValue(name, out int w) ? w : 0);
        view.Rows.Add(row);
      }

      return view;
    }

    // ------------------------------------------------------------------

    private static TowerStatsGroupSeason CurrentSeason(TowerStatsGroup group)
    {
      if (group?.Seasons == null || group.Seasons.Count == 0)
        return null;
      return group.Seasons.FirstOrDefault(s => s != null && s.Id == group.CurrentSeason) ?? group.Seasons[0];
    }

    private static TowerStatsGroupPlayer Player(TowerStatsGroupPeriod period, string name)
    {
      return period?.Players != null && period.Players.TryGetValue(name, out TowerStatsGroupPlayer p) ? p : null;
    }

    private static int Wins(TowerStatsGroupPeriod period, string name)
    {
      return Player(period, name)?.Wins ?? 0;
    }

    /// <summary>Victoires decroissantes, puis nom : le tri du site.</summary>
    private static List<string> Sorted(List<string> players, Func<string, int> value)
    {
      return players.OrderByDescending(value).ThenBy(n => n, StringComparer.Ordinal).ToList();
    }

    private static Podium MakePodium(string title, List<string> players, Func<string, int> value)
    {
      return new Podium
      {
        Title = title,
        Top = Sorted(players, value).Take(3).Select(n => new Entry { Name = n, Value = value(n) }).ToList(),
      };
    }

    /// <summary>Victoires / matchs de la periode, en pourcentage entier ; "-" sans match.</summary>
    public static string Percent(int wins, int matches)
    {
      if (matches <= 0)
        return "-";
      return Math.Round(100.0 * wins / matches, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>Kills / morts avec une decimale ; "-" sans stats ou sans mort.</summary>
    public static (string Text, bool Good) KillDeath(int kills, int deaths, bool known)
    {
      if (!known || deaths <= 0)
        return ("-", kills > 0);
      double ratio = (double)kills / deaths;
      return (ratio.ToString("0.0", CultureInfo.InvariantCulture), ratio >= 1.0);
    }

    public static string ShortTitle(string title)
    {
      if (string.IsNullOrWhiteSpace(title))
        return "";
      if (ShortTitles.TryGetValue(title.Trim(), out string known))
        return known;
      string[] words = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
      return words[words.Length - 1].ToUpperInvariant();
    }

    /// <summary>"dd/mm" (ou "dd/mm/yy") depuis "dd/mm/yyyy" ou "yyyy-mm-dd".</summary>
    public static string ShortDate(string formatted, string iso, bool withYear = false)
    {
      if (!string.IsNullOrEmpty(iso) && iso.Length >= 10 && iso[4] == '-')
      {
        string d = iso.Substring(8, 2) + "/" + iso.Substring(5, 2);
        return withYear ? d + "/" + iso.Substring(2, 2) : d;
      }
      if (!string.IsNullOrEmpty(formatted) && formatted.Length >= 10 && formatted[2] == '/')
        return withYear ? formatted.Substring(0, 6) + formatted.Substring(8, 2) : formatted.Substring(0, 5);
      return formatted ?? iso ?? "";
    }

    public static string FormatNumber(double value)
    {
      return Math.Abs(value % 1) < 0.0001
          ? ((long)value).ToString(CultureInfo.InvariantCulture)
          : value.ToString("0.#", CultureInfo.InvariantCulture);
    }
  }
}
