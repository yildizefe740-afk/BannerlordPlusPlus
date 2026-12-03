using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace BannerlordPlusPlus
{
    public class HordeBehavior : CampaignBehaviorBase
    {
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
        }

        public override void SyncData(IDataStore dataStore)
        {
            dataStore.SyncData("BannerlordPlusPlus_Hordes", ref _hordes);
            if (dataStore.IsLoading && _hordes == null)
                _hordes = new Dictionary<string, double>();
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
            // TODO: check the exact signature of KingdomManager.CreateKingdom(...) in dnSpy.
            // Do not go through vanilla's kingdom-creation flow, it requires a fief.
            return null;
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