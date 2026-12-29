using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Uncommon;

/// <summary>
///     通畅: 0 费, 失去 2 炁, 抽 2 → 3 张。
///     ★2026-12-29 用户定调: 抽到的诅咒/状态牌立即消耗, 并且**每消耗 1 张就补抽 1 张**
///     填补空缺 (补抽到的废牌继续消耗补抽, 直至不再抽到废牌)。纯即时结算, 不挂常驻能力,
///     与卜卦 (1 费 0 炁 预视+抽 2) 拉开定位。
///     <para>
///         行炁按失炁次数触发 (与失几点无关), 丹噬按实际失炁量结算, 失 2 炁使中毒翻倍。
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

            // ★抽到的诅咒/状态牌立即消耗, 每消耗 1 张补抽 1 张填补空缺。
            //   补抽到的废牌继续消耗补抽, 直到不再抽到废牌 (废牌有限, 必然收敛)。
            try
            {
                var batch = drawn.ToList();
                while (batch.Count > 0)
                {
                    var exhausted = 0;
                    foreach (var card in batch)
                    {
                        if (card == null) continue;
                        if (card.Type is CardType.Curse or CardType.Status)
                        {
                            await CardCmd.Exhaust(choiceContext, card);
                            exhausted++;
                        }
                    }
                    if (exhausted <= 0) break;
                    var refill = await CardPileCmd.Draw(choiceContext, exhausted, Owner);
                    batch = refill == null ? new List<CardModel>() : refill.ToList();
                }
            }
            catch (System.Exception ex)
            {
                MainFile.Logger.Warn($"[通畅] 消耗抽出废牌失败: {ex.Message}");
            }
        }
    }
}
