using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les chiffres de l'ecran de fin, deja tries et mis en forme (design v3) :
  /// CE SOIR, DETAILS DU SOIR, CLASSEMENTS, HISTORIQUE. Une page sans donnees est retiree.
  ///
  /// Aucun dessin ici, et aucune dependance au jeu : tests/SignatureCheck verifie
  /// ces calculs. Les textes restent en casse d'origine ; le dessin les passe en
  /// majuscules sans accents.
  /// </summary>
  public class TowerStatsView
  {
    public enum PageKind { Tonight, Details, Rankings, History }

    public List<PageKind> Pages { get; } = new();

    /// <summary>Les joueurs de la soiree, dans l'ordre de l'ecran de fin du jeu.</summary>
    public List<PlayerView> Players { get; } = new();
    public string Subtitle { get; private set; } = "";
    /// <summary>Faux si towerstats n'a pas envoye les stats du groupe.</summary>
    public bool HasSeason { get; private set; }
    public bool HasTotal { get; private set; }
    /// <summary>Les saisons officielles, la plus recente d'abord, puis tous les temps.</summary>
    public List<PeriodView> Periods { get; } = new();
    public HistoryView History { get; private set; }

    public class TitleView
    {
      public string Title;
      public string Text;
    }

    public class Rival
    {
      public string Name;
      public int Count;
    }

    public class PlayerView
    {
      public string Name;
      public int Tonight;
      public bool LeadsTonight;
      public int Season;
      public bool LeadsSeason;
      /// <summary>Victoires du groupe depuis toujours.</summary>
      public int Total;
      public bool LeadsTotal;
      public List<TitleView> Titles = new();
      public int Kills;
      public int Deaths;
      public int SelfKills;
      public string KillDeath;
      public bool KillDeathGood;
      /// <summary>Celui qu'il a le plus tue, et celui qui l'a le plus tue ; null si personne.</summary>
      public Rival Victim;
      public Rival Killer;
    }

    public class PeriodRow
    {
      public int Rank;
      public string Name;
      public int Wins;
      public string Percent;
    }

    public class PeriodView
    {
      public string Label;
      public string Subtitle;
      /// <summary>Du premier au dernier ; a egalite, meme rang.</summary>
      public List<PeriodRow> Rows = new();
    }

    public class HistoryRow
    {
      public string Date;
      /// <summary>Dans l'ordre de <see cref="Players"/>.</summary>
      public List<int> Wins = new();
      public List<bool> Winners = new();
    }

    public class HistoryView
    {
      public List<HistoryRow> Rows = new();
      public bool Truncated;
    }

    /// <summary>Noms courts des titres du site, quand towerstats n'envoie pas le bloc titles.</summary>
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

    /// <summary>Les titres de 8 lettres, en 7 au plus, pour les colonnes etroites (8 joueurs).</summary>
    public static readonly Dictionary<string, string> NarrowTitles = new()
    {
      ["BOURREAU"] = "BOUCHER",
      ["KAMIKAZE"] = "SUICIDE",
      ["COMEBACK"] = "RETOUR",
      ["POULIDOR"] = "SECOND",
      ["PAILLASS"] = "TAPIS",
      ["GRILLADE"] = "GRILLE",
      ["REGULIER"] = "NORMAL",
    };

    /// <param name="order">Les joueurs dans l'ordre de l'ecran du jeu ; un absent passe apres, par nom.</param>
    public static TowerStatsView Build(TowerStatsEndScreenData data, IEnumerable<string> order = null)
    {
      var view = new TowerStatsView();
      TowerStatsEvening evening = data?.Evening;
      if (evening == null)
        return view;

      List<string> places = (order ?? Enumerable.Empty<string>()).ToList();
      int Place(string name)
      {
        int i = places.FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? int.MaxValue : i;
      }

      List<TowerStatsEveningPlayer> players = (evening.Players ?? new()).Where(p => p?.Name != null)
          .GroupBy(p => p.Name).Select(g => g.First())
          .OrderBy(p => Place(p.Name)).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
      if (players.Count == 0)
        return view;

      TowerStatsGroup group = data.Group;
      TowerStatsGroupSeason current = CurrentSeason(group);
      view.HasSeason = current != null;
      view.HasTotal = group?.AllTime != null;
      view.Subtitle = EveningSubtitle(evening, group);

      Dictionary<string, TowerStatsCombat> combat = evening.Details?.Combat ?? new();
      foreach (TowerStatsEveningPlayer p in players)
      {
        combat.TryGetValue(p.Name, out TowerStatsCombat c);
        var row = new PlayerView
        {
          Name = p.Name,
          Tonight = p.Today,
          Season = Wins(current, p.Name),
          Total = Wins(group?.AllTime, p.Name),
          Kills = c?.Kill ?? 0,
          Deaths = c?.Death ?? 0,
          SelfKills = c?.Self ?? 0,
          Titles = Titles(data, p.Name),
          Victim = Best(combat.Where(v => v.Key != p.Name && v.Value?.KillBy != null)
              .Select(v => new Rival { Name = v.Key, Count = v.Value.KillBy.TryGetValue(p.Name, out int n) ? n : 0 })),
          Killer = Best((c?.KillBy ?? new()).Where(k => k.Key != p.Name)
              .Select(k => new Rival { Name = k.Key, Count = k.Value })),
        };
        (row.KillDeath, row.KillDeathGood) = KillDeath(row.Kills, row.Deaths, c != null);
        view.Players.Add(row);
      }

      int bestTonight = view.Players.Max(p => p.Tonight);
      int bestSeason = view.Players.Max(p => p.Season);
      int bestTotal = view.Players.Max(p => p.Total);
      foreach (PlayerView p in view.Players)
      {
        p.LeadsTonight = bestTonight > 0 && p.Tonight == bestTonight;
        p.LeadsSeason = bestSeason > 0 && p.Season == bestSeason;
        p.LeadsTotal = bestTotal > 0 && p.Total == bestTotal;
      }

      view.Pages.Add(PageKind.Tonight);
      if (combat.Count > 0)
        view.Pages.Add(PageKind.Details);

      if (group?.Seasons != null)
      {
        // Les soirees d'avant la Saison 1 ne forment pas une saison : elles ne vont que
        // dans TOUS LES TEMPS et l'HISTORIQUE.
        foreach (TowerStatsGroupSeason season in group.Seasons.Where(s => s != null && !IsPreSeason(s)))
          view.Periods.Add(BuildPeriod(season, season.Label ?? ("Saison " + season.Id), view.Players));
      }
      if (group?.AllTime != null && group.AllTime.Matches > 0)
        view.Periods.Add(BuildPeriod(group.AllTime, "TOUS LES TEMPS", view.Players));
      if (view.Periods.Count > 0)
        view.Pages.Add(PageKind.Rankings);

      if (group?.History != null && group.History.Count > 0)
      {
        view.History = BuildHistory(group, view.Players);
        view.Pages.Add(PageKind.History);
      }

      return view;
    }

    /// <summary>Une "saison 0" (soirees d'avant la S1) : id ou libelle a 0, ou id vide.</summary>
    public static bool IsPreSeason(TowerStatsGroupSeason season)
    {
      string id = (season.Id ?? "").Trim();
      return id == "" || id == "0" || (season.Label ?? "").Trim().EndsWith(" 0", StringComparison.Ordinal);
    }

    private static string EveningSubtitle(TowerStatsEvening evening, TowerStatsGroup group)
    {
      int matches = evening.Details?.MatchCount ?? 0;
      var parts = new List<string> { ShortDate(evening.FormattedDate, evening.Date) };
      if (matches > 0)
        parts.Add(MatchCount(matches));
      parts.Add(evening.GameModeLabel ?? group?.ModeLabel ?? evening.GameMode);
      return string.Join(" - ", parts.Where(h => !string.IsNullOrWhiteSpace(h)));
    }

    private static string MatchCount(int matches) => matches + (matches > 1 ? " MATCHS" : " MATCH");

    /// <summary>
    /// Le bloc titles de towerstats (au moins un titre par joueur). Un serveur plus ancien
    /// ne l'envoie pas : on garde alors les titres du site, pour ceux qui en ont.
    /// </summary>
    private static List<TitleView> Titles(TowerStatsEndScreenData data, string name)
    {
      if (data.Titles != null)
      {
        return data.Titles.TryGetValue(name, out List<TowerStatsTitle> own) && own != null
            ? own.Where(t => !string.IsNullOrWhiteSpace(t?.Title))
                .Select(t => new TitleView { Title = t.Title, Text = t.Text ?? "" }).ToList()
            : new List<TitleView>();
      }

      var titles = new List<TitleView>();
      foreach (TowerStatsAward award in (data.Evening.Details?.Awards ?? new()).Where(a => a != null))
      {
        List<string> holder = (award.Holders ?? new()).FirstOrDefault(h => h != null && h.Count > 0 && h[0] == name);
        if (holder != null)
          titles.Add(new TitleView
          {
            Title = ShortTitle(award.Title),
            Text = (holder.Count > 1 ? holder[1] + " " : "") + "x" + FormatNumber(award.Value),
          });
      }
      return titles.Take(3).ToList();
    }

    private static Rival Best(IEnumerable<Rival> rivals)
    {
      return rivals.Where(r => r.Count > 0).OrderByDescending(r => r.Count)
          .ThenBy(r => r.Name, StringComparer.Ordinal).FirstOrDefault();
    }

    private static PeriodView BuildPeriod(TowerStatsGroupPeriod period, string label, List<PlayerView> players)
    {
      var view = new PeriodView
      {
        Label = label,
        Subtitle = $"{period.Evenings} {(period.Evenings > 1 ? "SOIREES" : "SOIREE")} - {MatchCount(period.Matches)}",
      };
      foreach (string name in players.Select(p => p.Name)
          .OrderByDescending(n => Wins(period, n)).ThenBy(n => n, StringComparer.Ordinal))
      {
        int wins = Wins(period, name);
        PeriodRow above = view.Rows.LastOrDefault();
        view.Rows.Add(new PeriodRow
        {
          Rank = above != null && above.Wins == wins ? above.Rank : view.Rows.Count + 1,
          Name = name,
          Wins = wins,
          Percent = Percent(wins, period.Matches),
        });
      }
      return view;
    }

    private static HistoryView BuildHistory(TowerStatsGroup group, List<PlayerView> players)
    {
      var view = new HistoryView { Truncated = group.HistoryTruncated };
      foreach (TowerStatsHistoryEvening evening in group.History.Where(e => e != null))
      {
        var row = new HistoryRow { Date = ShortDate(null, evening.Date, withYear: true) };
        foreach (PlayerView p in players)
        {
          row.Wins.Add(evening.Wins != null && evening.Wins.TryGetValue(p.Name, out int w) ? w : 0);
          row.Winners.Add(evening.Winners != null && evening.Winners.Contains(p.Name));
        }
        view.Rows.Add(row);
      }
      return view;
    }

    private static TowerStatsGroupSeason CurrentSeason(TowerStatsGroup group)
    {
      if (group?.Seasons == null)
        return null;
      List<TowerStatsGroupSeason> real = group.Seasons.Where(s => s != null && !IsPreSeason(s)).ToList();
      return real.FirstOrDefault(s => s.Id == group.CurrentSeason) ?? real.FirstOrDefault();
    }

    private static int Wins(TowerStatsGroupPeriod period, string name)
    {
      return period?.Players != null && period.Players.TryGetValue(name, out TowerStatsGroupPlayer p) ? p?.Wins ?? 0 : 0;
    }

    /// <summary>Victoires / matchs de la periode, en pourcentage entier ; "-" sans match.</summary>
    public static string Percent(int wins, int matches)
    {
      if (matches <= 0)
        return "-";
      return Math.Round(100.0 * wins / matches, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>Kills / morts avec deux decimales ; "-" sans stats ou sans mort.</summary>
    public static (string Text, bool Good) KillDeath(int kills, int deaths, bool known)
    {
      if (!known || deaths <= 0)
        return ("-", kills > 0);
      double ratio = (double)kills / deaths;
      return (ratio.ToString("0.00", CultureInfo.InvariantCulture), ratio >= 1.0);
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
