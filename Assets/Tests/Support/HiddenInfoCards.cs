using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DuelChaos.Engine;

namespace DuelChaos.Tests.Support
{
    // Test-only cards for hidden information. No shipped card looks at a hidden card or shows a hand; these keep the private look (Prompt.Look, CardLookedAtMessage,
    // the seeded random pick), the shown hands (the RevealHand trait) and the owner-only "not usable" note tested.
    public static class HiddenInfoCards
    {
        // A Spell: look at one random card of an opponent's hand (2v2: you pick the opponent).
        public static Card HandLook(string name = "Hand Look") => new Card(name, new RandomHandLook(), CardKind.Spell);

        // A Spell: you may look at one face-down card of an opponent.
        public static Card FaceDownLook(string name = "Face-Down Look") => new Card(name, new FaceDownCardLook(), CardKind.Spell);

        // Continuous Trap: during each turn, the turn player's hand is shown to the other team (RevealHand "respect").
        public static Card TurnPlayerReveal(string name = "Turn Reveal") => Build(new Card(name, new ContinuousOnly(), CardKind.Trap) { Continuous = true },
            new EffectSpec { block = "RevealHand", mode = "respect" });

        // Continuous Trap: one opponent (picked when activated) shows their hand to your team (RevealHand "eye").
        public static Card OneWayReveal(string name = "One-Way Reveal") =>
            Build(new Card(name, EffectRegistry.Create(new List<EffectSpec> { new EffectSpec { block = "ChooseOpponentSeat", mode = "reveal" } }), CardKind.Trap) { Continuous = true },
                new EffectSpec { block = "RevealHand", mode = "eye" });

        // A monster: while face-up, you and one opponent (picked each time it comes face-up) show your hands to each other (RevealHand "bell").
        public static Card MutualReveal(string name = "Mutual Reveal") =>
            Build(new Card(name, 4, 1000, 1000) { IsEffectMonster = true },
                new EffectSpec { block = "RevealHand", mode = "bell" }, new EffectSpec { block = "ChooseOpponentSeat", mode = "reveal", trigger = "faceUp" });

        // A Trap Set for the opponent's attack that can never be activated: the engine must tell its owner why it was not offered (CardNotUsableMessage), and nobody else.
        public const string NotReadyReason = "It needs another face-up monster.";
        public static Card NotReadyTrap(string name = "Waiting Trap") =>
            new Card(name, new NeverReady(), CardKind.Trap) { ActivationWindow = WindowKind.AttackDeclared, WindowSeat = "foe" };

        private class NeverReady : IEffect
        {
            public string CheckActivate(DuelEngine engine, Card card) => NotReadyReason;
            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card) { yield break; }
        }

        private static Card Build(Card card, params EffectSpec[] specs)
        {
            Assert.IsTrue(EffectRegistry.ApplyTraits(card, specs), card.Name + " does not build.");
            return card;
        }

        private class RandomHandLook : IEffect
        {
            public string CheckActivate(DuelEngine engine, Card card) =>
                engine.Opponents(card.Seat).Any(seat => seat.Hand.Count > 0) ? null : "The opponents have no cards in their hands.";

            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                var chosen = new List<Seat>();
                var ask = EffectSides.ChooseSeats(engine, card, "opponent", seat => seat.Hand.Count > 0, $"{card}: choose the opponent whose hand you look at.", chosen);
                while (ask.MoveNext()) yield return ask.Current;
                if (chosen.Count == 0) yield break;
                var target = chosen[0];
                var seen = target.Hand[engine.RandomNext(target.Hand.Count)];
                engine.NoteLook(card.Seat, target, fromHand: true);
                yield return Prompt.Look(card.Seat, "A random card of your opponent's hand. Look at it, then press OK.", seen);
            }
        }

        private class FaceDownCardLook : IEffect
        {
            private static List<Card> Candidates(DuelEngine engine, Card card) =>
                engine.Opponents(card.Seat).SelectMany(seat => seat.MonsterZones.Concat(seat.SpellTrapZones).Concat(seat.FieldZones))
                    .Where(c => c != null && !c.IsFaceUp).ToList();

            public string CheckActivate(DuelEngine engine, Card card) => Candidates(engine, card).Count > 0 ? null : "The opponents have no face-down card.";

            public IEnumerator<Prompt> Resolve(DuelEngine engine, Card card)
            {
                var candidates = Candidates(engine, card);
                if (candidates.Count == 0) yield break;
                var pick = Prompt.ChooseCards(card.Seat, "You may choose 1 face-down card of your opponent to look at.", candidates, 0, 1);
                yield return pick;
                if (pick.Answer.Length == 0) yield break;
                var seen = pick.ChosenCards[0];
                if (seen.IsFaceUp || (seen.Zone != Zone.MonsterZone && seen.Zone != Zone.SpellTrapZone && seen.Zone != Zone.FieldZone)) yield break;
                engine.NoteLook(card.Seat, seen.Seat, fromHand: false);
                yield return Prompt.Look(card.Seat, "A face-down card of your opponent. Look at it, then press OK.", seen);
            }
        }
    }
}
