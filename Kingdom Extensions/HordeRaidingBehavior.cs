using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Actions;

namespace BannerlordPlusPlus
{
    public class HordeRaidingBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

       // Balance knobs: tune these during the weekend test
private const float SackProsperityLoss = 0.80f;   // city loses 80% of its prosperity
private const float GoldPerProsperity = 2f;       // gold per prosperity point lost
private const float InfluencePerProsperity = 0.02f;

/// <summary>
/// Sacks the city: the city loses prosperity, the player gains gold and influence.
/// Returns the gold earned (0 if the sack failed).
/// </summary>
        public int Sack(Settlement settlement)
        {
            Town town = settlement?.Town;                      // villages have no Town → null
            if (town == null || Clan.PlayerClan?.Kingdom == null ||
                !Clan.PlayerClan.Kingdom.IsHorde())
                return 0;

            float lostProsperity = town.Prosperity * SackProsperityLoss;
            int gold = (int)(lostProsperity * GoldPerProsperity);
            float influence = lostProsperity * InfluencePerProsperity;

            town.Prosperity -= lostProsperity;                 // the city keeps 20%
            GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, gold);
            ChangeClanInfluenceAction.Apply(Clan.PlayerClan, influence);

            return gold;                                       // the popup can show "You looted X gold"
        }
    }
}