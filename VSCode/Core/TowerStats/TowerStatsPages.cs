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
  /// Les 3 pages de l'ecran de fin (CE SOIR, SAISONS, HISTORIQUE DU GROUPE), leur
  /// navigation et leur dessin dans un rectangle donne.
  ///
  /// Mise en page normale jusqu'a 4 joueurs, compacte de 5 a 8. Gauche et droite
  /// changent de page (et parcourent les saisons), haut et bas font defiler la zone
  /// qui defile sur la page. Rien d'autre : CONFIRMER et RETOUR restent au jeu.
  /// </summary>
  public class TowerStatsPages
  {
    private const float Pad = 4f;
    private const float HeaderHeight = 10f;

    private static readonly Color Panel = new Color(16, 12, 30) * 0.92f;
    private static readonly Color Frame = new Color(120, 100, 160);
    private static readonly Color Dim = new Color(150, 150, 165);
    private static readonly Color Stripe = Color.White * 0.06f;

    private readonly TowerStatsView view;
    private readonly TowerStatsAvatars avatars;
    private readonly bool compact;

    private int page;
    private int seasonFirst;
    private readonly int[] scroll = new int[3];
    private readonly int[] maxScroll = new int[3];

    public TowerStatsPages(TowerStatsView view, TowerStatsAvatars avatars)
    {
      this.view = view;
      this.avatars = avatars;
      compact = view.Players.Count > 4;
    }

    private TowerStatsView.PageKind Current => view.Pages[Math.Min(page, view.Pages.Count - 1)];

    private int SeasonColumns => Math.Min(2, view.Seasons.Count);

    // ------------------------------------------------------------------ navigation

    public void HandleInput()
    {
      if (view.Pages.Count == 0)
        return;

      if (MenuInput.Right)
      {
        if (Current == TowerStatsView.PageKind.Seasons && seasonFirst + SeasonColumns < view.Seasons.Count)
          seasonFirst++;
        else if (page < view.Pages.Count - 1)
          Go(page + 1);
      }
      else if (MenuInput.Left)
      {
        if (Current == TowerStatsView.PageKind.Seasons && seasonFirst > 0)
          seasonFirst--;
        else if (page > 0)
          Go(page - 1);
      }
      else if (MenuInput.Down)
      {
        int k = (int)Current;
        if (scroll[k] < maxScroll[k])
          scroll[k]++;
      }
      else if (MenuInput.Up)
      {
        int k = (int)Current;
        if (scroll[k] > 0)
          scroll[k]--;
      }
    }

    private void Go(int next)
    {
      page = next;
      Sounds.ui_move1.Play(160f, 1f);
    }

    // ------------------------------------------------------------------ dessin

    public void Render(Rectangle area)
    {
      Draw.Rect(area.X, area.Y, area.Width, area.Height, Panel);
      Draw.HollowRect(area.X, area.Y, area.Width, area.Height, Frame);

      float left = area.X + Pad;
      float right = area.Right - Pad;
      float top = area.Y + 2f;

      // En-tete : titre de la page a gauche, "1/3" a droite.
      string pager = view.Pages.Count > 1 ? $"< {page + 1}/{view.Pages.Count} >" : "";
      float pagerWidth = Width(pager);
      Right(pager, right, top + HeaderHeight / 2f, Dim);

      string header = Current switch
      {
        TowerStatsView.PageKind.Tonight => view.Tonight.Header,
        TowerStatsView.PageKind.Seasons => "SAISONS",
        _ => "HISTORIQUE DU GROUPE",
      };
      Left(Prepare(header, right - left - pagerWidth - 6f), left, top + HeaderHeight / 2f, Color.White);

      var body = new RectangleF(left, top + HeaderHeight + 3f, right - left, area.Bottom - 2f - (top + HeaderHeight + 3f));
      HLine(left, body.Y - 2f, body.Width, Frame * 0.6f);

      switch (Current)
      {
        case TowerStatsView.PageKind.Tonight: RenderTonight(body); break;
        case TowerStatsView.PageKind.Seasons: RenderSeasons(body); break;
        default: RenderHistory(body); break;
      }
    }

    private struct RectangleF
    {
      public float X, Y, Width, Height;
      public RectangleF(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
      public float Right => X + Width;
      public float Bottom => Y + Height;
    }

    private struct Column
    {
      public string Title;
      public float Width;
      public bool AlignLeft;
      public Column(string title, float width, bool alignLeft = false) { Title = title; Width = width; AlignLeft = alignLeft; }
    }

    // ---- CE SOIR

    private void RenderTonight(RectangleF body)
    {
      TowerStatsView.TonightView t = view.Tonight;
      float y = body.Y;

      // Podiums : 3 cotes a cote, ou CE SOIR seul et centre.
      float podiumHeight = compact ? 40f : 56f;
      int count = t.Podiums.Count;
      float podiumWidth = count == 1 ? Math.Min(140f, body.Width) : body.Width / count;
      float podiumX = count == 1 ? body.X + (body.Width - podiumWidth) / 2f : body.X;
      for (int i = 0; i < count; i++)
      {
        if (compact)
          PodiumLines(t.Podiums[i], podiumX + i * podiumWidth, y, podiumWidth - 4f);
        else
          PodiumSteps(t.Podiums[i], podiumX + i * podiumWidth, y, podiumWidth - 4f, podiumHeight);
      }
      y += podiumHeight + 2f;

      // Tableau des joueurs.
      float row = compact ? 9f : 12f;
      var columns = new List<Column> { new Column("JOUEUR", 52f, true), new Column("SOIR", 24f), new Column("KILLS", 26f), new Column("MORTS", 26f), new Column("K/M", 24f) };
      if (t.HasGroupColumns)
        columns.AddRange(new[] { new Column("SAISON", 30f), new Column("%", 24f), new Column("TOTAL", 28f), new Column("%", 24f) });
      float used = columns.Sum(c => c.Width);
      columns.Add(new Column("TITRES", Math.Max(20f, body.Width - used), true));

      y = TableHeader(columns, body.X, y);
      for (int i = 0; i < t.Rows.Count; i++)
      {
        TowerStatsView.TonightRow r = t.Rows[i];
        var cells = new List<(string, Color)>
        {
          (r.Name, Color.White),
          (r.Tonight.ToString(), Gold),
          (r.Kills.ToString(), Color.White),
          (r.Deaths.ToString(), Color.White),
          (r.KillDeath, r.KillDeath == "-" ? Dim : (r.KillDeathGood ? Good : Bad)),
        };
        if (t.HasGroupColumns)
          cells.AddRange(new[] { (r.SeasonWins, Color.White), (r.SeasonPercent, Dim), (r.TotalWins, Color.White), (r.TotalPercent, Dim) });
        cells.Add((r.Titles, Gold));
        TableRow(columns, cells, r.Name, body.X, y, row, i);
        y += row;
      }
      y += 3f;

      // Titres de la soiree : grille de 3 colonnes, qui defile si elle deborde.
      List<TowerStatsView.AwardView> awards = t.Awards;
      if (awards.Count == 0)
        return;

      HLine(body.X, y - 1f, body.Width, Frame * 0.4f);
      float line = compact ? 10f : 12f;
      int perRow = 3;
      int rows = (awards.Count + perRow - 1) / perRow;
      int visible = Math.Max(1, (int)((body.Bottom - y) / line));
      maxScroll[0] = Math.Max(0, rows - visible);
      scroll[0] = Math.Min(scroll[0], maxScroll[0]);

      float cell = body.Width / perRow;
      for (int r = 0; r < visible && scroll[0] + r < rows; r++)
      {
        for (int c = 0; c < perRow; c++)
        {
          int index = (scroll[0] + r) * perRow + c;
          if (index >= awards.Count)
            break;
          TowerStatsView.AwardView a = awards[index];
          float x = body.X + c * cell;
          float cy = y + r * line + line / 2f;
          avatars.DrawFace(a.Holder, x + 5f, cy);
          string title = ForFont(a.Short);
          Left(title, x + 12f, cy, Gold);
          string value = Fit(ForFont(a.Value), cell - 16f - Width(title) - 4f);
          Left(value, x + 14f + Width(title) + 2f, cy, Color.White);
        }
      }
      ScrollHint(body.Right, y, visible * line, scroll[0], maxScroll[0]);
    }

    /// <summary>Podium classique : marches 2 / 1 / 3, portrait entier au-dessus, nom et valeur dessous.</summary>
    private void PodiumSteps(TowerStatsView.Podium podium, float x, float y, float width, float height)
    {
      Center(Prepare(podium.Title, width), x + width / 2f, y + 4f, Dim);

      float baseY = y + height - 9f;
      float slot = width / 3f;
      int[] order = { 1, 0, 2 };
      float[] steps = { 12f, 8f, 5f };
      Color[] colors = { Gold, Silver, Bronze };

      for (int s = 0; s < 3; s++)
      {
        int rank = order[s];
        if (rank >= podium.Top.Count)
          continue;
        TowerStatsView.Entry e = podium.Top[rank];
        float cx = x + slot * s + slot / 2f;
        float stepTop = baseY - steps[rank];
        Draw.Rect(cx - slot / 2f + 1f, stepTop, slot - 2f, steps[rank], colors[rank] * 0.8f);
        Center(e.Value.ToString(), cx, stepTop + steps[rank] / 2f + 0.5f, Color.White);
        avatars.DrawFull(e.Name, cx, stepTop - 13f);
        Center(Prepare(e.Name, slot - 1f), cx, baseY + 5f, rank == 0 ? Gold : Color.White);
      }
    }

    /// <summary>Podium compact : 3 lignes "1. [visage] NOM 12".</summary>
    private void PodiumLines(TowerStatsView.Podium podium, float x, float y, float width)
    {
      Center(Prepare(podium.Title, width), x + width / 2f, y + 4f, Dim);
      Color[] colors = { Gold, Silver, Bronze };
      for (int rank = 0; rank < podium.Top.Count && rank < 3; rank++)
      {
        TowerStatsView.Entry e = podium.Top[rank];
        float cy = y + 14f + rank * 10f;
        Left((rank + 1) + ".", x + 2f, cy, colors[rank]);
        avatars.DrawFace(e.Name, x + 17f, cy);
        string value = e.Value.ToString();
        Right(value, x + width - 2f, cy, Color.White);
        Left(Prepare(e.Name, width - 26f - Width(value) - 4f), x + 24f, cy, rank == 0 ? Gold : Color.White);
      }
    }

    private float TableHeader(List<Column> columns, float x, float y)
    {
      float cx = x;
      foreach (Column c in columns)
      {
        string title = Fit(ForFont(c.Title), c.Width - 2f);
        if (c.AlignLeft)
          Left(title, cx + 1f, y + 4f, Dim);
        else
          Center(title, cx + c.Width / 2f, y + 4f, Dim);
        cx += c.Width;
      }
      HLine(x, y + 9f, cx - x, Frame * 0.4f);
      return y + 10f;
    }

    /// <summary>Une ligne de tableau ; la 1re cellule est le nom, precede du visage.</summary>
    private void TableRow(List<Column> columns, List<(string Text, Color Color)> cells, string name, float x, float y, float height, int index)
    {
      if (index % 2 == 1)
        Draw.Rect(x, y, columns.Sum(c => c.Width), height, Stripe);

      float cy = y + height / 2f;
      float cx = x;
      for (int i = 0; i < columns.Count && i < cells.Count; i++)
      {
        Column c = columns[i];
        if (i == 0)
        {
          avatars.DrawFace(name, cx + 6f, cy);
          Left(Prepare(cells[i].Text, c.Width - 14f), cx + 13f, cy, cells[i].Color);
        }
        else if (c.AlignLeft)
          Left(Prepare(cells[i].Text, c.Width - 2f), cx + 2f, cy, cells[i].Color);
        else
          Center(Prepare(cells[i].Text, c.Width - 2f), cx + c.Width / 2f, cy, cells[i].Color);
        cx += c.Width;
      }
    }

    private static void ScrollHint(float right, float top, float height, int at, int max)
    {
      if (max <= 0)
        return;
      float rail = Math.Max(4f, height);
      float thumb = Math.Max(4f, rail / (max + 1));
      float offset = (rail - thumb) * at / max;
      Draw.Rect(right - 1f, top, 1f, rail, Color.Gray * 0.4f);
      Draw.Rect(right - 1f, top + offset, 1f, thumb, Color.White);
    }

    // ---- SAISONS

    private void RenderSeasons(RectangleF body)
    {
      int columns = SeasonColumns;
      float width = (body.Width - 4f * (columns - 1)) / columns;
      int longest = 0;

      for (int i = 0; i < columns; i++)
      {
        TowerStatsView.SeasonView s = view.Seasons[seasonFirst + i];
        float x = body.X + i * (width + 4f);
        if (i > 0)
          Draw.Rect(x - 2.5f, body.Y, 1f, body.Height, Frame * 0.4f);
        longest = Math.Max(longest, RenderSeason(s, x, body.Y, width, body.Bottom));
      }
      maxScroll[1] = longest;
      scroll[1] = Math.Min(scroll[1], longest);

      if (view.Seasons.Count > columns)
      {
        string more = (seasonFirst > 0 ? "< " : "") + $"{seasonFirst + 1}-{seasonFirst + columns} / {view.Seasons.Count}" + (seasonFirst + columns < view.Seasons.Count ? " >" : "");
        Right(more, body.Right, body.Bottom - 4f, Dim);
      }
    }

    /// <summary>Une colonne de saison ; rend le nombre de lignes qui ne tiennent pas.</summary>
    private int RenderSeason(TowerStatsView.SeasonView s, float x, float y, float width, float bottom)
    {
      Left(Prepare(s.Label, width), x, y + 4f, Gold);
      Right(Prepare(s.Dates, width / 2f), x + width, y + 4f, Dim);
      y += 10f;
      Left(Prepare(s.Summary, width), x, y + 4f, Color.White);
      if (!string.IsNullOrEmpty(s.Note))
        Right(Prepare(s.Note, width / 2f), x + width, y + 4f, Dim);
      y += 11f;

      if (compact)
      {
        string line = string.Join("  ", s.Podium.Top.Select((e, i) => $"{i + 1}. {ForFont(e.Name)} {e.Value}"));
        Left(Fit(line, width), x, y + 4f, Gold);
        y += 11f;
      }
      else
      {
        PodiumSteps(new TowerStatsView.Podium { Title = "", Top = s.Podium.Top }, x, y - 8f, width, 54f);
        y += 48f;
      }

      float row = compact ? 9f : 11f;
      var columns = new List<Column>
      {
        new Column("JOUEUR", 0f, true), new Column("VICT", 22f), new Column("%", 22f),
        new Column("SOIR.", 24f), new Column("K/M", 22f), new Column("AUTO", 22f),
      };
      columns[0] = new Column("JOUEUR", Math.Max(30f, width - columns.Skip(1).Sum(c => c.Width)), true);

      y = TableHeader(columns, x, y);
      int visible = Math.Max(1, (int)((bottom - 8f - y) / row));
      int first = Math.Min(scroll[1], Math.Max(0, s.Rows.Count - visible));
      for (int i = first; i < s.Rows.Count && i < first + visible; i++)
      {
        TowerStatsView.SeasonRow r = s.Rows[i];
        TableRow(columns, new List<(string, Color)>
        {
          (r.Name, Color.White), (r.Wins.ToString(), Gold), (r.Percent, Dim), (r.EveningsWon.ToString(), Color.White),
          (r.KillDeath, r.KillDeath == "-" ? Dim : (r.KillDeathGood ? Good : Bad)), (r.SelfKills.ToString(), Color.White),
        }, r.Name, x, y, row, i);
        y += row;
      }
      return Math.Max(0, s.Rows.Count - visible);
    }

    // ---- HISTORIQUE

    private void RenderHistory(RectangleF body)
    {
      TowerStatsView.HistoryView h = view.History;
      float y = body.Y;

      // Soirees gagnees (tous temps), avatar et nombre.
      Left("SOIREES GAGNEES", body.X, y + 4f, Dim);
      y += 10f;
      float slot = Math.Min(36f, body.Width / Math.Max(1, h.EveningsWon.Count));
      for (int i = 0; i < h.EveningsWon.Count; i++)
      {
        TowerStatsView.Entry e = h.EveningsWon[i];
        float cx = body.X + slot * i + slot / 2f;
        if (compact)
        {
          avatars.DrawFace(e.Name, cx - 6f, y + 6f);
          Left(e.Value.ToString(), cx + 1f, y + 6f, i == 0 ? Gold : Color.White);
        }
        else
        {
          avatars.DrawFull(e.Name, cx, y + 13f);
          Center(e.Value.ToString(), cx, y + 31f, i == 0 ? Gold : Color.White);
        }
      }
      y += compact ? 14f : 38f;

      // Le tableau : DATE puis une colonne par joueur, titree par son visage.
      float dateWidth = 40f;
      float col = Math.Min(32f, (body.Width - dateWidth - 3f) / Math.Max(1, h.Columns.Count));
      Left("DATE", body.X + 1f, y + 5f, Dim);
      for (int i = 0; i < h.Columns.Count; i++)
        avatars.DrawFace(h.Columns[i], body.X + dateWidth + col * i + col / 2f, y + 5f);
      HLine(body.X, y + 11f, dateWidth + col * h.Columns.Count, Frame * 0.4f);
      y += 12f;

      float row = compact ? 9f : 10f;
      int lines = h.Rows.Count + (h.Truncated ? 1 : 0);
      int visible = Math.Max(1, (int)((body.Bottom - y) / row));
      maxScroll[2] = Math.Max(0, lines - visible);
      scroll[2] = Math.Min(scroll[2], maxScroll[2]);

      for (int n = 0; n < visible && scroll[2] + n < lines; n++)
      {
        int index = scroll[2] + n;
        float cy = y + n * row + row / 2f;
        if (index >= h.Rows.Count)
        {
          Left("...", body.X + 1f, cy, Dim);
          break;
        }
        TowerStatsView.HistoryRow r = h.Rows[index];
        if (index % 2 == 1)
          Draw.Rect(body.X, y + n * row, dateWidth + col * h.Columns.Count, row, Stripe);
        Left(ForFont(r.Date), body.X + 1f, cy, Color.White);
        for (int i = 0; i < h.Columns.Count; i++)
        {
          bool winner = r.Winners.Contains(h.Columns[i]);
          Center(r.Wins[i].ToString(), body.X + dateWidth + col * i + col / 2f, cy, winner ? Gold : Dim);
        }
      }
      ScrollHint(body.Right, y, visible * row, scroll[2], maxScroll[2]);
    }
  }
}
