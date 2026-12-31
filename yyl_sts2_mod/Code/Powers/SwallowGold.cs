using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     噬金（二阶段）：你的金光护体每抵挡它造成的 1 点攻击伤害，它获得 1 点炁（×Amount）。
///     <para>
///         读取玩家 <see cref="GoldenAegis" /> 本次命中记下的「被抵挡掉血量」（只读 Peek，不消费，
///         避免和玩家自己的金光刺抢账）。玩家没有金光 / 本能全挡住时不触发。
///     </para>
/// </summary>
public sealed class SwallowGold : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature dealer,
        CardModel cardSource)
    {
        if (dealer != Owner || target == null || target == Owner || target.Player == null) return;
        if (!props.HasFlag(ValueProp.Move) || props.HasFlag(ValueProp.Unpowered)) return;
        if (result != null && result.WasFullyBlocked) return;

        try
        {
            var prevented = target.GetPower<GoldenAegis>()?.PeekLastEnemyAttackPrevented(Owner) ?? 0m;
            if (prevented <= 0m) return;

            await PowerCmd.Apply<BossQi>(
                choiceContext, new[] { Owner }, prevented * Amount, Owner, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 噬金失败: {ex.Message}");
        }
    }
}
