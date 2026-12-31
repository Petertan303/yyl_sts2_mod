using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace yyl_sts2_mod.Code.Utils;

/// <summary>帧动画角色统一触发入口；姿态仅使用角色着色，不依赖 Spine 节点。</summary>
public static class yylAnim
{
    public const string Attack = "Attack";
    public const string Cast = "Cast";
    public const string Hit = "Hit";
    public const string Dead = "Dead";
    public const string IdleLoop = "idle_loop";
    public const string HeavyAttack = "heavy_attack";
    public const string HeavyAttackCharge = "heavy_attack_charge";
    public const string HeavyAttackSlash = "heavy_attack_slash";

    private static readonly SpireField<Creature, Color?> OriginalTint = new(() => null);

    /// <summary>
    ///     播放自定义帧动画（如卡牌专属蓄力/释放动作）。
    ///     <para>
    ///         - 仅操作 <see cref="AnimatedSprite2D"/>；若当前立绘场景（如大瓶罐头奶龙变身）
    ///           没有该动画，则尝试 <paramref name="fallbackAnim"/>，仍没有则静默返回 <c>false</c>。<br/>
    ///         - <paramref name="returnToIdle"/> 为 <c>true</c> 且动画非循环时，播完自动切回
    ///           <see cref="IdleLoop"/>；蓄力类循环/定格动画请传 <c>false</c>，结束后手动切释放或调用
    ///           <see cref="ReturnToIdle"/>。
    ///     </para>
    /// </summary>
    public static bool PlayCustom(
        Creature creature,
        string animName,
        bool returnToIdle = true,
        string? fallbackAnim = null)
    {
        try
        {
            var sprite = FindSprite(creature);
            var frames = sprite?.SpriteFrames;
            if (sprite == null || frames == null) return false;

            string? targetAnim = null;
            if (!string.IsNullOrEmpty(animName) && frames.HasAnimation(animName))
                targetAnim = animName;
            else if (!string.IsNullOrEmpty(fallbackAnim) && frames.HasAnimation(fallbackAnim))
                targetAnim = fallbackAnim;

            if (targetAnim == null) return false;

            sprite.Play(targetAnim);

            if (returnToIdle && !frames.GetAnimationLoop(targetAnim))
            {
                var played = targetAnim;
                void OnFinished()
                {
                    if (!GodotObject.IsInstanceValid(sprite)) return;
                    sprite.AnimationFinished -= OnFinished;
                    if (sprite.Animation == played && sprite.SpriteFrames?.HasAnimation(IdleLoop) == true)
                        sprite.Play(IdleLoop);
                }

                sprite.AnimationFinished += OnFinished;
            }

            return true;
        }
        catch (System.Exception ex)
        {
            MainFile.Logger.Warn($"[yylAnim] 播放自定义动画 '{animName}' 失败: {ex.Message}");
            return false;
        }
    }

    /// <summary>将角色帧动画切回默认待机动画（<see cref="IdleLoop"/>）。</summary>
    public static void ReturnToIdle(Creature creature)
    {
        try
        {
            var sprite = FindSprite(creature);
            if (sprite != null && GodotObject.IsInstanceValid(sprite)
                && sprite.SpriteFrames?.HasAnimation(IdleLoop) == true)
            {
                sprite.Play(IdleLoop);
            }
        }
        catch (System.Exception ex)
        {
            MainFile.Logger.Warn($"[yylAnim] 恢复待机动画失败: {ex.Message}");
        }
    }

    public static Task TriggerAttack(CardModel card) =>
        TriggerAttack(card.Owner.Creature, card.Owner.Character.AttackAnimDelay);

    public static Task TriggerCast(CardModel card) =>
        TriggerCast(card.Owner.Creature, card.Owner.Character.CastAnimDelay);

    public static Task TriggerAttack(Creature creature, float delay) =>
        TriggerAnim(creature, Attack, "attack", delay);

    public static Task TriggerCast(Creature creature, float delay) =>
        TriggerAnim(creature, Cast, "cast", delay);

    public static Task TriggerHit(Creature creature, float delay = 0.1f) =>
        TriggerAnim(creature, Hit, "hurt", delay);

    public static Task TriggerDead(Creature creature, float delay = 0.1f) =>
        TriggerAnim(creature, Dead, "die", delay);

    public static async Task PlayStanceTransition(Creature creature, Color? tint)
    {
        await TriggerCast(creature, creature.Player?.Character.CastAnimDelay ?? 0.25f);
        if (tint == null) return;

        var sprite = FindSprite(creature);
        if (sprite == null) return;
        OriginalTint[creature] ??= sprite.Modulate;
        sprite.Modulate = tint.Value;
    }

    public static void ResetStanceTint(Creature creature)
    {
        var sprite = FindSprite(creature);
        if (sprite == null) return;
        if (OriginalTint[creature] is { } original)
            sprite.Modulate = original;
        OriginalTint[creature] = null;
    }

    public static async Task PlayCardAnimation(CardModel card)
    {
        if (card.Type == MegaCrit.Sts2.Core.Entities.Cards.CardType.Attack)
            await TriggerAttack(card);
        else
            await TriggerCast(card);
    }

    private static async Task TriggerAnim(Creature creature, string trigger, string frameAnimation, float delay)
    {
        await CreatureCmd.TriggerAnim(creature, trigger, delay);

        // 兼容当前帧动画场景：游戏触发名与 SpriteFrames 内的小写动画名不同。
        var sprite = FindSprite(creature);
        if (sprite?.SpriteFrames?.HasAnimation(frameAnimation) == true)
            sprite.Play(frameAnimation);
    }

    internal static AnimatedSprite2D? FindSprite(Creature creature)
    {
        var visuals = NCombatRoom.Instance?.GetCreatureNode(creature)?.Visuals;
        if (visuals == null) return null;
        if (visuals is not Node node) return null;
        if (node is AnimatedSprite2D direct) return direct;
        return node.FindChildren("*", nameof(AnimatedSprite2D), true, false)
            .OfType<AnimatedSprite2D>()
            .FirstOrDefault();
    }
}
