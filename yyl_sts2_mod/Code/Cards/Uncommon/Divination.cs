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

namespace yyl_sts2_mod.Code.Cards.Uncommon;

/// <summary>
///     卜卦: 1 费, 预视 3 → 4 张 (查看抽牌堆顶并任意弃掉), 然后抽 2 张。
///     ★2026-12-29 用户定调: 由「0 费 + 有 1 炁才扣炁抽 2」改为「1 费 0 炁」,
///     与通畅 (消耗联动引擎) 拉开定位; 原炁判定直接读 <c>GetPower&lt;Qi&gt;</c> 绕过了
///     <c>yylCmd.LoseQi</c> 的 <c>ModifyQiLoss</c> / 免费打出等统一入口, 一并移除。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class Divination(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public Divination() : this(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
        WithCards(3, 1);
        // 预视之后的抽牌数 (卡面用)
        WithCalculatedDamage("Draw", 2, (_, _) => 0m, 0, 0, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await yylAnim.TriggerCast(this);
        yylVfx.OnCreature(Owner.Creature, "vfx/vfx_starry_impact"); // 打出特效: 星象 (原版场景) // 打出动作: 施法帧动画
        await ScryCmd.Execute(choiceContext, this);
        await CardPileCmd.Draw(choiceContext, DynamicVars["Draw"].IntValue, Owner);
    }
}
