using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Cards.Common;

/// <summary>
///     蓄势: -1 费 (不可手动打出), 抽到时自动打出, 获得 3 → 5 点格挡, 下回合开始时获得 3 点炁。
///     延迟型产炁; 手动打出由「炁感」(CardGlowDriver.ShouldPlay) 拦截, 自动打出走 AutoPlayType.Default 放行。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class GatherMight(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public GatherMight() : this(-1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
        // ★2026-12-23 用户定调: 升级加"打出时额外获得 3→5 点格挡", 产炁仍固定 3 点。
        WithBlock(3, 2);
        WithPower<Powers.StoredMight>(3, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);
        var qi = DynamicVars["StoredMight"].IntValue;
        var storedMight = await PowerCmd.Apply<Powers.StoredMight>(
            choiceContext, Owner.Creature, qi, Owner.Creature, cardPlay.Card);
        // 抽牌在 SetupPlayerTurn 中先于 Hook.AfterPlayerTurnStart, 自动打出时跳过最近一次
        // 回合开始, 避免抽到的当回合立刻给炁; 绑定本次 apply 的返回实例 (Counter 叠层会合并)。
        if (cardPlay.IsAutoPlay) storedMight?.MarkDelayed();
    }
}
