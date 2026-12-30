using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    /// <summary>What a player expects under the cards it cannot see: what the other one has already shown, and what is played everywhere.</summary>
    public class Guess
    {
        readonly Random rng; readonly List<CardDef> shown, monsters, spells, traps, quick, extra;
        const string Traps = "Mirror Force;Mirror Force;Torrential Tribute;Torrential Tribute;Bottomless Trap Hole;Bottomless Trap Hole;Bottomless Trap Hole;Sakuretsu Armor;Sakuretsu Armor;Dimensional Prison;Dimensional Prison;Solemn Judgment;Compulsory Evacuation Device;Call of the Haunted;Dust Tornado;Magic Cylinder;Trap Hole;Ring of Destruction;Waboku;Royal Decree";
        const string Quick = "Mystical Space Typhoon;Mystical Space Typhoon;Book of Moon;Book of Moon;Enemy Controller;Scapegoat";
        const string Spells = "Heavy Storm;Brain Control;Smashing Ground;Smashing Ground;Fissure;Pot of Greed;Graceful Charity;Snatch Steal;Premature Burial;Nobleman of Crossout;Swords of Revealing Light;Lightning Vortex;Foolish Burial;Reinforcement of the Army;Cold Wave;Giant Trunade;Mind Control;Allure of Darkness";
        const string Edison = "Sangan;Card Trooper;Cyber Dragon;Breaker the Magical Warrior;D.D. Warrior Lady;Spirit Reaper;Caius the Shadow Monarch;Raiza the Storm Monarch;Thestalos the Firestorm Monarch;Gorz the Emissary of Darkness;Junk Synchron;Plaguespreader Zombie;Blackwing - Shura the Blue Flame;Blackwing - Bora the Spear;Elemental HERO Stratos;Gravekeeper's Spy;Ryko, Lightsworn Hunter;Mystic Tomato;Thunder King Rai-Oh;Honest;Dark Armed Dragon;Summoned Skull;Green Gadget;Gladiator Beast Laquari;Vorse Raider";
        const string Goat = "Sangan;Breaker the Magical Warrior;D.D. Warrior Lady;D.D. Assailant;Tribe-Infecting Virus;Spirit Reaper;Magician of Faith;Magician of Faith;Tsukuyomi;Asura Priest;Exiled Force;Jinzo;Airknight Parshath;Black Luster Soldier - Envoy of the Beginning;Mystic Tomato;Gravekeeper's Spy;Mobius the Frost Monarch;Zaborg the Thunder Monarch;Morphing Jar;Dekoichi the Battlechanted Locomotive;Berserk Gorilla;Kycoo the Ghost Destroyer;Blade Knight;Vorse Raider";
        const string Extra = "Stardust Dragon;Black Rose Dragon;Goyo Guardian;Brionac, Dragon of the Ice Barrier;Ally of Justice Catastor;Colossal Fighter;Red Dragon Archfiend;Thought Ruler Archfiend", Fused = "Thousand-Eyes Restrict;Ryu Senshi;Dark Balter the Terrible;Gatling Dragon;The Last Warrior from Another Planet;Dark Paladin";
        public static IEnumerable<string> All(bool old) => (Traps + ";" + Quick + ";" + Spells + ";" + (old ? Goat + ";" + Fused : Edison + ";" + Extra)).Split(';');
        public Guess(Duel d, int p, Random rng)
        {
            this.rng = rng; int o = 1 - p; List<CardDef> L(string s) => s.Split(';').Select(d.pool.Named).Where(x => x != null && RuleData.Now.Code(x.id, d.Old) != 0).ToList();
            traps = L(Traps); quick = L(Quick); spells = L(Spells); monsters = L(d.Old ? Goat : Edison); extra = L(d.Old ? Fused : Extra); if (d.Old) spells.RemoveAll(x => x.name == "Allure of Darkness" || x.name == "Cold Wave");
            else spells.RemoveAll(x => x.name == "Pot of Greed" || x.name == "Graceful Charity" || x.name == "Snatch Steal" || x.name == "Premature Burial"); if (!d.Old) traps.RemoveAll(x => x.name == "Ring of Destruction");
            shown = d.cards.Where(c => c.owner == o && c.loc != Loc.None && d.Known(c, p)).Select(c => c.trueDef ?? c.def).Where(x => !x.Is(Sub.Token) && !x.InExtra && x.id != 0 && RuleData.Now.Code(x.id, d.Old) != 0).ToList();
        }
        CardDef Any(List<CardDef> l) => l.Count == 0 ? null : l[rng.Next(l.Count)];
        CardDef Of(List<CardDef> known, List<CardDef> usual, int trust) => known.Count > 0 && rng.Next(known.Count + trust) < known.Count ? Any(known) : Any(usual);
        CardDef Monster() => Of(shown.Where(x => x.IsMonster).ToList(), monsters, 4);
        CardDef Trap() => Of(shown.Where(x => x.IsTrap).ToList(), traps, 12);
        CardDef Spell() => rng.Next(4) == 0 ? Any(quick) : Of(shown.Where(x => !x.IsMonster && !x.IsTrap).ToList(), spells, 6);
        public CardDef What(CardInst c)
        {
            if (c.loc == Loc.Mon) return Monster(); if (c.loc == Loc.Extra) return Any(extra); int k = rng.Next(100);
            if (c.loc == Loc.Sp) return k < 68 ? Trap() : k < 88 ? Any(quick) : Spell(); return k < 48 ? Monster() : k < 78 ? Spell() : Trap();
        }
    }
}
