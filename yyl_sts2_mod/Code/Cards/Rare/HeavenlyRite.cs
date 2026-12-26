using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     天师度 卡牌: 1 费, 获得 30 → 40 炁 + 10 层金光护体, 同时给予 天师度 Power
///     (回合一结束 -10 炁 / 层)。类比 Wraith Form: 强力正向 + 持续负面。
///     ★2026-11-16 曾把金光 10 → 20 层; ★2026-12-10 用户定调改回 10 层。
///     ★2026-12-24 用户定调: 由 Rare 升格为 <b>Ancient 先古卡</b>, 取代辟邪剑法在先古 NPC
///     赠予中的位置 (原「离了天师度走不动道」的问题已由基础产炁/产金光加强缓解,
///     此处改为特殊来源可规划核心); Rare 技能空位由「抱元守一」BaoYuanShouYi 补位。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class HeavenlyRite(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public HeavenlyRite() : this(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
        WithPower<Qi>(30, 10);
        // ★2026-12-10 用户定调: 金光 20 → 10 层 (30/40 炁与每回合 -10 炁不变)。
        WithPower<GoldenAegis>(10, 0);
        WithPower<HeavenlyBurden>(1, 0);
        // 仅用于卡面显示: 天师度每回合抽走的炁
        WithPower<Qi>("BurdenQi", 10, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await yylAnim.TriggerCast(this); // 打出动作: 施法帧动画
        // 正向: 获得 30 → 40 炁 + 10 层金光护体
        await yylCmd.GainQi(choiceContext, Owner, DynamicVars["Qi"].IntValue, this, cardPlay.Card);
        await PowerCmd.Apply<GoldenAegis>(choiceContext, new[] { Owner.Creature },
            DynamicVars["GoldenAegis"].IntValue, Owner.Creature, cardPlay.Card);
        // 负面: 给予天师度 debuff Power
        await PowerCmd.Apply<HeavenlyBurden>(choiceContext, new[] { Owner.Creature }, 1, Owner.Creature, cardPlay.Card);
    }
}
