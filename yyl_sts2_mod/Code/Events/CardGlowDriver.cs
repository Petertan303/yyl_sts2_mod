using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Cards.Common;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Events;

/// <summary>
///     手牌条件发光的**驱动 Power**(对玩家隐藏, <c>IsVisibleInternal => false</c>)。
///     由起始遗物(黄桃罐头)战斗开始时挂到玩家身上, 并经由
///     <see cref="yylSubscriber" /> 的订阅回调接收 CombatState hooks;
///     每当回合开始 / 抽牌 / 打出牌 / 任意 Power 数量变化(含炁增减)时,
///     触发 <see cref="GlowRegistry.Refresh" /> 重算手牌金光。
///     <para>
///         视觉本体是引擎的 <c>NCard.CardHighlight</c> (NCardHighlight,
///         公开 AnimShow/AnimHide), 参考原版华丽收场的"条件满足即高亮"。
///     </para>
/// </summary>
public sealed class CardGlowDriver : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>对玩家完全隐藏 (不占 buff 槽位、无图标)。</summary>
    protected override bool IsVisibleInternal => false;

    /// <summary>蓄势自动打出的重入保护 (照原版 HellraiserPower 范式)。</summary>
    private readonly HashSet<CardModel> _autoPlayingCards = new();

    /// <summary>
    ///     蓄势「不可手动打出」(2026-12-23 用户定调)。
    ///     挂在常驻隐形 power「炁感」而非「炁」(Qi 归零时会被引擎移除, 钩子会一起失效)。
    ///     手动出牌经 CardModel.CanPlay → Hook.ShouldPlay 传 AutoPlayType.None, 这里拦截;
    ///     抽牌自动打出走 AutoPlayType.Default, 放行。不用 CardKeyword.Unplayable,
    ///     因为 CardCmd.AutoPlay 也会检查 Unplayable 并连带阻断自动打出。
    /// </summary>
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card is GatherMight && autoPlayType == AutoPlayType.None && card.Owner?.Creature == Owner)
            return false;
        return true;
    }

    /// <summary>
    ///     蓄势「抽到自动打出」(照原版 HellraiserPower / CardCmd.AutoPlay 范式, 2026-12-23 用户定调)。
    ///     卡牌本身不是战斗 hook listener, 故挂在常驻隐形 power「炁感」上, 与当前炁量无关 ——
    ///     0 炁时也能正常自动打出并产炁启动。只自动打出本玩家抽到的蓄势, 不消耗能量
    ///     (AutoPlayType.Default); 延迟产炁的标记由 GatherMight.OnPlay 按 CardPlay.IsAutoPlay 精确绑定。
    /// </summary>
    public override async Task AfterCardDrawnEarly(
        PlayerChoiceContext choiceContext, CardModel card, bool drawnFromDrawPile)
    {
        if (card is not GatherMight) return;
        if (card.Owner?.Creature != Owner) return;
        if (!_autoPlayingCards.Add(card)) return;
        try
        {
            await CardCmd.AutoPlay(choiceContext, card, null, AutoPlayType.Default, false, false);
        }
        catch (System.Exception ex)
        {
            MainFile.Logger.Warn($"[yyl] 蓄势自动打出失败: {ex.Message}");
        }
        finally
        {
            _autoPlayingCards.Remove(card);
        }
    }

    /// <summary>
    ///     「风后奇门」跳过回合结束: 不弃手牌 (引擎 Hook.ShouldFlush 取所有监听器的逻辑与)。
    /// </summary>
    public override bool ShouldFlush(Player player)
        => !WindArraySkipTracker.ActiveFor(Owner?.CombatState, player);

    /// <summary>
    ///     「风后奇门」跳过回合结束: 下回合开始时不失去格挡。
    ///     引擎清格挡在 <c>Creature.AfterTurnStart</c> 而非回合结束, 故在此拦下下一次
    ///     <c>ClearBlock</c>; 标记在更晚的 <c>AfterPlayerTurnStart</c> 统一消费。
    /// </summary>
    public override bool ShouldClearBlock(Creature creature)
        => !WindArraySkipTracker.ActiveFor(creature);

    /// <summary>
    ///     「风后奇门」跳过回合结束: 能量保留至下回合 (同原版「冰淇淋」IceCream 的官方钩子)。
    ///     引擎 SetupPlayerTurn 见 false 时走 <c>AddMaxEnergyToCurrent()</c> ——
    ///     保留本回合剩余能量并照常再加一遍最大能量, 而非直接清零。
    /// </summary>
    public override bool ShouldPlayerResetEnergy(Player player)
        => !WindArraySkipTracker.ActiveFor(Owner?.CombatState, player);

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        // 清格挡(ShouldClearBlock)与能量重置(ShouldPlayerResetEnergy)都早于本钩子,
        // 等两项都兑现后再消费标记, 避免提前清掉导致能量照常重置。
        if (WindArraySkipTracker.ActiveFor(Owner?.CombatState, player))
            WindArraySkipTracker.Consume();
        GlowRegistry.Refresh();
        return Task.CompletedTask;
    }

    public override Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        GlowRegistry.Refresh();
        return Task.CompletedTask;
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GlowRegistry.Refresh();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature applier,
        CardModel cardSource)
    {
        // 炁/金光等数量变化都可能翻转条件 (如耗炁后炁冲不再满足)。
        GlowRegistry.Refresh();
        return Task.CompletedTask;
    }
}
