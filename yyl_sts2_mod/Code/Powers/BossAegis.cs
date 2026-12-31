using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     「黄色生物·本尊」的金光护体，规则与玩家的金光护体同源：
///     <list type="bullet">
///       <item>每层使受到的掉血 -1（走 ModifyHpLostAfterOstyLate，与 <see cref="GoldenAegis" /> 同挂点）；</item>
///       <item>自身回合开始时，失去等同于「上回合单次受击最多抵挡层数」的层数；</item>
///       <item>「破功」：单次攻击的伤害超过当前层数（金身被打穿）时，清空自身金光与炁。</item>
///     </list>
///     <para>
///         不直接复用 <see cref="GoldenAegis" />：那套的回合钩子、账本和 VFX 都写着「玩家」的假设，
///         且会被鎏金镜 / 铜镜 / 返照 / 守势等玩家侧补丁串到。
///     </para>
/// </summary>
public sealed class BossAegis : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private decimal _maxStacksUsedThisPeriod;
    private decimal _draftStacksUsed;
    private bool _piercedThisHit;

    /// <summary>减伤：与 GoldenAegis 同阶段，可把掉血减到 0；预览阶段直接放行。</summary>
    public override decimal ModifyHpLostAfterOstyLate(
        Creature target,
        decimal amount,
        ValueProp props,
        Creature dealer,
        CardModel cardSource,
        DamagePreviewTiming previewTiming)
    {
        if (target != Owner || previewTiming != DamagePreviewTiming.None) return amount;

        // 不挡同阵营其他单位（联机友伤类）——与本尊无关，但保持和金光护体一致的边界。
        if (dealer != null && dealer.Side == Owner.Side && dealer != Owner) return amount;

        var reduced = Math.Max(0m, amount - Amount);
        var prevented = amount - reduced;

        // 每层 -1：本次命中的用层数即被抵挡的掉血量（上限为 Amount）。多段取 max。
        _draftStacksUsed = Math.Max(_draftStacksUsed, prevented);

        // 打穿判定：减伤前的单次伤害 > 当前金光层数，且来自攻击（排除毒 / 爆炸等 Unpowered 掉血）。
        _piercedThisHit = props.HasFlag(ValueProp.Move)
                          && !props.HasFlag(ValueProp.Unpowered)
                          && amount > Amount;

        return reduced;
    }

    /// <summary>减伤修正刚结束：把草稿并入本账期（供回合开始衰减用）。</summary>
    public override Task AfterModifyingHpLostAfterOsty()
    {
        if (_draftStacksUsed > 0m)
        {
            _maxStacksUsedThisPeriod = Math.Max(_maxStacksUsedThisPeriod, _draftStacksUsed);
            _draftStacksUsed = 0m;
        }
        return Task.CompletedTask;
    }

    /// <summary>破功：本击打穿金身时清空炁与金光（此处带 ctx，可调用 PowerCmd）。</summary>
    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature dealer,
        CardModel cardSource)
    {
        if (target != Owner || !_piercedThisHit) return;
        _piercedThisHit = false;
        try
        {
            var qi = Owner.GetPower<BossQi>();
            if (qi != null && qi.Amount > 0m)
            {
                await PowerCmd.Apply<BossQi>(
                    choiceContext, new[] { Owner }, -qi.Amount, Owner, null);
            }

            var self = Amount;
            if (self > 0m)
            {
                await PowerCmd.Apply<BossAegis>(
                    choiceContext, new[] { Owner }, -self, Owner, null);
            }

            MainFile.Logger.Info("[本尊] 破功：金身被打穿，炁与金光清零");
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 破功结算失败: {ex.Message}");
        }
    }

    /// <summary>自身（敌方）回合开始时，按上回合单次受击的最大抵挡层数衰减。</summary>
    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (Owner == null || side != Owner.Side) return;
        try
        {
            var used = _maxStacksUsedThisPeriod;
            _maxStacksUsedThisPeriod = 0m;
            var decay = (int)Math.Min(Math.Floor(used), Amount);
            if (decay <= 0) return;

            MainFile.Logger.Info($"[本尊] 金光衰退: 单次最大用层={used} 扣层={decay} 结算前={Amount}");
            await PowerCmd.Apply<BossAegis>(
                choiceContext, new[] { Owner }, -decay, Owner, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 金光衰减失败: {ex.Message}");
        }
    }
}
