using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;   

namespace BannerlordPlusPlus
{
    public partial class HordeBehavior
    {
        // Sacked cities: SettlementId -> old owner HeroId.
        // Once the player leaves the city, it is handed back to its old owner.
        // Dictionary<string, string> is already registered in SaveDefiner.
        private Dictionary<string, string> _pendingReturns = new();

        // ── ADD TO RegisterEvents ──
        //   CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
        //   CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, OnSettlementLeft);
        //   CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, ProcessPendingReturns);

        // ── ADD TO SyncData ──
        //   dataStore.SyncData("BannerlordPlusPlus_HordePendingReturns", ref _pendingReturns);
        //   if (dataStore.IsLoading && _pendingReturns == null) _pendingReturns = new Dictionary<string, string>();

        private void OnSettlementOwnerChanged(
            Settlement settlement,
            bool openToClaim,
            Hero newOwner,
            Hero oldOwner,
            Hero capturerHero,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            // Only: the player's horde took a city/castle by siege
            if (detail != ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege)
                return;
            if (capturerHero != Hero.MainHero || settlement?.Town == null)
                return;

            Kingdom horde = Clan.PlayerClan?.Kingdom;
            if (horde == null || !horde.IsHorde())
                return;

            ShowSackOrSettleInquiry(settlement, oldOwner);
        }

        private void ShowSackOrSettleInquiry(Settlement settlement, Hero oldOwner)
        {
            string text =
                $"{settlement.Name} has fallen to your horde.\n\n" +
                "SACK: Plunder the city, take gold and influence, then ride on. " +
                "The city returns to its old lords, ruined.\n\n" +
                "SETTLE: Take the city as your seat. Your horde becomes a kingdom. " +
                "This cannot be undone.";

            InformationManager.ShowInquiry(
                new InquiryData(
                    "The city is yours",
                    text,
                    isAffirmativeOptionShown: true,
                    isNegativeOptionShown: true,
                    affirmativeText: "Sack",
                    negativeText: "Settle",
                    affirmativeAction: () => OnSackChosen(settlement, oldOwner),
                    negativeAction: () => OnSettleChosen(settlement)),
                pauseGameActiveState: true);
        }

        private void OnSackChosen(Settlement settlement, Hero oldOwner)
        {
            int gold = Sack(settlement);   // the Sack() you already wrote: gold + influence + prosperity loss

            // Can't hand it back while the player is still inside; done when he leaves.
            Hero returnTo = FindReturnOwner(settlement, oldOwner);
            if (returnTo != null)
                _pendingReturns[settlement.StringId] = returnTo.StringId;

            InformationManager.DisplayMessage(new InformationMessage(
                $"You sacked {settlement.Name} and took {gold} gold.", Colors.Yellow));
        }

        private void OnSettleChosen(Settlement settlement)
        {
            Kingdom horde = Clan.PlayerClan?.Kingdom;
            if (horde == null)
                return;

            // The city is already ours (vanilla transferred it by siege).
            // We only remove the horde flag: from now on, a normal kingdom with vanilla rules.
            Settle(horde);

            InformationManager.DisplayMessage(new InformationMessage(
                $"Your horde settles in {settlement.Name}. The {horde.Name} is now a kingdom.",
                Colors.Green));
        }

        // Old owner dead/missing → the ruler of the old kingdom. Neither → null (the city stays with us).
        private static Hero FindReturnOwner(Settlement settlement, Hero oldOwner)
        {
            if (oldOwner != null && oldOwner.IsAlive && oldOwner.Clan != null && !oldOwner.Clan.IsEliminated)
                return oldOwner;

            Kingdom oldKingdom = oldOwner?.Clan?.Kingdom;
            Hero ruler = oldKingdom?.Leader;
            return ruler != null && ruler.IsAlive ? ruler : null;
        }

        private void OnSettlementLeft(MobileParty party, Settlement settlement)
        {
            if (party != MobileParty.MainParty || settlement == null)
                return;

            TryReturnSettlement(settlement);
        }

        // Safety net: if the leave event is missed (e.g. after a load), retry daily.
        private void ProcessPendingReturns()
        {
            if (_pendingReturns == null || _pendingReturns.Count == 0)
                return;

            foreach (string settlementId in _pendingReturns.Keys.ToList())
            {
                Settlement settlement = Settlement.Find(settlementId);
                if (settlement == null)
                {
                    _pendingReturns.Remove(settlementId);
                    continue;
                }

                if (MobileParty.MainParty.CurrentSettlement != settlement)
                    TryReturnSettlement(settlement);
            }
        }

        private void TryReturnSettlement(Settlement settlement)
        {
            if (_pendingReturns == null ||
                !_pendingReturns.TryGetValue(settlement.StringId, out string heroId))
                return;

            _pendingReturns.Remove(settlement.StringId);

            // Still ours? (We may have lost it in the meantime.)
            if (settlement.OwnerClan != Clan.PlayerClan)
                return;

            Hero returnTo = Hero.FindFirst(h => h.StringId == heroId);
            if (returnTo == null || !returnTo.IsAlive)
                return;

            ChangeOwnerOfSettlementAction.ApplyByDefault(returnTo, settlement);
        }

        public int Sack(Settlement settlement)
        {
            Town town = settlement?.Town;                      // villages have no Town → null
            if (town == null || !Clan.PlayerClan.Kingdom.IsHorde())
            return 0;

            float lostProsperity = town.Prosperity * SackProsperityLoss;
            int gold = (int)(lostProsperity * GoldPerProsperity);
            float influence = lostProsperity * InfluencePerProsperity;

            town.Prosperity -= lostProsperity;                 // the city keeps 80%
            GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, gold);
            ChangeClanInfluenceAction.Apply(Clan.PlayerClan, influence);

            return gold;                                       // the popup can show "You looted X gold"
        }
    }
}