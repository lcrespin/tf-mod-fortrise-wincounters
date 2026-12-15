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
    /// <summary>Vitesse du bandeau, en pixels par image (30 par seconde).</summary>
    private const float TickerSpeed = 0.5f;
    /// <summary>La colonne des libelles des pages en tableau.</summary>
    private const float LabelWidth = 56f;

    private static readonly Color Frame = new Color(120, 100, 160);
    private static readonly Color GoldDark = new Color(150, 100, 30);
    private static readonly Color Stone = new Color(92, 90, 100);
    private static readonly Color StoneDark = new Color(50, 48, 58);
    private static readonly Color Ruby = new Color(200, 20, 30);
    private static readonly Color Musing = new Color(190, 170, 230);
    private static readonly Color Backdrop = Color.Black * 0.55f;
    private static readonly Color Inside = new Color(17, 17, 17);
    private static readonly Color PortraitEdge = new Color(110, 90, 80);
    private static readonly Color Dim = new Color(166, 157, 189);
    private static readonly Color Column = Color.White * 0.05f;
    private static readonly Color Leader = new Color(230, 180, 40) * 0.2f;
    private static readonly Color[] Medals = { Gold, Silver, Bronze };

    private readonly TowerStatsView view;
    private readonly TowerStatsAvatars avatars;

    private int page;
    private int period;
    private int scroll;
    private int maxScroll;
    private float tickerOffset;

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
      tickerOffset += TickerSpeed;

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

      // Pas de panneau : les cadres du jeu sont masques, on garde son voile sur le niveau.
      (string title, string subtitle, string help) = Texts();
      float left = area.X + 5f;
      float right = area.Right - 5f;
      float y = area.Y + 7f;
      string pager = $"{page + 1}/{view.Pages.Count}";
      title = ForFont(title);
      TowerStatsSprites.Centered(TowerStatsSprites.Crown, left + 5f, y);
      float titleLeft = left + 12f;
      Left(title, titleLeft, y, Gold);
      float afterTitle = titleLeft + Width(title) + 4f;
      if (UpDown())
      {
        // Haut / bas possible ici : deux petites fleches a cote du titre.
        TowerStatsSprites.Outlined(TowerStatsSprites.Arrow, afterTitle + 5f, y, MathHelper.PiOver2);
        TowerStatsSprites.Outlined(TowerStatsSprites.Arrow, afterTitle + 15f, y, -MathHelper.PiOver2);
        afterTitle += 22f;
      }
      Right(pager, right, y, Dim);
      Right(Prepare(subtitle, right - afterTitle - Width(pager) - 14f), right - Width(pager) - 10f, y, Color.White);

      float barTop = area.Bottom - TowerStatsSprites.BarHeight - 2f;
      var body = new Box(area.X + 2f, area.Y + HeaderHeight, area.Width - 4f, barTop - area.Y - HeaderHeight - 2f);
      Footer(area, barTop, help);

      // Les pages en tableau dans le cadre de pierre des menus du jeu (fond noir leger sinon).
      if (Current == TowerStatsView.PageKind.Details || Current == TowerStatsView.PageKind.History)
      {
        if (TowerStatsSprites.StonePanel(body.X, body.Y, (int)body.Width, (int)body.Height, Inside))
          body = new Box(body.X + 6f, body.Y + 5f, body.Width - 12f, body.Height - 10f);
        else
          Draw.Rect(body.X, body.Y, body.Width, body.Height, Backdrop);
      }

      switch (Current)
      {
        case TowerStatsView.PageKind.Tonight: RenderTonight(body); break;
        case TowerStatsView.PageKind.Details: RenderDetails(body); break;
        case TowerStatsView.PageKind.Rankings: RenderRankings(body); break;
        default: RenderHistory(body); break;
      }
    }

    private bool UpDown() =>
        (Current == TowerStatsView.PageKind.Rankings && view.Periods.Count > 1)
        || (Current == TowerStatsView.PageKind.History && maxScroll > 0);

    // ------------------------------------------------------------------ barre du bas

    /// <summary>La barre de pierre : fleche gauche, bandeau (ou aide), fleche droite.</summary>
    private void Footer(Rectangle area, float top, string help)
    {
      float left = area.X + 3f, right = area.Right - 3f, cy = top + TowerStatsSprites.BarHeight / 2f;
      TowerStatsSprites.StoneBar(left, right, top);
      TowerStatsSprites.Outlined(TowerStatsSprites.Arrow, left + 9f, cy, 0f, page > 0 ? 1f : 0.3f);
      TowerStatsSprites.Outlined(TowerStatsSprites.Arrow, right - 9f, cy, MathHelper.Pi, page < view.Pages.Count - 1 ? 1f : 0.3f);

      if (Ticker(left + 19f, right - 19f, cy))
        return;
      Center(ForFont(help), (left + right) / 2f, cy, Color.White);
    }

    private enum PieceKind { Text, Crown, Eye }

    private struct Piece
    {
      public PieceKind Kind;
      public string Text;
      public Color Color;
      public float Width;
      /// <summary>Largeur de chaque lettre : le bandeau ne dessine que les lettres visibles.</summary>
      public float[] Letters;
    }

    private List<Piece> pieces;
    private float tickerLength;

    /// <summary>Les phrases du serveur, mises en morceaux une fois pour toutes.</summary>
    private void BuildTicker()
    {
      pieces = new List<Piece>();
      void Add(string text, Color color, float gap)
      {
        text = ForFont(text);
        if (text == "")
          return;
        var letters = new float[text.Length];
        // La place de chaque lettre DANS le texte (espaces et approche compris) : la
        // difference des largeurs de ce qui precede, pour garder l'espacement du jeu.
        float before = 0f;
        for (int i = 0; i < text.Length; i++)
        {
          float upTo = Width(text.Substring(0, i + 1));
          letters[i] = upTo - before;
          before = upTo;
        }
        pieces.Add(new Piece { Kind = PieceKind.Text, Text = text, Color = color, Letters = letters, Width = letters.Sum() + gap });
      }

      foreach (TowerStatsTickerItem item in view.Ticker)
      {
        if (item.Player != null)
        {
          Add(item.Player + " :", avatars.ColorOf(item.Player), 3f);
          Add("\"" + item.Text + "\"", Color.White, 6f);
        }
        else
        {
          // Une phrase sans nom : la machine qui pense tout haut, avec son oeil.
          pieces.Add(new Piece { Kind = PieceKind.Eye, Width = 13f });
          Add(item.Text, Musing, 6f);
        }
        pieces.Add(new Piece { Kind = PieceKind.Crown, Width = 16f });
      }
      tickerLength = pieces.Sum(p => p.Width);
    }

    /// <summary>Fait defiler le bandeau entre left et right ; faux s'il n'y a rien a montrer.</summary>
    private bool Ticker(float left, float right, float cy)
    {
      if (pieces == null)
        BuildTicker();
      if (tickerLength <= 0f)
        return false;

      // Le bandeau entre par la droite puis boucle, une copie suivant l'autre.
      // Arrondi au pixel : sinon les lettres tombent entre deux pixels et tremblent.
      float x = (float)Math.Round(right - tickerOffset % (tickerLength + (right - left)));
      for (int copy = 0; copy < 2 && x < right; copy++)
      {
        foreach (Piece p in pieces)
        {
          if (x >= right)
            break;
          if (x + p.Width > left)
            DrawPiece(p, x, cy, left, right);
          x += p.Width;
        }
        x += right - left;
      }
      return true;
    }

    private static void DrawPiece(Piece p, float x, float cy, float left, float right)
    {
      if (p.Kind != PieceKind.Text)
      {
        float cx = x + (p.Kind == PieceKind.Crown ? 8f : 5f);
        if (cx - 6f >= left && cx + 6f <= right)
          TowerStatsSprites.Centered(p.Kind == PieceKind.Crown ? TowerStatsSprites.Crown : TowerStatsSprites.Eye, cx, cy);
        return;
      }
      for (int i = 0; i < p.Text.Length; i++)
      {
        float w = p.Letters[i];
        if (x >= left && x + w <= right && p.Text[i] != ' ')
          Left(p.Text.Substring(i, 1), x, cy, p.Color);
        x += w;
      }
    }

    private (string Title, string Subtitle, string Help) Texts()
    {
      switch (Current)
      {
        case TowerStatsView.PageKind.Tonight:
          return ("CE SOIR", view.Subtitle, view.Pages.Count > 1 ? "PLUS DE STATS" : "");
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

    /// <summary>
    /// CE SOIR, une colonne par joueur dans les cadres de l'ecran de resultats du jeu :
    /// - 2 a 4 joueurs : cadre entier, grand portrait ;
    /// - 5 et 6 : cadre retreci, petit portrait ;
    /// - 7 et 8 : cadre simple, sans gemme ni picto.
    /// </summary>
    private void RenderTonight(Box body)
    {
      List<TowerStatsView.PlayerView> players = view.Players;
      int n = players.Count;
      bool real = n <= 6, big = n <= 4;
      float slot = Math.Min(TowerStatsSprites.FrameWidth + 4f, body.Width / n);
      int frameWidth = real ? (int)Math.Min(TowerStatsSprites.FrameWidth, slot - 2f) : (int)slot - 1;
      float x0 = body.X + (body.Width - slot * n) / 2f;
      float top = body.Y + 9f, bottom = body.Bottom;
      int frameHeight = (int)(bottom - top);

      for (int i = 0; i < n; i++)
      {
        TowerStatsView.PlayerView p = players[i];
        float cx = x0 + slot * (i + 0.5f);
        float fx = (float)Math.Round(cx - frameWidth / 2f);
        bool framed = real && TowerStatsSprites.GameFrame(fx, top, frameWidth, frameHeight, p.LeadsTonight);
        if (!framed)
          ColumnFrame(fx, top, frameWidth, frameHeight, p.LeadsTonight);

        // La gemme de l'archer sur le haut du cadre, comme dans le jeu.
        if (framed)
          avatars.DrawGem(p.Name, cx, top - 3f);

        float portrait = big ? 50f : 25f;
        float py = top + (framed ? 12f : 4f);
        if (big)
          Draw.Rect(cx - 26f, py - 1f, 52f, 52f, p.LeadsTonight ? Gold : PortraitEdge);
        avatars.DrawPortrait(p.Name, cx, py + portrait / 2f, p.LeadsTonight, portrait);

        float inner = frameWidth - (framed ? 12f : 4f);
        float y = py + portrait + 5f;
        Center(Prepare(p.Name, inner + 4f), cx, y, avatars.ColorOf(p.Name));
        y += 8f;

        // Tout sous la photo : le soir en gros, puis saison et total.
        y += 3f;
        Center("SOIR", cx, y, Dim);
        y += 14f;
        Big(p.Tonight.ToString(), cx, y, p.LeadsTonight ? Gold : Color.White, big ? 3f : 2f);
        y += big ? 15f : 12f;
        if (big && view.HasSeason && view.HasTotal)
        {
          Cumul("SAISON", p.Season, p.LeadsSeason, cx - inner / 4f - 1f, y);
          y = Cumul("TOTAL", p.Total, p.LeadsTotal, cx + inner / 4f + 1f, y);
        }
        else
        {
          if (view.HasSeason)
            y = Cumul("SAISON", p.Season, p.LeadsSeason, cx, y);
          if (view.HasTotal)
            y = Cumul("TOTAL", p.Total, p.LeadsTotal, cx, y);
        }
        y += 3f;

        // Un titre entier ou rien : le dernier saute s'il ne tient pas avant le bas effrite.
        float floor = bottom - (framed ? 5f : 3f);
        foreach (TowerStatsView.TitleView title in p.Titles)
        {
          Subtexture icon = framed ? TowerStatsSprites.Award(ForFont(title.Title)) : null;
          List<string> lines = Wrap(title.Text, inner);
          float need = (icon != null ? 16f : 0f) + lines.Count * (Line - 1f) + Line / 2f;
          if (y + need > floor)
            break;
          if (icon != null)
          {
            TowerStatsSprites.Centered(icon, cx, y + 3f);
            y += 16f;
          }
          Center(TitleFor(title.Title, inner + 2f), cx, y, Gold);
          foreach (string line in lines)
          {
            y += Line - 1f;
            Center(line, cx, y, Color.White);
          }
          y += Line + 2f;
        }
      }
    }

    /// <summary>Cadre simple (7 et 8 joueurs) : deux liseres or ou pierre, rubis aux coins.</summary>
    private static void ColumnFrame(float x, float y, float w, float h, bool gold)
    {
      Draw.Rect(x, y, w, h, gold ? GoldDark : StoneDark);
      Draw.Rect(x + 1f, y + 1f, w - 2f, h - 2f, gold ? Gold : Stone);
      Draw.Rect(x + 2f, y + 2f, w - 4f, h - 4f, Inside);
      foreach (float px in new[] { x + 1f, x + w - 3f })
        foreach (float py in new[] { y + 1f, y + h - 3f })
          Draw.Rect(px, py, 2f, 2f, Ruby);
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
        avatars.DrawPortrait(name, cx, body.Y + 2f + AvatarSize / 2f, view.Players[i].LeadsTonight);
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

    /// <summary>
    /// Le podium : un pilier par joueur, du premier au dernier, taille dans les cadres du
    /// jeu comme la page CE SOIR (or pour le premier, pierre aux rubis pour les autres ;
    /// cadre simple a 7-8). Dans le pilier : la place, puis les victoires.
    /// </summary>
    private void RenderRankings(Box body)
    {
      const float lowest = 52f;
      List<TowerStatsView.PeriodRow> rows = view.Periods[period].Rows;
      int n = rows.Count;
      bool real = n <= 6;
      float slot = Math.Min(TowerStatsSprites.FrameWidth + 4f, body.Width / n);
      int pillarWidth = real ? (int)Math.Min(TowerStatsSprites.FrameWidth, slot - 2f) : (int)slot - 1;
      float x0 = body.X + (body.Width - slot * n) / 2f;
      float foot = body.Bottom;
      float highest = foot - body.Y - AvatarSize - 22f;
      int best = Math.Max(1, rows[0].Wins);

      for (int i = 0; i < n; i++)
      {
        TowerStatsView.PeriodRow r = rows[i];
        float cx = x0 + slot * (i + 0.5f);
        int height = (int)Math.Round(lowest + (highest - lowest) * r.Wins / best);
        float top = foot - height;
        float px = (float)Math.Round(cx - pillarWidth / 2f);
        bool first = r.Rank == 1;
        if (!(real && TowerStatsSprites.GameFrame(px, top, pillarWidth, height, first)))
          ColumnFrame(px, top, pillarWidth, height, first);

        // Dans le pilier : la place en couleur de medaille, puis les victoires.
        Color medal = r.Rank <= 3 ? Medals[r.Rank - 1] : Dim;
        Center(r.Rank == 1 ? "1ER" : r.Rank + "E", cx, top + 13f, medal);
        Center(Width("VICTOIRES") <= pillarWidth - 10f ? "VICTOIRES" : "VICT.", cx, top + 24f, Dim);
        Big(r.Wins.ToString(), cx, top + 36f, first ? Gold : Color.White, 2f);

        // Au-dessus : le nom, le portrait, la couronne du premier.
        Center(Prepare(r.Name, slot), cx, top - 5f, avatars.ColorOf(r.Name));
        avatars.DrawPortrait(r.Name, cx, top - 11f - AvatarSize / 2f, first);
        if (first)
          TowerStatsSprites.Centered(TowerStatsSprites.Crown, cx, top - 11f - AvatarSize - 4f);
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
