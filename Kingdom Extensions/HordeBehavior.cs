using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization; 

namespace BannerlordPlusPlus
{
    public partial class HordeBehavior : CampaignBehaviorBase
    {

        private const float SackProsperityLoss = 0.80f;
        private const float GoldPerProsperity = 2f;
        private const float InfluencePerProsperity = 0.02f;
            public const int RequiredClanTier = 4;

        public static HordeBehavior Instance { get; private set; }

        // KingdomId -> day it became a horde.
        // Dictionary<string, double> is already registered in SaveDefiner, so no new save definition is needed.
        private Dictionary<string, double> _hordes = new();

        public HordeBehavior()
        {
            Instance = this;
        }

        public override void RegisterEvents()
        {
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, OnKingdomDestroyed);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
            CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, OnSettlementLeft);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, ProcessPendingReturns);
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BannerlordPlusPlus_Hordes", ref _hordes);
            if (dataStore.IsLoading && _hordes == null)
                _hordes = new Dictionary<string, double>();

            dataStore.SyncData("BannerlordPlusPlus_HordePendingReturns", ref _pendingReturns);
            if (dataStore.IsLoading && _pendingReturns == null)
                _pendingReturns = new Dictionary<string, string>();
        }

        public bool IsHorde(Kingdom kingdom)
        {
            return kingdom != null && _hordes != null && _hordes.ContainsKey(kingdom.StringId);
        }

        // Called by the UI button. Shows the reason on the button when it returns false.
        public bool CanBecomeHorde(out string reason)
        {
            Clan clan = Clan.PlayerClan;
            reason = string.Empty;

            if (clan == null) { reason = "No player clan."; return false; }
            if (clan.Kingdom != null) { reason = "Leave your kingdom first."; return false; }
            if (clan.Tier < RequiredClanTier) { reason = $"Clan tier {RequiredClanTier} required."; return false; }
            if (clan.Settlements.Count > 0) { reason = "A horde cannot own settlements."; return false; }

            return true;
        }

        // The only call the button makes: HordeBehavior.Instance.BecomeHorde()
        public void BecomeHorde()
        {
            if (!CanBecomeHorde(out string reason))
            {
                InformationManager.DisplayMessage(new InformationMessage(reason, Colors.Red));
                return;
            }

            Kingdom horde = CreateHordeKingdom(Clan.PlayerClan);
            if (horde == null)
                return;

            _hordes[horde.StringId] = CampaignTime.Now.ToDays;
            InformationManager.DisplayMessage(new InformationMessage(
                $"{horde.Name} rides out as a horde!", Colors.Green));
        }

        // Settling: the horde flag comes off and vanilla rules apply from now on (one-way).
        public void Settle(Kingdom kingdom)
        {
            if (kingdom != null)
                _hordes?.Remove(kingdom.StringId);
        }

       private Kingdom CreateHordeKingdom(Clan founder)
{
    if (founder?.Leader == null || founder.Culture == null)
        return null;

    TextObject name = new TextObject("{CLAN_NAME} Horde");
    name.SetTextVariable("CLAN_NAME", founder.Name);

    TextObject informalName = new TextObject("{CLAN_NAME}");
    informalName.SetTextVariable("CLAN_NAME", founder.Name);

    TextObject encyclopediaTitle = new TextObject("Horde of {CLAN_NAME}");
    encyclopediaTitle.SetTextVariable("CLAN_NAME", founder.Name);

    // Let vanilla fill the encyclopedia text and ruler title (null = default).
    Campaign.Current.KingdomManager.CreateKingdom(
        name,
        informalName,
        founder.Culture,
        founder,
        initialPolicies: null,
        encyclopediaText: null,
        encyclopediaTitle: encyclopediaTitle,
        encyclopediaRulerTitle: null);

    // CreateKingdom returns void; ApplyByCreateKingdom has already put the founder into the new kingdom.
    Kingdom created = founder.Kingdom;
    if (created == null || created.RulingClan != founder)
    {
        InformationManager.DisplayMessage(new InformationMessage(
            "Horde could not be created.", Colors.Red));
        return null;
    }

    return created;
}

        private void OnKingdomDestroyed(Kingdom kingdom)
        {
            if (kingdom != null)
                _hordes?.Remove(kingdom.StringId);
        }
    }

    public static class HordeExtensions
    {
        public static bool IsHorde(this Kingdom kingdom)
        {
            return HordeBehavior.Instance?.IsHorde(kingdom) == true;
        }
    }
}