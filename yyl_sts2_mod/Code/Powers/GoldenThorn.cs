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
///     金光刺: 每当金光护体抵挡敌人的攻击伤害时，对攻击者造成等量（×层数）伤害，每段分别计算。
/// </summary>
public sealed class GoldenThorn : yylPowerModel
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
        if (target != Owner || dealer == null || dealer == Owner || dealer.Side == Owner.Side || !dealer.IsAlive)
            return;
        if (!props.HasFlag(ValueProp.Move) || props.HasFlag(ValueProp.Unpowered))
            return;
        if (Amount <= 0m)
            return;

        try
        {
            var prevented = Owner.GetPower<GoldenAegis>()?.ConsumeLastEnemyAttackPrevented(dealer) ?? 0m;
            if (prevented <= 0m) return;

            Flash();
            await CreatureCmd.Damage(choiceContext, dealer, prevented * Amount, ValueProp.Unpowered, Owner);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[yyl_sts2_mod] 金光刺反伤失败: {ex.Message}");
        }
    }
}
