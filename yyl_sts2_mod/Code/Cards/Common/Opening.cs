using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Common;

/// <summary>
///     破绽: 1 费 → 升级后 0 费, 失去 1 炁, 给予 2 层易伤与 2 层虚弱。
///     ★2026-11-23 用户定调: 原版效果(2→3 易伤+虚弱)与二代原版 PUTREFY 完全重合,
///     改为"升级降费 + 耗炁"以区分: 层数固定 2, 升级由 +1 层改为 -1 费, 并加耗 1 炁前提。
///     炁不足时整张牌无效 (走耗炁卡统一判定, 入口在 GlowRegistry 红警示表)。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class Opening(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public Opening() : this(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
        WithCostUpgradeBy(-1);
        // 卡面显示耗炁; 层数固定 2 (升级不再 +1, 改为降费)。
        WithPower<Qi>("QiLoss", 1, 0);
        WithPower<VulnerablePower>(2, 0);
        WithPower<WeakPower>(2, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target!;
        if (target == null) return;
        // 耗炁卡统一判定: 炁不足则整张牌无效。
        if (!yylFreePlay.IsFreePlayed(cardPlay.Card) && (Owner.Creature.GetPower<Qi>()?.Amount ?? 0) < 1) return;
        await yylCmd.LoseQi(choiceContext, Owner, 1, this, cardPlay.Card);
        await CommonActions.Apply<VulnerablePower>(choiceContext, new[] { target }, this);
        await CommonActions.Apply<WeakPower>(choiceContext, new[] { target }, this);
    }
}
