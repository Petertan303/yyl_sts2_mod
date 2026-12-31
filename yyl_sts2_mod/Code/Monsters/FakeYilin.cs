using System;
using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Fake;
using yyl_sts2_mod.Code.UI;

namespace yyl_sts2_mod.Code.Monsters;

/// <summary>
///     「假」伊林占位怪物：用于验证「下回合预演」面板与干跑模拟链路。
///     <para>
///         行为：每回合用初始牌组（5 打击 / 5 防御 / 1 掌心雷 / 1 金光咒）随机组一个 3 费计划，
///         在玩家回合期间通过 <see cref="FakeYilinPreviewPanel" /> 显示预演；轮到它时按计划逐张执行，
///         执行完立刻生成下回合计划并刷新面板。
///     </para>
///     <para>
///         骨架说明：血量先用 225（原设想 75×10=750，改 <see cref="BaseHp" /> 即可）；金光护体为内部计数
///         （尚未接 BossAegis）；计划使用 System.Random（联机需换同步 RNG）；出牌动作为占位实现。
///     </para>
/// </summary>
public sealed class FakeYilin : CustomMonsterModel
{
    public const int BaseHp = 225;
    public const int EnergyPerTurn = 3;
    public const int StartQi = 3; // 黄桃罐头：战斗开始获得 3 炁
    public const string HitFx = "vfx/vfx_attack_slash";

    public override int MinInitialHp => BaseHp;
    public override int MaxInitialHp => BaseHp;

    protected override string VisualsPath =>
        "res://yyl_sts2_mod/scenes/creature_visuals/fake_yilin.tscn";

    public override NCreatureVisuals CreateCustomVisuals()
    {
        var visuals = NodeFactory<NCreatureVisuals>.CreateFromScene(VisualsPath);
        if (visuals == null)
            MainFile.Logger.Warn($"[假伊林] 视觉场景转换失败: {VisualsPath}");
        return visuals;
    }

    // ── 预演/执行共享的持久状态（只存跨回合延续的字段：炁、金光） ────────────
    private readonly Random _rng = new();
    private FakeTurnPlan _plan = new();
    private int _persistentQi = StartQi;
    private int _persistentAegis;

    private FakeYilinPreviewPanel? _panel;

    public override Task AfterAddedToRoom()
    {
        try
        {
            _persistentQi = StartQi;
            _persistentAegis = 0;
            _plan = FakeYilinDeck.GenerateRandomPlan(_rng, FakeYilinDeck.StarterDeck, EnergyPerTurn);
            _panel = FakeYilinPreviewPanel.Spawn(Creature, BuildPreview);
            if (_panel == null)
                MainFile.Logger.Warn("[假伊林] 预演面板未能创建（战斗房间尚未就绪？）。");
            else
                MainFile.Logger.Info($"[假伊林] 预演面板已挂载，首回合计划: {string.Join(" → ", _plan.Cards)}");
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[假伊林] AfterAddedToRoom 异常: {ex.Message}");
        }

        return base.AfterAddedToRoom();
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        // 原生意图隐藏，由自绘面板接管预演显示。
        var playPlan = new MoveState("PLAY_PLAN", PlayPlanMove, new HiddenIntent());
        playPlan.FollowUpState = playPlan;
        return new MonsterMoveStateMachine(new MonsterState[] { playPlan }, playPlan);
    }

    /// <summary>给预演面板每帧调用：计划固定，数值按当前战斗状态实时重算。</summary>
    public FakeTurnPreview BuildPreview()
    {
        if (_plan.Cards.Count == 0)
            _plan = FakeYilinDeck.GenerateRandomPlan(_rng, FakeYilinDeck.StarterDeck, EnergyPerTurn);
        return FakeYilinDeck.Simulate(_plan, CaptureState());
    }

    private FakeState CaptureState()
    {
        var s = new FakeState
        {
            Qi = _persistentQi,
            Aegis = _persistentAegis,
        };
        try
        {
            var cs = Creature?.CombatState;
            if (cs != null)
            {
                var player = cs.Creatures.FirstOrDefault(c => c != null && c != Creature && c.Player != null);
                if (player != null)
                    s.TargetVulnerable = player.HasPower<VulnerablePower>();
            }
            if (Creature != null)
                s.SelfWeak = Creature.HasPower<WeakPower>();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[假伊林] 读取战斗状态失败: {ex.Message}");
        }
        return s;
    }

    private async Task PlayPlanMove(IReadOnlyList<Creature> targets)
    {
        try
        {
            // 若进房时房间尚未就绪导致面板没挂上，这里补挂一次（之后每帧由面板自己刷新）。
            if (_panel == null || !GodotObject.IsInstanceValid(_panel))
                _panel = FakeYilinPreviewPanel.Spawn(Creature, BuildPreview);

            // 按当前真实状态重新干跑一次（与面板同一份模拟），然后逐张执行
            var state = CaptureState();
            var plan = _plan;
            MainFile.Logger.Info($"[假伊林] 出牌: {string.Join(" → ", plan.Cards)}");

            foreach (var id in plan.Cards)
            {
                var outcome = FakeYilinDeck.SimulateCard(id, state);
                await ExecuteCard(id, outcome, targets);
            }

            _persistentQi = state.Qi;
            _persistentAegis = state.Aegis;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[假伊林] 出牌异常: {ex.Message}");
        }

        // 生成下回合计划；面板会在下一帧按新计划自动重建
        try
        {
            _plan = FakeYilinDeck.GenerateRandomPlan(_rng, FakeYilinDeck.StarterDeck, EnergyPerTurn);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[假伊林] 生成下回合计划失败: {ex.Message}");
        }
    }

    private async Task ExecuteCard(string id, FakeCardOutcome outcome, IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();

        if (outcome.Hits.Count > 0)
        {
            // 假牌表里同一张牌的各段伤害相同；逐段执行用 WithHitCount。
            var per = outcome.Hits[0];
            var cmd = DamageCmd.Attack(per).FromMonster(this).WithNoAttackerAnim();
            if (outcome.Hits.Count > 1) cmd = cmd.WithHitCount(outcome.Hits.Count);
            await cmd.WithHitFx(HitFx, null, null).Execute(null);
        }

        if (outcome.Block > 0)
            await CreatureCmd.GainBlock(Creature, outcome.Block, ValueProp.Move, null);

        if (outcome.DebuffVulnerable > 0 && targets != null)
        {
            foreach (var t in targets)
            {
                if (t == null || t.Player == null || !t.IsAlive) continue;
                await PowerCmd.Apply<VulnerablePower>(ctx, t, outcome.DebuffVulnerable, Creature, null);
            }
        }

        if (outcome.BuffAegis > 0)
            MainFile.Logger.Info($"[假伊林] 金光咒：护体 +{outcome.BuffAegis}（骨架版内部计数）");
    }
}
