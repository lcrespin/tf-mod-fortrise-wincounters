using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;
using static TFModFortRiseWinCounters.TowerStatsDrawing;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les 4 pages de l'ecran de fin (design v3) : CE SOIR, DETAILS DU SOIR, CLASSEMENTS,
  /// HISTORIQUE.
  ///
  /// Comme dans l'ecran du jeu, un joueur = une colonne, toujours a la meme place ;
  /// seuls les classements sont tries, en marches. Le nom et le haut de la colonne sont
  /// dans la couleur de l'archer.
  ///
  /// Gauche et droite changent de page ; haut et bas changent de saison (classements)
  /// ou font defiler (historique). CONFIRMER et RETOUR restent au jeu.
  /// </summary>
  public class TowerStatsPages
  {
    private const float Line = 9f;
    private const float AvatarSize = 25f;
    private const float HeaderHeight = 13f;
    private const float HelpHeight = 9f;
    /// <summary>La colonne des libelles des pages en tableau.</summary>
    private const float LabelWidth = 56f;

    /// <summary>Largeur de colonne a partir de laquelle SAISON et TOTAL tiennent cote a cote.</summary>
    private const float SideBySide = 72f;

    private static readonly Color Panel = new Color(16, 12, 30) * 0.94f;
    private static readonly Color Frame = new Color(120, 100, 160);
    private static readonly Color Dim = new Color(166, 157, 189);
    private static readonly Color Column = Color.White * 0.05f;
    private static readonly Color Leader = new Color(230, 180, 40) * 0.2f;
    private static readonly Color Step = new Color(70, 58, 105);
    private static readonly Color[] Medals = { Gold, Silver, Bronze };

    private readonly TowerStatsView view;
    private readonly TowerStatsAvatars avatars;

    private int page;
    private int period;
    private int scroll;
    private int maxScroll;

    public TowerStatsPages(TowerStatsView view, TowerStatsAvatars avatars)
    {
      this.view = view;
      this.avatars = avatars;
    }

    private TowerStatsView.PageKind Current => view.Pages[page];

    // ------------------------------------------------------------------ navigation

    public void HandleInput()
    {
      if (view.Pages.Count == 0)
        return;

      if (MenuInput.Right && page < view.Pages.Count - 1)
        Go(page + 1);
      else if (MenuInput.Left && page > 0)
        Go(page - 1);
      else if (Current == TowerStatsView.PageKind.Rankings)
      {
        if (MenuInput.Down && period < view.Periods.Count - 1)
          SetPeriod(period + 1);
        else if (MenuInput.Up && period > 0)
          SetPeriod(period - 1);
      }
      else if (Current == TowerStatsView.PageKind.History)
      {
        if (MenuInput.Down && scroll < maxScroll)
          scroll++;
        else if (MenuInput.Up && scroll > 0)
          scroll--;
      }
    }

    private void Go(int next)
    {
      page = next;
      Sounds.ui_move1.Play(160f, 1f);
    }

    private void SetPeriod(int next)
    {
      period = next;
      Sounds.ui_move1.Play(160f, 1f);
    }

    // ------------------------------------------------------------------ cadre et en-tete

    private struct Box
    {
      public float X, Y, Width, Height;
      public Box(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
      public float Right => X + Width;
      public float Bottom => Y + Height;
    }

    public void Render(Rectangle area)
    {
      if (view.Pages.Count == 0)
        return;

      Draw.Rect(area.X, area.Y, area.Width, area.Height, Panel);
      Draw.HollowRect(area.X, area.Y, area.Width, area.Height, Frame);

      (string title, string subtitle, string help) = Texts();
      float left = area.X + 5f;
      float right = area.Right - 5f;
      float y = area.Y + 7f;
      string pager = $"{page + 1}/{view.Pages.Count}";
      title = ForFont(title);
      Left(title, left, y, Gold);
      Right(pager, right, y, Dim);
      Right(Prepare(subtitle, right - left - Width(title) - Width(pager) - 20f), right - Width(pager) - 10f, y, Color.White);

      var body = new Box(area.X + 2f, area.Y + HeaderHeight, area.Width - 4f, area.Height - HeaderHeight - HelpHeight - 1f);
      Right(ForFont(help), right, area.Bottom - 5f, Dim);

      switch (Current)
      {
        case TowerStatsView.PageKind.Tonight: RenderTonight(body); break;
        case TowerStatsView.PageKind.Details: RenderDetails(body); break;
        case TowerStatsView.PageKind.Rankings: RenderRankings(body); break;
        default: RenderHistory(body); break;
      }
    }

    private (string Title, string Subtitle, string Help) Texts()
    {
      switch (Current)
      {
        case TowerStatsView.PageKind.Tonight:
          return ("CE SOIR", view.Subtitle, view.Pages.Count > 1 ? "GAUCHE / DROITE : PLUS DE STATS" : "");
        case TowerStatsView.PageKind.Details:
          return ("DETAILS DU SOIR", view.Subtitle, "");
        case TowerStatsView.PageKind.Rankings:
          TowerStatsView.PeriodView p = view.Periods[period];
          return (p.Label, p.Subtitle, view.Periods.Count > 1 ? "HAUT / BAS : AUTRE SAISON" : "");
        default:
          return ("HISTORIQUE", "VICTOIRES PAR SOIREE", maxScroll > 0 ? "HAUT / BAS : DEFILER" : "");
      }
    }

    // ------------------------------------------------------------------ CE SOIR

    private void RenderTonight(Box body)
    {
      List<TowerStatsView.PlayerView> players = view.Players;
      float slot = body.Width / players.Count;

      for (int i = 0; i < players.Count; i++)
      {
        TowerStatsView.PlayerView p = players[i];
        float x = body.X + i * slot;
        float cx = x + slot / 2f;
        Color color = avatars.ColorOf(p.Name);

        Draw.Rect(x + 0.5f, body.Y, slot - 1f, body.Height, p.LeadsTonight ? Leader : Column);
        Draw.Rect(x + 0.5f, body.Y, slot - 1f, 2f, color);

        float y = body.Y + 4f;
        avatars.DrawFull(p.Name, cx, y + AvatarSize / 2f);
        y += AvatarSize + 6f;
        Center(Prepare(p.Name, slot), cx, y, color);

        y += Line + 3f;
        Center("SOIR", cx, y, Dim);
        y += 14f;
        Big(p.Tonight.ToString(), cx, y, p.LeadsTonight ? Gold : Color.White, 3f);
        y += 15f;

        // Saison et total cote a cote si la colonne est assez large, sinon l'un sous l'autre.
        if (view.HasSeason && view.HasTotal && slot >= SideBySide)
        {
          Cumul("SAISON", p.Season, p.LeadsSeason, cx - slot / 4f + 1f, y);
          y = Cumul("TOTAL", p.Total, p.LeadsTotal, cx + slot / 4f - 1f, y);
        }
        else
        {
          if (view.HasSeason)
            y = Cumul("SAISON", p.Season, p.LeadsSeason, cx, y);
          if (view.HasTotal)
            y = Cumul("TOTAL", p.Total, p.LeadsTotal, cx, y);
        }

        if (p.Titles.Count > 0)
          HLine(x + 4f, y, slot - 8f, Frame * 0.6f);
        y += 6f;

        // Un titre entier ou rien : le dernier saute s'il ne tient pas en hauteur.
        foreach (TowerStatsView.TitleView title in p.Titles)
        {
          List<string> lines = Wrap(title.Text, slot - 1f);
          if (y + lines.Count * Line + Line / 2f > body.Bottom)
            break;
          Center(TitleFor(title.Title, slot - 2f), cx, y, Gold);
          foreach (string line in lines)
          {
            y += Line;
            Center(line, cx, y, Color.White);
          }
          y += Line + 3f;
        }
      }
    }

    /// <summary>Un libelle et son nombre en gros dessous. Rend le bas.</summary>
    private static float Cumul(string label, int value, bool leads, float x, float y)
    {
      Center(label, x, y, Dim);
      Big(value.ToString(), x, y + 11f, leads ? Gold : Color.White, 2f);
      return y + 21f;
    }

    /// <summary>A 8 joueurs, une colonne tient 7 lettres : les titres de 8 ont un nom plus court.</summary>
    private static string TitleFor(string title, float maxWidth)
    {
      string text = ForFont(title);
      if (Width(text) > maxWidth && TowerStatsView.NarrowTitles.TryGetValue(text, out string narrow))
        text = narrow;
      return Fit(text, maxWidth);
    }

    /// <summary>"BENOIT X24" sur une ligne si elle tient, sinon coupe a l'espace.</summary>
    private static List<string> Wrap(string text, float maxWidth)
    {
      string whole = ForFont(text);
      int space = whole.LastIndexOf(' ');
      if (whole == "")
        return new List<string>();
      if (Width(whole) <= maxWidth || space <= 0)
        return new List<string> { Fit(whole, maxWidth) };
      return new List<string> { Fit(whole.Substring(0, space), maxWidth), Fit(whole.Substring(space + 1), maxWidth) };
    }

    // ------------------------------------------------------------------ colonnes communes

    /// <summary>L'avatar et le nom de chaque joueur au-dessus des colonnes. Rend le bas.</summary>
    private float PlayerHeads(Box body, float slot)
    {
      for (int i = 0; i < view.Players.Count; i++)
      {
        string name = view.Players[i].Name;
        float cx = body.X + LabelWidth + slot * (i + 0.5f);
        avatars.DrawFull(name, cx, body.Y + 2f + AvatarSize / 2f);
        Center(Prepare(name, slot), cx, body.Y + AvatarSize + 8f, avatars.ColorOf(name));
      }
      return body.Y + AvatarSize + 14f;
    }

    private float Slot(Box body) => (body.Width - LabelWidth) / view.Players.Count;

    // ------------------------------------------------------------------ DETAILS DU SOIR

    private void RenderDetails(Box body)
    {
      const float row = 15f;
      const float tall = 27f;
      float slot = Slot(body);
      float y = PlayerHeads(body, slot);

      y = Values(body, slot, y, row, "VICTOIRES", p => (p.Tonight.ToString(), p.LeadsTonight ? Gold : Color.White));
      y = Values(body, slot, y, row, "KILLS", p => (p.Kills.ToString(), Color.White));
      y = Values(body, slot, y, row, "MORTS", p => (p.Deaths.ToString(), Color.White));
      y = Values(body, slot, y, row, "K/M", p => (p.KillDeath, p.KillDeath == "-" ? Dim : p.KillDeathGood ? Good : Bad));
      y = Values(body, slot, y, row, "SUICIDES", p => (p.SelfKills.ToString(), Color.White));
      y = Rivals(body, slot, y, tall, "A TUE", "LE PLUS", p => p.Victim);
      Rivals(body, slot, y, tall, "TUE LE", "PLUS PAR", p => p.Killer);
    }

    private float Values(Box body, float slot, float y, float height, string label,
        Func<TowerStatsView.PlayerView, (string Text, Color Color)> value)
    {
      HLine(body.X + 3f, y, body.Width - 6f, Frame * 0.35f);
      Left(label, body.X + 4f, y + height / 2f + 1f, Dim);
      for (int i = 0; i < view.Players.Count; i++)
      {
        (string text, Color color) = value(view.Players[i]);
        Center(text, body.X + LabelWidth + slot * (i + 0.5f), y + height / 2f + 1f, color);
      }
      return y + height;
    }

    private float Rivals(Box body, float slot, float y, float height, string label1, string label2,
        Func<TowerStatsView.PlayerView, TowerStatsView.Rival> rival)
    {
      HLine(body.X + 3f, y, body.Width - 6f, Frame * 0.35f);
      float line1 = y + 9f;
      float line2 = line1 + Line;
      Left(label1, body.X + 4f, line1, Dim);
      Left(label2, body.X + 4f, line2, Dim);
      for (int i = 0; i < view.Players.Count; i++)
      {
        TowerStatsView.Rival r = rival(view.Players[i]);
        float cx = body.X + LabelWidth + slot * (i + 0.5f);
        if (r == null)
        {
          Center("-", cx, line1, Dim);
          continue;
        }
        Center(Prepare(r.Name, slot), cx, line1, avatars.ColorOf(r.Name));
        Center("X" + r.Count, cx, line2, Color.White);
      }
      return y + height;
    }

    // ------------------------------------------------------------------ CLASSEMENTS

    /// <summary>Une marche par joueur, du premier au dernier : le podium, sans oublier personne.</summary>
    private void RenderRankings(Box body)
    {
      const float lowest = 12f;
      List<TowerStatsView.PeriodRow> rows = view.Periods[period].Rows;
      float slot = Math.Min(80f, body.Width / rows.Count);
      float x0 = body.X + (body.Width - slot * rows.Count) / 2f;
      float foot = body.Bottom - 44f;
      float highest = foot - body.Y - AvatarSize - 16f;
      int best = Math.Max(1, rows[0].Wins);

      for (int i = 0; i < rows.Count; i++)
      {
        TowerStatsView.PeriodRow r = rows[i];
        float cx = x0 + slot * (i + 0.5f);
        float height = (float)Math.Round(lowest + (highest - lowest) * r.Wins / best);
        float top = foot - height;

        Draw.Rect(x0 + slot * i + 1f, top, slot - 2f, height, r.Rank <= 3 ? Medals[r.Rank - 1] * 0.85f : Step);
        Center(r.Rank.ToString(), cx, top + 7f, Color.White);
        Center(Prepare(r.Name, slot), cx, top - 5f, avatars.ColorOf(r.Name));
        avatars.DrawFull(r.Name, cx, top - 11f - AvatarSize / 2f);

        Center("VICT.", cx, foot + 7f, Dim);
        Big(r.Wins.ToString(), cx, foot + 19f, r.Rank == 1 ? Gold : Color.White, 2f);
        Center(r.Percent, cx, foot + 34f, Color.White);
      }
    }

    // ------------------------------------------------------------------ HISTORIQUE

    private void RenderHistory(Box body)
    {
      const float row = 12f;
      TowerStatsView.HistoryView h = view.History;
      float slot = Slot(body);
      float y = PlayerHeads(body, slot);

      int lines = h.Rows.Count + (h.Truncated ? 1 : 0);
      int visible = Math.Max(1, (int)((body.Bottom - y) / row));
      maxScroll = Math.Max(0, lines - visible);
      scroll = Math.Min(scroll, maxScroll);

      for (int k = 0; k < visible && scroll + k < lines; k++)
      {
        float cy = y + k * row + row / 2f + 1f;
        HLine(body.X + 3f, y + k * row, body.Width - 6f, Frame * 0.35f);
        if (scroll + k >= h.Rows.Count)
        {
          Left("...", body.X + 4f, cy, Dim);
          break;
        }
        TowerStatsView.HistoryRow r = h.Rows[scroll + k];
        Left(r.Date, body.X + 4f, cy, Dim);
        for (int i = 0; i < r.Wins.Count; i++)
        {
          float x = body.X + LabelWidth + slot * i;
          bool winner = r.Winners[i];
          if (winner)
            Draw.Rect(x + 1f, y + k * row + 1f, slot - 2f, row - 1f, Leader);
          Center(r.Wins[i].ToString(), x + slot / 2f, cy, winner ? Gold : Color.White);
        }
      }
      ScrollHint(body.Right - 1f, y, visible * row);
    }

    private void ScrollHint(float right, float top, float height)
    {
      if (maxScroll <= 0)
        return;
      float thumb = Math.Max(4f, height / (maxScroll + 1));
      float offset = (height - thumb) * scroll / maxScroll;
      Draw.Rect(right, top, 1f, height, Color.Gray * 0.4f);
      Draw.Rect(right, top + offset, 1f, thumb, Color.White);
    }
  }
}
