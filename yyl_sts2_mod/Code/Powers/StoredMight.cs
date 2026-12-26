using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Commands;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     蓄势 (delayed-Qi buff): 打出蓄势牌后, 在玩家下个回合开始时获得 N 炁 (N = Amount),
///     之后自动移除。
///     <para>
///         Stack: Counter, Amount = 即将获得的炁数量(固定 3; 2026-12-23 起升级改为给格挡)。
///     </para>
///     <para>
///         ★2026-11-18 时机修正: 原挂 <c>BeforeSideTurnStart</c>(清格挡前), 得炁经温养换算出的
///         格挡紧接着被引擎 <c>ClearBlock</c> 抹掉 (观感: 炁到账、格挡冒一下就没了)。
///         挪到 <c>AfterPlayerTurnStart</c>(清格挡之后), 与 QiHai / 金光衰减同款;
///         守卫用 <c>player == Owner.Player</c> 而非 side (联机时 side 判不出是谁的回合)。
///     </para>
/// </summary>
public sealed class StoredMight : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    ///     ★2026-12-26: 每个蓄势各持一个独立实例 (同名共存, 不合并 Amount / 不共享 MarkDelayed)。
    ///     引擎默认 InstanceType=None 会按 Id 合并进旧实例, 导致「先打的蓄势」被「后打的蓄势」
    ///     的 MarkDelayed 一起推迟一回合。原版 NightmarePower / TheBombPower 同款用法。
    /// </summary>
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>
    ///     自动打出路径专用 (由 GatherMight.OnPlay 按 CardPlay.IsAutoPlay 调用):
    ///     引擎 SetupPlayerTurn 里 CardPileCmd.Draw 在 Hook.AfterPlayerTurnStart 之前,
    ///     若直接挂本 power 会在「抽到的当回合」就到账, 违背"下回合开始时获得"的语义。
    ///     打上标记后跳过最近一次 AfterPlayerTurnStart (不给炁、不移除), 到下一回合再兑现。
    /// </summary>
    private bool _skipNextTurnStart;

    public void MarkDelayed() => _skipNextTurnStart = true;

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext ctx, Player player)
    {
        if (Owner == null || player == null || player != Owner.Player) return;
        if (Amount <= 0) return;
        if (_skipNextTurnStart)
        {
            _skipNextTurnStart = false;
            return;
        }

        await yylCmd.GainQi(ctx, player, Amount, this, null);
        await PowerCmd.Remove(this);
    }
}
