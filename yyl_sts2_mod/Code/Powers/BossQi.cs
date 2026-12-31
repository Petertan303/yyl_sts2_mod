using MegaCrit.Sts2.Core.Entities.Powers;
using yyl_sts2_mod.Code.Abstract;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     「黄色生物·本尊」的炁。
///     <para>
///         只做资源计数，<b>不提供被动伤害加成</b>——它的炁只在「吐气 / 吞光」里按层数直接折算成伤害，
///         这样意图数字就是实际伤害、不会和玩家炁的复合曲线缠在一起，也便于平衡。
///     </para>
/// </summary>
public sealed class BossQi : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
