using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Monocle;
using MonoMod.Utils;
using TowerFall;

namespace TFModFortRiseWinCounters
{
  /// <summary>
  /// L'ecran de fin TowerStats : remplace les cadres des joueurs de l'ecran de fin de
  /// match du jeu par les 3 pages, des que towerstats a repondu pour CE match.
  ///
  /// Garde-fous :
  /// - l'ecran du jeu s'affiche d'abord, tel quel ; la bascule n'a lieu que si la
  ///   reponse passe la regle stricte (TowerStatsResult), sinon rien ne change ;
  /// - sans towerstats.json, ou avec le reglage coupe, rien n'est ajoute ;
  /// - seuls les cadres sont masques (Visible = false, ils restent actifs) : les
  ///   boutons, CONFIRMER et RETOUR restent ceux du jeu ;
  /// - X revient aux cadres du jeu, et inversement ;
  /// - une erreur de dessin rend les cadres et coupe le panneau pour ce match.
  /// </summary>
  public class TowerStatsEndScreen : Entity
  {
    /// <summary>
    /// La zone du panneau, en pixels de l'ecran (320 x 240). A ajuster apres mesure
    /// en jeu : elle doit couvrir les cadres sans cacher les invites de boutons.
    /// </summary>
    public static Rectangle Area = new Rectangle(2, 14, 316, 200);

    /// <summary>
    /// <see cref="Area"/>, recentree sur la largeur reelle de l'ecran : 320 d'ordinaire,
    /// plus avec WiderSet (420). La mise en page reste pensee pour 320.
    /// </summary>
    public static Rectangle CurrentArea()
    {
      int width = 320;
      try { width = Math.Max(320, Engine.Instance?.Screen?.Width ?? 320); }
      catch (Exception) { }
      return new Rectangle((width - Area.Width) / 2, Area.Y, Area.Width, Area.Height);
    }

    private readonly VersusMatchResults results;
    private readonly TowerStatsExpected expected;

    private TowerStatsPages pages;
    private List<Entity> hidden = new List<Entity>();
    private bool userWantsGame;
    private bool showing;
    private bool broken;
    private bool altLastFrame = true;
    private bool measured;

    private TowerStatsEndScreen(VersusMatchResults results, TowerStatsExpected expected) : base(3)
    {
      this.results = results;
      this.expected = expected;
      Depth = results.Depth + 1;
    }

    /// <summary>
    /// Appele par le constructeur de l'ecran de fin (MyVersusMatchResults), une fois le
    /// match compte. <paramref name="matches"/> : matchs de la photo de ce match.
    /// </summary>
    public static void Attach(VersusMatchResults results, int matches)
    {
      try
      {
        var settings = TFModFortRiseWinCountersModule.Settings;
        if (settings == null || !settings.showTowerStats || !TowerStatsSender.Enabled)
          return;

        var expected = new TowerStatsExpected(
            TFModFortRiseWinCountersModule.getTeamName(), DateTime.Now.ToString("yyyy-MM-dd"), matches);

        // La scene n'est connue qu'apres le constructeur : meme procede que StatsInputWatcher.
        Alarm.Set(results, 1, delegate
        {
          results.Scene?.Add(new TowerStatsEndScreen(results, expected));
        }, Alarm.AlarmMode.Oneshot);
      }
      catch (Exception ex)
      {
        TFModFortRiseWinCounters.Logger.Info($"[TowerStats] ecran de fin non pose : {ex.Message}");
      }
    }

    public override void Update()
    {
      base.Update();
      if (broken)
        return;

      if (results.Scene == null || results.Scene != Scene)
      {
        ShowGame();
        RemoveSelf();
        return;
      }

      bool alt = MenuInput.Alt;
      bool altPressed = alt && !altLastFrame;
      altLastFrame = alt;

      try
      {
        var dyn = DynamicData.For(results);
        bool settled = dyn.Get<bool>("focused") && !dyn.Get<bool>("tweening");

        // L'ecran part (RETOUR, ou fin) : on rend les cadres pour leur animation.
        if (!settled)
        {
          ShowGame();
          return;
        }

        if (pages == null)
        {
          TowerStatsEndScreenData data = TowerStatsSender.AcceptedFor(expected);
          if (data == null)
            return;
          var frames = dyn.Get<List<VersusPlayerMatchResults>>("playerResults") ?? new List<VersusPlayerMatchResults>();
          TowerStatsView view = TowerStatsView.Build(data);
          if (view.Pages.Count == 0)
          {
            broken = true;
            return;
          }
          pages = new TowerStatsPages(view, TowerStatsAvatars.FromResults(frames));
          Measure();
          TFModFortRiseWinCounters.Logger.Info($"[TowerStats] ecran de fin : {view.Pages.Count} page(s), {view.Players.Count} joueur(s)");
        }

        // La popup Y de WinCounters passe devant : le panneau se tait pendant ce temps.
        if (StatsInputWatcher.popupIsShown)
          return;

        if (altPressed)
          userWantsGame = !userWantsGame;

        if (userWantsGame)
          ShowGame();
        else
        {
          ShowPanel(dyn);
          pages.HandleInput();
        }
      }
      catch (Exception ex)
      {
        Fail(ex);
      }
    }

    public override void Render()
    {
      base.Render();
      if (!showing || broken || pages == null || StatsInputWatcher.popupIsShown)
        return;

      try
      {
        pages.Render(CurrentArea());
      }
      catch (Exception ex)
      {
        Fail(ex);
      }
    }

    public override void Removed()
    {
      ShowGame();
      base.Removed();
    }

    private void ShowPanel(DynamicData dyn)
    {
      if (showing)
        return;
      hidden = new List<Entity>();
      foreach (VersusPlayerMatchResults frame in dyn.Get<List<VersusPlayerMatchResults>>("playerResults") ?? new List<VersusPlayerMatchResults>())
      {
        if (frame != null && frame.Visible)
        {
          frame.Visible = false;
          hidden.Add(frame);
        }
      }
      showing = true;
    }

    private void ShowGame()
    {
      foreach (Entity e in hidden)
        e.Visible = true;
      hidden.Clear();
      showing = false;
    }

    private void Fail(Exception ex)
    {
      broken = true;
      ShowGame();
      TFModFortRiseWinCounters.Logger.Info($"[TowerStats] ecran de fin coupe, retour aux cadres : {ex}");
    }

    /// <summary>
    /// Une fois par match, le releve des entites visibles de l'ecran de fin (type,
    /// position) : sert a regler <see cref="Area"/> et le masquage du bandeau en jeu.
    /// </summary>
    private void Measure()
    {
      if (measured || Scene == null)
        return;
      measured = true;
      try
      {
        IEnumerable<string> lines = Scene.Layers
            .SelectMany(layer => layer.Value.Entities.Select(e => (Layer: layer.Key, Entity: e)))
            .Where(x => x.Entity != this && x.Entity.Visible)
            .Select(x => $"{x.Entity.GetType().Name}@({x.Entity.Position.X:0},{x.Entity.Position.Y:0}) l={x.Layer} d={x.Entity.Depth}");
        TFModFortRiseWinCounters.Logger.Info("[TowerStats] entites visibles : " + string.Join(" | ", lines));
      }
      catch (Exception ex)
      {
        TFModFortRiseWinCounters.Logger.Info($"[TowerStats] releve impossible : {ex.Message}");
      }
    }
  }
}
