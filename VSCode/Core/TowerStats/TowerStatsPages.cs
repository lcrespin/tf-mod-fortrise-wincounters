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
  /// Les pages de l'ecran de fin (design v2), leur navigation et leur dessin.
  ///
  /// Regles de mise en page : police a l'echelle 1 ; les largeurs de colonnes sont
  /// MESUREES sur leur contenu, et une colonne qui ne tient pas est retiree plutot
  /// que de couper un mot ; avatars seulement sur les podiums, a taille fixe ;
  /// ailleurs, le nom est ecrit dans la couleur de l'archer ; toutes les lignes d'un
  /// tableau ont la meme hauteur.
  ///
  /// Gauche et droite changent de page, haut et bas font defiler la page si elle
  /// deborde. CONFIRMER et RETOUR restent au jeu.
  /// </summary>
  public class TowerStatsPages
  {
    private const float Pad = 5f;
    private const float Line = 10f;
    private const float Row = 11f;
    private const float AvatarSize = 25f;

    private static readonly Color Panel = new Color(16, 12, 30) * 0.94f;
    private static readonly Color Frame = new Color(120, 100, 160);
    private static readonly Color Dim = new Color(160, 160, 175);
    private static readonly Color Stripe = Color.White * 0.06f;
    private static readonly Color[] Medals = { Gold, Silver, Bronze };

    private readonly TowerStatsView view;
    private readonly TowerStatsAvatars avatars;
    private readonly bool many;

    private int page;
    private readonly Dictionary<int, int> scroll = new();
    private int maxScroll;

    public TowerStatsPages(TowerStatsView view, TowerStatsAvatars avatars)
    {
      this.view = view;
      this.avatars = avatars;
      many = view.Players.Count > 4;
    }

    private TowerStatsView.Page Current => view.Pages[Math.Min(page, view.Pages.Count - 1)];

    private int Scroll
    {
      get => scroll.TryGetValue(page, out int s) ? s : 0;
      set => scroll[page] = value;
    }

    // ------------------------------------------------------------------ navigation

    public void HandleInput()
    {
      if (view.Pages.Count == 0)
        return;

      if (MenuInput.Right && page < view.Pages.Count - 1)
        Go(page + 1);
      else if (MenuInput.Left && page > 0)
        Go(page - 1);
      else if (MenuInput.Down && Scroll < maxScroll)
        Scroll++;
      else if (MenuInput.Up && Scroll > 0)
        Scroll--;
    }

    private void Go(int next)
    {
      page = next;
      maxScroll = 0;
      Sounds.ui_move1.Play(160f, 1f);
    }

    // ------------------------------------------------------------------ cadre et en-tete

    public void Render(Rectangle area)
    {
      Draw.Rect(area.X, area.Y, area.Width, area.Height, Panel);
      Draw.HollowRect(area.X, area.Y, area.Width, area.Height, Frame);

      float left = area.X + Pad;
      float right = area.Right - Pad;
      float top = area.Y + 2f;

      (string title, string subtitle) = Titles();
      string pager = view.Pages.Count > 1 ? $"{page + 1}/{view.Pages.Count}" : "";
      Right(pager, right, top + 5f, Dim);
      Left(Prepare(title, right - left - Width(pager) - 8f), left, top + 5f, Gold);
      Left(Prepare(subtitle, right - left), left, top + 5f + Line, Dim);
      HLine(left, top + 2f * Line + 2f, right - left, Frame * 0.6f);

      var body = new Box(left, top + 2f * Line + 5f, right - left, area.Bottom - 3f - (top + 2f * Line + 5f));
      maxScroll = 0;

      TowerStatsView.Page p = Current;
      switch (p.Kind)
      {
        case TowerStatsView.PageKind.Tonight: RenderTonight(body); break;
        case TowerStatsView.PageKind.Detail: RenderDetail(body); break;
        case TowerStatsView.PageKind.Titles: RenderTitles(body); break;
        case TowerStatsView.PageKind.Season: RenderPeriod(body, view.Seasons[p.Index]); break;
        case TowerStatsView.PageKind.AllTime: RenderPeriod(body, view.AllTime); break;
        default: RenderHistory(body); break;
      }

      if (Scroll > maxScroll)
        Scroll = maxScroll;
    }

    private (string, string) Titles()
    {
      TowerStatsView.Page p = Current;
      return p.Kind switch
      {
        TowerStatsView.PageKind.Tonight => ("CE SOIR", view.Tonight.Subtitle),
        TowerStatsView.PageKind.Detail => ("DETAIL DU SOIR", view.Tonight.Subtitle),
        TowerStatsView.PageKind.Titles => ("TITRES DU SOIR", view.Tonight.Subtitle),
        TowerStatsView.PageKind.Season => (view.Seasons[p.Index].Label, view.Seasons[p.Index].Dates),
        TowerStatsView.PageKind.AllTime => (view.AllTime.Label, view.AllTime.Dates),
        _ => ("HISTORIQUE", view.History.Rows.Count + (view.History.Rows.Count > 1 ? " SOIREES DU GROUPE" : " SOIREE DU GROUPE")),
      };
    }

    private struct Box
    {
      public float X, Y, Width, Height;
      public Box(float x, float y, float w, float h) { X = x; Y = y; Width = w; Height = h; }
      public float Right => X + Width;
      public float Bottom => Y + Height;
    }

    // ------------------------------------------------------------------ CE SOIR

    private void RenderTonight(Box body)
    {
      TowerStatsView.TonightView t = view.Tonight;
      var blocks = new List<TowerStatsView.Ranking> { t.Evening };
      if (t.Season != null)
        blocks.Add(t.Season);

      float blockWidth = Math.Min(160f, body.Width / blocks.Count);
      float startX = body.X + (body.Width - blockWidth * blocks.Count) / 2f;
      float bottom = body.Y;
      for (int i = 0; i < blocks.Count; i++)
        bottom = Math.Max(bottom, RankingBlock(blocks[i], startX + i * blockWidth + 3f, body.Y, blockWidth - 6f));
      for (int i = 1; i < blocks.Count; i++)
        Draw.Rect(startX + i * blockWidth, body.Y, 1f, bottom - body.Y, Frame * 0.35f);

      // Les titres fun du soir : 4 jusqu'a 4 joueurs, 2 au-dela, sur 2 colonnes.
      float helpY = body.Bottom - 4f;
      int count = Math.Min(t.Awards.Count, many ? 2 : 4);
      float y = bottom + 4f;
      if (count > 0)
      {
        HLine(body.X, y - 2f, body.Width, Frame * 0.35f);
        float cell = body.Width / 2f;
        for (int i = 0; i < count; i++)
        {
          float x = body.X + (i % 2) * cell;
          float cy = y + (i / 2) * (2f * Line + 2f);
          if (cy + 2f * Line > helpY - 5f)
            break;
          AwardCell(t.Awards[i], x + 2f, cy, cell - 6f);
        }
      }

      if (view.Pages.Count > 1)
        Right("GAUCHE / DROITE : PLUS DE STATS", body.Right, helpY, Dim * 0.8f);
    }

    /// <summary>Un bloc : titre, podium a marches, puis les places 4 a 8. Rend le bas du bloc.</summary>
    private float RankingBlock(TowerStatsView.Ranking ranking, float x, float y, float width)
    {
      Center(Prepare(ranking.Title, width), x + width / 2f, y + 4f, Color.White);
      float bottom = Podium(ranking.Entries, x, y + Line, width);
      return Places(ranking.Entries, 3, x, bottom + 1f, width);
    }

    /// <summary>
    /// Podium a marches : 2e a gauche, 1er au centre et plus haut, 3e a droite. Au-dessus
    /// de chaque marche le score puis l'avatar, le rang sur la marche, le nom dessous.
    /// Rend le bas du podium.
    /// </summary>
    private float Podium(List<TowerStatsView.Entry> entries, float x, float y, float width)
    {
      float slot = Math.Min(54f, width / 3f);
      float startX = x + (width - slot * 3f) / 2f;
      float[] steps = { 18f, 13f, 9f };
      int[] order = { 1, 0, 2 };
      float baseY = y + Line + AvatarSize + 2f + steps[0];

      for (int s = 0; s < 3; s++)
      {
        int rank = order[s];
        if (rank >= entries.Count)
          continue;
        TowerStatsView.Entry e = entries[rank];
        float cx = startX + slot * s + slot / 2f;
        float stepTop = baseY - steps[rank];

        Draw.Rect(cx - slot / 2f + 2f, stepTop, slot - 4f, steps[rank], Medals[rank] * 0.85f);
        Center((rank + 1).ToString(), cx, stepTop + steps[rank] / 2f + 0.5f, Color.White);
        avatars.DrawFull(e.Name, cx, stepTop - 1f - AvatarSize / 2f);
        Center(e.Value.ToString(), cx, stepTop - AvatarSize - 6f, Color.White);
        Center(Prepare(e.Name, slot), cx, baseY + 6f, avatars.ColorOf(e.Name));
      }
      return baseY + 6f + Line / 2f;
    }

    /// <summary>
    /// Les places a partir de <paramref name="from"/> : "4 NOM 12", sur 2 colonnes si
    /// elles tiennent sans se toucher, sinon sur une. Rend le bas.
    /// </summary>
    private float Places(List<TowerStatsView.Entry> entries, int from, float x, float y, float width)
    {
      List<TowerStatsView.Entry> rest = entries.Skip(from).ToList();
      if (rest.Count == 0)
        return y;

      float rankWidth = Width("8") + 4f;
      float nameWidth = rest.Max(e => Width(ForFont(e.Name)));
      float valueWidth = rest.Max(e => Width(e.Value.ToString()));
      float needed = rankWidth + nameWidth + 6f + valueWidth;
      int columns = needed * 2f + 10f <= width ? 2 : 1;
      float colWidth = columns == 2 ? width / 2f : Math.Min(width, needed + 20f);
      float colX = columns == 2 ? x : x + (width - colWidth) / 2f;

      for (int i = 0; i < rest.Count; i++)
      {
        float cx = colX + (i % columns) * colWidth + (columns == 2 ? 3f : 0f);
        float cy = y + (i / columns) * Line + Line / 2f;
        float cw = colWidth - (columns == 2 ? 6f : 0f);
        Left((from + i + 1).ToString(), cx, cy, Dim);
        Left(Prepare(rest[i].Name, cw - rankWidth - valueWidth - 6f), cx + rankWidth, cy, avatars.ColorOf(rest[i].Name));
        Right(rest[i].Value.ToString(), cx + cw, cy, Color.White);
      }
      return y + ((rest.Count + columns - 1) / columns) * Line;
    }

    /// <summary>Largeur des <paramref name="groups"/> premiers groupes de detenteurs, separateurs compris.</summary>
    private static float HoldersWidth(List<List<string>> holders, int groups)
    {
      float w = 0f;
      for (int g = 0; g < Math.Min(groups, holders.Count); g++)
      {
        if (g > 0)
          w += Width(", ");
        for (int n = 0; n < holders[g].Count; n++)
          w += (n > 0 ? Width(" > ") : 0f) + Width(ForFont(holders[g][n]));
      }
      return w;
    }

    /// <summary>
    /// Un titre de la page 1, groupe comme sur la maquette : le titre (jaune) suivi du
    /// joueur (en couleur) sur la 1re ligne, la valeur (gris) dessous.
    /// </summary>
    private void AwardCell(TowerStatsView.AwardView award, float x, float y, float width)
    {
      string title = ForFont(award.Short);
      string value = ForFont(award.Value);
      float line1 = y + Line / 2f;
      float line2 = y + Line + Line / 2f;

      Left(title, x, line1, Gold);
      float gap = Width("  ");
      DrawParts(HoldersParts(award.Holders, width - Width(title) - gap), x + Width(title) + gap, line1);
      Left(Width(value) <= width ? value : ForFont(award.Number), x, line2, Dim);
    }

    /// <summary>
    /// Les detenteurs, chacun dans sa couleur : "A > B" pour un groupe, des virgules entre
    /// les egalites. Ce qui ne tient pas dans <paramref name="maxWidth"/> devient "+N" ; si
    /// meme le premier groupe ne tient pas, seul son premier nom est ecrit.
    /// </summary>
    private List<(string Text, Color Color)> HoldersParts(List<List<string>> holders, float maxWidth)
    {
      var parts = new List<(string Text, Color Color)>();
      if (holders.Count == 0)
        return parts;

      if (HoldersWidth(holders, 1) > maxWidth)
      {
        string first = holders[0][0];
        parts.Add((ForFont(first), avatars.ColorOf(first)));
        if (holders[0].Count > 1 || holders.Count > 1)
          parts.Add((" +" + (holders[0].Count - 1 + holders.Count - 1), Dim));
        return parts;
      }

      int shown = 0;
      for (int g = 0; g < holders.Count; g++)
      {
        var candidate = new List<(string Text, Color Color)>(parts);
        if (g > 0)
          candidate.Add((", ", Dim));
        for (int n = 0; n < holders[g].Count; n++)
        {
          if (n > 0)
            candidate.Add((" > ", Dim));
          candidate.Add((ForFont(holders[g][n]), avatars.ColorOf(holders[g][n])));
        }
        string more = g + 1 < holders.Count ? " +" + (holders.Count - g - 1) : "";
        if (g > 0 && candidate.Sum(p => Width(p.Text)) + Width(more) > maxWidth)
          break;
        parts = candidate;
        shown = g + 1;
      }
      if (shown < holders.Count)
        parts.Add((" +" + (holders.Count - shown), Dim));
      return parts;
    }

    private static void DrawParts(List<(string Text, Color Color)> parts, float x, float y)
    {
      foreach ((string text, Color color) in parts)
      {
        Left(text, x, y, color);
        x += Width(text);
      }
    }

    /// <summary>Les detenteurs alignes a droite (page TITRES DU SOIR).</summary>
    private void HoldersRight(List<List<string>> holders, float right, float y, float maxWidth)
    {
      List<(string Text, Color Color)> parts = HoldersParts(holders, maxWidth);
      DrawParts(parts, right - parts.Sum(p => Width(p.Text)), y);
    }

    // ------------------------------------------------------------------ tableaux

    private class Col
    {
      public string Header;
      public string Group;
      public bool LeftAlign;
      public float Width;
      public Func<int, (string Text, Color Color)> Cell;
    }

    /// <summary>
    /// Mesure les colonnes sur leur contenu. Si le tableau ne tient pas, l'espace entre
    /// colonnes se resserre (8, 6 puis 4 pixels), puis seulement les groupes de droite
    /// sont retires : jamais un mot coupe. Rend les colonnes gardees et la largeur totale.
    /// </summary>
    private static (List<Col>, float) Fit(List<Col> columns, int rows, float available)
    {
      var content = new Dictionary<Col, float>();
      foreach (Col c in columns)
      {
        float widest = Width(ForFont(c.Header));
        for (int r = 0; r < rows; r++)
          widest = Math.Max(widest, Width(c.Cell(r).Text));
        content[c] = widest;
      }

      var kept = columns.ToList();
      while (true)
      {
        foreach (float gap in new[] { 8f, 6f, 4f })
        {
          foreach (Col c in kept)
            c.Width = content[c] + gap;
          WidenForGroupTitles(kept);
          if (kept.Sum(c => c.Width) <= available)
            return (kept, kept.Sum(c => c.Width));
        }

        string lastGroup = kept[kept.Count - 1].Group;
        if (lastGroup == null || kept.All(c => c.Group == lastGroup || c.Group == null))
          return (kept, kept.Sum(c => c.Width));
        kept = kept.Where(c => c.Group != lastGroup).ToList();
      }
    }

    /// <summary>Un groupe plus etroit que son sur-titre s'elargit.</summary>
    private static void WidenForGroupTitles(List<Col> cols)
    {
      foreach (IGrouping<string, Col> group in cols.Where(c => c.Group != null).GroupBy(c => c.Group))
      {
        float span = group.Sum(c => c.Width);
        float need = Width(ForFont(group.Key)) + 6f;
        if (span < need)
          foreach (Col c in group)
            c.Width += (need - span) / group.Count();
      }
    }

    /// <summary>Dessine un tableau qui defile si besoin. Rend le bas du tableau.</summary>
    private float Table(List<Col> columns, int rows, Box box, float y)
    {
      (List<Col> cols, float total) = Fit(columns, rows, box.Width);
      float x0 = box.X + Math.Max(0f, (box.Width - total) / 2f);

      // Sur-titres et separateurs verticaux entre les groupes.
      bool groups = cols.Any(c => c.Group != null);
      if (groups)
      {
        float gx = x0;
        foreach (var run in Runs(cols))
        {
          float span = run.Sum(c => c.Width);
          if (run[0].Group != null)
          {
            Center(ForFont(run[0].Group), gx + span / 2f, y + Line / 2f, Gold);
            HLine(gx + 3f, y + Line - 1f, span - 6f, Frame * 0.5f);
          }
          gx += span;
        }
        y += Line;
      }

      float cx = x0;
      foreach (Col c in cols)
      {
        string header = ForFont(c.Header);
        if (c.LeftAlign)
          Left(header, cx + 3f, y + Line / 2f, Dim);
        else
          Center(header, cx + c.Width / 2f, y + Line / 2f, Dim);
        cx += c.Width;
      }
      y += Line + 1f;
      HLine(x0, y - 1f, total, Frame * 0.5f);

      int visible = Math.Max(1, (int)((box.Bottom - y) / Row));
      maxScroll = Math.Max(maxScroll, rows - visible);
      int first = Math.Min(Scroll, Math.Max(0, rows - visible));
      float tableTop = y;

      for (int n = 0; n < visible && first + n < rows; n++)
      {
        int r = first + n;
        if (r % 2 == 1)
          Draw.Rect(x0, y, total, Row, Stripe);
        cx = x0;
        foreach (Col c in cols)
        {
          (string text, Color color) = c.Cell(r);
          if (c.LeftAlign)
            Left(text, cx + 3f, y + Row / 2f, color);
          else
            Center(text, cx + c.Width / 2f, y + Row / 2f, color);
          cx += c.Width;
        }
        y += Row;
      }

      if (groups)
      {
        float sx = x0;
        foreach (var run in Runs(cols))
        {
          if (sx > x0)
            Draw.Rect(sx, tableTop - 2f * Line - 1f, 1f, y - (tableTop - 2f * Line - 1f), Frame * 0.5f);
          sx += run.Sum(c => c.Width);
        }
      }

      ScrollHint(box.Right, tableTop, visible * Row, first, Math.Max(0, rows - visible));
      return y;
    }

    private static IEnumerable<List<Col>> Runs(List<Col> cols)
    {
      var run = new List<Col>();
      foreach (Col c in cols)
      {
        if (run.Count > 0 && run[0].Group != c.Group)
        {
          yield return run;
          run = new List<Col>();
        }
        run.Add(c);
      }
      if (run.Count > 0)
        yield return run;
    }

    private static void ScrollHint(float right, float top, float height, int at, int max)
    {
      if (max <= 0)
        return;
      float thumb = Math.Max(4f, height / (max + 1));
      float offset = (height - thumb) * at / max;
      Draw.Rect(right, top, 1f, height, Color.Gray * 0.4f);
      Draw.Rect(right, top + offset, 1f, thumb, Color.White);
    }

    private (string, Color) Name(string name) => (ForFont(name), avatars.ColorOf(name));

    private static (string, Color) KillDeath(string text, bool good) =>
        (text, text == "-" ? Dim : (good ? Good : Bad));

    // ------------------------------------------------------------------ DETAIL DU SOIR

    private void RenderDetail(Box body)
    {
      List<TowerStatsView.TonightRow> rows = view.Tonight.Rows;
      var cols = new List<Col>
      {
        new Col { Header = "JOUEUR", LeftAlign = true, Cell = r => Name(rows[r].Name) },
        new Col { Header = "VIC", Group = "CE SOIR", Cell = r => (rows[r].Tonight.ToString(), Gold) },
        new Col { Header = "K", Group = "CE SOIR", Cell = r => (rows[r].Kills.ToString(), Color.White) },
        new Col { Header = "M", Group = "CE SOIR", Cell = r => (rows[r].Deaths.ToString(), Color.White) },
        new Col { Header = "K/M", Group = "CE SOIR", Cell = r => KillDeath(rows[r].KillDeath, rows[r].KillDeathGood) },
      };
      if (view.Tonight.Season != null)
      {
        cols.Add(new Col { Header = "VIC", Group = "SAISON", Cell = r => (rows[r].SeasonWins, Color.White) });
        cols.Add(new Col { Header = "%", Group = "SAISON", Cell = r => (rows[r].SeasonPercent, Color.White) });
      }
      if (view.AllTime != null)
      {
        cols.Add(new Col { Header = "VIC", Group = "TOUS", Cell = r => (rows[r].TotalWins, Color.White) });
        cols.Add(new Col { Header = "%", Group = "TOUS", Cell = r => (rows[r].TotalPercent, Color.White) });
      }
      Table(cols, rows.Count, body, body.Y + 2f);
    }

    // ------------------------------------------------------------------ TITRES DU SOIR

    private void RenderTitles(Box body)
    {
      List<TowerStatsView.AwardView> awards = view.Tonight.Awards;
      float height = 2f * Line + 3f;
      int visible = Math.Max(1, (int)(body.Height / height));
      maxScroll = Math.Max(0, awards.Count - visible);
      int first = Math.Min(Scroll, maxScroll);

      for (int n = 0; n < visible && first + n < awards.Count; n++)
      {
        TowerStatsView.AwardView a = awards[first + n];
        float y = body.Y + n * height;
        if ((first + n) % 2 == 1)
          Draw.Rect(body.X, y, body.Width, height - 1f, Stripe);
        string title = ForFont(a.Title);
        if (Width(title) > body.Width / 2f)
          title = ForFont(a.Short);
        Left(title, body.X + 2f, y + Line / 2f + 1f, Gold);
        HoldersRight(a.Holders, body.Right - 3f, y + Line / 2f + 1f, body.Width - Width(title) - 12f);
        string value = ForFont(a.Value);
        if (Width(value) > body.Width - 4f)
          value = ForFont(a.Number);
        Left(value, body.X + 2f, y + Line + Line / 2f + 1f, Dim);
      }
      ScrollHint(body.Right, body.Y, visible * height, first, maxScroll);
    }

    // ------------------------------------------------------------------ SAISON / TOUS LES TEMPS

    private void RenderPeriod(Box body, TowerStatsView.PeriodView period)
    {
      float y = body.Y;
      Left(ForFont(period.Summary), body.X, y + Line / 2f, Color.White);
      y += Line;
      if (!string.IsNullOrEmpty(period.Note))
      {
        Left(Prepare(period.Note, body.Width), body.X, y + Line / 2f, Dim);
        y += Line;
      }

      if (!many)
        y = Podium(period.Ranking.Entries, body.X, y + 1f, body.Width) + 2f;
      else
        y += 2f;

      List<TowerStatsView.PeriodRow> rows = period.Rows;
      var cols = new List<Col>
      {
        new Col { Header = "", LeftAlign = true, Cell = r => ((r + 1).ToString(), r < 3 ? Medals[r] : Dim) },
        new Col { Header = "JOUEUR", LeftAlign = true, Cell = r => Name(rows[r].Name) },
        new Col { Header = "VIC", Cell = r => (rows[r].Wins.ToString(), Gold) },
        new Col { Header = "%", Cell = r => (rows[r].Percent, Color.White) },
        new Col { Header = "SOIREES", Cell = r => (rows[r].EveningsWon.ToString(), Color.White) },
        new Col { Header = "K/M", Cell = r => KillDeath(rows[r].KillDeath, rows[r].KillDeathGood) },
        new Col { Header = "AUTO", Cell = r => (rows[r].SelfKills.ToString(), Color.White) },
      };
      Table(cols, rows.Count, body, y);
    }

    // ------------------------------------------------------------------ HISTORIQUE

    private void RenderHistory(Box body)
    {
      TowerStatsView.HistoryView h = view.History;
      float dateWidth = Width("00/00/00") + 10f;
      int n = Math.Max(1, h.Columns.Count);
      float col = Math.Min(64f, (body.Width - dateWidth) / n);
      float total = dateWidth + col * h.Columns.Count;
      float x0 = body.X + (body.Width - total) / 2f;
      float y = body.Y;

      Left("DATE", x0 + 2f, y + Line / 2f, Dim);
      for (int i = 0; i < h.Columns.Count; i++)
      {
        string name = ForFont(h.Columns[i]);
        string label = many || Width(name) > col - 4f ? name.Substring(0, Math.Min(2, name.Length)) : name;
        Center(label, x0 + dateWidth + col * i + col / 2f, y + Line / 2f, avatars.ColorOf(h.Columns[i]));
      }
      y += Line + 1f;
      HLine(x0, y - 1f, total, Frame * 0.5f);

      int lines = h.Rows.Count + (h.Truncated ? 1 : 0);
      int visible = Math.Max(1, (int)((body.Bottom - y) / Row));
      maxScroll = Math.Max(0, lines - visible);
      int first = Math.Min(Scroll, maxScroll);

      for (int k = 0; k < visible && first + k < lines; k++)
      {
        int index = first + k;
        float cy = y + k * Row + Row / 2f;
        if (index >= h.Rows.Count)
        {
          Left("...", x0 + 2f, cy, Dim);
          break;
        }
        TowerStatsView.HistoryRow r = h.Rows[index];
        if (index % 2 == 1)
          Draw.Rect(x0, y + k * Row, total, Row, Stripe);
        Left(r.Date, x0 + 2f, cy, Color.White);
        for (int i = 0; i < h.Columns.Count; i++)
        {
          bool winner = r.Winners.Contains(h.Columns[i]);
          Center(r.Wins[i].ToString(), x0 + dateWidth + col * i + col / 2f, cy, winner ? Gold : Dim);
        }
      }
      ScrollHint(body.Right, y, visible * Row, first, maxScroll);
    }
  }
}
