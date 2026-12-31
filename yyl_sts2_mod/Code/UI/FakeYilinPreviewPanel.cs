using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using yyl_sts2_mod.Code.Fake;

namespace yyl_sts2_mod.Code.UI;

/// <summary>
///     假伊林的「下回合预演」面板（自绘 Control，挂在敌人头顶的 IntentPos 附近）。
///     <para>
///         内容：计划打出的卡牌小图 + 汇总行（伤害按段/相邻同伤害 a×b、格挡汇总、减益、强化）。
///         每帧向 <c>provider</c> 要一次最新预演（计划固定、数值按当前状态实时重算），
///         签名不变就不重建节点；整段包 try/catch，UI 异常绝不阻断战斗。
///     </para>
/// </summary>
public sealed partial class FakeYilinPreviewPanel : Control
{
    private const float PanelWidth = 580f;
    private const float PanelHeight = 148f;
    private const float AboveHeadOffset = -300f;

    private static readonly Dictionary<string, Texture2D?> TextureCache = new();
    private static Font? _cachedFont;

    private Creature? _owner;
    private Func<FakeTurnPreview?>? _provider;
    private PanelContainer? _box;
    private VBoxContainer? _root;
    private HBoxContainer? _cardsRow;
    private Label? _header;
    private Label? _summary;
    private string _lastSignature = "";

    public FakeYilinPreviewPanel()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.62f),
            ContentMarginLeft = 12f,
            ContentMarginRight = 12f,
            ContentMarginTop = 8f,
            ContentMarginBottom = 8f,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
        };

        _box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        _box.AddThemeStyleboxOverride("panel", style);
        _box.Position = Vector2.Zero;
        _box.Size = new Vector2(PanelWidth, PanelHeight);
        AddChild(_box);

        _root = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _root.AddThemeConstantOverride("separation", 4);
        _box.AddChild(_root);

        _header = MakeLabel("", 16);
        _root.AddChild(_header);

        _cardsRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _cardsRow.AddThemeConstantOverride("separation", 8);
        _root.AddChild(_cardsRow);

        _summary = MakeLabel("", 18);
        _summary.AutowrapMode = TextServer.AutowrapMode.Off;
        _root.AddChild(_summary);

        Size = new Vector2(PanelWidth, PanelHeight);
    }

    /// <summary>创建并挂到战斗房间（TopLevel，不随父节点变换），返回实例。</summary>
    public static FakeYilinPreviewPanel? Spawn(Creature owner, Func<FakeTurnPreview?> provider)
    {
        try
        {
            var room = NCombatRoom.Instance;
            if (room == null || !GodotObject.IsInstanceValid(room)) return null;

            var panel = new FakeYilinPreviewPanel();
            room.AddChild(panel);
            panel.TopLevel = true;
            panel.Bind(owner, provider);
            return panel;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[假伊林] 预演面板创建失败: {ex.Message}");
            return null;
        }
    }

    public void Bind(Creature owner, Func<FakeTurnPreview?> provider)
    {
        _owner = owner;
        _provider = provider;
        _lastSignature = "";
    }

    public override void _Process(double delta)
    {
        try
        {
            if (_owner == null || _provider == null) return;

            // 1) 取最新预演（计划不变；数值随玩家当前易伤/虚弱等状态实时重算）
            var preview = _provider();
            if (preview == null || preview.Cards.Count == 0)
            {
                Visible = false;
                return;
            }

            // 2) 签名变化才重建
            var sig = BuildSignature(preview);
            if (sig != _lastSignature)
            {
                _lastSignature = sig;
                Render(preview);
            }

            // 3) 跟随敌人头顶（每帧跟随，防止动画位移后错位）
            FollowOwner();
            Visible = true;
        }
        catch (Exception ex)
        {
            // 仅记一次? 避免刷屏：直接隐藏即可
            Visible = false;
            MainFile.Logger.Warn($"[假伊林] 预演面板刷新失败: {ex.Message}");
        }
    }

    // ── 渲染 ──────────────────────────────────────────────────────────────

    private static string BuildSignature(FakeTurnPreview p)
    {
        return string.Join(",", p.Cards.Select(c => c.CardId))
               + "|" + FakeTurnPreview.FormatHits(p.Hits)
               + "|" + p.TotalBlock
               + "|" + p.HasDebuff + p.DebuffVulnerable
               + "|" + p.HasBuff + p.BuffAegis;
    }

    private void Render(FakeTurnPreview p)
    {
        if (_header == null || _summary == null || _cardsRow == null) return;

        _header.Text = Loc("header") + "：";

        // 卡牌小图行
        foreach (var child in _cardsRow.GetChildren())
        {
            _cardsRow.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var planned in p.Cards)
        {
            if (!FakeYilinDeck.Defs.TryGetValue(planned.CardId, out var def)) continue;

            var cell = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            cell.AddThemeConstantOverride("separation", 2);

            var icon = new TextureRect
            {
                MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = new Vector2(44f, 58f),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture = LoadTexture(def.PortraitPath),
            };
            cell.AddChild(icon);

            var name = MakeLabel(GetLoc("cards", def.NameLocKey), 13);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.CustomMinimumSize = new Vector2(64f, 0f);
            cell.AddChild(name);

            _cardsRow.AddChild(cell);
        }

        // 汇总行：伤害 a×b、格挡合计、减益、强化
        var parts = new List<string>();
        if (p.Hits.Count > 0)
            parts.Add($"{Loc("damage")} {FakeTurnPreview.FormatHits(p.Hits)}");
        if (p.TotalBlock > 0)
            parts.Add($"{Loc("block")} {p.TotalBlock}");
        if (p.HasDebuff)
            parts.Add(p.DebuffVulnerable ? $"{Loc("debuff")}·{Loc("vulnerable")}" : Loc("debuff"));
        if (p.HasBuff)
            parts.Add(p.BuffAegis ? $"{Loc("buff")}·{Loc("aegis")}" : Loc("buff"));
        if (parts.Count == 0)
            parts.Add(Loc("none"));

        _summary.Text = string.Join("  |  ", parts);
    }

    private void FollowOwner()
    {
        if (_owner == null) return;
        var room = NCombatRoom.Instance;
        if (room == null || !GodotObject.IsInstanceValid(room)) return;

        var node = room.GetCreatureNode(_owner);
        if (node == null || !GodotObject.IsInstanceValid(node)) return;

        var pos = node.GlobalPosition + new Vector2(-Size.X / 2f, -Size.Y + AboveHeadOffset);

        // 简单夹回视口内，避免边缘出屏
        var viewport = GetViewportRect().Size;
        pos.X = Mathf.Clamp(pos.X, 8f, Mathf.Max(8f, viewport.X - Size.X - 8f));
        pos.Y = Mathf.Max(8f, pos.Y);
        Position = pos;
    }

    // ── 工具 ──────────────────────────────────────────────────────────────

    private Label MakeLabel(string text, int fontSize)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(1f, 0.96f, 0.85f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 1f));
        label.AddThemeConstantOverride("outline_size", 4);

        var font = LoadFont();
        if (font != null) label.AddThemeFontOverride("font", font);
        return label;
    }

    private static Font? LoadFont()
    {
        if (_cachedFont != null) return _cachedFont;
        try
        {
            _cachedFont = ResourceLoader.Load<Font>(
                "res://themes/fonts/zhs/source_han_serif_sc_bold_shared.tres");
        }
        catch
        {
            _cachedFont = null;
        }
        return _cachedFont;
    }

    private static Texture2D? LoadTexture(string path)
    {
        if (TextureCache.TryGetValue(path, out var cached)) return cached;
        Texture2D? tex = null;
        try
        {
            tex = ResourceLoader.Load<Texture2D>(path);
        }
        catch
        {
            tex = null;
        }
        TextureCache[path] = tex;
        return tex;
    }

    /// <summary>读取 powers.json 里的假伊林预演词条（如 FAKE_PREVIEW.header）。</summary>
    private static string Loc(string key)
    {
        try
        {
            return new LocString("powers", $"YYL_STS2_MOD-FAKE_PREVIEW.{key}").GetFormattedText();
        }
        catch
        {
            return key;
        }
    }

    private static string GetLoc(string table, string key)
    {
        try
        {
            return new LocString(table, key).GetFormattedText();
        }
        catch
        {
            return key;
        }
    }
}
