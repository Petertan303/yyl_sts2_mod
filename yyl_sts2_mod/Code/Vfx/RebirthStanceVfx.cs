using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using yyl_sts2_mod.Code.Stances.Vfx;
using yyl_sts2_mod.Code.Utils;

namespace yyl_sts2_mod.Code.Vfx;

/// <summary>
///     逆生三重专属着色器与变身演出控制器：
///     <list type="bullet">
///         <item>通过 <c>rebirth_qi.gdshader</c> 动态驱动角色 <see cref="AnimatedSprite2D"/> 的三段质变
///               （1=皮肉炁化、2=通体玉白、3=先天一炁半透明灵体），自动兼容所有攻击/施法/天火/重击帧动画；</item>
///         <item>每次进入或晋升阶段时播放专属聚气/飞升动作 + 自下而上白炁扫光 + 水波纹/呼唤波纹转变特效；</item>
///         <item>逆生三重额外开启轻盈的离地上下悬浮循环；退出姿态或战斗结束时无痕还原材质与坐标。</item>
///     </list>
/// </summary>
public static class RebirthStanceVfx
{
    private const string ShaderPath = "res://yyl_sts2_mod/shaders/rebirth_qi.gdshader";
    private const string EnterAnimName = "rebirth_enter";
    private const string AscendAnimName = "rebirth_ascend";

    private sealed class State
    {
        public AnimatedSprite2D? Sprite;
        public Material? OriginalMaterial;
        public Vector2 OriginalPosition;
        public ShaderMaterial? ShaderMat;
        public float CurrentStage;
        public Tween? TransitionTween;
        public Tween? FloatTween;
    }

    private static readonly Dictionary<Creature, State> States = new();

    /// <summary>进入或晋升至逆生第 <paramref name="targetStage"/> 重（1 / 2 / 3）。</summary>
    public static void ApplyStage(Creature creature, int targetStage)
    {
        if (targetStage <= 0)
        {
            Clear(creature);
            return;
        }

        try
        {
            var sprite = yylAnim.FindSprite(creature);
            if (sprite == null || !GodotObject.IsInstanceValid(sprite)) return;

            if (!States.TryGetValue(creature, out var st) || st.Sprite != sprite || !GodotObject.IsInstanceValid(st.Sprite))
            {
                st = new State
                {
                    Sprite = sprite,
                    OriginalMaterial = sprite.Material,
                    OriginalPosition = sprite.Position,
                    CurrentStage = 0f,
                };
                States[creature] = st;
            }

            if (st.ShaderMat == null)
            {
                var shader = ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
                if (shader == null)
                {
                    MainFile.Logger.Warn($"[RebirthStanceVfx] 未找到着色器: {ShaderPath}");
                    return;
                }

                st.ShaderMat = new ShaderMaterial { Shader = shader };
                st.ShaderMat.SetShaderParameter("stage", st.CurrentStage);
                st.ShaderMat.SetShaderParameter("flash", 0f);
                st.ShaderMat.SetShaderParameter("wave_pos", -0.4f);
                sprite.Material = st.ShaderMat;
            }

            // 1. 播放聚气 / 羽化飞升变身动作（奶龙变身等无此动画的场景静默跳过）
            var animName = targetStage >= 3 ? AscendAnimName : EnterAnimName;
            yylAnim.PlayCustom(creature, animName, returnToIdle: true, fallbackAnim: "cast");

            // 2. 平滑插值阶段参数 + 自下而上白炁扫光 + 全身白光闪耀
            KillTween(ref st.TransitionTween);
            var mat = st.ShaderMat;
            var fromStage = st.CurrentStage;
            var toStage = (float)targetStage;
            st.CurrentStage = toStage;

            var tw = sprite.CreateTween();
            st.TransitionTween = tw;
            tw.SetParallel(true);

            // 阶段平滑演进（0->1 / 1->2 / 2->3）
            tw.TweenMethod(
                Callable.From<float>(v =>
                {
                    if (GodotObject.IsInstanceValid(mat)) mat.SetShaderParameter("stage", v);
                }),
                fromStage, toStage, 0.65f)
              .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

            // 自脚底扫向头顶的白炁光带
            tw.TweenMethod(
                Callable.From<float>(v =>
                {
                    if (GodotObject.IsInstanceValid(mat)) mat.SetShaderParameter("wave_pos", v);
                }),
                1.25f, -0.35f, 0.55f)
              .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

            // 瞬时白炁强光脉冲（重数越高越亮）
            var peakFlash = targetStage switch { 1 => 0.55f, 2 => 0.78f, _ => 1.0f };
            tw.TweenMethod(
                Callable.From<float>(v =>
                {
                    if (GodotObject.IsInstanceValid(mat)) mat.SetShaderParameter("flash", v);
                }),
                peakFlash, 0f, 0.60f)
              .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);

            // 3. 类似金光/佛光出现的扩散波纹与屏闪特效
            PlayTransitionVfx(creature, targetStage);

            // 4. 逆生三重：离地悬浮 + 轻盈上下呼吸；一/二重保持稳健落地
            if (targetStage >= 3)
                StartLevitation(st);
            else
                StopLevitation(st, smooth: true);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[RebirthStanceVfx] ApplyStage({targetStage}) 失败: {ex.Message}");
        }
    }

    /// <summary>退出逆生姿态或战斗结束时清理着色器与悬浮，恢复角色原始材质与坐标。</summary>
    public static void Clear(Creature creature)
    {
        try
        {
            if (!States.Remove(creature, out var st)) return;
            KillTween(ref st.TransitionTween);
            KillTween(ref st.FloatTween);

            if (st.Sprite != null && GodotObject.IsInstanceValid(st.Sprite))
            {
                st.Sprite.Material = st.OriginalMaterial;
                st.Sprite.Position = st.OriginalPosition;
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[RebirthStanceVfx] Clear 失败: {ex.Message}");
        }
    }

    private static void PlayTransitionVfx(Creature creature, int stage)
    {
        try
        {
            switch (stage)
            {
                case 1:
                    yylVfx.WaterRipple(creature, raiseFraction: 0.25f, sizePx: 760f, duration: 0.90f, peakIntensity: 0.0045f);
                    break;
                case 2:
                    yylVfx.WaterRipple(creature, raiseFraction: 0.30f, sizePx: 960f, duration: 1.05f, peakIntensity: 0.0055f);
                    if (LocalContext.IsMe(creature))
                        ScreenFlashEffect.Play(new Color(0.88f, 0.96f, 1.0f, 0.35f));
                    break;
                default: // 3: 羽化飞升大演出
                    yylVfx.BeckonRipple(creature, lifeSeconds: 1.15f, sizeFactor: 1.25f);
                    yylVfx.WaterRipple(creature, raiseFraction: 0.35f, sizePx: 1220f, duration: 1.25f, peakIntensity: 0.0065f);
                    if (LocalContext.IsMe(creature))
                        ScreenFlashEffect.Play(new Color(0.92f, 0.98f, 1.0f, 0.55f));
                    break;
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[RebirthStanceVfx] PlayTransitionVfx 失败: {ex.Message}");
        }
    }

    private static void StartLevitation(State st)
    {
        if (st.Sprite == null || !GodotObject.IsInstanceValid(st.Sprite)) return;
        KillTween(ref st.FloatTween);

        var sprite = st.Sprite;
        var highPos = st.OriginalPosition + new Vector2(0f, -20f);
        var lowPos = st.OriginalPosition + new Vector2(0f, -11f);

        // 先平滑升空离地，再进入柔和的无限正弦悬浮呼吸
        var liftTw = sprite.CreateTween();
        st.FloatTween = liftTw;
        liftTw.TweenProperty(sprite, "position", highPos, 0.55f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        liftTw.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(sprite)) return;
            var loopTw = sprite.CreateTween().SetLoops();
            st.FloatTween = loopTw;
            loopTw.TweenProperty(sprite, "position", lowPos, 1.25f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            loopTw.TweenProperty(sprite, "position", highPos, 1.25f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        }));
    }

    private static void StopLevitation(State st, bool smooth)
    {
        KillTween(ref st.FloatTween);
        if (st.Sprite == null || !GodotObject.IsInstanceValid(st.Sprite)) return;
        if (!smooth)
        {
            st.Sprite.Position = st.OriginalPosition;
            return;
        }

        var tw = st.Sprite.CreateTween();
        st.FloatTween = tw;
        tw.TweenProperty(st.Sprite, "position", st.OriginalPosition, 0.35f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    private static void KillTween(ref Tween? tw)
    {
        if (tw != null && GodotObject.IsInstanceValid(tw))
            tw.Kill();
        tw = null;
    }
}
