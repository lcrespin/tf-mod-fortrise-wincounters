using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les chiffres de l'ecran de fin, deja tries et mis en forme, page par page
  /// (design v2) : CE SOIR, DETAIL DU SOIR, TITRES DU SOIR, une page par saison,
  /// TOUS LES TEMPS, HISTORIQUE. Une page sans donnees est retiree.
  ///
  /// Aucun dessin ici, et aucune dependance au jeu : tests/SignatureCheck verifie
  /// ces calculs (%, K/M, tri, pages retirees). Les textes restent en casse
  /// d'origine ; le dessin les passe en majuscules sans accents.
  /// </summary>
  public class TowerStatsView
  {
    public enum PageKind { Tonight, Detail, Titles, Season, AllTime, History }

    public struct Page
    {
      public PageKind Kind;
      /// <summary>Pour une page Season : l'index dans <see cref="Seasons"/>.</summary>
      public int Index;
    }

    public List<Page> Pages { get; } = new();
    public TonightView Tonight { get; private set; }
    /// <summary>Les saisons officielles, la plus recente d'abord (jamais de saison 0).</summary>
    public List<PeriodView> Seasons { get; } = new();
    public PeriodView AllTime { get; private set; }
    public HistoryView History { get; private set; }

    /// <summary>Les joueurs de la soiree, du meilleur au moins bon ce soir.</summary>
    public List<string> Players { get; } = new();

    public class Entry
    {
      public string Name;
      public int Value;
    }

    /// <summary>Un classement complet : le podium prend les 3 premiers, la suite les autres.</summary>
    public class Ranking
    {
      public string Title;
      public List<Entry> Entries = new();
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
    }

    public class AwardView
    {
      public string Title;
      public string Short;
      /// <summary>Les detenteurs : une egalite donne plusieurs groupes, le bourreau un groupe de 2 noms.</summary>
      public List<List<string>> Holders = new();
      public string Value;
      /// <summary>La valeur seule, quand l'unite ne tient pas.</summary>
      public string Number;
    }

    public class TonightView
    {
      public string Subtitle;
      public Ranking Evening = new();
      /// <summary>La saison en cours ; null sans bloc group.</summary>
      public Ranking Season;
      public List<TonightRow> Rows = new();
      public List<AwardView> Awards = new();
      public bool HasGroupColumns;
    }

    public class PeriodRow
    {
      public string Name;
      public int Wins;
      public string Percent;
      public int EveningsWon;
      public string KillDeath;
      public bool KillDeathGood;
      public int SelfKills;
    }

    public class PeriodView
    {
      public string Label;
      public string Dates;
      public string Summary;
      public string Note;
      public Ranking Ranking = new();
      public List<PeriodRow> Rows = new();
    }

    public class HistoryRow
    {
      public string Date;
      public List<int> Wins = new();
      public HashSet<string> Winners = new();
    }

    public class HistoryView
    {
      /// <summary>L'ordre des colonnes : celui des joueurs de la soiree.</summary>
      public List<string> Columns = new();
      public List<HistoryRow> Rows = new();
      public bool Truncated;
    }

    /// <summary>Noms courts des titres du site, pour la page 1.</summary>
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
          .GroupBy(p => p.Name).Select(g => g.First())
          .OrderByDescending(p => p.Today).ThenBy(p => p.Name, StringComparer.Ordinal))
        view.Players.Add(p.Name);

      view.Tonight = BuildTonight(data, view.Players);
      view.Pages.Add(new Page { Kind = PageKind.Tonight });
      view.Pages.Add(new Page { Kind = PageKind.Detail });
      if (view.Tonight.Awards.Count > 0)
        view.Pages.Add(new Page { Kind = PageKind.Titles });

      if (group?.Seasons != null)
      {
        // Les soirees d'avant la Saison 1 ne forment pas une saison : elles ne vont que
        // dans TOUS LES TEMPS et l'HISTORIQUE.
        foreach (TowerStatsGroupSeason season in group.Seasons.Where(s => s != null && !IsPreSeason(s)))
        {
          view.Pages.Add(new Page { Kind = PageKind.Season, Index = view.Seasons.Count });
          view.Seasons.Add(BuildPeriod(season, season.Label ?? ("Saison " + season.Id),
              ShortDate(null, season.Start, true) + " - " + (string.IsNullOrEmpty(season.End) ? "EN COURS" : ShortDate(null, season.End, true)),
              view.Players));
        }
      }

      if (group?.AllTime != null && group.AllTime.Matches > 0)
      {
        TowerStatsGroupPeriod all = group.AllTime;
        view.AllTime = BuildPeriod(all, "TOUS LES TEMPS",
            "DEPUIS LE " + ShortDate(null, all.FirstEvening, true), view.Players);
        view.Pages.Add(new Page { Kind = PageKind.AllTime });
      }

      if (group?.History != null && group.History.Count > 0)
      {
        view.History = BuildHistory(group, view.Players);
        view.Pages.Add(new Page { Kind = PageKind.History });
      }

      return view;
    }

    /// <summary>Une "saison 0" (soirees d'avant la S1) : id ou libelle a 0, ou id vide.</summary>
    public static bool IsPreSeason(TowerStatsGroupSeason season)
    {
      string id = (season.Id ?? "").Trim();
      return id == "" || id == "0" || (season.Label ?? "").Trim().EndsWith(" 0", StringComparison.Ordinal);
    }

    private static TonightView BuildTonight(TowerStatsEndScreenData data, List<string> players)
    {
      TowerStatsEvening evening = data.Evening;
      TowerStatsGroup group = data.Group;
      var tonight = new TonightView();

      int matches = evening.Details?.MatchCount ?? 0;
      var parts = new List<string> { ShortDate(evening.FormattedDate, evening.Date) };
      if (matches > 0)
        parts.Add(matches + (matches > 1 ? " MATCHS" : " MATCH"));
      parts.Add(evening.GameModeLabel ?? group?.ModeLabel ?? evening.GameMode);
      tonight.Subtitle = string.Join(" - ", parts.Where(h => !string.IsNullOrWhiteSpace(h)));

      Dictionary<string, int> todays = (evening.Players ?? new())
          .Where(p => p?.Name != null)
          .GroupBy(p => p.Name)
          .ToDictionary(g => g.Key, g => g.First().Today);

      tonight.Evening = MakeRanking("VICTOIRES DU SOIR", players, n => todays.TryGetValue(n, out int v) ? v : 0);

      TowerStatsGroupSeason current = CurrentSeason(group);
      TowerStatsGroupPeriod allTime = group?.AllTime;
      tonight.HasGroupColumns = current != null || allTime != null;

      if (current != null)
        tonight.Season = MakeRanking(data.Season?.Label ?? current.Label ?? "SAISON", players, n => Wins(current, n));

      Dictionary<string, TowerStatsCombat> combat = evening.Details?.Combat ?? new();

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
        tonight.Rows.Add(row);
      }

      foreach (TowerStatsAward award in (evening.Details?.Awards ?? new()).Where(a => a != null))
      {
        List<List<string>> holders = (award.Holders ?? new())
            .Where(h => h != null && h.Count > 0 && h.All(n => n != null))
            .ToList();
        if (holders.Count == 0)
          continue;
        tonight.Awards.Add(new AwardView
        {
          Title = award.Title ?? "",
          Short = ShortTitle(award.Title),
          Holders = holders,
          Number = FormatNumber(award.Value),
          Value = (FormatNumber(award.Value) + " " + (award.Unit ?? "")).Trim(),
        });
      }

      return tonight;
    }

    private static PeriodView BuildPeriod(TowerStatsGroupPeriod period, string label, string dates, List<string> players)
    {
      var view = new PeriodView
      {
        Label = label,
        Dates = dates,
        Summary = $"{period.Evenings} {(period.Evenings > 1 ? "SOIREES" : "SOIREE")} - {period.Matches} {(period.Matches > 1 ? "MATCHS" : "MATCH")}",
      };

      if (period.DetailedMatches.HasValue && period.DetailedMatches.Value < period.Matches)
        view.Note = $"K/M ET AUTO SUR {period.DetailedMatches.Value} MATCHS";

      view.Ranking = MakeRanking(label, players, n => Wins(period, n));

      foreach (TowerStatsView.Entry e in view.Ranking.Entries)
      {
        TowerStatsGroupPlayer p = Player(period, e.Name);
        var row = new PeriodRow
        {
          Name = e.Name,
          Wins = p?.Wins ?? 0,
          Percent = Percent(p?.Wins ?? 0, period.Matches),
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
      var view = new HistoryView { Truncated = group.HistoryTruncated, Columns = players.ToList() };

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
      if (group?.Seasons == null)
        return null;
      List<TowerStatsGroupSeason> real = group.Seasons.Where(s => s != null && !IsPreSeason(s)).ToList();
      return real.FirstOrDefault(s => s.Id == group.CurrentSeason) ?? real.FirstOrDefault();
    }

    private static TowerStatsGroupPlayer Player(TowerStatsGroupPeriod period, string name)
    {
      return period?.Players != null && period.Players.TryGetValue(name, out TowerStatsGroupPlayer p) ? p : null;
    }

    private static int Wins(TowerStatsGroupPeriod period, string name)
    {
      return Player(period, name)?.Wins ?? 0;
    }

    /// <summary>Valeur decroissante, puis nom : le tri du site.</summary>
    private static Ranking MakeRanking(string title, List<string> players, Func<string, int> value)
    {
      return new Ranking
      {
        Title = title,
        Entries = players.OrderByDescending(value).ThenBy(n => n, StringComparer.Ordinal)
            .Select(n => new Entry { Name = n, Value = value(n) }).ToList(),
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

    /// <summary>Lettres que la decomposition Unicode ne ramene pas a une lettre simple.</summary>
    private static readonly Dictionary<char, string> Ligatures = new()
    {
      ['Œ'] = "OE", ['œ'] = "OE", ['Æ'] = "AE", ['æ'] = "AE", ['ß'] = "SS",
      ['’'] = "'", ['‘'] = "'", ['«'] = "\"", ['»'] = "\"", ['→'] = ">",
      ['–'] = "-", ['—'] = "-", ['…'] = "...", [' '] = " ",
    };

    /// <summary>
    /// Majuscules sans accents, pour la police du jeu : "Meilleure série" donne
    /// "MEILLEURE SERIE", "d'affilée" "D'AFFILEE" ; e, e, e, a, c... donnent E, E, E, A, C.
    /// Ne retire pas les caracteres absents de la police : c'est le role du dessin.
    /// </summary>
    public static string StripAccents(string text)
    {
      if (string.IsNullOrEmpty(text))
        return "";

      var mapped = new System.Text.StringBuilder(text.Length);
      foreach (char c in text)
        mapped.Append(Ligatures.TryGetValue(c, out string s) ? s : c.ToString());

      string decomposed = mapped.ToString().Normalize(System.Text.NormalizationForm.FormD);
      var kept = new System.Text.StringBuilder(decomposed.Length);
      foreach (char c in decomposed)
      {
        if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
          kept.Append(c);
      }
      return kept.ToString().Normalize(System.Text.NormalizationForm.FormC).ToUpperInvariant();
    }

    public static string FormatNumber(double value)
    {
      return Math.Abs(value % 1) < 0.0001
          ? ((long)value).ToString(CultureInfo.InvariantCulture)
          : value.ToString("0.#", CultureInfo.InvariantCulture);
    }
  }
}
