using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Commands;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     抱元 (「抱元守一」延迟还炁): 下回合开始时获得 Amount 点炁, 之后自动移除。
///     <para>
///         Stack: Counter, Amount = 本次「抱元守一」<b>实际失去</b>的炁量。
///         多张同回合打出时引擎 PowerCmd.Apply 会合并进同一实例, 层数累加, 下回合一并返还。
///     </para>
///     <para>
///         与 <see cref="StoredMight" /> 同款时机: 挂 <c>AfterPlayerTurnStart</c>(清格挡之后),
///         避免温养把还炁转出的格挡被 ClearBlock 抹掉。本卡仅在玩家回合打出,
///         故无需 StoredMight 的 MarkDelayed 跳过机制。
///     </para>
/// </summary>
public sealed class ReturnQi : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext ctx, Player player)
    {
        if (Owner == null || player == null || player != Owner.Player) return;
        if (Amount <= 0) return;

        await yylCmd.GainQi(ctx, player, Amount, this, null);
        await PowerCmd.Remove(this);
    }
}
