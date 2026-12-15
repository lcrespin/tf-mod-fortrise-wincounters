using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Les images du jeu reprises par l'ecran de fin : pictos des recompenses, couronne,
  /// fleche du choix d'arc, barre de pierre aux rubis. Chargees une fois, a la demande ;
  /// une image absente (autre version du jeu) est simplement omise.
  /// </summary>
  public static class TowerStatsSprites
  {
    /// <summary>Notre titre (forme longue ou courte) -> picto de recompense du jeu (48 x 14).</summary>
    private static readonly Dictionary<string, string> AwardOf = new(StringComparer.OrdinalIgnoreCase)
    {
      ["TUEUR"] = "mostLethal", ["SERIE"] = "overachieverAward", ["BOURREAU"] = "vendettaAward", ["BOUCHER"] = "vendettaAward",
      ["KAMIKAZE"] = "happyAccidentAward", ["SUICIDE"] = "happyAccidentAward", ["CLUTCH"] = "nervesOfSteelAward",
      ["COMEBACK"] = "comebackKing", ["RETOUR"] = "comebackKing", ["SNIPER"] = "eagleEyeAward", ["PRUDENT"] = "mostEvasive",
      ["CIBLE"] = "marksmanshipAward", ["ZEN"] = "mostZen", ["POULIDOR"] = "consolationPrize", ["SECOND"] = "consolationPrize",
      ["PAILLASS"] = "superBooper", ["TAPIS"] = "superBooper", ["CREPE"] = "mostCompressed", ["RONCES"] = "greenThumbAward",
      ["GRILLADE"] = "mostReckless", ["GRILLE"] = "mostReckless", ["BOUM"] = "bottleRocketAward",
      ["REGULIER"] = "ironmanAward", ["NORMAL"] = "ironmanAward",
    };

    private static readonly Dictionary<string, Subtexture> cache = new();

    private static Subtexture Get(Atlas atlas, string name)
    {
      string key = (atlas == TFGame.Atlas ? "a:" : "m:") + name;
      if (cache.TryGetValue(key, out Subtexture known))
        return known;
      Subtexture found = null;
      try { found = atlas?[name]; }
      catch (Exception) { }
      cache[key] = found;
      return found;
    }

    public static Subtexture Award(string title) =>
        title != null && AwardOf.TryGetValue(title.Trim(), out string name) ? Get(TFGame.MenuAtlas, "awards/" + name) : null;

    public static Subtexture Crown => Get(TFGame.Atlas, "versus/crown");
    public static Subtexture Arrow => Get(TFGame.MenuAtlas, "bowSelectionArrow");
    public static Subtexture Eye => Get(TFGame.MenuAtlas, "questResults/goldEye");

    /// <summary>Une image a taille reelle, centree en (x, y), tournee de rotation (radians).</summary>
    public static void Centered(Subtexture texture, float x, float y, float rotation = 0f, Color? color = null)
    {
      if (texture == null)
        return;
      var origin = new Vector2(texture.Width / 2f, texture.Height / 2f);
      Draw.Texture(texture, new Vector2((float)Math.Round(x), (float)Math.Round(y)), color ?? Color.White, origin, 1f, rotation);
    }

    /// <summary>Pareil, avec un contour noir d'un pixel, comme le texte du jeu.</summary>
    public static void Outlined(Subtexture texture, float x, float y, float rotation = 0f, float alpha = 1f)
    {
      if (texture == null)
        return;
      for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
          if (dx != 0 || dy != 0)
            Centered(texture, x + dx, y + dy, rotation, Color.Black * alpha);
      Centered(texture, x, y, rotation, Color.White * alpha);
    }

    // ------------------------------------------------------------------ cadres des resultats

    /// <summary>Largeur des cadres de l'ecran de resultats du jeu (versusResults/bg et winnerbg).</summary>
    public const int FrameWidth = 74;
    private const int FrameCap = 14, FrameTop = 120, FrameSlice = 10, FrameBottom = 80;
    private static readonly Dictionary<(bool, int, int, int, int), Subtexture> frameParts = new();

    private static Subtexture FramePart(bool gold, int x, int y, int w, int h)
    {
      var key = (gold, x, y, w, h);
      if (frameParts.TryGetValue(key, out Subtexture part))
        return part;
      Subtexture frame = Get(TFGame.MenuAtlas, gold ? "versusResults/winnerbg" : "versusResults/bg");
      part = frame == null ? null : new Subtexture(frame, x, y, w, h);
      frameParts[key] = part;
      return part;
    }

    /// <summary>
    /// Le cadre de colonne du jeu, mur de pierre ou mur dore, de largeur w (74 au plus) et
    /// de hauteur h : plus haut, une tranche de mur sans rubis est repetee ; plus etroit, le
    /// milieu est retire et les deux murs gardes. Faux si l'image manque.
    /// </summary>
    public static bool GameFrame(float x, float y, int w, int h, bool gold)
    {
      if (FramePart(gold, 0, 0, 1, 1) == null)
        return false;
      w = Math.Min(w, FrameWidth);
      int left = w / 2, right = w - left;
      int x0 = (int)Math.Round(x), y0 = (int)Math.Round(y);
      FrameColumn(gold, x0, y0, 0, left, h);
      FrameColumn(gold, x0 + left, y0, FrameWidth - right, right, h);
      return true;
    }

    /// <summary>
    /// Une moitie de cadre : le chapiteau a rubis toujours entier, le bas effrite (raccourci
    /// sur un pilier court), et entre les deux le mur, prolonge par une tranche repetee.
    /// </summary>
    private static void FrameColumn(bool gold, int x, int y, int sx, int sw, int h)
    {
      int cap = Math.Min(FrameCap, h);
      Draw.Texture(FramePart(gold, sx, 0, sw, cap), new Vector2(x, y), Color.White);
      int foot = Math.Min(FrameBottom, (h - cap) * 2 / 3);
      int wall = h - cap - foot;
      int straight = Math.Min(wall, FrameTop - FrameCap);
      if (straight > 0)
        Draw.Texture(FramePart(gold, sx, FrameCap, sw, straight), new Vector2(x, y + cap), Color.White);
      for (int done = straight; done < wall; done += FrameSlice)
        Draw.Texture(FramePart(gold, sx, FrameTop, sw, Math.Min(FrameSlice, wall - done)), new Vector2(x, y + cap + done), Color.White);
      if (foot > 0)
        Draw.Texture(FramePart(gold, sx, FrameTop + FrameBottom - foot, sw, foot), new Vector2(x, y + cap + wall), Color.White);
    }

    // ------------------------------------------------------------------ panneau de pierre

    private static readonly Dictionary<(string, int, int), Subtexture> panelParts = new();

    /// <summary>Un morceau du panneau des menus du jeu (panel/...), recoupe a w x h et garde en cache.</summary>
    private static Subtexture PanelPart(string name, int w, int h)
    {
      var key = (name, w, h);
      if (panelParts.TryGetValue(key, out Subtexture part))
        return part;
      Subtexture whole = Get(TFGame.MenuAtlas, "panel/" + name);
      part = whole == null ? null : w >= whole.Width && h >= whole.Height ? whole : new Subtexture(whole, 0, 0, Math.Min(w, whole.Width), Math.Min(h, whole.Height));
      panelParts[key] = part;
      return part;
    }

    /// <summary>
    /// Le cadre de pierre aux rubis des menus du jeu (panel/topLeft... bottomRight), autour
    /// d'un fond noir. Faux si une image manque.
    /// </summary>
    public static bool StonePanel(float x, float y, int w, int h, Color inside)
    {
      Subtexture tl = PanelPart("topLeft", 99, 99), tr = PanelPart("topRight", 99, 99), bl = PanelPart("bottomLeft", 99, 99), br = PanelPart("bottomRight", 99, 99);
      Subtexture top = PanelPart("top", 99, 99), bottom = PanelPart("bottom", 99, 99), left = PanelPart("left", 99, 99), right = PanelPart("right", 99, 99);
      if (tl == null || tr == null || bl == null || br == null || top == null || bottom == null || left == null || right == null)
        return false;
      int x0 = (int)Math.Round(x), y0 = (int)Math.Round(y), c = tl.Width;
      Draw.Rect(x0 + 3, y0 + 3, w - 6, h - 6, inside);
      for (int dx = c; dx < w - c; dx += top.Width)
      {
        int part = Math.Min(top.Width, w - c - dx);
        Draw.Texture(PanelPart("top", part, top.Height), new Vector2(x0 + dx, y0), Color.White);
        Draw.Texture(PanelPart("bottom", part, bottom.Height), new Vector2(x0 + dx, y0 + h - bottom.Height), Color.White);
      }
      for (int dy = c; dy < h - c; dy += left.Height)
      {
        int part = Math.Min(left.Height, h - c - dy);
        Draw.Texture(PanelPart("left", left.Width, part), new Vector2(x0, y0 + dy), Color.White);
        Draw.Texture(PanelPart("right", right.Width, part), new Vector2(x0 + w - right.Width, y0 + dy), Color.White);
      }
      Draw.Texture(tl, new Vector2(x0, y0), Color.White);
      Draw.Texture(tr, new Vector2(x0 + w - tr.Width, y0), Color.White);
      Draw.Texture(bl, new Vector2(x0, y0 + h - bl.Height), Color.White);
      Draw.Texture(br, new Vector2(x0 + w - br.Width, y0 + h - br.Height), Color.White);
      return true;
    }

    // ------------------------------------------------------------------ barre de pierre

    private const int BarTop = 12;
    private const int Cap = 24;
    private static Subtexture barLeft, barMiddle, barRight;
    private static readonly Dictionary<int, Subtexture> barEnds = new();

    /// <summary>Hauteur de la barre dessinee.</summary>
    public const float BarHeight = 10f;

    /// <summary>La barre de pierre aux rubis (questResults/bottom), etiree par le milieu, de left a right.</summary>
    public static void StoneBar(float left, float right, float y)
    {
      if (barLeft == null)
      {
        Subtexture bar = Get(TFGame.MenuAtlas, "questResults/bottom");
        if (bar == null)
        {
          Draw.Rect(left, y, right - left, BarHeight, new Color(60, 58, 68));
          return;
        }
        int h = bar.Height - BarTop;
        barLeft = new Subtexture(bar, 0, BarTop, Cap, h);
        barMiddle = new Subtexture(bar, Cap + 8, BarTop, 40, h);
        barRight = new Subtexture(bar, bar.Width - Cap, BarTop, Cap, h);
      }

      int x0 = (int)Math.Round(left), x1 = (int)Math.Round(right), top = (int)Math.Round(y);
      Draw.Texture(barLeft, new Vector2(x0, top), Color.White);
      for (int x = x0 + Cap; x < x1 - Cap; x += barMiddle.Width)
      {
        int part = Math.Min(barMiddle.Width, x1 - Cap - x);
        if (part == barMiddle.Width)
          Draw.Texture(barMiddle, new Vector2(x, top), Color.White);
        else
        {
          // Le dernier morceau, plus court : cree une fois par largeur, pas a chaque image.
          if (!barEnds.TryGetValue(part, out Subtexture end))
            barEnds[part] = end = new Subtexture(barMiddle, 0, 0, part, barMiddle.Height);
          Draw.Texture(end, new Vector2(x, top), Color.White);
        }
      }
      Draw.Texture(barRight, new Vector2(x1 - Cap, top), Color.White);
    }
  }
}
