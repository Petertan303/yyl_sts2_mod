using BaseLib.Abstracts;
using BaseLib.Patches.UI;
using BaseLib.Utils.NodeFactories;
using yyl_sts2_mod.Code.Extensions;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Relics;
using yyl_sts2_mod.Code.Cards.Basic;
using yyl_sts2_mod.Code.Relics;

namespace yyl_sts2_mod.Code.Character;


public class yyl_sts2_mod : PlaceholderCharacterModel
{
    public const string CharacterId = "yyl_sts2_mod";

    public static readonly Color Color = new("fbfac2");

    public override Color NameColor => Color;

    /*  左下角大能量球上「数字外圈描边」的颜色。
        引擎链路（已反编译 sts2.dll 确认）：
            NEnergyCounter.RefreshLabel
              -> _label.AddThemeColorOverride(FontOutlineColor,
                     Energy > 0 ? get_OutlineColor() : unplayableEnergyCostOutline)
              -> get_OutlineColor()  ==  _player.Character.EnergyLabelOutlineColor

        基类 CharacterModel 默认返回 Color("0000000D") —— 黑色但 alpha 仅 13/255(约 5%)，
        等于「几乎没有描边」，奶黄数字直接贴在大球上缺乏暗色托底。
        静默猎手把这里覆写为深绿 "004f04FF"（注意与其 NameColor 是两套值），
        此处同样覆写为深墨绿。

        重要：这个属性与 NameColor(fbfac2) 完全无关 ——
          * 改这里不会影响角色名颜色；
          * 也不会影响卡牌颜色（卡牌的墨绿来自卡池 H/S/V 着色，见 yyl_sts2_modCardPool）。
        想再暗/再绿，直接改下面这个 16 进制值即可。 */
    public override Color EnergyLabelOutlineColor => new("004f04FF");

    public override CharacterGender Gender => CharacterGender.Masculine;
    // 2026-12-29 用户定调: 85 → 75 (对标原版机器人/储君, 高于静默猎手 70, 保留自伤缓冲)
    public override int StartingHp => 75;

    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<YylStrike>(),
        ModelDb.Card<YylStrike>(),
        ModelDb.Card<YylStrike>(),
        ModelDb.Card<YylStrike>(),
        ModelDb.Card<YylStrike>(),
        ModelDb.Card<YylDefend>(),
        ModelDb.Card<YylDefend>(),
        ModelDb.Card<YylDefend>(),
        ModelDb.Card<YylDefend>(),
        ModelDb.Card<YylDefend>(),
        ModelDb.Card<PalmThunder>(),
        ModelDb.Card<GoldenCharm>()
    ];

    public override IReadOnlyList<RelicModel> StartingRelics =>
    [
        ModelDb.Relic<PeachCan>()
    ];

    public override CardPoolModel CardPool => ModelDb.CardPool<yyl_sts2_modCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<yyl_sts2_modRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<yyl_sts2_modPotionPool>();

    /*  PlaceholderCharacterModel will utilize placeholder basegame assets for most of your character assets until you
        override all the other methods that define those assets.
        These are just some of the simplest assets, given some placeholders to differentiate your character with.
        You don't have to, but you're suggested to rename these images. */
    public override Control CustomIcon
    {
        get
        {
            var icon = NodeFactory<Control>.CreateFromResource(CustomIconTexturePath);
            icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return icon;
        }
    }

    public override string CustomCharacterSelectBg => "res://yyl_sts2_mod/scenes/yylUI.tscn";

    /*  多人模式下的「手臂」贴图 (四种手势: 指向 / 石头 / 布 / 剪刀, 各 422×1200)。
        不覆写这四个属性时, BaseLib 的 PlaceholderCharacterModel 会用
        ImageHelper.GetImagePath("ui/hands/multiplayer_hand_" + PlaceholderID + "_<gesture>.png"),
        而 PlaceholderID 默认 = "ironclad" ⇒ 多人里伊林伸出来的是【铁甲战士的手臂】。
        写法参照 LexNinja2 的同名资产 (同样放在 images/charui/ + CharacterUiPath()),
        但它走的是 RitsuLib 的 CharacterMultiplayerAssetSet 构造参数;
        我们继承的是 BaseLib 的 PlaceholderCharacterModel, 所以用覆写属性这条同源路径。 */
    public override string CustomArmPointingTexturePath => "Point.png".CharacterUiPath();
    public override string CustomArmRockTexturePath => "Rock.png".CharacterUiPath();
    public override string CustomArmPaperTexturePath => "Paper.png".CharacterUiPath();
    public override string CustomArmScissorsTexturePath => "Scissors.png".CharacterUiPath();

    /*  The combat visual is built through the BaseLib node factory instead of relying on
        CustomVisualPath + a C# script on the scene root. Godot's binary scene export strips
        the script ext_resource from the packed scene, which left the root a bare Node2D and
        made CharacterModel.CreateVisuals_Patch2 throw InvalidCastException (Node2D -> NCreatureVisuals).
        NodeFactory<NCreatureVisuals>.CreateFromScene auto-converts the bare Node2D root (which already
        carries the required Visuals / Bounds / IntentPos / CenterPos named children) into a proper
        NCreatureVisuals, which is exactly the pattern LexNinja2 uses and which works. */
    public override NCreatureVisuals CreateCustomVisuals()
    {
        return NodeFactory<NCreatureVisuals>.CreateFromScene("res://yyl_sts2_mod/scenes/yylCharacter.tscn");
    }
    public override string CustomMerchantAnimPath => "res://yyl_sts2_mod/scenes/yylMerchant.tscn";
    public override string CustomRestSiteAnimPath => "res://yyl_sts2_mod/scenes/yylRest.tscn";
    public override string CustomIconTexturePath => "character_icon_char_name.png".CharacterUiPath();
    public override string CustomIconOutlineTexturePath => "character_icon_char_name_outline.png".CharacterUiPath();
    public override string CustomCharacterSelectIconPath => "char_select_char_name.png".CharacterUiPath();
    public override string CustomCharacterSelectLockedIconPath => "char_select_char_name_locked.png".CharacterUiPath();
    public override string CustomMapMarkerPath => "map_marker_char_name.png".CharacterUiPath();

    // 美味饼干（YummyCookie）角色专属遗物图标：大图 256×256、小图 94×94、轮廓图 94×94
    public override RelicIconData? CustomYummyCookie => new(
        "yummy_cookie_yyl.png".BigRelicImagePath(),
        "yummy_cookie_yyl.png".RelicImagePath(),
        "yummy_cookie_yyl_outline.png".RelicOutlineImagePath()
    );

    // 底部战斗能量计数器（左下角大球）用自定义场景渲染 bigger_energy.png，
    // 与卡费图标(BigEnergyIconPath=big_energy.png)、文字能量(text_energy.png)三者解耦。
    public override string CustomEnergyCounterPath => "res://yyl_sts2_mod/scenes/yyl_energy_counter.tscn";

    /*  ★通关后与建筑师对话的攻击特效 (TheArchitect.AnimPlayerAttackIfNecessary 按得分分批循环播放)。
        之前没覆写 → 落到 BaseLib 占位符的通用钝器/挥砍列表, 而且玩家侧攻击动画因视觉是
        AnimatedSprite2D(非 Spine) 靠 BaseLib 的 CustomAnimationPatch 映射到 SpriteFrames 的
        "attack" 动画 —— 那个动画此前只有 1 帧与 idle 同图, 播了也看不出来。
        本列表全部用原版已验证可加载的路径 (vfx_attack_lightning 就是 TheArchitect 事件自己
        反过来打玩家用的那个), 主题=雷法+居合斩。 */
    public override List<string> GetArchitectAttackVfx() => new()
    {
        "vfx/vfx_attack_lightning",
        "vfx/vfx_attack_slash",
        "vfx/vfx_heavy_blunt",
        "vfx/vfx_bloody_impact",
        "vfx/vfx_rock_shatter"
    };
}