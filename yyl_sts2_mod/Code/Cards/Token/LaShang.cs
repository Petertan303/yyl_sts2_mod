using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;

namespace yyl_sts2_mod.Code.Cards.Token;

/// <summary>
///     内伤: 状态牌。3 费可打出 (打出即清掉); 每个回合结束时若留在手里, 失去 3 点生命。
///     由「血雷」塞进手牌 —— 是攻击留下的后续账单, 玩家可花 3 能量主动清理。
///     2026-11-18 用户定调: 从不可打出 (-1 费) 改为 3 费, 给玩家一个"付费消灾"的选择。
///     ★2026-11-22 用户定调: 打出时获得 1 点能量 (净花 2 费消灾), 费用文本照指认同款
///     <c>{Energy:energyIcons()}</c> 图标写法。
///     ★2026-12-27 用户定调: 回合末结算改为照原版状态卡「呼唤」Beckon 走
///     <c>CreatureCmd.Damage(..., props=14, this, null)</c>, 接入标准失去生命管线
///     (与原版卡牌联动, 金光护体可抵挡), 不再用 yylCmd.LoseHp 绕过引擎。
/// </summary>
[Pool(typeof(TokenCardPool))]
public sealed class LaShang(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    // ★2026-11-18: 原 -1 费 + Unplayable (原版感染/灼伤同款), 改为 3 费可打出 ——
    //   玩家可主动花 3 能量把这张账单牌打出, 避免回合末在手里失去 3 血。
    public LaShang() : this(3, CardType.Status, CardRarity.Status, TargetType.None)
    {
        // 每回合结束的自伤 (卡面用)。★2026-11-23: 自伤 2 → 3, 且原用 WithCalculatedDamage
        //   会让 {HpLoss:diff()} 在战斗内随状态乱跳、与实际固定扣血不符; 改普通 DynamicVar。
        WithVar("HpLoss", 3, 0);
        // 打出时返还的能量 (卡面用能量图标, 照指认 WithEnergy 写法)
        WithEnergy(1, 0);
    }

    // 原版状态牌均不可升级 (Infection/Burn/Wound 同款)
    public override int MaxUpgradeLevel => 0;

    public override bool HasTurnEndInHandEffect => true;

    /// <summary>打出时返还能量 (净花 2 费清掉这张账单牌)。</summary>
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    protected override async Task OnTurnEndInHand(PlayerChoiceContext choiceContext)
    {
        // ★2026-12-27 用户定调: 照原版状态卡「呼唤」Beckon 的结算方式 ——
        //   CreatureCmd.Damage(..., props=14 = Unblockable|Unpowered|Move, this, null)。
        //   走标准伤害管线, 与原版「失去生命」联动 (Hook.ModifyHpLost / AfterDamageReceived /
        //   金光护体), 不再用 yylCmd.LoseHp → LoseHpInternal 绕过引擎。
        //   props=14 无视格挡且不吃增减伤, 卡面「失去 N 点生命」语义不变。
        if (Owner?.Creature is not { } creature) return;
        await CreatureCmd.Damage(
            choiceContext, creature, DynamicVars["HpLoss"].BaseValue,
            ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move, this, null);
    }
}
