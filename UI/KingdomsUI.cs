using HarmonyLib;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Election;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace BannerlordPlusPlus
{
    public static class KingdomsUI
    {
        private const string HarmonyId = "com.bannerlordplusplus.patch";
        private static bool _patchesApplied;

        private static readonly uint SettlementLightBlue =
            new Color(0.58f, 0.78f, 1f, 1f).ToUnsignedInteger();

        // Snapshot of relation state. Getters read this without performing a scan.
        private class Snapshot
        {
            public Kingdom Player;
            public int Day = -1;
            // Display in blue: allies, vassals, and marches.
            public readonly HashSet<Kingdom> Highlighted = new HashSet<Kingdom>();
            // Use the player's banner colors: vassals and marches only.
            public readonly HashSet<Kingdom> FollowBanner = new HashSet<Kingdom>();
            // Created banners, to avoid generating a new Banner on every call.
            public readonly ConcurrentDictionary<Kingdom, Banner> Banners =
                new ConcurrentDictionary<Kingdom, Banner>();
        }

        private static readonly Snapshot Empty = new Snapshot();
        private static volatile Snapshot _snap = Empty;
        private static volatile bool _dirty = true;
        private static readonly object _lock = new object();

        [System.ThreadStatic] private static bool _building;

        /// <summary>
        /// Call when subjects or alliances change (AddSubject, EndSubject, OnKingdomDestroyed, alliance formed/broken).
        /// If not called, refreshes by the next day at the latest or when the player changes kingdoms.
        /// </summary>
        public static void Invalidate()
        {
            _dirty = true;
        }

        public static void ApplyPatches()
        {
            if (_patchesApplied)
                return;

            MethodInfo colorGetter = GetRequiredMethod("get_Color");
            MethodInfo color2Getter = GetRequiredMethod("get_Color2");
            MethodInfo primaryBannerColorGetter = GetRequiredMethod("get_PrimaryBannerColor");
            MethodInfo secondaryBannerColorGetter = GetRequiredMethod("get_SecondaryBannerColor");
            MethodInfo bannerGetter = GetRequiredMethod("get_Banner");
            ConstructorInfo kingdomManagementConstructor = GetKingdomManagementConstructor();

            var harmony = new Harmony(HarmonyId);
            harmony.Patch(
                colorGetter,
                prefix: new HarmonyMethod(typeof(KingdomColorPatch), nameof(KingdomColorPatch.Prefix)));
            harmony.Patch(
                color2Getter,
                prefix: new HarmonyMethod(typeof(KingdomColor2Patch), nameof(KingdomColor2Patch.Prefix)));
            harmony.Patch(
                primaryBannerColorGetter,
                prefix: new HarmonyMethod(
                    typeof(KingdomPrimaryBannerColorPatch),
                    nameof(KingdomPrimaryBannerColorPatch.Prefix)));
            harmony.Patch(
                secondaryBannerColorGetter,
                prefix: new HarmonyMethod(
                    typeof(KingdomSecondaryBannerColorPatch),
                    nameof(KingdomSecondaryBannerColorPatch.Prefix)));
            harmony.Patch(
                bannerGetter,
                postfix: new HarmonyMethod(typeof(KingdomBannerPatch), nameof(KingdomBannerPatch.Postfix)));
            harmony.Patch(
                kingdomManagementConstructor,
                postfix: new HarmonyMethod(
                    typeof(KingdomManagementDiplomacyPatch),
                    nameof(KingdomManagementDiplomacyPatch.Postfix)));

            _patchesApplied = true;
        }

        private static ConstructorInfo GetKingdomManagementConstructor()
        {
            Type viewModelType = AccessTools.TypeByName(
                "TaleWorlds.CampaignSystem.ViewModelCollection.KingdomManagement.KingdomManagementVM");
            if (viewModelType == null)
                throw new TypeLoadException("Could not find KingdomManagementVM.");

            ConstructorInfo constructor = viewModelType
                .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(candidate =>
                {
                    ParameterInfo[] parameters = candidate.GetParameters();
                    return parameters.Length == 3 &&
                           parameters[0].ParameterType == typeof(Action) &&
                           parameters[1].ParameterType == typeof(Action) &&
                           parameters[2].ParameterType.IsGenericType &&
                           parameters[2].ParameterType.GetGenericTypeDefinition() == typeof(Action<>);
                });

            return constructor
                ?? throw new MissingMethodException(viewModelType.FullName, ".ctor(Action, Action, Action<T>)");
        }

        private static MethodInfo GetRequiredMethod(string methodName)
        {
            return AccessTools.Method(typeof(Kingdom), methodName)
                ?? throw new MissingMethodException(typeof(Kingdom).FullName, methodName);
        }

        private static class KingdomManagementDiplomacyPatch
        {
            public static void Postfix(object __instance)
            {
                if (__instance == null)
                    return;

                PropertyInfo diplomacyProperty = AccessTools.Property(
                    __instance.GetType(),
                    "Diplomacy");
                if (diplomacyProperty == null || !diplomacyProperty.CanWrite)
                    throw new MissingMemberException(__instance.GetType().FullName, "Diplomacy");

                object nativeDiplomacy = diplomacyProperty.GetValue(__instance);
                if (nativeDiplomacy == null || nativeDiplomacy is KingdomDiplomacyScreenVM)
                    return;

                FieldInfo decisionCallbackField = AccessTools.Field(
                    nativeDiplomacy.GetType(),
                    "_forceDecision");
                if (decisionCallbackField == null)
                {
                    throw new MissingFieldException(
                        nativeDiplomacy.GetType().FullName,
                        "_forceDecision");
                }

                var forceDecision = decisionCallbackField.GetValue(nativeDiplomacy)
                    as Action<KingdomDecision>;
                if (forceDecision == null)
                    throw new InvalidOperationException("The native diplomacy decision callback is unavailable.");

                diplomacyProperty.SetValue(
                    __instance,
                    new KingdomDiplomacyScreenVM(forceDecision));
            }
        }

        private static Snapshot Current()
        {
            if (Campaign.Current == null)
                return Empty;

            Snapshot s = _snap;
            Kingdom playerKingdom = Clan.PlayerClan?.Kingdom;
            int day = (int)CampaignTime.Now.ToDays;

            if (!_dirty && s.Player == playerKingdom && s.Day == day)
                return s;

            // If re-entered during a build, use the previous snapshot to avoid an infinite loop.
            if (_building)
                return s;

            lock (_lock)
            {
                s = _snap;
                if (!_dirty && s.Player == playerKingdom && s.Day == day)
                    return s;

                _building = true;
                try
                {
                    _dirty = false;
                    s = Build(playerKingdom, day);
                    _snap = s; // Reference replacement is atomic; readers see either the old or new snapshot.
                }
                finally
                {
                    _building = false;
                }
            }
            return s;
        }

        private static Snapshot Build(Kingdom playerKingdom, int day)
        {
            var s = new Snapshot { Player = playerKingdom, Day = day };
            if (playerKingdom == null)
                return s;

            // FIX: mod alliances were never highlighted (only vanilla AlliedKingdoms was checked).
            // Static instance: this runs inside the Kingdom.Color getter, keep it cheap and load-safe.
            AllianceBehavior allianceBehavior = AllianceBehavior.Instance;

            foreach (Kingdom k in Kingdom.All.ToList())
            {
                if (k == null || k == playerKingdom || k.IsEliminated)
                    continue;

                if (allianceBehavior != null && allianceBehavior.HasAlliance(playerKingdom, k))
                    s.Highlighted.Add(k);

                if (playerKingdom.AlliedKingdoms != null &&
                    playerKingdom.AlliedKingdoms.Any(allied => allied == k))
                {
                    s.Highlighted.Add(k);
                }

                SubjectAttributes subject = SubjectBehavior.GetSubjectBetween(playerKingdom, k);
                if (subject != null &&
                    subject.SeniorKingdom == playerKingdom &&
                    subject.JuniorKingdom == k &&
                    (subject.Type == SubjectType.Vassal || subject.Type == SubjectType.March))
                {
                    s.Highlighted.Add(k);
                    s.FollowBanner.Add(k);
                }
            }
            return s;
        }

        public static class KingdomColorPatch
        {
            public static bool Prefix(Kingdom __instance, ref uint __result)
            {
                if (!Current().Highlighted.Contains(__instance))
                    return true;

                __result = SettlementLightBlue;
                return false;
            }
        }

        public static class KingdomColor2Patch
        {
            public static bool Prefix(Kingdom __instance, ref uint __result)
            {
                if (!Current().Highlighted.Contains(__instance))
                    return true;

                __result = SettlementLightBlue;
                return false;
            }
        }

        public static class KingdomPrimaryBannerColorPatch
        {
            public static bool Prefix(Kingdom __instance, ref uint __result)
            {
                Snapshot s = Current();
                if (!s.FollowBanner.Contains(__instance))
                    return true;

                __result = s.Player.PrimaryBannerColor;
                return false;
            }
        }

        public static class KingdomSecondaryBannerColorPatch
        {
            public static bool Prefix(Kingdom __instance, ref uint __result)
            {
                Snapshot s = Current();
                if (!s.FollowBanner.Contains(__instance))
                    return true;

                __result = s.Player.SecondaryBannerColor;
                return false;
            }
        }

        public static class KingdomBannerPatch
        {
            public static void Postfix(Kingdom __instance, ref Banner __result)
            {
                if (__result == null)
                    return;

                Snapshot s = Current();
                if (!s.FollowBanner.Contains(__instance))
                    return;

                if (s.Banners.TryGetValue(__instance, out Banner cached))
                {
                    __result = cached;
                    return;
                }

                Banner created = new Banner(
                    __result,
                    s.Player.PrimaryBannerColor,
                    s.Player.SecondaryBannerColor);

                s.Banners[__instance] = created;
                __result = created;
            }
        }
    }
}