using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     抱元守一: 2 费, 获得 8 点格挡; 失去所有炁, 每失去 3 点炁额外获得 5 → 8 点格挡;
///     下回合开始时获得失去的炁 (经「抱元」延迟 power 兑现)。
///     <para>
///         ★2026-12-24 用户定调: 与「天火」构成攻防对称 —— 同为 2 费、失去全部炁、
///         每 3 点炁一档 (floor(Q/3)); 天火 8→12 全体伤害且真烧炁,
///         本卡 5→8 自身格挡且下回合还炁, 每档约为天火的六成, 用「返还」换掉永久消耗。
///         基础 8 点保证前中期 0 炁也有合格防御, 分档线性压平高炁二次爆炸。
///     </para>
///     <para>
///         卡面用 <c>WithCalculatedBlock</c> 在战斗中实时显示实际格挡 (基础 8 + 每档 5→8 × floor(Q/3)),
///         战斗外回落基础值 8。与天火同序: 先按当前炁算格挡并结算, 再失炁,
///         最后按<b>实际失炁量</b>挂「抱元」延迟 power (免费打出 / 失炁修正都不会多还)。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class BaoYuanShouYi(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    /// <summary>基础格挡 (与炁量无关)。</summary>
    public const int BaseBlock = 8;

    /// <summary>每 3 点失去的炁的额外格挡。</summary>
    public const int PerQiBlock = 5;

    /// <summary>升级时每档格挡的增量: 5 → 8。</summary>
    public const int PerQiBlockUpgrade = 3;

    /// <summary>每档对应的炁量 —— 与天火 / 寸劲同款, multiplier = floor(当前炁 / 3)。</summary>
    public const int QiPerStack = 3;

    public BaoYuanShouYi() : this(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
        WithCalculatedBlock(
            BaseBlock,
            PerQiBlock,
            static (card, _) => Math.Floor(
                (card.Owner?.Creature.GetPower<Qi>()?.Amount ?? 0m) / QiPerStack),
            upgrade: 0,
            bonusUpgrade: PerQiBlockUpgrade);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var before = (int)(Owner.Creature.GetPower<Qi>()?.Amount ?? 0m);

        // 与卡面 CalculatedBlock 严格同源: 8 + per × floor(失炁前当前炁 / 3)。
        // 必须在 LoseQi 之前算好 (与天火先算伤害再清炁同序), 否则档数会读到 0。
        var per = IsUpgraded ? PerQiBlock + PerQiBlockUpgrade : PerQiBlock;
        var block = BaseBlock + per * (before / QiPerStack);
        // 传 cardPlay: 让逆生三重「每回合首次格挡翻倍」等依赖 CardPlay 的钩子正常生效,
        // 同时与卡面预览 (cardPlay=null) 区分开。
        await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, cardPlay);

        // 在 LoseQi 之前先读暂缓状态，确保「天才在左」双打时只挂 1 次抱元返炁。
        var deferring = Powers.LeftOfSanity.IsDeferringQiLoss(cardPlay.Card);
        await yylCmd.LoseQi(choiceContext, Owner, before, this, cardPlay.Card);

        // ★2026-12-26 用户定调: 延迟还炁与「实际扣炁」解耦, 一律按打出时的炁量 before 挂载。
        //   免费打出时 LoseQi 免除扣炁, 但仍照常挂 ReturnQi —— 于是「免费打出」= 保留当前炁
        //   + 下回合再得等量炁 = 双倍的炁, 而不是白省一笔本来就会还的炁。
        if (before > 0 && !deferring)
        {
            await PowerCmd.Apply<ReturnQi>(
                choiceContext, new[] { Owner.Creature }, before, Owner.Creature, cardPlay.Card);
        }
    }
}
