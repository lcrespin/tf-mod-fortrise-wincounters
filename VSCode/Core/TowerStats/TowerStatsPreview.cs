using System;
using System.Linq;
using System.Text.Json;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Monocle;
using TowerFall;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// Montre l'ecran de fin TowerStats sans jouer : F9 depuis le menu principal.
  ///
  /// Avec "TowerStats: use sample data", l'exemple livre avec le mod
  /// (towerstats-sample.json, joueurs fictifs) ; F10 passe de 2 a 3, 4 puis 8 joueurs.
  /// Sinon, la derniere soiree recue de towerstats pendant cette session de jeu.
  /// CONFIRMER ou RETOUR ramene au menu principal.
  ///
  /// La touche n'agit que depuis le menu principal, jamais en partie, et seulement
  /// si le reglage de l'ecran de fin est actif.
  /// </summary>
  public class TowerStatsPreview : IHookable
  {
    public const Keys PreviewKey = Keys.F9;
    public const Keys SwitchKey = Keys.F10;
    public const string SampleFileName = "towerstats-sample.json";

    private static string sampleJson;

    /// <summary>Lit l'exemple livre avec le mod. Appele une fois, au chargement.</summary>
    public static void Configure(IModContent content)
    {
      try
      {
        if (content != null && content.TryGetResource(SampleFileName, out IResourceInfo sample))
          sampleJson = sample.Text;
      }
      catch (Exception ex)
      {
        TFModFortRiseWinCounters.Logger.Info($"[TowerStats] exemple illisible : {ex.Message}");
      }
    }

    public static void Load(IHarmony harmony)
    {
      // Engine.Update est protegee : patch par nom.
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(Engine), "Update"),
          postfix: new HarmonyMethod(Update_patch)
      );
    }

    private static void Update_patch()
    {
      // Appele a chaque image, partie comprise : sortir tout de suite, sans rien allouer,
      // tant que F9 n'est pas presse.
      if (MInput.Keyboard == null || !MInput.Keyboard.Pressed(PreviewKey)) return;

      var settings = TFModFortRiseWinCountersModule.Settings;
      if (settings == null || !settings.showTowerStats) return;

      if (Engine.Instance?.Scene is MainMenu menu)
      {
        TFModFortRiseWinCounters.Logger.Info("[TowerStats] apercu ouvert (F9)");
        Engine.Instance.Scene = new TowerStatsPreviewScene(menu.Camera, settings.towerStatsSample);
      }
    }

    /// <summary>Une des deux reponses de l'exemple : "two" ou "eight".</summary>
    public static TowerStatsEndScreenData Sample(string variant)
    {
      if (sampleJson == null)
        return null;
      try
      {
        using JsonDocument doc = JsonDocument.Parse(sampleJson);
        return doc.RootElement.TryGetProperty(variant, out JsonElement response)
            ? TowerStatsEndScreenData.FromJson(response.GetRawText())
            : null;
      }
      catch (JsonException)
      {
        return null;
      }
    }
  }

  /// <summary>Un fond sombre et les pages, rien d'autre.</summary>
  public class TowerStatsPreviewScene : Scene
  {
    private readonly bool useSample;

    /// <summary>
    /// La camera est recopiee sur celle du menu : une camera neuve n'a pas le meme
    /// cadrage que l'ecran du jeu, et tout se retrouvait decale.
    /// </summary>
    public TowerStatsPreviewScene(Camera from, bool useSample)
    {
      this.useSample = useSample;
      SetLayer(0, new Layer());
      SetLayer(3, new Layer());

      if (from != null)
      {
        Camera.Viewport = from.Viewport;
        Camera.Origin = from.Origin;
        Camera.Position = from.Position;
        Camera.Zoom = from.Zoom;
        Camera.Angle = from.Angle;
      }
    }

    public override void Begin()
    {
      base.Begin();
      Add(new Backdrop());
      Add(new Viewer(useSample));
    }

    private class Backdrop : Entity
    {
      public Backdrop() : base(0) { }

      public override void Render()
      {
        base.Render();
        // Tout ce que la camera montre, bandes de WiderSet comprises.
        Rectangle view = TowerStatsEndScreen.VisibleRect(Scene);
        Draw.Rect(view.X, view.Y, view.Width, view.Height, new Color(28, 20, 44));
        // Le panneau est transparent : l'etiquette va dans le coin bas gauche, hors du titre.
        Draw.TextCentered(TFGame.Font, "APERCU F9", new Vector2(view.X + 22f, view.Bottom - 6f), Color.Gray * 0.6f);
      }
    }

    private class Viewer : Entity
    {
      private static readonly string[] Variants = { "two", "three", "four", "eight" };
      private readonly bool useSample;
      private int variant = Variants.Length - 1;
      private TowerStatsPages pages;
      private string message;
      private bool confirmLastFrame = true;

      public Viewer(bool useSample) : base(3)
      {
        this.useSample = useSample;
        Load();
      }

      private void Load()
      {
        TowerStatsEndScreenData data = useSample
            ? TowerStatsPreview.Sample(Variants[variant])
            : TowerStatsSender.LastAccepted;

        pages = null;
        message = null;
        if (data == null)
        {
          message = useSample ? "EXEMPLE INTROUVABLE" : "AUCUNE SOIREE RECUE DE TOWERSTATS";
          return;
        }

        TowerStatsView view = TowerStatsView.Build(data);
        pages = new TowerStatsPages(view, TowerStatsAvatars.ForPreview(view.Players.Select(p => p.Name)));
      }

      public override void Update()
      {
        base.Update();

        bool confirm = MenuInput.Confirm || MenuInput.Back;
        bool confirmPressed = confirm && !confirmLastFrame;
        confirmLastFrame = confirm;
        if (confirmPressed)
        {
          Engine.Instance.Scene = new MainMenu(MainMenu.MenuState.Main);
          return;
        }

        if (useSample && MInput.Keyboard != null && MInput.Keyboard.Pressed(TowerStatsPreview.SwitchKey))
        {
          variant = (variant + 1) % Variants.Length;
          Load();
        }

        pages?.HandleInput();
      }

      public override void Render()
      {
        base.Render();
        try
        {
          if (pages != null)
          {
            Rectangle panel = TowerStatsEndScreen.CurrentArea(Scene);
            TowerStatsEndScreen.LogPlacement(Scene, "apercu F9", panel);
            pages.Render(panel);
          }
          else
            Draw.TextCentered(TFGame.Font, message ?? "", new Vector2(TowerStatsEndScreen.CurrentArea(Scene).Center.X, TowerStatsEndScreen.CurrentArea(Scene).Center.Y), Color.Gray);
        }
        catch (Exception ex)
        {
          pages = null;
          message = "ERREUR DE DESSIN (VOIR LE JOURNAL)";
          TFModFortRiseWinCounters.Logger.Info($"[TowerStats] apercu : {ex}");
        }
      }
    }
  }
}
