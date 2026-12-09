using FortRise;

namespace TFModFortRiseWinCounters
{
  public class TFModFortRiseWinCountersSettings: ModuleSettings
  {
    public override void Create(ISettingsCreate settings)
    {
      settings.CreateOnOff("Enable", enable, (x) => enable = x);
      settings.CreateOnOff("Display total win after today win", displayTotalWin, (x) => displayTotalWin = x);
      settings.CreateOnOff("Reset today counter\n\n(if a new player begin later)", resetTodayCounter, (x) => resetTodayCounter = x);
      settings.CreateOnOff("Use Online stat (need a config file)", useOnlineStat, (x) => useOnlineStat = x);
      settings.CreateOnOff("TowerStats end screen\n\n(needs towerstats.json; X: game screen)", showTowerStats, (x) => showTowerStats = x);
      settings.CreateOnOff("TowerStats: F9 preview uses sample data", towerStatsSample, (x) => towerStatsSample = x);

    }

    /// <summary>
    /// Ecran de fin TowerStats : remplace les cadres des joueurs par les stats renvoyees
    /// par towerstats pour ce match. Sans effet sans towerstats.json. F9 au menu
    /// principal en montre un apercu.
    /// </summary>
    public bool showTowerStats { get; set; } = false;

    /// <summary>
    /// L'apercu F9 montre l'exemple livre avec le mod (joueurs fictifs, F10 : 2 ou 8
    /// joueurs) au lieu de la derniere soiree recue.
    /// </summary>
    public bool towerStatsSample { get; set; } = false;

    //[SettingsName("Enable")]
    public bool enable { get; set; } = false;

    //[SettingsName("Display total win after today win")]
    public bool displayTotalWin { get; set; } = false;

    //[SettingsName("Reset today counter\n\n(if a new player begin later)")]
    public bool resetTodayCounter { get; set; } = false;

    //[SettingsName("Use Online stat (need a config file)")]
    public bool useOnlineStat { get; set; } = false;

  }
}
