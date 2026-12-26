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
///     通畅: 0 费, 失去 2 炁, 抽 2 → 3 张。过牌引擎。
///     ★2026-12-24 用户定调: 费用 1→0, 失炁 1→2 (产炁变多后把成本从能量挪到炁),
///     抽牌 2→3 与"抽到的诅咒/状态牌立即消耗"不变。
///     (历史: 2026-11-22 抽牌由 3→4 下调为 2→3, 当时因行炁联动下 1 炁换 4-5 抽过强。)
///     <para>
///         行炁按失炁次数触发 (与失几点无关), 故失 2 炁仍只额外抽 2 张;
///         丹噬按实际失炁量结算, 失 2 炁使中毒翻倍。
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
    public FreeFlow() : this(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
        WithCards(2, 1);
        // 仅用于卡面显示: 这张卡要花掉的炁
        WithPower<Qi>("QiLoss", 2, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var cost = DynamicVars["QiLoss"].IntValue;
        if (yylFreePlay.IsFreePlayed(cardPlay.Card) || Owner.Creature.GetPower<Qi>()?.Amount >= cost)
        {
            await yylCmd.LoseQi(choiceContext, Owner, cost, this, cardPlay.Card);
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
