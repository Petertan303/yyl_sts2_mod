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
///     天才在左: 2 费稀有能力（升级固有）。每回合打出的第一张失去炁的牌生效两次，但只失去一次炁。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class LeftOfSanity(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public LeftOfSanity() : this(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
        WithPower<Powers.LeftOfSanity>(1, 0);
        WithKeyword(CardKeyword.Innate, UpgradeType.Add);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<Powers.LeftOfSanity>(
            choiceContext,
            new[] { Owner.Creature },
            DynamicVars["LeftOfSanity"].IntValue,
            Owner.Creature,
            cardPlay.Card);
    }
}
