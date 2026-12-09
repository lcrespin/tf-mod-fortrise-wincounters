using System;
using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Monocle;
using TowerFall;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Petites briques de dessin de l'ecran de fin : texte, coupe, rectangles.
  ///
  /// Tout le texte est a l'echelle 1 : la police du jeu est un bitmap, et reduite elle
  /// perd des lignes de pixels. Un texte trop long est donc COUPE, jamais reduit.
  /// </summary>
  public static class TowerStatsDrawing
  {
    public static readonly Color Gold = new Color(230, 180, 40);
    public static readonly Color Silver = new Color(170, 180, 195);
    public static readonly Color Bronze = new Color(190, 110, 55);
    public static readonly Color Good = new Color(110, 220, 110);
    public static readonly Color Bad = new Color(235, 90, 80);

    /// <summary>
    /// Rend un texte du site dessinable : majuscules, accents retires (e -> E), et tout
    /// caractere absent de la police supprime - un seul ferait lever MeasureString en
    /// plein rendu, a chaque image.
    /// </summary>
    public static string ForFont(string text)
    {
      if (string.IsNullOrEmpty(text))
        return "";

      string decomposed = text.Replace("→", ">").Normalize(NormalizationForm.FormD).ToUpperInvariant();
      var kept = new StringBuilder(decomposed.Length);

      foreach (char c in decomposed)
      {
        if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
          continue;
        if (c == ' ' || TFGame.Font.Characters.Contains(c))
          kept.Append(c);
      }

      return string.Join(" ", kept.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static float Width(string text)
    {
      return string.IsNullOrEmpty(text) ? 0f : TFGame.Font.MeasureString(text).X;
    }

    /// <summary>Coupe un texte DEJA passe par ForFont pour qu'il tienne dans maxWidth, avec un point final.</summary>
    public static string Fit(string text, float maxWidth)
    {
      if (string.IsNullOrEmpty(text) || Width(text) <= maxWidth)
        return text ?? "";

      for (int length = text.Length - 1; length > 0; length--)
      {
        string cut = text.Substring(0, length).TrimEnd() + ".";
        if (Width(cut) <= maxWidth)
          return cut;
      }
      return "";
    }

    /// <summary>ForFont puis Fit : le cas courant.</summary>
    public static string Prepare(string text, float maxWidth)
    {
      return Fit(ForFont(text), maxWidth);
    }

    public static void Left(string text, float x, float y, Color color)
    {
      Pixel(text, new Vector2(x, y), color, new Vector2(0f, 0.5f));
    }

    public static void Center(string text, float x, float y, Color color)
    {
      Pixel(text, new Vector2(x, y), color, new Vector2(0.5f, 0.5f));
    }

    public static void Right(string text, float x, float y, Color color)
    {
      Pixel(text, new Vector2(x, y), color, new Vector2(1f, 0.5f));
    }

    /// <summary>
    /// Centrer un texte de largeur impaire le place sur un demi-pixel, et la police
    /// pixel perd alors une colonne. Le coin haut-gauche est donc arrondi.
    /// </summary>
    private static void Pixel(string text, Vector2 at, Color color, Vector2 justify)
    {
      if (string.IsNullOrEmpty(text))
        return;
      Vector2 size = TFGame.Font.MeasureString(text);
      var topLeft = new Vector2(
          (float)Math.Round(at.X - size.X * justify.X),
          (float)Math.Round(at.Y - size.Y * justify.Y));
      Draw.OutlineTextJustify(TFGame.Font, text, topLeft, color, Color.Black, Vector2.Zero, 1f);
    }

    public static void HLine(float x, float y, float width, Color color)
    {
      Draw.Rect(x, y, width, 1f, color);
    }
  }
}
