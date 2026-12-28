using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using yyl_sts2_mod.Code.Commands;

namespace yyl_sts2_mod.Code.Potions;

/// <summary>
///     便携炁囊: 罕见药水, 战斗中直接使用, 获得 5 点炁。
///     <para>
///         走全 mod 统一产炁入口 <see cref="yylCmd.GainQi" />: 吃养炁 / 祖炁形态等修正,
///         并记入「本回合获得过炁」供崩拳、思维膨大、生生不息等卡联动。
///         不覆写 Custom*ImagePath, 使用引擎默认药水图标。
///     </para>
/// </summary>
public sealed class PortableQiPouch : yyl_sts2_modPotion
{
    public override string CustomPackedImagePath =>
        "res://yyl_sts2_mod/images/potions/portable_qi_pouch.png";
    public override string CustomPackedOutlinePath =>
        "res://yyl_sts2_mod/images/potions/outline/portable_qi_pouch_outline.png";
    public override string CustomLargeImagePath =>
        "res://yyl_sts2_mod/images/potions/big/portable_qi_pouch.png";

    public override PotionRarity Rarity => PotionRarity.Uncommon;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    public override TargetType TargetType => TargetType.Self;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("Qi", 5m)];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (Owner?.Creature is not { } creature || creature.CombatState == null) return;
        await yylCmd.GainQi(choiceContext, Owner, (int)DynamicVars["Qi"].BaseValue, this);
    }
}
