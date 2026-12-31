using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Random;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Monsters;

/// <summary>
///     第三幕 Boss「黄色生物·本尊」的骨架实现（数值为暂定基准，按同幕 Boss 档位填）。
///     <para>
///         设计骨架（详见 BossAegis / SwallowGold / BossQi）：
///         一阶段「纳气 → 撩掌 → 吐气」循环：和自己一样攒炁、披金光护体，用多段与耗炁大击试探玩家；
///         单次攻击打穿它的金光（伤害 &gt; 当前层数）会「破功」清空它的金光与炁。
///         血量首次 ≤ 50% 时转入「噬金」：清空炁、获得噬金（玩家的金光护体每抵挡 1 点，它得 1 点炁），
///         之后「鳞光 → 扑食 → 吞光」循环。
///     </para>
///     <para>
///         占位说明：当前复用 res://.../creature_visuals/yellow_one.tscn（伊林立绘占位），
///         攻击暂用 WithNoAttackerAnim；换正式美术后可切回 WithAttackerAnim("Attack", 0.2f, null)。
///     </para>
/// </summary>
public sealed class YellowOne : CustomMonsterModel
{
    public const int BaseHp = 380;

    // ── 一阶段「它在学你」 ────────────────────────────────────────────────
    public const int ChargeQi = 3;        // 纳气：+3 炁
    public const int ChargeAegis = 5;     // 纳气：+5 金光
    public const int PalmDamage = 4;      // 撩掌：4×3 多段
    public const int PalmHits = 3;
    public const int BurstBase = 6;       // 吐气：消耗全部炁，6 + 炁×2 单发
    public const int BurstPerQi = 2;

    // ── 二阶段「噬金」 ────────────────────────────────────────────────────
    public const int P2Aegis = 6;         // 转阶段 + 鳞光：+6 金光
    public const int P2Qi = 2;            // 鳞光：+2 炁
    public const int PounceDamage = 5;    // 扑食：5×2 多段（钓玩家金光）
    public const int PounceHits = 2;
    public const int SwallowBase = 4;     // 吞光：消耗全部炁，4 + 炁×3 单发
    public const int SwallowPerQi = 3;

    public const string HitFx = "vfx/vfx_attack_slash";

    public override int MinInitialHp => BaseHp;
    public override int MaxInitialHp => BaseHp;

    /// <summary>占位视觉场景：根 Node2D 带 Visuals / Bounds / CenterPos / IntentPos，同 osty.tscn 结构。</summary>
    protected override string VisualsPath =>
        "res://yyl_sts2_mod/scenes/creature_visuals/yellow_one.tscn";

    public override NCreatureVisuals CreateCustomVisuals()
    {
        var visuals = NodeFactory<NCreatureVisuals>.CreateFromScene(VisualsPath);
        if (visuals == null)
            MainFile.Logger.Warn($"[本尊] 视觉场景转换失败: {VisualsPath}");
        return visuals;
    }

    private int QiAmount => (int)(Creature?.GetPower<BossQi>()?.Amount ?? 0m);

    private decimal BurstPreview() => BurstBase + QiAmount * BurstPerQi;

    private decimal SwallowPreview() => SwallowBase + QiAmount * SwallowPerQi;

    private bool ShouldEnterPhaseTwo()
        => Creature != null
           && !Creature.HasPower<SwallowGold>()
           && Creature.CurrentHp * 2 <= Creature.MaxHp;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        // 一阶段：纳气 → 撩掌 → 吐气 → 纳气…（每次结束时检查是否转入二阶段）
        MoveState naQi = new PhaseGateState(
            "NA_QI", NaQiMove, ShouldEnterPhaseTwo, "TUN_JIN", new BuffIntent());
        MoveState liaoZhang = new PhaseGateState(
            "LIAO_ZHANG", LiaoZhangMove, ShouldEnterPhaseTwo, "TUN_JIN",
            new MultiAttackIntent(PalmDamage, PalmHits));
        MoveState tuQi = new PhaseGateState(
            "TU_QI", TuQiMove, ShouldEnterPhaseTwo, "TUN_JIN",
            new SingleAttackIntent(BurstPreview));

        // 二阶段：噬金（转阶段）→ 鳞光 → 扑食 → 吞光 → 鳞光…
        MoveState tunJin = new MoveState("TUN_JIN", TunJinMove, new BuffIntent());
        MoveState linGuang = new MoveState(
            "LIN_GUANG", LinGuangMove, new BuffIntent());
        MoveState puShi = new MoveState(
            "PU_SHI", PuShiMove, new MultiAttackIntent(PounceDamage, PounceHits));
        MoveState tunGuang = new MoveState(
            "TUN_GUANG", TunGuangMove, new SingleAttackIntent(SwallowPreview));

        naQi.FollowUpState = liaoZhang;
        liaoZhang.FollowUpState = tuQi;
        tuQi.FollowUpState = naQi;

        tunJin.FollowUpState = linGuang;
        linGuang.FollowUpState = puShi;
        puShi.FollowUpState = tunGuang;
        tunGuang.FollowUpState = linGuang;

        return new MonsterMoveStateMachine(
            new MonsterState[] { naQi, liaoZhang, tuQi, tunJin, linGuang, puShi, tunGuang },
            naQi);
    }

    // ── 招式动作 ──────────────────────────────────────────────────────────

    private async Task NaQiMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            var me = Creature;
            var ctx = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<BossQi>(ctx, new[] { me }, ChargeQi, me, null);
            await PowerCmd.Apply<BossAegis>(ctx, new[] { me }, ChargeAegis, me, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 纳气异常: {ex.Message}");
        }
    }

    private async Task LiaoZhangMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            await Attack(PalmDamage, PalmHits);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 撩掌异常: {ex.Message}");
        }
    }

    private async Task TuQiMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            var dmg = BurstBase + QiAmount * BurstPerQi;
            await Attack(dmg, 1);
            await ClearQi();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 吐气异常: {ex.Message}");
        }
    }

    private async Task TunJinMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            var me = Creature;
            var ctx = new ThrowingPlayerChoiceContext();
            await ClearQi();
            await PowerCmd.Apply<SwallowGold>(ctx, new[] { me }, 1m, me, null);
            await PowerCmd.Apply<BossAegis>(ctx, new[] { me }, P2Aegis, me, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 噬金变身异常: {ex.Message}");
        }
    }

    private async Task LinGuangMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            var me = Creature;
            var ctx = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<BossQi>(ctx, new[] { me }, P2Qi, me, null);
            await PowerCmd.Apply<BossAegis>(ctx, new[] { me }, P2Aegis, me, null);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 鳞光异常: {ex.Message}");
        }
    }

    private async Task PuShiMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            await Attack(PounceDamage, PounceHits);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 扑食异常: {ex.Message}");
        }
    }

    private async Task TunGuangMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            var dmg = SwallowBase + QiAmount * SwallowPerQi;
            await Attack(dmg, 1);
            await ClearQi();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[本尊] 吞光异常: {ex.Message}");
        }
    }

    // ── 工具 ──────────────────────────────────────────────────────────────

    private async Task Attack(int damage, int hits)
    {
        var cmd = DamageCmd.Attack(damage).FromMonster(this).WithNoAttackerAnim();
        if (hits > 1) cmd = cmd.WithHitCount(hits);
        await cmd.WithHitFx(HitFx, null, null).Execute(null);
    }

    private async Task ClearQi()
    {
        var me = Creature;
        var qi = me?.GetPower<BossQi>();
        if (me == null || qi == null || qi.Amount <= 0m) return;
        await PowerCmd.Apply<BossQi>(
            new ThrowingPlayerChoiceContext(), new[] { me }, -qi.Amount, me, null);
    }

    /// <summary>
    ///     带阶段门的招式状态：招式结束后若 <see cref="ShouldEnterPhaseTwo" /> 成立，下一回合进入指定状态
    ///     （噬金变身），否则走正常 FollowUpState。
    /// </summary>
    private sealed class PhaseGateState : MoveState
    {
        private readonly Func<bool> _gate;
        private readonly string _switchTo;

        public PhaseGateState(
            string stateId,
            Func<IReadOnlyList<Creature>, Task> onPerform,
            Func<bool> gate,
            string switchTo,
            params AbstractIntent[] intents)
            : base(stateId, onPerform, intents)
        {
            _gate = gate;
            _switchTo = switchTo;
        }

        public override string GetNextState(Creature owner, Rng rng)
            => _gate() ? _switchTo : base.GetNextState(owner, rng);
    }
}
