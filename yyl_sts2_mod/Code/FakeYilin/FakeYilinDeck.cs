using System;
using System.Collections.Generic;
using System.Linq;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Fake;

/// <summary>
///     假伊林预演用的轻量战斗状态（只保留会影响意图数字的字段）。
///     <para>
///         预演与实战执行共用本状态机和 <see cref="FakeYilinDeck.SimulateCard" />，
///         保证「意图显示」与「实际结算」是同一份数据。
///     </para>
/// </summary>
public sealed class FakeState
{
    /// <summary>炁：沿用玩家同一条增伤曲线（12 点 ×1.70，之后每点 +2.25%）。</summary>
    public int Qi;

    /// <summary>金光护体层数（首版骨架用内部计数；掌心雷判定与消耗用）。</summary>
    public int Aegis;

    /// <summary>玩家当前是否有易伤（受伤 ×1.5）。</summary>
    public bool TargetVulnerable;

    /// <summary>假伊林当前是否有虚弱（造成伤害 ×0.75）。</summary>
    public bool SelfWeak;

    public FakeState Clone() => (FakeState)MemberwiseClone();
}

/// <summary>一张牌在一回合内的结算产物（干跑结果）。</summary>
public sealed class FakeCardOutcome
{
    public List<int> Hits { get; } = new();
    public int Block;
    public int DebuffVulnerable;
    public int BuffAegis;
}

public sealed class FakePlannedCard
{
    public string CardId = "";
    public int[] Hits = Array.Empty<int>();
    public int Block;
    public bool HasDebuff;
    public bool HasBuff;
}

public sealed class FakeTurnPlan
{
    public List<string> Cards { get; } = new();
}

/// <summary>一整个回合的预演结果（供 <see cref="UI.FakeYilinPreviewPanel" /> 渲染）。</summary>
public sealed class FakeTurnPreview
{
    public FakeTurnPlan Plan = new();
    public List<FakePlannedCard> Cards { get; } = new();

    /// <summary>按出牌顺序摊平后的每一段伤害（如 [6,6,3,3]）。</summary>
    public List<int> Hits { get; } = new();

    public int TotalBlock;
    public bool HasDebuff;
    public bool HasBuff;
    public bool DebuffVulnerable;
    public bool BuffAegis;

    /// <summary>
    ///     把伤害段按顺序压成「a×b」：只合并<b>相邻</b>的同伤害。
    ///     [6,6,9] → "6×2、9"；[6,6,9,6] → "6×2、9、6"。
    /// </summary>
    public static string FormatHits(IReadOnlyList<int> hits)
    {
        if (hits == null || hits.Count == 0) return "";
        var parts = new List<string>();
        var i = 0;
        while (i < hits.Count)
        {
            var j = i;
            while (j + 1 < hits.Count && hits[j + 1] == hits[i]) j++;
            var count = j - i + 1;
            parts.Add(count > 1 ? $"{hits[i]}×{count}" : hits[i].ToString());
            i = j + 1;
        }
        return string.Join("、", parts);
    }
}

public sealed class FakeCardDef
{
    public string Id = "";
    public string NameLocKey = "";
    public string PortraitPath = "";
    public int Cost;
    public Func<FakeState, FakeCardOutcome> Simulate = _ => new FakeCardOutcome();
}

/// <summary>
///     假伊林的首版牌表：只做伊林初始牌组（5 打击 / 5 防御 / 1 掌心雷 / 1 金光咒）。
///     每张牌是一个纯函数（状态 → 结算产物），预演与实际出牌共用。
/// </summary>
public static class FakeYilinDeck
{
    public const string Strike = "YYL_STRIKE";
    public const string Defend = "YYL_DEFEND";
    public const string PalmThunder = "PALM_THUNDER";
    public const string GoldenCharm = "GOLDEN_CHARM";

    /// <summary>伊林初始牌组 12 张（见 Character/yyl_sts2_mod.StartingDeck）。</summary>
    public static readonly string[] StarterDeck =
    {
        Strike, Strike, Strike, Strike, Strike,
        Defend, Defend, Defend, Defend, Defend,
        PalmThunder, GoldenCharm,
    };

    public static readonly Dictionary<string, FakeCardDef> Defs = BuildDefs();

    private static Dictionary<string, FakeCardDef> BuildDefs()
    {
        var defs = new Dictionary<string, FakeCardDef>();

        // 打击：1 费，6 伤害 1 段
        defs[Strike] = new FakeCardDef
        {
            Id = Strike,
            NameLocKey = "YYL_STS2_MOD-YYL_STRIKE.title",
            PortraitPath = "res://yyl_sts2_mod/images/card_portraits/yyl_strike.png",
            Cost = 1,
            Simulate = s =>
            {
                var o = new FakeCardOutcome();
                o.Hits.Add(CalcDamage(6, s));
                return o;
            },
        };

        // 防御：1 费，5 格挡
        defs[Defend] = new FakeCardDef
        {
            Id = Defend,
            NameLocKey = "YYL_STS2_MOD-YYL_DEFEND.title",
            PortraitPath = "res://yyl_sts2_mod/images/card_portraits/yyl_defend.png",
            Cost = 1,
            Simulate = _ => new FakeCardOutcome { Block = 5 },
        };

        // 掌心雷：1 费，3×2；有金光护体时每段 +1 并消耗 1 层；结算后施加 1 易伤
        defs[PalmThunder] = new FakeCardDef
        {
            Id = PalmThunder,
            NameLocKey = "YYL_STS2_MOD-PALM_THUNDER.title",
            PortraitPath = "res://yyl_sts2_mod/images/card_portraits/palm_thunder.png",
            Cost = 1,
            Simulate = s =>
            {
                var o = new FakeCardOutcome();
                var hasAegis = s.Aegis > 0;
                var perHit = CalcDamage(3 + (hasAegis ? 1 : 0), s);
                o.Hits.Add(perHit);
                o.Hits.Add(perHit);
                if (hasAegis) s.Aegis -= 1;
                o.DebuffVulnerable = 1;
                s.TargetVulnerable = true; // 后续牌会吃到易伤
                return o;
            },
        };

        // 金光咒：2 费，8 格挡 + 4 金光护体
        defs[GoldenCharm] = new FakeCardDef
        {
            Id = GoldenCharm,
            NameLocKey = "YYL_STS2_MOD-GOLDEN_CHARM.title",
            PortraitPath = "res://yyl_sts2_mod/images/card_portraits/golden_charm.png",
            Cost = 2,
            Simulate = s =>
            {
                s.Aegis += 4;
                return new FakeCardOutcome { Block = 8, BuffAegis = 4 };
            },
        };

        return defs;
    }

    /// <summary>玩家炁的同一套增伤曲线（数值常量直接取自 <see cref="Qi" />，不另维护一份）。</summary>
    public static decimal QiMultiplier(decimal stacks)
    {
        if (stacks <= 0m) return 1m;
        var bonus = stacks <= Qi.LogCap
            ? Qi.LogCoeff * (decimal)Math.Log((double)(1m + stacks))
            : Qi.LogCapBonus + Qi.FarSlope * (stacks - Qi.LogCap);
        return 1m + bonus;
    }

    /// <summary>单段伤害：基础 × 炁倍率 × 虚弱(×0.75) × 目标易伤(×1.5)，向下取整。</summary>
    public static int CalcDamage(int baseDamage, FakeState s)
    {
        var dmg = (decimal)baseDamage * QiMultiplier(s.Qi);
        if (s.SelfWeak) dmg *= 0.75m;
        if (s.TargetVulnerable) dmg *= 1.5m;
        return Math.Max(0, (int)Math.Floor(dmg));
    }

    /// <summary>
    ///     随机计划（骨架版）：从牌组随机不放回抽牌，直到能量用尽或满 4 张。
    ///     <para>⚠ 联机需改为同步随机（固定时机 + 同步 Rng / 同步状态），当前先用 System.Random 占位。</para>
    /// </summary>
    public static FakeTurnPlan GenerateRandomPlan(Random rng, IReadOnlyList<string> deck, int energy)
    {
        var plan = new FakeTurnPlan();
        var pool = deck.ToList();
        var budget = energy;
        var guard = 0;
        while (budget > 0 && pool.Count > 0 && plan.Cards.Count < 4 && guard++ < 8)
        {
            var affordable = pool
                .Where(id => Defs.TryGetValue(id, out var d) && d.Cost <= budget)
                .ToList();
            if (affordable.Count == 0) break;
            var pick = affordable[rng.Next(affordable.Count)];
            plan.Cards.Add(pick);
            budget -= Defs[pick].Cost;
            pool.Remove(pick);
        }
        if (plan.Cards.Count == 0) plan.Cards.Add(Strike);
        return plan;
    }

    /// <summary>干跑一张牌：返回结算产物，就地推进传入的状态（顺序敏感：金光咒→掌心雷会吃到加成）。</summary>
    public static FakeCardOutcome SimulateCard(string id, FakeState state)
    {
        return Defs.TryGetValue(id, out var def) ? def.Simulate(state) : new FakeCardOutcome();
    }

    /// <summary>干跑整个计划，产出可直接渲染的预演结果。</summary>
    public static FakeTurnPreview Simulate(FakeTurnPlan plan, FakeState state)
    {
        var preview = new FakeTurnPreview { Plan = plan };
        foreach (var id in plan.Cards)
        {
            var outcome = SimulateCard(id, state);
            var planned = new FakePlannedCard
            {
                CardId = id,
                Hits = outcome.Hits.ToArray(),
                Block = outcome.Block,
                HasDebuff = outcome.DebuffVulnerable > 0,
                HasBuff = outcome.BuffAegis > 0,
            };
            preview.Cards.Add(planned);
            preview.Hits.AddRange(outcome.Hits);
            preview.TotalBlock += outcome.Block;
            if (planned.HasDebuff)
            {
                preview.HasDebuff = true;
                preview.DebuffVulnerable = true;
            }
            if (planned.HasBuff)
            {
                preview.HasBuff = true;
                preview.BuffAegis = true;
            }
        }
        return preview;
    }
}
