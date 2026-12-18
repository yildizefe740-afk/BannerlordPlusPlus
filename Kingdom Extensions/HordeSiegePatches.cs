using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace BannerlordPlusPlus
{
    // Horde: no prebuilt engines and none can be built. Only ladders.
    [HarmonyPatch]
    internal static class HordeNoSiegeEnginesPatch
    {
        private static IEnumerable<MethodBase> FindTargets()
        {
            return AccessTools.GetDeclaredMethods(typeof(DefaultSiegeEventModel))
                .Where(m => m.ReturnType == typeof(IEnumerable<SiegeEngineType>) &&
                            (m.Name == "GetPrebuiltSiegeEnginesOfSiegeCamp" ||
                             m.Name.StartsWith("GetAvailableAttacker")))
                .Cast<MethodBase>()
                .ToList();
        }

        private static bool Prepare() => FindTargets().Any();

        private static IEnumerable<MethodBase> TargetMethods() => FindTargets();

        private static void Postfix(object[] __args, ref IEnumerable<SiegeEngineType> __result)
        {
            if (IsHordeAttacker(__args))
                __result = Enumerable.Empty<SiegeEngineType>();
        }

        // The parameter can be a party (PartyBase) or the siege camp (BesiegerCamp); handle both.
        private static bool IsHordeAttacker(object[] args)
        {
            if (args == null) return false;

            foreach (object arg in args)
            {
                IFaction faction = null;

                if (arg is PartyBase party)
                    faction = party.MapFaction;
                else if (arg is BesiegerCamp camp)
                    faction = camp.LeaderParty?.MapFaction;

                if (faction is Kingdom kingdom && kingdom.IsHorde())
                    return true;
            }
            return false;
        }

         // Horde: the siege camp is ready the moment the siege starts → no waiting, assault opens immediately.
        [HarmonyPatch(typeof(BesiegerCamp), "PreparationProgress", MethodType.Getter)]
        internal static class HordeInstantSiegePatch
        {
            private static void Postfix(BesiegerCamp __instance, ref float __result)
            {
                if (__instance?.LeaderParty?.MapFaction is Kingdom kingdom && kingdom.IsHorde())
                 __result = 1f;
            }
        }

    }
}