using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Patches;

/// <summary>
///     「风后奇门」跳过回合结束阶段的 Harmony 总闸 (2026-12-24 用户定调)。
///     <para>
///         引擎没有「跳过整个回合结束」的单一钩子, 所以分三处短路:
///         ① <c>CombatManager.DoTurnEnd</c>(internal, 故用字符串名 + __args 反射取参数) ——
///            球状物 BeforeTurnEnd、虚无消耗、手牌中的回合结束效果、<c>Hook.BeforeSideTurnEnd</c>;
///         ② <c>Hook.BeforeSideTurnEnd</c> —— 兜底 (DoTurnEnd 已短路时通常不会走到);
///         ③ <c>Hook.AfterSideTurnEnd</c> —— 天师度 -10 炁、回合结束遗物/能力等。
///         弃牌与清格挡走引擎官方 <c>Hook.ShouldFlush</c> / <c>Hook.ShouldClearBlock</c>
///         (由常驻隐形 power「炁感」CardGlowDriver 覆写)。
///     </para>
///     <para>
///         注意: <c>SwitchSides</c> 与 <c>CheckWinCondition</c> 不在短路范围内,
///         回合仍正常切到敌人侧, 不会卡住流程。
///     </para>
/// </summary>
[HarmonyPatch(typeof(CombatManager), "DoTurnEnd")]
internal static class WindArrayDoTurnEndPatch
{
    /// <summary>__args = [CombatTurnState, Player, PlayerChoiceContext]。</summary>
    [HarmonyPrefix]
    private static bool Prefix(object[] __args, ref Task __result)
    {
        if (__args.Length < 2 || __args[1] is not Player player) return true;
        var turnState = __args[0];
        var stateProp = turnState?.GetType().GetProperty("State");
        var combat = stateProp?.GetValue(turnState) as ICombatState;
        if (!WindArraySkipTracker.ActiveFor(combat, player)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnEnd))]
internal static class WindArrayBeforeSideTurnEndPatch
{
    /// <summary>兜底: 若绕过 DoTurnEnd 直接触发 BeforeSideTurnEnd, 同样短路。</summary>
    [HarmonyPrefix]
    private static bool Prefix(object[] __args, ref Task __result)
    {
        if (__args.Length < 4) return true;
        var combat = __args[0] as ICombatState;
        var side = __args[1] is CombatSide s ? s : default;
        var participants = __args[2] as IEnumerable<Creature>;
        if (!WindArraySkipTracker.ActiveFor(combat, side, participants)) return true;
        // __args[3] 是 beforeWaitingForChoices: 告知联机 ActionQueueSynchronizer 进入等待选择状态, 不能连带跳过。
        (__args[3] as Action)?.Invoke();
        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeFlush))]
internal static class WindArrayBeforeFlushPatch
{
    /// <summary>__args = [ICombatState, Player]。</summary>
    [HarmonyPrefix]
    private static bool Prefix(object[] __args, ref Task __result)
    {
        if (__args.Length < 2) return true;
        if (!WindArraySkipTracker.ActiveFor(__args[0] as ICombatState, __args[1] as Player)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterFlush))]
internal static class WindArrayAfterFlushPatch
{
    /// <summary>__args = [ICombatState, Player, ...]: 如 Bookmark 的弃牌相关遗物效果。</summary>
    [HarmonyPrefix]
    private static bool Prefix(object[] __args, ref Task __result)
    {
        if (__args.Length < 2) return true;
        if (!WindArraySkipTracker.ActiveFor(__args[0] as ICombatState, __args[1] as Player)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnEnd))]
internal static class WindArrayAfterSideTurnEndPatch
{
    /// <summary>PhaseTwo 的 AfterSideTurnEnd: 天师度 -10 炁等回合结束负面都挂这里。</summary>
    [HarmonyPrefix]
    private static bool Prefix(object[] __args, ref Task __result)
    {
        if (__args.Length < 3) return true;
        var combat = __args[0] as ICombatState;
        var side = __args[1] is CombatSide s ? s : default;
        var participants = __args[2] as IEnumerable<Creature>;
        if (!WindArraySkipTracker.ActiveFor(combat, side, participants)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}
