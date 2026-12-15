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
