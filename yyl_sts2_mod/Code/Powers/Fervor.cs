using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Patches;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     狂热: 持有者攻击奶龙时, 每层额外造成 2 点伤害。
///     与「破损的奶龙玩偶」(减伤)分属攻防两端,互不影响。
/// </summary>
public sealed class Fervor : yylPowerModel, IModifyDamageAdditive
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>每层对奶龙目标的额外伤害。</summary>
    public const int BonusDamage = 2;

    /// <summary>
    ///     描述里直接给出「层数 × 每层伤害」的结果, 避免出现「2×1」这类乘号表达式。
    ///     (PowerModel.GetDumbHoverTip 会取本属性再注入 {Amount}, 故此处追加 {BonusDamage} 即可。)
    /// </summary>
    public override LocString Description
    {
        get
        {
            var desc = base.Description;
            desc.Add("BonusDamage", BonusDamage * Amount);
            return desc;
        }
    }

    /// <summary>
    ///     让 HasSmartDescription 返回 false, 使 hover tip 一律走
    ///     <c>GetDumbHoverTip → Description</c>, 从而显示乘后的 {BonusDamage}。
    ///     (smartDescription 本地化键仍保留以通过 STS001 静态校验, 但运行时不采用。)
    /// </summary>
    protected override string SmartDescriptionLocKey => Id.Entry + ".noSmartDescription";

    public decimal ModifyDamageAdditiveCompability(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner) return 0m;
        if (props.HasFlag(ValueProp.Unpowered)) return 0m;
        if (!yylNailong.IsNailong(target)) return 0m;
        return BonusDamage * Amount;
    }
}
