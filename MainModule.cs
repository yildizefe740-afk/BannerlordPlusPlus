using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace BannerlordPlusPlus
{
    public class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();

            CrashLogger.Initialize();
            FinanceStartupGuard.ApplyPatch();

            // Load Harmony patches.
            var harmony = new Harmony("com.bannerlordplusplus.patch");
            harmony.PatchAll();
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);

            if (gameStarterObject is CampaignGameStarter starter)
            {
                // Add all behaviors to the game.
                starter.AddBehavior(new AllianceBehavior());
                starter.AddBehavior(new SubjectBehavior());
                starter.AddBehavior(new TradeAgreementBehavior());
                starter.AddBehavior(new DefensivePactBehavior());
                starter.AddBehavior(new NonAggressionPactBehavior());
                starter.AddBehavior(new HordeBehavior());
                starter.AddBehavior(new TreasuryBehavior());
                starter.AddBehavior(new CustomPeaceBehavior());
                starter.AddBehavior(new AiPeaceProposalBehavior());
                starter.AddBehavior(new MarriagePactBehavior());
                starter.AddBehavior(new GiftBehavior());
                starter.AddBehavior(new HordeRaidingBehavior()); 
            }
        }
    }
}