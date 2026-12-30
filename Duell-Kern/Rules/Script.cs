using System;
using System.Collections.Generic;
using System.Linq;

namespace Duell.Rules
{
    public enum Who { Any, Me, Opp, Both, Turn }

    /// <summary>Which cards a sentence means: "1 face-up Level 4 or lower DARK monster you control".</summary>
    public class Filter
    {
        public int min = 1, max = 1;
        public bool all, random, other, distinct, attacking, highestAtk, lowestAtk, highestDef, lowestDef, isEvent, countPrev, levelAsPrev, ofRace, ownHand, belowEvent, exactLevels, equippedToSelf, belowSelf, belowStake, battleDead, attackedNow, normalSummoned, specialSummoned, noTribute;
        public Who who;
        public Loc loc;
        public CT kind;
        public Sub need, not;
        public List<string> attrs = new List<string>(), races = new List<string>(), notAttrs = new List<string>(), notRaces = new List<string>();
        /// <summary>names: this very card name. groups: the word is part of the card name.</summary>
        public List<string> names = new List<string>(), groups = new List<string>(), except = new List<string>();
        public bool? faceUp, def;
        public int lvMin = 0, lvMax = 99, atkMin = -1, atkMax = int.MaxValue, defMin = -1, defMax = int.MaxValue;
        public string counter, holds; public int levelSum, lvPlus = -1; public Num maxNum, atkIs;
        public Filter Clone()
        {
            var f = (Filter)MemberwiseClone();
            f.attrs = new List<string>(attrs); f.races = new List<string>(races); f.names = new List<string>(names); f.groups = new List<string>(groups); f.except = new List<string>(except);
            return f;
        }
    }

    public enum SelKind { None, Self, Targets, Prev, Equipped, Attacker, Attacked, Event, EventOther, Link, Choose, Every, Battled, OwnBattler, FoeBattler }
    /// <summary>The cards a step works on: a pronoun, or a new choice.</summary>
    public class Sel
    {
        public SelKind kind; public Filter f;
        public static readonly Sel Self = new Sel { kind = SelKind.Self }, Targets = new Sel { kind = SelKind.Targets }, Prev = new Sel { kind = SelKind.Prev }, Event = new Sel { kind = SelKind.Event };
        public static Sel Of(SelKind k) => new Sel { kind = k };
        public static Sel From(Filter f) => new Sel { kind = f.all ? SelKind.Every : SelKind.Choose, f = f };
    }

    public enum NumOf { Const, Count, Atk, Def, Level, OrigAtk, OrigDef, PrevCount, Damage, Lp, OppLp, Counters, Die, AtkDiff, HandDiff, SumAtk, UpTo, PerPlayer, Standbys, MatCount, LpDiff }
    public class Num
    {
        public int k; public NumOf of; public Filter f, f2; public Sel sel; public int div = 1; public string counter;
        public Num() { }
        public Num(int k) { this.k = k; }
        public static implicit operator Num(int k) => new Num(k);
    }

    public enum Op
    {
        Destroy, Banish, ToHand, ToDeckTop, ToDeckBottom, ToDeck, ToGrave, Tribute, Discard, DiscardRandom, DiscardHand, Draw, Mill, Damage, Heal, PayLp, PayHalf, Summon, Token,
        PosChange, ToDef, ToAtk, FaceDown, FaceUp, Control, Atk, Def, SetAtk, SetDef, HalfAtk, DoubleAtk, SwapStats, NegateActivation, NegateEffect, NegateAttack, NegateCardEffects, EndBattle,
        Equip, AddCounter, RemoveCounter, Reveal, LookHand, Coin, Die, ChooseOne, FusionSummon, RitualSummon, Grant, Shuffle, SkipDraw, SkipBattle, ExtraNormal, SetLp, Search, SetCard, NoAttackThisTurn, BanishGrave, Swap, Manual, AtEnd, SetLevel, MillBanish, GiveControl, MarkBanish, NoDamageThisTurn, ShieldAll, GiveDraw, SkipDraws, Code, DeclareRace, NegateNext, Later, ClearCounters, PlaceSpell, TrapMonster, ColdWave, TrapStun, NoSummon
    }
    public enum Until { Forever, EndOfTurn, WhileFaceUp, DamageStep, NextStandby, WhileSource, EndOfNextTurn, EndOfOppTurn }
    public class Step
    {
        public Op op; public Sel sel = new Sel(); public Num n = 0, n2 = 0; public Who who = Who.Me; public Until until;
        /// <summary>needPrev: only when the step before did something. optional: "you can".</summary>
        public bool needPrev, needNotPrev, optional, ownerHand, noDamageBattle, both, atkPos, defPos, faceDown, negated, ignoreConditions;
        public Filter f, ifPrev; public List<int> ifCount; public SOp grant; public string text; public CardDef token; public string counter;
        public List<List<Step>> branches; public List<string> labels; public List<Step> later;
        public override string ToString() => op.ToString();
    }

    public enum CondKind { Exists, NotExists, LpMax, LpMin, MyTurn, OppTurn, MainPhase, BattlePhase, EndPhase, DamageStep, HandEmpty, SelfAtk, SelfDef, ChainMin, FewerMonsters, FewerHand, OppHandMin, Gemini, NoNormalSummoned, SpecialSummonedSelf, FirstMain, OnlyMe, LpLower, SelfBanished, HandMin, SelfFaceUp, BothTurns, NotAttacked, SelfSpecial, SelfBattled, SelfAttacked, SummonedNow, ChainNoSame, SelfDestroyedMonster, OwnEffect, EventLevel, OnlyOpp, InGrave, UsedThisTurn, DuringStandby, LpHigher, DiedByOpp, FirstAct, WasDown, NotSummoned, WasFlipped, BornBy, OppBattle, TributedFor, PhoenixDue, FoeLpMin, TwoMore, BanishedNow, Cheap, BuriedNow }
    public class Cond { public CondKind kind; public Filter f; public int n; public int max = 999; }

    public enum Evt
    {
        None, NormalSummon, TributeSummon, SpecialSummon, FlipSummon, Flipped, Destroyed, ToGrave, Banished, ToHand, LeftField, AttackDeclared, BattleDamage, BattleDestroys, Drawn, Discarded, Activated, Targeted, Tributed,
        PosChanged, DrawPhase, Standby, MainPhase, BattleStart, BattleEnd, EndPhase, DamageStepStart, DamageStepEnd, DamageCalc, Damaged, Healed, Equipped, Summoned, UsedAsMaterial, SetCard, ToDeck, SynchroSummon
    }
    [Flags] public enum Why { None = 0, Battle = 1, Effect = 2, Cost = 4, Tribute = 8, Material = 16, Rule = 32, ByOpp = 64, ByMe = 128 }

    /// <summary>When X happens. self: X happens to this card, otherwise to a card that fits f.</summary>
    public class Trig
    {
        public List<Evt> on = new List<Evt>(); public bool self = true, otherSelf; public Filter f, other; public Loc from; public Why why, notWhy; public Who who = Who.Any, turn = Who.Any;
        public bool direct, attacked; public CT activated; public Sub activatedSub; public bool summonResponse, wouldDestroy, wouldSummon, specialOnly, battler, notSelf, inBattle; public Filter by, targetsOne, tributeOf; public int tributeN;
    }

    public enum EKind { Card, Ignition, Trigger, Quick, Continuous }
    public class Effect
    {
        public EKind kind; public Trig trig; public bool optional = true, missable; public Loc from = Loc.Field;
        public int perTurn; public bool perName, oath, oncePerFaceUp, needsAtk, needsDef, anyTurn, damageStep, anyPlayer, noResponse, onceEver; public int slot = -1;
        public List<Cond> conds = new List<Cond>(); public List<Step> cost = new List<Step>(), steps = new List<Step>(); public List<Filter> targets = new List<Filter>();
        public string text = ""; public bool manual; public int index; public bool gemini;
        /// <summary>"Activate 1 of these effects": each of them as a full effect of its own. Which one is chosen while activating, then its costs are paid and its targets chosen, just like with any other card.</summary>
        public List<Effect> modes; public string label = "";
        public Effect With(Effect m)
        {
            var k = (Effect)MemberwiseClone(); k.modes = null; k.text = m.text; k.conds = conds.Concat(m.conds).ToList(); k.cost = cost.Concat(m.cost).ToList(); k.targets = targets.Concat(m.targets).ToList(); k.steps = steps.SelectMany(s => s.op == Op.ChooseOne && s.text == "mode" ? m.steps : new List<Step> { s }).ToList();
            var w = m.steps.FirstOrDefault(s => s.op != Op.Search && s.op != Op.Code); k.label = w == null ? m.text : "mode:" + w.op + (w.n.of == NumOf.Const && w.n.k > 0 ? ":" + w.n.k : ""); return k;
        }
        public int Speed(CardDef d) => d.Is(Sub.Counter) && d.IsTrap ? 3 : kind == EKind.Quick || d.IsTrap || (kind == EKind.Card && d.Is(Sub.Quick)) ? 2 : 1;
    }

    public enum SOp
    {
        None, Atk, SetAtk, NoBattleDestroy, NoEffectDestroy, NoTarget, Pierce, Direct, Twice, AttackAll, CannotAttack, NegateEffects, NoActivate, NoSpecial, NoNormal, NoBattleDamage, NoAttackTarget, MustAttack,
        Attribute, Race, Level, CannotDirect, NoDefPos, DestroyIfTargeted, ReflectDamage, CannotAttackIfOther, ExtraNormal, NoPosChange, NoTribute, HandLimit, NoTargetOpp, LoseIfNoField, SelfDestroy, NoSpellTrapInBattle, NoSetSp, DoubleTribute, BanishInstead, NoDraw, NoOppEffectDestroy, NoTrapDestroy, DoublePierce, EquipDestroyWith, NoDamageEffect, NameIs, MustBeAttacked, TrapFromHand, CounterOnSpell, FusionSub, Substitute, AttackCost, QuietSummon, Expire, NoSummonOther, LifeToHeal, HalfDamage, NoBanish, NoSearch, SynchroOnly, SynchroOther, TunerSub, GraveLock, FirstBattle, NoControl, NoTrapEffect,
        // from here on asked for one by one, not kept as a flag on the card (see CardInst.flags)
        MirrorAttr, BattleVs, FirstOfGroup, NoGraveBanish, NegateKilled, SynchroHand, NegateTargeting, HighAtkBonus, PayForTribute, HalveAttackers, LinkInAttack, SpellCharge, OnlyRaceTribute, NoFoeBattleDamage, SummonCounter, Kinship,
        // Goat
        NoSpellEffect, NoQuick, NoFoeDraw, DefAttack, EquipAttacks, SecondOnMonster, AttackTribute, BattleSafe, DieShield, NoDiscardCost, FreeArchfiends, FreeSpells, Absorb, SpellBurn, ZoneBlock
    }
    /// <summary>A rule that holds as long as the card is face-up. scope null = the card itself (or the equipped monster).</summary>
    public class Static
    {
        public SOp op; public Filter scope; public bool equipped; public Num atk, def; public List<Cond> conds = new List<Cond>(); public Who who = Who.Any; public CT kind = CT.None; public bool gemini; public string text;
        public bool inBattleOnly, onlyWhenAttacking; public string counter; public int max; public Filter versus; public bool everywhere;
    }

    /// <summary>"You can Special Summon this card (from your hand) by ..."</summary>
    public class Proc { public Loc from = Loc.Hand; public List<Cond> conds = new List<Cond>(); public List<Step> cost = new List<Step>(); public bool materials; public bool banishMaterials, deckMaterials; public bool oncePerTurn, chimera, noNormal; public int foeTributes; }

    /// <summary>Everything the reader understood about one card. rest: sentences it did not understand.</summary>
    public class Script
    {
        public CardDef card;
        public List<Effect> effects = new List<Effect>(); public List<Static> statics = new List<Static>(); public List<Proc> procs = new List<Proc>();
        public bool noNormal, setOnly, noSpecial, mustProc, onlyBy, spiritReturn, onlyOne, noSet, noTribute; public int tributes = -1;
        public List<string> alsoNamed = new List<string>(), rest = new List<string>();
        public Filter equipTo; public List<Filter> materials = new List<Filter>(); public Filter tuner; public int nonTunerMin = 1;
        public List<string> ritualOf = new List<string>(); public bool ritualExact; public string raw = "";
        public bool union; public Filter unionTo; public string maxOne;
        /// <summary>linkedTo: this card dies with the monster it brought or targeted. linkedKills: that monster dies with this card.</summary>
        public bool linkedTo, linkedKills, freeTribute, notFromGrave, banishAfterProc, banishAlways, crystal, triple, brood, broodKills, ritualDeck; public int freeAtk; public Cond fromHand; public List<Cond> freeIf; public Filter needToSummon, oneTribute; public List<string> winWith = new List<string>();
        /// <summary>2 = plays by itself, 1 = partly, 0 = the player carries the effect out by hand.</summary>
        public int Auto => rest.Count == 0 ? 2 : effects.Count + statics.Count + procs.Count > 0 ? 1 : 0;
    }
}
