using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Relics;
using yyl_sts2_mod.Code.Monsters;

namespace yyl_sts2_mod.Code.Patches;

/// <summary>
///     自定义宠物来源兼容补丁 (2026-12-26 用户定调)。
///     <para>
///         引擎把「宠物出手」的判定硬编码为只认原版 Osty:
///         <c>PenNib.ModifyDamageMultiplicative</c> 判 <c>dealer == Owner.Creature || dealer == Owner.Osty</c>,
///         <c>MightyWings.AfterDamageGiven</c> 同样判这两个来源。
///         蛇花咬的 dealer 是 <see cref="SnakeFlowerMissPet" />, 因此能吃到力量等 dealer 增伤,
///         却会被这两处白名单挡掉 (计数照吞但不翻倍 / 高伤不触发巨翼给玩家加力量)。
///     </para>
///     <para>
///         只在上述两个判定的入口把宠物 dealer 临时映射成 <c>Owner.Osty ?? Owner.Creature</c>,
///         <b>不改 AttackCommand.Attacker</b>, 所以蛇花自身挂的力量/减伤 buff 仍然生效。
///     </para>
/// </summary>
[HarmonyPatch(typeof(PenNib), nameof(PenNib.ModifyDamageMultiplicative))]
internal static class PenNibPetSourcePatch
{
    /// <summary>__args = [target, amount, props, dealer, cardSource, cardPlay]。</summary>
    [HarmonyPrefix]
    private static void MapPetDealer(PenNib __instance, object[] __args)
    {
        if (__args.Length <= 3 || __args[3] is not Creature dealer) return;
        if (dealer.Monster is SnakeFlowerMissPet && dealer.PetOwner == __instance.Owner)
            __args[3] = __instance.Owner.Osty ?? __instance.Owner.Creature;
    }
}

[HarmonyPatch(typeof(MightyWings), nameof(MightyWings.AfterDamageGiven))]
internal static class MightyWingsPetSourcePatch
{
    /// <summary>__args = [ctx, target, result, props, dealer, cardSource]。</summary>
    [HarmonyPrefix]
    private static void MapPetDealer(MightyWings __instance, object[] __args)
    {
        if (__args.Length <= 4 || __args[4] is not Creature dealer) return;
        if (dealer.Monster is SnakeFlowerMissPet && dealer.PetOwner == __instance.Owner)
            __args[4] = __instance.Owner.Osty ?? __instance.Owner.Creature;
    }
}
