using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     金光刺: 1 费稀有能力。获得 4 → 6 层金光护体；每当金光护体抵挡敌人的攻击伤害时，对攻击者造成等量伤害。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class GoldenThorn(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public GoldenThorn() : this(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
        WithPower<GoldenAegis>(4, 2);
        WithPower<Powers.GoldenThorn>(1, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<GoldenAegis>(
            choiceContext,
            new[] { Owner.Creature },
            DynamicVars["GoldenAegis"].IntValue,
            Owner.Creature,
            cardPlay.Card);
        await PowerCmd.Apply<Powers.GoldenThorn>(
            choiceContext,
            new[] { Owner.Creature },
            DynamicVars["GoldenThorn"].IntValue,
            Owner.Creature,
            cardPlay.Card);
    }
}
