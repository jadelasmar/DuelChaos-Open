using System;
using DuelChaos.Engine;
using UnityEngine;

namespace DuelChaos.View
{
    // The 7 card frame types. Order matches UiTheme's sprite arrays.
    public enum CardFrame { Normal, Effect, Fusion, Ritual, Token, Spell, Trap }

    // ui-layout.json read with JsonUtility. JsonUtility cannot read dictionaries, but the
    // JSON keys ("Normal", "Spell"...) are valid C# names, so plain fields work.
    [Serializable]
    public class CardLayout
    {
        public const float CardWidth = 300, CardHeight = 436;

        [Serializable] public class Px { public float x, y, w, h; }
        [Serializable] public class Palette { public string c1, c2, c3; }

        [Serializable]
        public class Frame
        {
            // Card style E + J: namePlate = the see-through top bar, level = the level number, levelOrb = the orb after it,
            // typeLine / typeIcon = the monster type, gem = the attribute icon, statPlate = the bottom bar (ATK | DEF).
            public Px namePlate, nameText, gem, level, levelOrb, typeIcon, artWindow, art, textBox, typeLine, body, serial, statPlate;
            public Palette palette;
            public Color C1 => UiTheme.Hex(palette.c1);
            public Color C2 => UiTheme.Hex(palette.c2);
            public Color C3 => UiTheme.Hex(palette.c3);
        }

        [Serializable]
        public class Frames { public Frame Normal, Effect, Fusion, Ritual, Token, Spell, Trap; }

        public Frames frames;

        public static CardLayout Parse(string json) => JsonUtility.FromJson<CardLayout>(json);

        public Frame Get(CardFrame type)
        {
            switch (type)
            {
                case CardFrame.Effect: return frames.Effect;
                case CardFrame.Fusion: return frames.Fusion;
                case CardFrame.Ritual: return frames.Ritual;
                case CardFrame.Token: return frames.Token;
                case CardFrame.Spell: return frames.Spell;
                case CardFrame.Trap: return frames.Trap;
                default: return frames.Normal;
            }
        }

        // Engine monsters have no effects yet, so every monster uses the Normal frame for now.
        public static CardFrame FrameOf(Card card)
        {
            // A real card: the frame colour follows its kind (Normal / Effect / Fusion / Ritual monsters).
            var data = card.Code == null ? null : CardDatabase.Find(card.Code);
            if (data != null && card.Kind == CardKind.Monster)
            {
                switch (data.stats.monster_kind)
                {
                    case "Effect": return CardFrame.Effect;
                    case "Fusion": return CardFrame.Fusion;
                    case "Ritual": return CardFrame.Ritual;
                }
            }
            switch (card.Kind)
            {
                case CardKind.Spell:
                case CardKind.QuickSpell: return CardFrame.Spell;
                case CardKind.Trap:
                case CardKind.CounterTrap: return CardFrame.Trap;
                default: return CardFrame.Normal;
            }
        }

        // Place a RectTransform on a rect given in the JSON's top-left pixel coordinates.
        // Unity UI measures from the bottom-left, hence y = height - y - h.
        public static void Place(RectTransform rt, Px px)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(px.x, CardHeight - px.y - px.h);
            rt.sizeDelta = new Vector2(px.w, px.h);
        }
    }
}
