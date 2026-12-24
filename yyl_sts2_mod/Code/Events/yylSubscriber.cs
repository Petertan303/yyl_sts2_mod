using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using yyl_sts2_mod.Code.Core;
using yyl_sts2_mod.Code.Stances;

namespace yyl_sts2_mod.Code.Events;

public class yylSubscriber
{
    public static void Subscribe()
    {
        ModHelper.SubscribeForCombatStateHooks(MainFile.ModId, CollectModels2);
    }

    private static IEnumerable<AbstractModel> CollectModels2(CombatState combatState)
    {
        // 这里只收集"不在任何 Creature 身上"的模型(姿态)。
        // ★挂在 Creature 身上的 Power(如 CardGlowDriver「炁感」)已由引擎
        //   CombatState.IterateHookListeners 自动枚举, 切勿再加入本收集器 ——
        //   否则它的钩子会被派发两次, 蓄势的 AfterCardDrawnEarly 会重复打出。
        //   (同理切勿把 CardSfxDriver 加进来, 会导致出牌音效响两遍。)
        return combatState.Players
            .Select(yylModel.GetStanceModel)
            .Where(s => s is not NoStance);
    }
}