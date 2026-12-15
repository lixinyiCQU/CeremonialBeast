using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace CeremonialBeast.CeremonialBeastCode.Cards;

public sealed class Geburah() : CeremonialBeastCard(2, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
{
    // Temporary portrait from this Mod's existing art; replace when dedicated art is available.
    public override string CustomPortraitPath => "res://CeremonialBeast/images/card_portraits/big/soul_siphon.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromCard<Justice>(IsUpgraded)];

    protected override async Task OnPlayCard(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState!;
        List<CardModel> cards = [];
        foreach (var player in combat.Players.Where(player => player.Creature.IsAlive
            && player.Creature.CurrentHp * 2L <= player.Creature.MaxHp))
        {
            CardModel justice = combat.CreateCard<Justice>(player);
            if (IsUpgraded)
                CardCmd.Upgrade(justice);
            cards.Add(justice);
        }
        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, Owner);
    }

    protected override void OnUpgrade() { }
}
