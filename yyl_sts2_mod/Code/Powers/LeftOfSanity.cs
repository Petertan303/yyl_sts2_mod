using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Cards.Common;
using yyl_sts2_mod.Code.Cards.Multiplayer;
using yyl_sts2_mod.Code.Cards.Rare;
using yyl_sts2_mod.Code.Cards.Uncommon;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Powers;

/// <summary>
///     天才在左: 每回合打出的第一张失去炁的牌生效两次，但只失去一次炁。
/// </summary>
public sealed class LeftOfSanity : yylPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    // 全部会调用 yylCmd.LoseQi 的卡牌类型
    private static readonly HashSet<Type> QiLossCardTypes =
    [
        typeof(Opening),
        typeof(QiBurst),
        typeof(QiDispersal),
        typeof(QiTransmute),
        typeof(AcupointShift),
        typeof(Divination),
        typeof(FreeFlow),
        typeof(ShiQi),
        typeof(TaiChi),
        typeof(WindArray),
        typeof(ChuanGong),
        typeof(SkyFire),
        typeof(BaoYuanShouYi),
        typeof(ShenYou),
    ];

    private int _triggeredThisTurn;
    private CardModel? _activeCard;
    private bool _deferringFirstPlay;
    private (PlayerChoiceContext Ctx, Player Player, int Amount, AbstractModel? Source, CardModel? CardSource)? _deferredQiLoss;

    private static bool IsEligibleQiLossCard(CardModel card)
    {
        if (!QiLossCardTypes.Contains(card.GetType())) return false;
        if (yylFreePlay.IsFreePlayed(card)) return true;

        var currentQi = card.Owner?.Creature?.GetPower<Qi>()?.Amount ?? 0;
        if (card.DynamicVars.TryGetValue("QiLoss", out var qiLoss))
            return currentQi >= qiLoss.IntValue;
        if (card.DynamicVars.TryGetValue("QiCost", out var qiCost))
            return currentQi >= qiCost.IntValue;
        // QiBurst / SkyFire / BaoYuanShouYi / ShenYou: 至少 1 点炁才会失炁
        return currentQi >= 1;
    }

    public static bool IsDeferringQiLoss(CardModel? card)
    {
        if (card?.Owner?.Creature == null) return false;
        var power = card.Owner.Creature.GetPower<LeftOfSanity>();
        return power != null && ReferenceEquals(card, power._activeCard) && power._deferringFirstPlay;
    }

    public static bool TryDeferQiLoss(
        PlayerChoiceContext ctx,
        Player player,
        int amount,
        AbstractModel? source,
        CardModel? cardSource)
    {
        var power = player?.Creature?.GetPower<LeftOfSanity>();
        if (player == null || power == null || cardSource == null || !ReferenceEquals(cardSource, power._activeCard))
            return false;

        if (power._deferringFirstPlay)
        {
            power._deferredQiLoss = (ctx, player, amount, source, cardSource);
            power._deferringFirstPlay = false;
            return true;
        }

        power._deferredQiLoss = null;
        return false;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _triggeredThisTurn = 0;
            _activeCard = null;
            _deferringFirstPlay = false;
            _deferredQiLoss = null;
        }
        return Task.CompletedTask;
    }

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card?.Owner?.Creature != Owner) return playCount;
        if (_triggeredThisTurn >= Amount || _activeCard != null) return playCount;
        if (!IsEligibleQiLossCard(card)) return playCount;

        _activeCard = card;
        return playCount + 1;
    }

    public override Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (ReferenceEquals(card, _activeCard))
        {
            _triggeredThisTurn++;
            _deferringFirstPlay = true;
            _deferredQiLoss = null;
            Flash();
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // ★引擎 OnPlayWrapper 对 playCount>1 是循环调用, 每次迭代都会派发 AfterCardPlayed
        //   (原版 VoidFormPower 等用 IsLastInSeries 区分最终一次)。
        //   若第一次迭代就清空 _activeCard / 补扣暂缓的炁, 第二次迭代的 OnPlay 会读到
        //   已扣完的炁且 TryDeferQiLoss 失效 —— 表现为抱元守一两次格挡档数不对、
        //   且 ReturnQi 完全不挂 (无法获得炁)。必须等整个系列打完再清理。
        if (!cardPlay.IsLastInSeries) return;
        if (!ReferenceEquals(cardPlay.Card, _activeCard)) return;

        var pending = _deferredQiLoss;
        _activeCard = null;
        _deferringFirstPlay = false;
        _deferredQiLoss = null;

        // 兜底: 若第 1 次就击杀目标导致引擎跳过第 2 次打出，补扣一次暂缓的炁
        if (pending.HasValue && Owner != null && Owner.IsAlive && Owner.CombatState is { HittableEnemies.Count: > 0 })
        {
            var p = pending.Value;
            try
            {
                await yylCmd.LoseQi(p.Ctx, p.Player, p.Amount, p.Source, p.CardSource);
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn($"[yyl_sts2_mod] 天才在左补扣炁失败: {ex.Message}");
            }
        }
    }
}
