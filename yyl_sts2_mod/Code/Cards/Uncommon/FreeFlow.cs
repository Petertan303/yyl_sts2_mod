using System.Linq;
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

namespace yyl_sts2_mod.Code.Cards.Uncommon;

/// <summary>
///     通畅: 1 费, 失去 1 炁, 抽 2 → 3 张。过牌引擎。
///     ★2026-11-22 用户定调: 抽牌由 3→4 下调为 2→3; "抽到的诅咒/状态牌立即消耗"不变。
///     ★2026-11-22 用户定调: 抽到的[gold]诅咒[/gold]与[gold]状态[/gold]牌立即消耗。
///     <para>
///         ⚠ 数值风险: 1 炁换 4-5 抽 + 10% 增伤,可能过强。后续可改为
///         "本回合抽牌上限 +3"而非直接抽。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class FreeFlow(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public FreeFlow() : this(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
        WithCards(2, 1);
        // 仅用于卡面显示: 这张卡要花掉的炁
        WithPower<Qi>("QiLoss", 1, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (yylFreePlay.IsFreePlayed(cardPlay.Card) || Owner.Creature.GetPower<Qi>()?.Amount >= 1)
        {
            await yylCmd.LoseQi(choiceContext, Owner, 1, this, cardPlay.Card);
            // CommonActions.Draw 返回本次抽到的牌 —— 直接接返回值, 抽牌行为不变。
            var drawn = await CommonActions.Draw(this, choiceContext);
            if (drawn == null) return;

            // ★抽到的诅咒/状态牌立即消耗 (拷贝成 List: Exhaust 会改牌堆)。
            try
            {
                foreach (var card in drawn.ToList())
                {
                    if (card == null) continue;
                    if (card.Type is CardType.Curse or CardType.Status)
                        await CardCmd.Exhaust(choiceContext, card);
                }
            }
            catch (System.Exception ex)
            {
                MainFile.Logger.Warn($"[通畅] 消耗抽出废牌失败: {ex.Message}");
            }
        }
    }
}
