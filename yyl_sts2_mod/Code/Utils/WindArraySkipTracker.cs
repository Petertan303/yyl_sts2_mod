using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace yyl_sts2_mod.Code.Utils;

/// <summary>
///     「风后奇门」跳过回合结束的战斗内标记 (2026-12-24 用户定调: 全跳过, 完全替换旧效果)。
///     <para>
///         绑定 <see cref="ICombatState" /> 引用 + <see cref="Player" />, 跨战斗/跨玩家天然失效。
///         标记由 <c>WindArray.OnPlay</c> 设置, 由 <c>CardGlowDriver.AfterPlayerTurnStart</c>
///         在下回合开始逐层消费 (此时 ShouldClearBlock 与 ShouldPlayerResetEnergy 均已兑现)。
///         ★2026-12-28 用户定调: 改为可叠加层数 <c>_layers</c>, 每回合消费 1 层 ——
///         打出 2 张 / 天才在左双打即连续 2 个回合跳过结束阶段, 归零后清除绑定。
///     </para>
///     <para>
///         引擎回合结束与实际跨回合重置分三段:
///         ① PhaseOne <c>DoTurnEnd</c>(球状物/虚无/手牌回合结束效果/<c>BeforeSideTurnEnd</c>);
///         ② PhaseTwo <c>FlushPlayerHand</c>(<c>ShouldFlush</c>) + <c>AfterSideTurnEnd</c>
///         (天师度 -10 炁等);
///         ③ <b>下回合开始</b> <c>Creature.AfterTurnStart → ClearBlock</c>(<c>ShouldClearBlock</c>)
///         → <c>SetupPlayerTurn</c> 能量重置(<c>ShouldPlayerResetEnergy</c>, 同「冰淇淋」)
///         → <c>AfterPlayerTurnStart</c>(消费标记)。
///         前三处由 <c>WindArrayEndTurnPatch</c> 与 <c>CardGlowDriver</c> 分别拦截。
///     </para>
/// </summary>
public static class WindArraySkipTracker
{
    private static ICombatState? _combat;
    private static Player? _player;
    private static int _layers;

    public static void Mark(ICombatState combat, Player player)
    {
        _combat = combat;
        _player = player;
        _layers++;
    }

    public static bool ActiveFor(ICombatState? combat, Player? player)
        => _layers > 0 && combat != null && player != null
        && ReferenceEquals(_combat, combat) && ReferenceEquals(_player, player);

    public static bool ActiveFor(ICombatState? combat, CombatSide side, IEnumerable<Creature>? participants)
        => _layers > 0 && combat != null && _player != null
        && ReferenceEquals(_combat, combat)
        && side == _player.Creature.Side
        && (participants == null || participants.Contains(_player.Creature));

    public static bool ActiveFor(Creature? creature)
        => _layers > 0 && creature != null && _player != null
        && ReferenceEquals(_player.Creature, creature)
        && creature.CombatState is { } combat && ReferenceEquals(_combat, combat);

    /// <summary>每回合消费 1 层, 归零后清除战斗/玩家绑定。</summary>
    public static void Consume()
    {
        if (_layers > 0) _layers--;
        if (_layers <= 0)
        {
            _layers = 0;
            _combat = null;
            _player = null;
        }
    }
}
