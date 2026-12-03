using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace BannerlordPlusPlus
{
    public static class KingdomExtensions
    {
        public static int TaxAmount(this Kingdom kingdom)
        {
            if (kingdom == null) return 0;

            int totalTax = 0;

            foreach (Clan clan in kingdom.Clans)
            {
                if (clan.IsEliminated) continue;

                foreach (Settlement settlement in clan.Settlements)
                {
                    if (settlement.IsTown || settlement.IsCastle)
                    {
                        totalTax += (int)Campaign.Current.Models.SettlementTaxModel.CalculateTownTax(settlement.Town).ResultNumber;
                    }
                }
            }

            return totalTax;
        }

        /// <summary>
        /// True only if the player's clan actually rules this kingdom.
        /// A player who is just a lord inside an AI kingdom must not make that kingdom's decisions.
        /// </summary>
        public static bool IsRuledByPlayer(this Kingdom kingdom)
        {
            return kingdom != null &&
                   Clan.PlayerClan != null &&
                   kingdom.RulingClan == Clan.PlayerClan;
        }

        /// <summary>Number of towns and castles (villages excluded).</summary>
        public static int FortificationCount(this Kingdom kingdom)
        {
            if (kingdom == null) return 0;

            int count = 0;
            foreach (Settlement settlement in kingdom.Settlements)
            {
                if (settlement != null && settlement.IsFortification)
                    count++;
            }
            return count;
        }
    }
}