using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     燃炁: 0 费, 失去 3 点生命, 获得 6 点炁, 抽 3 → 5 张。
///     对标原版"祭品": 用血量换一手资源。丹噬 / 天火 / 散炁 都能把这笔炁立刻放大。
///     ★2026-11-16 用户定调: 升级效果由「+3 炁 (6→9)」改为「多抽 2 张 (3→5)」,
///     产炁量升级前后都固定 6 点 —— 避免升级后把炁推得更高、放大线性三兄弟。
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class BurnQi(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public BurnQi() : this(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
        // 6 点炁固定不升级；升级改为多抽 2 张 (WithCards 第 2 个参数 = 升级增量)。
        WithPower<Qi>(6, 0);
        WithCards(3, 2);
        // 自伤代价 (卡面用)。★2026-11-23: 原用 WithCalculatedDamage, 其 {HpLoss:diff()}
        //   在战斗内会随状态重算显示、与"固定扣 3 血"不符; 改普通 DynamicVar, 卡面恒为 3。
        WithVar("HpLoss", 3, 0);
        // ★启动卡需要"一次性爆发"的仪式感 —— 补上消耗关键字。
        //   文档一直按"消耗、失6血"记载，但代码此前既无 Exhaust、代价也只有 3，
        //   导致它实际是张可反复使用的平淡运转件。现在代价保持 3，只补消耗。
        WithKeyword(CardKeyword.Exhaust);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await yylAnim.TriggerCast(this);
        yylVfx.OnCreature(Owner.Creature, "vfx/vfx_fire_burst"); // 打出特效: 燃炁起火 // 打出动作: 施法帧动画
        // 代价是"失去生命"而非伤害: 不走伤害管线, 不吃格挡、不吃炁/姿态/遗物的增减伤。
        // (之前用 CreatureCmd.Damage 实现, 自伤会被炁增伤乘区放大 —— 已改 yylCmd.LoseHp。)
        yylCmd.LoseHp(Owner.Creature, DynamicVars["HpLoss"].IntValue);
        await yylCmd.GainQi(choiceContext, Owner, DynamicVars["Qi"].IntValue, this, cardPlay.Card);
        await CommonActions.Draw(this, choiceContext);
    }
}
