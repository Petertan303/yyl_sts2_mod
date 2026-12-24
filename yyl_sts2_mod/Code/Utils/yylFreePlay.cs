using System.Collections.Generic;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace yyl_sts2_mod.Code.Utils;

/// <summary>
///     精确判定「免费打出」(对齐原版「飞溅」/「富足」/「发现」/「子弹时间」等)。
///     <para>
///         ★2026-12-23 修正: 引擎没有独立的 IsFreePlayed 查询 API, 但原版免费打出统一走
///         <c>CardModel.SetToFreeThisTurn</c> / <c>SetToFreeThisCombat</c>, 两者底层都向
///         <c>CardEnergyCost._localModifiers</c> 插入
///         <c>LocalCostModifier(0, LocalCostType.Absolute, ...)</c> (IL 实证)。
///         而生旺死衰/头脑风暴等普通降费走 <c>Add...</c> → <c>LocalCostType.Relative</c>,
///         不会命中本判定, 避免把"费用降低"误当成"免费打出"。
///     </para>
///     <para>
///         引擎 SetToFree* 同时归零 EnergyCost 与 StarCost, 但炁是自定义动态变量,
///         不会被自动免除 —— 本 helper 供 <c>yylCmd.LoseQi</c> 与各耗炁卡的门槛判断共用。
///     </para>
///     <para>
///         ⚠ 「虚空形态」走 <c>VoidFormPower.TryModifyEnergyCostInCombatLate</c> 直接改费用,
///         不产生 LocalCostModifier, 故不在本判定覆盖范围内。
///     </para>
/// </summary>
public static class yylFreePlay
{
    private static readonly FieldInfo? LocalModifiersField =
        typeof(CardEnergyCost).GetField("_localModifiers", BindingFlags.Instance | BindingFlags.NonPublic);

    public static bool IsFreePlayed(CardModel? card)
    {
        if (card == null) return false;
        var cost = card.EnergyCost;
        if (cost == null || cost.GetResolved() > 0) return false;
        var modifiers = LocalModifiersField?.GetValue(cost) as List<LocalCostModifier>;
        if (modifiers == null) return false;
        foreach (var m in modifiers)
        {
            if (m != null && m.Type == LocalCostType.Absolute && m.Amount == 0)
                return true;
        }
        return false;
    }
}
