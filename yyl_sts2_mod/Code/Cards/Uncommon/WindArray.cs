using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Uncommon;

/// <summary>
///     风后奇门: 1 费技能, 跳过本回合的结束阶段并直接结束你的回合。
///     <para>
///         ★2026-12-24 用户定调(完全替换旧效果「全体 1→2 虚弱 + 抽 1」): 全跳过回合结束 ——
///         不弃手牌、不触发 DoTurnEnd / BeforeSideTurnEnd / AfterSideTurnEnd 的任何效果
///         (含天师度 -10 炁、虚无消耗、球状物与回合结束遗物), 且下回合开始时不失去格挡。
///         八奇技之「风后奇门」主"布局操控": 直接把回合结束规则掀掉一回合。
///         ★2026-12-25 用户定调: 移除曾短暂加入的「自身 3 层中毒」代价, 恢复纯跳过。
///         ★2026-12-26 用户定调: 再加入「保留能量」(同原版 IceCream 冰淇淋的官方钩子
///         ShouldPlayerResetEnergy, 走 AddMaxEnergyToCurrent 保留余量并补满最大能量)。
///         ★2026-12-27 用户定调: 补升级效果 —— 基础 1 费 2 炁, 升级 0 费 2 炁
///         (WithCostUpgradeBy(-1)); 因本卡保留能量, 减费等于下回合净多 1 点可累加能量,
///         且升级收益不随产炁膨胀贬值。耗炁不足 2 点时照常可打出但整张牌空过
///         (与其他耗炁卡一致, 由 GlowRegistry 亮红警示), 不设硬门槛。
///     </para>
///     <para>
///         实现分三处: 本卡打上 <see cref="WindArraySkipTracker" /> 标记;
///         <c>WindArrayEndTurnPatch</c> 短路 DoTurnEnd 与 Before/AfterSideTurnEnd;
///         常驻隐形 power「炁感」<c>CardGlowDriver</c> 覆写 ShouldFlush / ShouldClearBlock /
///         ShouldPlayerResetEnergy, 并在 AfterPlayerTurnStart 统一消费标记。
///         切边与胜利判定不在短路范围内。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class WindArray(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    public WindArray() : this(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
        WithCostUpgradeBy(-1); // 1 → 0 费
        // 仅用于卡面显示与硬门槛: 基础与升级均需 2 炁 (升级只降费)。
        WithPower<Qi>("QiLoss", 2, 0);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var cost = DynamicVars["QiLoss"].IntValue;
        if (!yylFreePlay.IsFreePlayed(cardPlay.Card)
            && (Owner.Creature.GetPower<Qi>()?.Amount ?? 0) < cost)
            return;

        await yylCmd.LoseQi(choiceContext, Owner, cost, this, cardPlay.Card);
        // 原版华丽收场的花瓣粒子: 从玩家位置向右洒落, 扫过敌阵 ("风"起)。
        yylVfx.BurstOneShot(Owner.Creature, "vfx/grand_finale/vfx_grand_finale_petals");
        if (Owner.Creature.CombatState is { } combat)
        {
            WindArraySkipTracker.Mark(combat, Owner);
        }
    }
}
