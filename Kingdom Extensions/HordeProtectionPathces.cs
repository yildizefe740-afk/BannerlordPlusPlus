using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace BannerlordPlusPlus
{
    /// <summary>
    /// Keeps the Horde (a kingdom with no fiefs) alive.
    /// Vanilla removes fiefless kingdoms in FactionDiscontinuationCampaignBehavior:
    ///   1) the kingdom is discontinued, its clans become independent
    ///   2) after ~4 weeks the independent clan is deleted (DiscontinueClan)
    /// We block both steps for the Horde. Applied automatically via harmony.PatchAll().
    /// </summary>
    internal static class HordeProtection
    {
        internal const string DiscontinuationTypeName =
            "TaleWorlds.CampaignSystem.CampaignBehaviors.FactionDiscontinuationCampaignBehavior";

        internal static Type DiscontinuationType => AccessTools.TypeByName(DiscontinuationTypeName);

        /// <summary>Is any of the original method's arguments a Horde kingdom?</summary>
        internal static bool AnyArgIsHorde(object[] args)
        {
            if (args == null) return false;

            foreach (object arg in args)
            {
                if (arg is Kingdom kingdom && kingdom.IsHorde())
                    return true;
            }
            return false;
        }

        /// <summary>Is the Horde's ruling clan still really alive?</summary>
        internal static bool IsHordeStillAlive(Kingdom kingdom)
        {
            Clan ruling = kingdom?.RulingClan;
            return ruling != null &&
                   !ruling.IsEliminated &&
                   ruling.Leader != null &&
                   ruling.Leader.IsAlive;
        }
    }

    // ── 1) Kingdom-level discontinuation ──
    // We don't know the exact method name, so every void method in the class
    // whose name contains "Discontinu" and that takes a Kingdom parameter is patched.
    [HarmonyPatch]
    internal static class HordeKingdomDiscontinuationPatch
    {
        private static IEnumerable<MethodBase> FindTargets()
        {
            Type type = HordeProtection.DiscontinuationType;
            if (type == null)
                return Enumerable.Empty<MethodBase>();

            return AccessTools.GetDeclaredMethods(type)
                .Where(m => m.ReturnType == typeof(void) &&
                            m.Name.Contains("Discontinu") &&
                            m.GetParameters().Any(p => p.ParameterType == typeof(Kingdom)))
                .Cast<MethodBase>()
                .ToList();
        }

        // If there is no matching method, skip this patch instead of crashing.
        private static bool Prepare() => FindTargets().Any();

        private static IEnumerable<MethodBase> TargetMethods() => FindTargets();

        private static bool Prefix(object[] __args)
        {
            // Horde: skip discontinuation. Others: vanilla continues.
            return !HordeProtection.AnyArgIsHorde(__args);
        }
    }

    // ── 2) Safety net: direct kingdom destruction ──
    // If the kingdom is destroyed through another path, block it as long as the Horde's clan and leader are alive.
    // If the leader is dead/the clan is gone, allow it (no ghost kingdom left behind).
    [HarmonyPatch(typeof(DestroyKingdomAction), "ApplyInternal")]
    internal static class HordeDestroyKingdomGuardPatch
    {
        private static bool Prefix(object[] __args)
        {
            if (__args == null || __args.Length == 0 || !(__args[0] is Kingdom kingdom))
                return true;

            if (!kingdom.IsHorde())
                return true;

            return !HordeProtection.IsHordeStillAlive(kingdom);
        }
    }

    // ── 3) Clan-level deletion (independent clans) ──
    // The player clan is never deleted for "no fiefs".
    // (Leader death etc. use other paths; they are not affected.)
    [HarmonyPatch]
    internal static class PlayerClanDiscontinuationPatch
    {
        private static MethodBase FindTarget()
        {
            Type type = HordeProtection.DiscontinuationType;
            return type == null ? null : AccessTools.Method(type, "DiscontinueClan");
        }

        private static bool Prepare() => FindTarget() != null;

        private static MethodBase TargetMethod() => FindTarget();

        private static bool Prefix(Clan clan)
        {
            return clan != Clan.PlayerClan;
        }
    }
}