using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Events;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Commands;

public class yylCmd
{
    private static readonly System.Reflection.MethodInfo? LoseHpInternalMethod = typeof(Creature).GetMethod(
        "LoseHpInternal",
        System.Reflection.BindingFlags.Instance
        | System.Reflection.BindingFlags.NonPublic
        | System.Reflection.BindingFlags.Public);

    /// <summary>
    ///     失去生命 (HP Loss): 绕过伤害管线 —— 不吃格挡、不吃炁/姿态/遗物的增减伤,
    ///     与原版"失去 N 点生命"语义一致。
    ///     <para>
    ///         ⚠ 不要用 <c>CreatureCmd.Damage</c> 打自己来实现"失去生命":
    ///         它走完整伤害管线, 燃炁/内伤的"固定自伤"会被炁增伤等乘区放大 (v0.111.0 实测)。
    ///         底层反射 <c>Creature.LoseHpInternal</c> (原版同款私有入口)。
    ///     </para>
    /// </summary>
    public static void LoseHp(Creature creature, decimal amount)
    {
        if (creature == null || amount <= 0) return;
        // ★引擎更新后 LoseHpInternal 签名由 (Decimal, ValueProp) 改为 (Decimal, Boolean):
        //   第二参 true = 只算结果不真扣血(伤害管线用), false = 真正扣血 —— 失血必须传 false。
        //   旧的 default(ValueProp) 会抛 ArgumentException 冻结战斗 (2026-11-28 实测)。
        LoseHpInternalMethod?.Invoke(creature, new object[] { amount, false });
    }
    public static async Task<CardModel?> GiveCard<T>(Player player,
        PileType pileType,
        CardPilePosition pos = CardPilePosition.Bottom,
        float animationTime = 0.6f,
        CardPreviewStyle animationStyle = CardPreviewStyle.HorizontalLayout,
        bool upgraded = false,
        bool skipAnimation = false) where T : CardModel
    {
        var combatState = player.Creature.CombatState;
        if (combatState == null) return null;
        var card = combatState.CreateCard(ModelDb.Card<T>(), player);
        if (upgraded)
            CardCmd.Upgrade(card);
        var result = await CardPileCmd.AddGeneratedCardToCombat(card, pileType, player, pos);
        if (skipAnimation) return card;
        CardCmd.PreviewCardPileAdd(result, animationTime, animationStyle);
        return card;
    }

    public static async Task GiveCards<T>(Player player,
        int amount,
        PileType pileType,
        CardPilePosition pos = CardPilePosition.Bottom,
        float animationTime = 0.6f,
        CardPreviewStyle animationStyle = CardPreviewStyle.HorizontalLayout,
        bool upgraded = false,
        bool skipAnimation = false) where T : CardModel
    {
        var cardsToGive = new List<CardModel>();
        var combatState = player.Creature.CombatState;
        if (combatState == null) return;
        for (var i = 0; i < amount; i++)
        {
            var card = combatState.CreateCard(ModelDb.Card<T>(), player);
            if (upgraded)
                CardCmd.Upgrade(card);
            cardsToGive.Add(card);
        }

        var result = await CardPileCmd.AddGeneratedCardsToCombat(cardsToGive, pileType, player, pos);
        if (skipAnimation || pileType == PileType.Hand) return;
        CardCmd.PreviewCardPileAdd(result, animationTime, animationStyle);
    }

    /// <summary>
    ///     Gain Qi through the <see cref="IGainQi" /> hook chain (e.g. <c>CultivateQi</c> modifies
    ///     the amount, <c>Nurture</c> gains Block as a follow-up side effect).
    /// </summary>
    public static async Task GainQi(
        PlayerChoiceContext ctx,
        Player player,
        int amount,
        AbstractModel? source,
        CardModel? cardSource = null)
    {
        if (amount <= 0) return;
        // 记录"本回合获得过炁"与累计数量 (全 mod 唯一产炁入口, 供崩拳等条件牌查询、
        //以及"按获炁量成长"的卡使用)。★ 传 **modified**(经养炁/ 祖炁形态等修正后**实际入账**的量),
        //   而不是原始 amount —— 否则这些乘区会让计数与玩家真正持有的炁对不上。
        var modified = yylHook.ModifyQiGain(player, amount, out var modifiers);
        QiGainTracker.Mark(player, player.Creature?.CombatState, (int)modified);
        if (modified > 0)
            await PowerCmd.Apply<Qi>(ctx, new[] { player.Creature }, modified, player.Creature, cardSource);
        await yylHook.AfterQiGained(ctx, player, amount, modified);
    }

    /// <summary>
    ///     Lose Qi through the <see cref="ILoseQi" /> hook chain (e.g. <c>CinnabarBite</c> applies
    ///     Poison, <c>XingQi</c> draws as follow-up side effects). The hook is allowed to scale the loss up or down; the
    ///     final value is applied to the existing <c>Qi</c> counter.
    /// </summary>
    public static async Task LoseQi(
        PlayerChoiceContext ctx,
        Player player,
        int amount,
        AbstractModel? source,
        CardModel? cardSource = null)
    {
        if (amount <= 0) return;
        // ★2026-12-23: 免费打出 (原版 SetToFreeThisTurn/Combat 会把能量/辉星花费归零)
        //   连带免除炁花费 —— 炁是自定义动态变量, 引擎不会自动处理。
        if (yylFreePlay.IsFreePlayed(cardSource)) return;
        if (LeftOfSanity.TryDeferQiLoss(ctx, player, amount, source, cardSource)) return;
        var modified = yylHook.ModifyQiLoss(player, amount, out _);
        var current = player.Creature.GetPower<Qi>()?.Amount ?? 0;
        var actualLoss = Math.Min(modified, Math.Max(current, 0));
        if (actualLoss > 0)
        {
            // PowerCmd.Apply with negative amount reduces counter powers (Qi is Counter stack).
            // If a future BaseLib version rejects negative amounts, fall back to a direct
            // ReduceAmount on the existing Qi power.
            await PowerCmd.Apply<Qi>(ctx, new[] { player.Creature }, -actualLoss, player.Creature, cardSource);
        }
        await yylHook.AfterQiLost(ctx, player, amount, actualLoss);
    }
}
