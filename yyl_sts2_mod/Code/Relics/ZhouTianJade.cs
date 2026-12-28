using System;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using yyl_sts2_mod.Code.Abstract;
using yyl_sts2_mod.Code.Character;
using yyl_sts2_mod.Code.Powers;

namespace yyl_sts2_mod.Code.Relics;

/// <summary>
///     周天玉佩（稀有）：回合开始时，若你的炁不少于 12 点，额外抽 2 张牌。
/// </summary>
[Pool(typeof(yyl_sts2_modRelicPool))]
public sealed class ZhouTianJade : yylRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    public const int QiThreshold = 12;
    public const int ExtraDraw = 2;

    public override async Task AfterPlayerTurnStartLate(PlayerChoiceContext choiceContext, Player player)
    {
        if (player == null || Owner == null || player != Owner) return;

        var qi = Owner.Creature.GetPower<Qi>()?.Amount ?? 0m;
        if (qi < QiThreshold) return;

        try
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, ExtraDraw, Owner);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[yyl_sts2_mod] 周天玉佩触发失败: {ex.Message}");
        }
    }
}
