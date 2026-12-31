using System;
using BaseLib.Abstracts;
using yyl_sts2_mod.Code.Abstract;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Commands;
using yyl_sts2_mod.Code.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Cards.Rare;

/// <summary>
///     天火: 2 费, 失去所有炁, <b>每 3 点炁</b>对所有敌人造成 4 → 6 点伤害。
///     [rule 2026-09-18] 炁不足时无额外效果 (不打出一滴伤害)。
///     <para>
///         ★2026-11-16 重做数值(用户定调): 由「每 1 点炁 6 → 9 伤」改为
///         「<b>每 3 点炁 4 → 6 伤</b>」, 照 <c>ShengShengBuXie</c> 的
///         <c>WithCalculatedDamage</c> 分档写法(multiplier = floor(当前炁 / 3))。
///         原因: 炁增伤改两段线性后(见 <c>Powers.Qi</c>), 天火的基数本身随炁线性,
///         乘区又随炁增长 —— 两条线相乘是 Q² 二次增长, 151 炁可打出上万伤害。
///         分档后基数只按 Q/3 增长且斜率从 6 降到 4, 把这条二次项压平。
///         20 炁时基数 24 → 36(旧版 120 → 180), 33 炁时 44 → 66(旧版 198 → 297)。
///     </para>
///     <para>
///         ★2026-09-30 演出重做: 照华丽收场 GrandFinale 的「前摇→伤害」骨架 + 重锤 Bludgeon 的
///         落击写法。炁量经滚石 RollingBoulder 的渐近饱和曲线 (ratio = qi/(qi+40)) 同时驱动
///         ①特效尺寸 (1.0→1.8) 与 ②前摇时长 (0.35→1.25s) —— 炁越大, 天火酝酿越久、砸得越猛。
///     </para>
/// </summary>
[Pool(typeof(yyl_sts2_modCardPool))]
public sealed class SkyFire(
    int canonicalEnergyCost,
    CardType type,
    CardRarity rarity,
    TargetType targetType,
    bool shouldShowInCardLibrary = true)
    : yylCardModel(canonicalEnergyCost, type, rarity, targetType, shouldShowInCardLibrary)
{
    /// <summary>滚石同款饱和分母: ratio = qi / (qi + 40), 40 炁时已到 50% 缩放, 永不超 1。</summary>
    public const decimal SaturationDivisor = 40m;

    /// <summary>特效基础尺寸 (0 炁兜底, 实际 0 炁打不出)。</summary>
    public const float MinScale = 1.0f;

    /// <summary>缩放振幅: 满ratio时尺寸 = MinScale + ScaleAmp (1.8 倍)。</summary>
    public const float ScaleAmp = 0.8f;

    /// <summary>前摇基础秒数 (≥1.3s: 保证聚光灯完整淡入 + 天际光斑亮起)。</summary>
    public const float MinPreDelay = 1.3f;

    /// <summary>前摇振幅: 满ratio时 = MinPreDelay + PreDelayAmp (约 2.2s)。</summary>
    public const float PreDelayAmp = 0.9f;

    /// <summary>落击之后、地表火爆爆开之前的固定间隔 (实测 0.3s 偏长, 改 0.1s)。</summary>
    public const float FireBurstDelay = 0.0f;

    /// <summary>重锤尺寸 = 炁缩放(scale) × 此系数。目的: 让重锤与火爆视觉大小相近
    /// (实测火爆天生偏大、重锤偏小); 采用「随炁×1.5」方案而非「火爆0.75/重锤1.25」。</summary>
    public const float HeavyBluntScale = 1.8f;

    /// <summary>每 <see cref="QiPerStack" /> 点炁造成的伤害 (固定, 不随力量等变化)。</summary>
    public const int PerQiBonus = 8;

    /// <summary>升级时每档伤害的增量 (4 → 6)。</summary>
    public const int PerQiBonusUpgrade = 4;

    /// <summary>每档消耗的炁量 —— 与生生不息同款, multiplier = floor(当前炁 / 3)。</summary>
    public const int QiPerStack = 3;

    /// <summary>卡牌打出瞬间（聚光灯亮起前）的举手起势动画名。</summary>
    public const string RaiseAnimName = "sky_fire_raise";

    /// <summary>蓄力期间高举双拳定格的专属帧动画名（在 yylCharacter.tscn 中配置）。</summary>
    public const string ChargeAnimName = "sky_fire_charge";

    /// <summary>落击瞬间俯身猛砸并恢复原状的释放帧动画名。</summary>
    public const string ReleaseAnimName = "sky_fire_release";

    /// <summary>举手起势时长（4 帧 @ 12 FPS ≈ 0.33s），在聚光灯渐亮前完成举手。</summary>
    public const float RaiseAnimDuration = 0.33f;

    public SkyFire() : this(2, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
        // ★2026-11-16 重做数值(用户定调): 每 1 点炁 6 → 9 伤 改为 每 3 点炁 4 → 6 伤。
        // ★2026-10-21 卡面改版 (照生生不息 SHENG_SHENG_BU_XIE 的 CalculatedDamage 三件套):
        //   每档伤害固定显示 {ExtraDamage} (标准 Damage 变量的显示值会被力量等污染);
        //   战斗时 {InCombat} 括号显示 {CalculatedDamage} = 每档伤害 × floor(当前炁 / 3)。
        //   与生生不息的区别: 生生不息读本场累计获炁, 天火读**当前持有炁**(打出前炁还在,
        //   伤害先结算再清空, 见 OnPlay 注释), 这样卡面预览与实际结算同源。
        WithCalculatedDamage(
            0,
            PerQiBonus,
            static (card, _) => Math.Floor(
                (card.Owner.Creature.GetPower<Powers.Qi>()?.Amount ?? 0m) / QiPerStack),
            upgrade: 0,
            bonusUpgrade: PerQiBonusUpgrade);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combatState = Owner.Creature.CombatState;
        if (combatState == null) return;

        var current = Owner.Creature.GetPower<Qi>()?.Amount ?? 0;
        if (current <= 0) return;

        var totalDamage = DynamicVars.CalculatedDamage;

        // ★滚石同款渐近饱和: 炁越大 ratio 越接近 1 但永不超 1, 特效/前摇不会失控。
        var ratio = (float)(current / (current + SaturationDivisor));
        var scale = MinScale + ratio * ScaleAmp;
        var preDelay = MinPreDelay + ratio * PreDelayAmp;
        var enemies = combatState.HittableEnemies.ToList();

        /*  ★四段演出 (2026-09-30, 对话定案; 三轮修订):
            阶段一 聚光灯  : yylVfx.Spotlight —— 从华丽收场场景**单独摘出**聚光灯容器
                             (照风后奇门借花瓣的同思路), 不入树的根被丢弃,
                             花瓣/斩击/结尾容器根本不进场景树 → **前摇任意时长都干净**,
                             不再需要固定 1.2s 掐断。复刻原版 1s 淡入, 结束前 0.4s 淡出。
            阶段二 天降火光: vfx_missile_sky_flare —— 原版"大型魔法飞弹"测试场的
                             蓄势天际光斑 (真场景), 借 BurstOneShot 管线手动触发
                             Emitting 并抬到头顶之上, 撑住聚光灯淡出后的蓄势时间。
            阶段三 落击    : 重锤特效(放大) + 伤害同步。
            阶段四 地表火爆: 落击后固定 0.3s, NFireBurstVfx(放大)原地爆开。
            (肾上腺素聚炁特效已按实测反馈移除 —— 风格不合。) */

        // 阶段零（聚光灯开始之前）：打出瞬间立刻举起双拳模仿天火卡面姿势；
        // 随后切入高举定格（sky_fire_charge），覆盖整个聚光灯变亮与蓄力前摇；
        // 落击瞬间俯身双拳猛砸（sky_fire_release）并自动恢复 idle_loop。
        // 奶龙变身等无此动画的场景会静默跳过，try/finally 保证异常时也能归位待机。
        var playingCustom = yylAnim.PlayCustom(Owner.Creature, RaiseAnimName, returnToIdle: false);
        try
        {
            if (playingCustom)
            {
                await Cmd.Wait(RaiseAnimDuration);
                yylAnim.PlayCustom(Owner.Creature, ChargeAnimName, returnToIdle: false);
            }
            else
            {
                playingCustom = yylAnim.PlayCustom(Owner.Creature, ChargeAnimName, returnToIdle: false);
            }

            // 阶段一: 聚光灯 ×3 层叠加 (单层偏淡, 原版即如此; 实测反馈加多层), 固定屏幕位。
            yylVfx.Spotlight(preDelay + 0.5f);
            yylVfx.Spotlight(preDelay + 0.5f);
            yylVfx.Spotlight(preDelay + 0.5f);

            const float rippleAt = 0.4f;
            const float skyFlareAt = 0.9f;

            // 阶段一点五: 呼唤波纹 (灵魂异鱼「呼唤」同款, 2026-09-30) —— 打出后 0.4s 起纹,
            // 与聚光灯/天降火光并行, 围绕施法者蓄力。时长盖住整个前摇, 落击前收回。
            await Cmd.Wait(rippleAt);
            yylVfx.BeckonRipple(Owner.Creature, lifeSeconds: preDelay, sizeFactor: 1.6f);

            await Cmd.Wait(skyFlareAt - rippleAt);

            // 阶段二 (确保落击前至少 0.4s 天际光斑已经亮起)
            if (preDelay > skyFlareAt + 0.4f)
            {
                foreach (var enemy in enemies)
                {
                    yylVfx.BurstOneShot(
                        enemy, "vfx/missile/vfx_missile_sky_flare",
                        lifeSeconds: preDelay - skyFlareAt + 1.5f, raiseFraction: 1.4f);
                }
            }

            // 等满整个前摇 (聚光灯由 yylVfx 自管生命周期, 含淡出)。
            if (preDelay > skyFlareAt)
            {
                await Cmd.Wait(preDelay - skyFlareAt);
            }

            // 阶段三（落击瞬间）：俯身双手猛砸并自动恢复 idle_loop。
            if (playingCustom)
            {
                if (!yylAnim.PlayCustom(Owner.Creature, ReleaseAnimName, returnToIdle: true))
                    yylAnim.ReturnToIdle(Owner.Creature);
                playingCustom = false;
            }
        }
        finally
        {
            if (playingCustom)
                yylAnim.ReturnToIdle(Owner.Creature);
        }

        // 阶段三: 落击瞬间: 每个敌人同时获得自上而下的重击特效 (手动实例化以放大), 与伤害同步。
        // ★落点 = GetBottomOfHitbox (脚底, NFireBurstVfx 同款) —— VfxSpawnPosition 在
        //   角色半空, 实测重锤会悬在头顶 (2026-09-30 截图反馈)。
        foreach (var enemy in enemies)
        {
            var creatureNode = NCombatRoom.Instance?.GetCreatureNode(enemy);
            if (creatureNode != null)
            {
                // 路径型特效没有缩放参数 → 照 VfxCmd.PlayVfx 内部写法手动实例化
                // (GetScenePath→Instantiate→挂该敌人的 vfx 容器→设坐标), 再放大节点。
                var scenePath = SceneHelper.GetScenePath("vfx/vfx_heavy_blunt");
                var blunt = PreloadManager.Cache.GetScene(scenePath)
                    .Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
                enemy.GetVfxContainer()?.AddChildSafely(blunt);
                blunt.GlobalPosition = creatureNode.GetBottomOfHitbox();
                blunt.Scale = Vector2.One * (scale * HeavyBluntScale);
            }
        }

        /*  ★2026-09-22 修复: 先结算伤害(炁还在, 乘区与预览同源)再失炁。
            ★2026-09-23 修复: AllEnemies 卡, CommonActions.CardAttack 忽略 target 自动打全体,
            原 foreach 循环会把全体伤害按敌人数翻倍 → 改为单次调用。
            ★2026-09-30: 命中特效已由上面的缩放节点承担, 这里只保留重击音效。 */
        await DamageCmd.Attack(totalDamage).FromCard(this, cardPlay).TargetingAllOpponents(combatState)
            .WithHitFx(null, null, "heavy_attack.mp3")
            .Execute(choiceContext);

        // 伤害打完再清空炁
        await yylCmd.LoseQi(choiceContext, Owner, current, this, cardPlay.Card);

        // 阶段四: 地表火爆 —— 落击后固定 0.3s 原地爆开 (与重锤错开, 二段观感)。
        await Cmd.Wait(FireBurstDelay);
        foreach (var enemy in enemies)
        {
            // NFireBurstVfx.Create 不自动挂父 (TheArchitect 同款用法: 手动 AddChildSafely)。
            // _Ready 里自动 PlaySequence (粒子重启 + 弱震屏, ~2s 后自毁)。
            NCombatRoom.Instance?.CombatVfxContainer
                .AddChildSafely(NFireBurstVfx.Create(enemy, scale));
        }
    }
}
