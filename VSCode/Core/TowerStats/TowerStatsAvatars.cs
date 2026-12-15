using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Monocle;
using MonoMod.Utils;
using TowerFall;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// L'avatar de chaque joueur : le portrait de l'archer qu'il a choisi.
  ///
  /// Sur l'ecran de fin, on prend le portrait que le cadre du jeu affiche VRAIMENT
  /// (champ <c>portrait</c> de VersusPlayerMatchResults) : c'est celui de victoire ou
  /// de defaite, deja remplace par le mod Archer si le profil a une image a lui, et
  /// celui des archers ajoutes par un mod. Replis, dans l'ordre : le portrait de
  /// l'ArcherData, un carre de la couleur de l'archer avec l'initiale, un carre gris.
  ///
  /// Les Subtexture sont creees une fois, a la construction, jamais a chaque image.
  /// </summary>
  public class TowerStatsAvatars
  {
    /// <summary>Le visage : un carre de 20 pixels dans le haut du portrait (50 x 50 dans le jeu).</summary>
    private const int FaceSize = 20;
    private const int FaceTop = 4;

    private class Avatar
    {
      public Subtexture Full;
      public Subtexture Face;
      /// <summary>Portraits de victoire et de defaite (les memes si le mod Archer en impose un).</summary>
      public Subtexture Win;
      public Subtexture Lose;
      /// <summary>La gemme de l'archer, une image de 20 x 20.</summary>
      public Subtexture Gem;
      public Color Color = Color.Gray;
    }

    /// <summary>Les joueurs, dans l'ordre ou ils ont ete ajoutes.</summary>
    public List<string> Names { get; } = new();

    private readonly Dictionary<string, Avatar> byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Depuis les cadres de l'ecran de fin (a appeler quand tous les postfix sont passes).</summary>
    public static TowerStatsAvatars FromResults(IEnumerable<VersusPlayerMatchResults> frames)
    {
      var avatars = new TowerStatsAvatars();
      foreach (VersusPlayerMatchResults frame in frames)
      {
        try
        {
          var dyn = DynamicData.For(frame);
          int playerIndex = dyn.Get<int>("playerIndex");
          string name = ProfilesImport.GetPlayerName(playerIndex);

          var avatar = new Avatar { Color = ArcherColor(playerIndex) };
          Image portrait = dyn.Get<Image>("portrait");
          if (portrait != null && portrait.Texture != null)
            avatar.Full = new Subtexture(portrait.Texture, portrait.ClipRect);
          else
            avatar.Full = ArcherPortrait(TFGame.Characters[playerIndex], TFGame.AltSelect[playerIndex]);
          SetWinLose(avatar, TFGame.Characters[playerIndex], TFGame.AltSelect[playerIndex], portrait);

          try
          {
            var gem = dyn.Get<Sprite<string>>("gem");
            if (gem != null && gem.Texture != null)
              avatar.Gem = new Subtexture(gem.Texture, gem.ClipRect);
          }
          catch (Exception) { }
          avatar.Gem ??= GemOf(TFGame.Characters[playerIndex]);

          avatar.Face = FaceOf(avatar.Full);
          avatars.byName[name] = avatar;
          avatars.Names.Add(name);
        }
        catch (Exception ex)
        {
          Logger.Info($"[TowerStats] avatar indisponible : {ex.Message}");
        }
      }
      return avatars;
    }

    /// <summary>Pour l'apercu : des archers du jeu, un par nom fictif.</summary>
    public static TowerStatsAvatars ForPreview(IEnumerable<string> names)
    {
      var avatars = new TowerStatsAvatars();
      int index = 0;
      foreach (string name in names)
      {
        int count = Math.Max(1, ArcherData.Archers?.Length ?? 1);
        int character = index % count;
        var avatar = new Avatar { Full = ArcherPortrait(character, ArcherData.ArcherTypes.Normal) };
        SetWinLose(avatar, character, ArcherData.ArcherTypes.Normal, null);
        avatar.Gem = GemOf(character);
        try { avatar.Color = ArcherData.Get(character, ArcherData.ArcherTypes.Normal).ColorA; }
        catch (Exception) { }
        avatar.Face = FaceOf(avatar.Full);
        avatars.byName[name] = avatar;
        avatars.Names.Add(name);
        index++;
      }
      return avatars;
    }

    /// <summary>
    /// Victoire et defaite de l'archer. Si le cadre du jeu montre une autre image (le mod
    /// Archer avec une image de profil), on garde celle-la pour les deux.
    /// </summary>
    private static void SetWinLose(Avatar avatar, int character, ArcherData.ArcherTypes type, Image shown)
    {
      try
      {
        ArcherData data = ArcherData.Get(character, type);
        avatar.Win = data.Portraits.Win;
        avatar.Lose = data.Portraits.Lose;
        if (shown?.Texture != null && !Same(shown, avatar.Win) && !Same(shown, avatar.Lose))
          avatar.Win = avatar.Lose = avatar.Full;
      }
      catch (Exception) { }
      avatar.Win ??= avatar.Full;
      avatar.Lose ??= avatar.Full;
    }

    private static bool Same(Image image, Subtexture texture) =>
        texture != null && image.Texture == texture.Texture && image.ClipRect == texture.Rect;

    /// <summary>La gemme du menu des archers de base (portraits/gem0 a gem8), premiere image.</summary>
    private static Subtexture GemOf(int character)
    {
      try
      {
        Subtexture sheet = TFGame.MenuAtlas["portraits/gem" + character];
        return sheet == null ? null : new Subtexture(sheet, 0, 0, 20, 20);
      }
      catch (Exception)
      {
        return null;
      }
    }

    private static Subtexture ArcherPortrait(int character, ArcherData.ArcherTypes type)
    {
      try
      {
        return ArcherData.Get(character, type).Portraits.Win;
      }
      catch (Exception)
      {
        return null;
      }
    }

    private static Color ArcherColor(int playerIndex)
    {
      try
      {
        return ArcherData.Get(TFGame.Characters[playerIndex], TFGame.AltSelect[playerIndex]).ColorA;
      }
      catch (Exception)
      {
        return Color.Gray;
      }
    }

    private static Subtexture FaceOf(Subtexture full)
    {
      if (full == null)
        return null;
      try
      {
        int w = (int)full.Size.X;
        int h = (int)full.Size.Y;
        int size = Math.Min(FaceSize, Math.Min(w, h));
        int x = Math.Max(0, (w - size) / 2);
        int y = Math.Min(FaceTop, Math.Max(0, h - size));
        return new Subtexture(full, x, y, size, size);
      }
      catch (Exception)
      {
        return null;
      }
    }

    /// <summary>La couleur de l'archer du joueur, pour ecrire son nom ; blanc si inconnue.</summary>
    public Color ColorOf(string name)
    {
      if (name != null && byName.TryGetValue(name, out Avatar avatar) && avatar.Color != Color.Gray)
        return Readable(avatar.Color);
      return Color.White;
    }

    /// <summary>Eclaircit une couleur trop sombre pour rester lisible sur le fond du panneau.</summary>
    private static Color Readable(Color c)
    {
      float light = (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f;
      return light >= 0.45f ? c : Color.Lerp(c, Color.White, 0.45f - light + 0.15f);
    }

    /// <summary>Le portrait entier, reduit de moitie, centre en (x, y). Taille : 25 pixels.</summary>
    public void DrawFull(string name, float x, float y)
    {
      byName.TryGetValue(name ?? "", out Avatar avatar);
      Draw(avatar?.Full, avatar, name, x, y, 25f);
    }

    /// <summary>Portrait de victoire (meneur) ou de defaite, reduit de moitie, centre en (x, y).</summary>
    public void DrawPortrait(string name, float x, float y, bool leads)
    {
      byName.TryGetValue(name ?? "", out Avatar avatar);
      Draw(leads ? avatar?.Win ?? avatar?.Full : avatar?.Lose ?? avatar?.Full, avatar, name, x, y, 25f);
    }

    /// <summary>La gemme de l'archer, taille reelle, centree en (x, y) ; rien si inconnue.</summary>
    public void DrawGem(string name, float x, float y)
    {
      if (!byName.TryGetValue(name ?? "", out Avatar avatar) || avatar.Gem == null)
        return;
      Monocle.Draw.Texture(avatar.Gem, new Vector2((float)Math.Round(x - avatar.Gem.Width / 2f), (float)Math.Round(y - avatar.Gem.Height / 2f)), Color.White);
    }

    /// <summary>Le visage seul, reduit de moitie, centre en (x, y). Taille : 10 pixels.</summary>
    public void DrawFace(string name, float x, float y)
    {
      byName.TryGetValue(name ?? "", out Avatar avatar);
      Draw(avatar?.Face, avatar, name, x, y, 10f);
    }

    private static void Draw(Subtexture texture, Avatar avatar, string name, float x, float y, float size)
    {
      if (texture != null)
      {
        float scale = size / Math.Max(texture.Size.X, texture.Size.Y);
        Monocle.Draw.Texture(texture, new Vector2((float)Math.Round(x - texture.Size.X * scale / 2f), (float)Math.Round(y - texture.Size.Y * scale / 2f)),
            Color.White, Vector2.Zero, scale, 0f);
        return;
      }

      // Repli : un carre de la couleur de l'archer (gris si inconnu) et l'initiale.
      float half = size / 2f;
      Monocle.Draw.Rect(x - half, y - half, size, size, avatar?.Color ?? Color.Gray);
      string initial = TowerStatsDrawing.ForFont(string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1));
      TowerStatsDrawing.Center(initial, x, y, Color.White);
    }
  }
}
