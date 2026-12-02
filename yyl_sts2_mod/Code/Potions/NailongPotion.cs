using System.Linq;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Relics;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Potions;

/// <summary>
///     奶龙药水 —— 旧版「指认」的效果做成消耗品:
///     目标已带奶龙标记(普通/心魔) → 获得 2 点能量;
///     否则 → 按当前持有的初始遗物为其补上对应标记。
///     <para>
///         ★2026-11-23 用户定调: 目标<b>任意</b>(敌人/队友/自己均可) —— 用 BaseLib 的
///         <see cref="CustomTargetType.Anyone" />, 而不是原指认的 AnyEnemy。
///         指认改成"1 费 3→5 能量 + 消耗"的一次性爆发后, 补标记的职责交给这瓶药水,
///         让第二波敌人/召唤物也有机会纳入奶龙体系。
///     </para>
///     <para>
///         补标记统一走 <see cref="yylNailong.ApplyMark" />: 联机去重、心魔优先覆盖自动继承。
///     </para>
/// </summary>
public sealed class NailongPotion : yyl_sts2_modPotion
{
    // ★2026-12-02: 自定义药水图标 (圆瓶 + 鲜黄内容物), 参考原版火焰药水构图。
    //   三张图由 tools/gen_nailong_potion_icon.py 生成, 各自带 .import。
    public override string CustomPackedImagePath =>
        "res://yyl_sts2_mod/images/potions/nailong_potion.png";
    public override string CustomPackedOutlinePath =>
        "res://yyl_sts2_mod/images/potions/outline/nailong_potion_outline.png";
    public override string CustomLargeImagePath =>
        "res://yyl_sts2_mod/images/potions/big/nailong_potion.png";

    public override PotionRarity Rarity => PotionRarity.Common;

    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>任意目标: 敌人、队友、自己都能选。</summary>
    public override TargetType TargetType => CustomTargetType.Anyone;

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        // 联机/预览场景可能拿到空 owner 或 target —— 静默退出, 绝不把异常抛给引擎 (会冻结战斗)。
        if (target == null || !target.IsAlive || Owner?.Creature is not { } applier) return;

        // 已带任意奶龙标记 → 转为能量 (旧版指认的 2 费档)。
        if (yylNailong.IsNailongMarked(target))
        {
            await PlayerCmd.GainEnergy(2m, Owner);
            return;
        }

        // 未带标记 → 按初始遗物补上 (大瓶 → 心魔, 否则 → 普通奶龙)。
        var demon = Owner.Relics.Any(r => r is NlCan2);
        await yylNailong.ApplyMark(choiceContext, new[] { target }, applier, demon);
    }
}
