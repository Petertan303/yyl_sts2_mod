using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using yyl_sts2_mod.Code.Monsters;
using ActRoomType = MegaCrit.Sts2.Core.Rooms.RoomType;

namespace yyl_sts2_mod.Code.Encounters;

/// <summary>
///     假伊林的测试遭遇。受 <see cref="UpcomingContent.EnableNewBossContent" /> 总开关控制：
///     默认关闭（不注册、不进任何幕）；打开后与「本尊」一起进入第三幕 Glory 的 Boss 池，用于实测预演面板。
///     <para>
///         正式版再接入「通关后彩蛋事件」时，建议单独走事件遭遇而非 Boss 池。
///     </para>
/// </summary>
public sealed class FakeYilinEncounter : CustomEncounterModel
{
    public FakeYilinEncounter() : base(ActRoomType.Boss, autoAdd: UpcomingContent.EnableNewBossContent)
    {
    }

    public override bool IsValidForAct(ActModel act)
        => UpcomingContent.EnableNewBossContent && act is Glory;

    public override IEnumerable<MonsterModel> AllPossibleMonsters
        => new[] { ModelDb.Monster<FakeYilin>() };

    protected override IReadOnlyList<(MonsterModel, string)> GenerateMonsters()
        => new (MonsterModel, string)[] { (ModelDb.Monster<FakeYilin>().ToMutable(), null!) };
}
