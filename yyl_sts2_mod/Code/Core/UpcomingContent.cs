namespace yyl_sts2_mod.Code;

/// <summary>
///     未公开新内容（最近新增的 Boss / 遭遇：本尊、假伊林测试遭遇）的展示总开关。
///     <para>
///         <b>false（当前默认）</b>：这些遭遇完全不注册、<c>IsValidForAct</c> 恒为 false，
///         不会进入任何一幕的遭遇池 / Boss 轮换，玩家侧不可见。<br/>
///         <b>true</b>：本尊与假伊林遭遇进入第三幕（Glory）的 Boss 池（测试 / 正式发布时再打开）。
///     </para>
///     <para>
///         相关代码（保留在仓库里，只是被开关隐藏）：
///         <c>Code/Monsters/YellowOne.cs</c>、<c>Code/Monsters/FakeYilin.cs</c>、
///         <c>Code/Powers/BossQi.cs</c>、<c>Code/Powers/BossAegis.cs</c>、<c>Code/Powers/SwallowGold.cs</c>、
///         <c>Code/FakeYilin/*</c>、<c>Code/UI/FakeYilinPreviewPanel.cs</c>、
///         <c>Code/Encounters/*</c> 以及对应本地化词条。
///     </para>
/// </summary>
public static class UpcomingContent
{
    /// <summary>是否展示最近新增的 Boss / 遭遇。发布前保持 false。</summary>
    public const bool EnableNewBossContent = false;
}
