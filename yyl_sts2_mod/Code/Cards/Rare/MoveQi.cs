using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     行炁: 1 费能力牌, 获得 1 → 2 层[行炁] —— 每当你失去炁, 每层抽 1 张牌。
///     ★2026-12-30 用户定调: 对标战士「凶恶」(1 费、每给予易伤抽 1→2、不降费),
///     由「1→0 费、恒定抽 2」改为「固定 1 费、抽 1→2」, 去掉升级降 0 费。
///     <para>
///         耗炁流的过牌核心: 丹噬把"失去炁"换成中毒, 行炁换成过牌 (2026-11-08 触发端定调)。
///         配合通畅 / 散炁 / 炁化金光, 可以把同一份炁同时当伤害、能量和过牌用。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class MoveQi(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public MoveQi() : this(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
        // 基础 1 层, 升级 +1 → 2 层 (每层对应抽 1 张); 固定 1 费, 不随升级降费。
        WithPower<XingQi>(1, 1);
        // 仅用于卡面显示: 每次失去炁时抽几张 (1 → 2)
        WithPower<XingQi>("DrawCount", 1, 1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await yylAnim.TriggerCast(this); // 打出动作: 施法帧动画
        await PowerCmd.Apply<XingQi>(choiceContext, new[] { Owner.Creature },
            DynamicVars["XingQi"].IntValue, Owner.Creature, cardPlay.Card);
    }
}
