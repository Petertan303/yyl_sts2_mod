using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using yyl_sts2_mod.Code.Monsters;
using ActRoomType = MegaCrit.Sts2.Core.Rooms.RoomType;

namespace yyl_sts2_mod.Code.Encounters;

/// <summary>
///     第三幕（Glory）Boss 遭遇「黄色生物·本尊」。
///     <para>
///         展示由 <see cref="UpcomingContent.EnableNewBossContent" /> 总开关控制：
///         为 false 时既不自动注册，<see cref="IsValidForAct" /> 也返回 false，不会进入任何幕的遭遇池；
///         打开后由 BaseLib 的 AddActContent 补丁按 <see cref="IsValidForAct" /> 自动加入 Glory 的遭遇列表，
///         该幕 Boss 池 = <c>ActModel.AllBossEncounters</c>，开局 <c>ActModel.GenerateRooms</c> 随机抽。
///     </para>
///     <para>
///         单 Boss、无召唤：GenerateMonsters 返回 (本尊, null) 单槽（同原版 CeremonialBeastBoss 写法）。
///     </para>
/// </summary>
public sealed class YellowOneBossEncounter : CustomEncounterModel
{
    public YellowOneBossEncounter() : base(ActRoomType.Boss, autoAdd: UpcomingContent.EnableNewBossContent)
    {
    }

    /// <summary>总开关关闭时恒 false；打开后仅进入第三幕 Glory 的遭遇池。</summary>
    public override bool IsValidForAct(ActModel act)
        => UpcomingContent.EnableNewBossContent && act is Glory;

    public override IEnumerable<MonsterModel> AllPossibleMonsters
        => new[] { ModelDb.Monster<YellowOne>() };

    protected override IReadOnlyList<(MonsterModel, string)> GenerateMonsters()
        => new (MonsterModel, string)[] { (ModelDb.Monster<YellowOne>().ToMutable(), null!) };
}
