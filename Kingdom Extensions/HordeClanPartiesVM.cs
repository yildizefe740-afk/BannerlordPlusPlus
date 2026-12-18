using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Library;

namespace BannerlordPlusPlus
{
    public sealed class HordeClanPartiesVM : ClanPartiesVM
    {
        private static readonly BindingFlags InstanceFields =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public HordeClanPartiesVM(ClanPartiesVM source)
            : base(
                ReadField<Action>(source, "_onExpenseChange"),
                ReadField<Action<Hero>>(source, "_openPartyAsManage"),
                ReadField<Action>(source, "_onRefresh"),
                ReadField<Action<ClanCardSelectionInfo>>(source, "_openCardSelectionPopup"))
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            foreach (FieldInfo field in typeof(ClanPartiesVM).GetFields(
                         InstanceFields | BindingFlags.DeclaredOnly))
            {
                if (!field.IsStatic)
                    field.SetValue(this, field.GetValue(source));
            }
        }

        [DataSourceProperty]
        public bool IsBecomeHordeVisible =>
            Clan.PlayerClan != null && Clan.PlayerClan.Kingdom == null;

        [DataSourceProperty]
        public bool CanBecomeHorde =>
            HordeBehavior.Instance != null &&
            HordeBehavior.Instance.CanBecomeHorde(out _);

        public void ExecuteBecomeHorde()
        {
            HordeBehavior behavior = HordeBehavior.Instance;
            if (behavior == null)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    "The horde system is unavailable.", Colors.Red));
                return;
            }

            behavior.BecomeHorde();
            OnPropertyChanged(nameof(IsBecomeHordeVisible));
            OnPropertyChanged(nameof(CanBecomeHorde));
        }

        private static T ReadField<T>(ClanPartiesVM source, string fieldName)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            FieldInfo field = typeof(ClanPartiesVM).GetField(fieldName, InstanceFields);
            if (field == null)
                throw new MissingFieldException(typeof(ClanPartiesVM).FullName, fieldName);

            return (T)field.GetValue(source);
        }
    }

    [HarmonyPatch]
    internal static class HordeClanPartiesVMPatch
    {
        private static ConstructorInfo TargetMethod()
        {
            Type viewModelType = AccessTools.TypeByName(
                "TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.ClanManagementVM");
            if (viewModelType == null)
                throw new TypeLoadException("Could not find ClanManagementVM.");

            return viewModelType
                       .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                       .FirstOrDefault(constructor =>
                       {
                           ParameterInfo[] parameters = constructor.GetParameters();
                           return parameters.Length == 4 &&
                                  parameters[0].ParameterType == typeof(Action) &&
                                  parameters[1].ParameterType == typeof(Action<Hero>) &&
                                  parameters[2].ParameterType == typeof(Action<Hero>) &&
                                  parameters[3].ParameterType == typeof(Action);
                       })
                   ?? throw new MissingMethodException(
                       viewModelType.FullName,
                       ".ctor(Action, Action<Hero>, Action<Hero>, Action)");
        }

        private static void Postfix(object __instance)
        {
            if (__instance == null)
                return;

            PropertyInfo partiesProperty = AccessTools.Property(__instance.GetType(), "ClanParties");
            if (partiesProperty == null || !partiesProperty.CanWrite)
                throw new MissingMemberException(__instance.GetType().FullName, "ClanParties");

            if (!(partiesProperty.GetValue(__instance) is ClanPartiesVM parties) ||
                parties is HordeClanPartiesVM)
            {
                return;
            }

            partiesProperty.SetValue(__instance, new HordeClanPartiesVM(parties));
        }
    }
}
