using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Uncommon;

/// <summary>
///     养炁: ★2026-12-14 用户定调: 固定 1 费 (取消升级降为 0 费), 获得 2 → 3 层[养炁]
///     (原为 1 层/升级 0 费) —— 获得炁时每层额外获得 1 点炁。
///     <para>
///         与「温养」(获得炁→格挡) 同源互补: 养炁放大"获得炁"本身,
///         让后续温养的倍率更高 (丹噬已改为失炁触发, 不受养炁影响)。
///         养炁层数即"每次获得炁多给几炁"。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
#pragma warning disable STS004
public sealed class CultivateQi(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public CultivateQi() : this(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
        // ★2026-12-14: 固定 1 费 (去掉 WithCostUpgradeBy(-1), 不再升级 0 费);
        //   获得 2 层养炁, 升级 +1 → 3 层 (每层使后续获得炁 +1)。
        WithPower<Powers.CultivateQi>(2, 1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await yylAnim.TriggerCast(this); // 打出动作: 施法帧动画
        var amount = DynamicVars[typeof(Powers.CultivateQi).Name].IntValue;
        await PowerCmd.Apply<Powers.CultivateQi>(
            choiceContext,
            new[] { Owner.Creature },
            amount,
            Owner.Creature,
            cardPlay.Card);
    }
}
