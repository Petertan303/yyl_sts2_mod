using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     共情: 1 → 0 费稀有能力。每当奶龙获得格挡时，你获得等量格挡。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class Empathy(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public Empathy() : this(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
        WithPower<Powers.Empathy>(1, 0);
        WithCostUpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<Powers.Empathy>(
            choiceContext,
            new[] { Owner.Creature },
            DynamicVars["Empathy"].IntValue,
            Owner.Creature,
            cardPlay.Card);
    }
}
