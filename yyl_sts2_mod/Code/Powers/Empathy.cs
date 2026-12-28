using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     共情: 每当任意奶龙获得格挡时，你获得等量格挡（防递归，不含生命回复）。
/// </summary>
public sealed class Empathy : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 防止共情自身产出的格挡再次触发共情（大瓶罐头自身也是奶龙 / 东尼之霸改写场景）。
    private static int _mirrorDepth;

    public override async Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (_mirrorDepth > 0) return;
        if (creature == null || amount <= 0m || Owner == null || !Owner.IsAlive || Amount <= 0m) return;
        if (!yylNailong.IsNailong(creature)) return;

        try
        {
            _mirrorDepth++;
            Flash();
            await CreatureCmd.GainBlock(Owner, amount * Amount, ValueProp.Unpowered, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[yyl_sts2_mod] 共情触发失败: {ex.Message}");
        }
        finally
        {
            _mirrorDepth--;
        }
    }
}
