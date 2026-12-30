using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// 5D's: the places of one player around their motorbike. Five fixed ones for monsters in a half circle, the way to the front free (Ride.At); which place a monster has on the disk does not matter. The first one always comes to the left before the rider, the next to the right, and so on: always to the first place that is free. Three are to the left and two to the right, like on the disk. Laid cards gather in one row in the middle before the bike.
    /// Already at a slow pace it comes alive, and more so the faster it goes: each place sways by itself, to the sides, ahead and back, up and down, the wider the fewer there are. When it is really fast one monster goes over to a free place now and then, not often: which one, where to and on which way is left to chance. They never change places with each other, so a full field only sways. Who gets which place is settled when that begins, so a monster that is summoned meanwhile already comes to where a place becomes free. A change that has begun is always carried through, also when the player slows down.
    /// While a card works the swaying stops: the clock stands still, nothing jumps. While a target is looked for and during a blow it goes on: one has to catch up and hit, and who strikes in the middle of a change starts from where it just is and returns to where its place is then. Whose field it is decides about the changes and tells the other headset (Code, Told).
    /// Reckoned as seen from the rider: x to the right, z to the front.
    /// </summary>
    public class Herd
    {
        class Place
        {
            public int uid = -1, slot; public float angle, far, high; public Vector3 at, was, speed; public bool There => uid != -1;
            // on the way to another place: from where, by how many degrees, how far (0 to 1), how long it takes, further out or closer by, how high
            public float angle0, turn, far0, way = 1, time = 1, round, rise; public int how; public bool Goes => way < 1;
        }
        readonly FieldView field; readonly int player; readonly float unit; readonly Place[] mon = Enumerable.Range(0, 5).Select(_ => new Place()).ToArray(); readonly bool[] lies = new bool[6]; readonly float[] x = new float[6], vx = new float[6], wantX = new float[6];
        float loose, wave, flow = 1, up = 1, reach, due = 7, still = 9; int count, told;
        /// <summary>0 = every place stands still, 1 = on the move.</summary>
        public float Loose => Fx.Ease(loose); /// <summary>Something here has moved a moment ago.</summary>
        public bool Lively => still < 1.5f;
        public Herd(FieldView f, int player, float unit) { field = f; this.player = player; this.unit = unit; wave = 3 + player * 11; reach = Ride.Reach(unit); }

        // ------------------------------------------------------------------ which monster has which place
        bool Taken(int slot) => mon.Any(p => p.There && p.slot == slot);
        int First(int seq) { int want = (told >> (3 * seq) & 7) - 1; if (want >= 0 && want < 5 && !Taken(want)) return want; for (int k = 0; k < 5; k++) if (!Taken(k)) return k; return 4; }
        /// <summary>The place of every monster in one number, for the other headset: three bits each, 0 = nobody there. Above them the way the last one took (Go).</summary>
        public int Code { get { int c = 0; for (int i = 0; i < 5; i++) if (mon[i].There) c |= mon[i].slot + 1 << 3 * i; return c | last << 15; } }
        /// <summary>What the other headset says about its own field. Whom it does not know yet stays where it is, if nobody else gets that place.</summary>
        public void Told(int code)
        {
            if (code == told) return; told = code; int how = code >> 15 & 3; var to = new int[5]; var used = new HashSet<int>(); for (int i = 0; i < 5; i++) { to[i] = -1; int w = (code >> (3 * i) & 7) - 1; if (mon[i].There && w >= 0 && w < 5 && used.Add(w)) to[i] = w; }
            for (int i = 0; i < 5; i++) if (mon[i].There && to[i] < 0) { to[i] = used.Contains(mon[i].slot) ? Enumerable.Range(0, 5).First(k => !used.Contains(k)) : mon[i].slot; used.Add(to[i]); }
            for (int i = 0; i < 5; i++) if (mon[i].There && mon[i].slot != to[i]) Go(mon[i], to[i], how);
        }
        int last;
        /// <summary>To another place. how: 0 = in a wide bend around the outside, 1 = close before the rider, low over the laid cards, 2 = straight there in a high arc, only for the look, 3 = behind the rider, over the motorbike.</summary>
        void Go(Place p, int slot, int how)
        {
            p.slot = slot; p.angle0 = p.angle; p.far0 = p.far; p.way = 0; p.how = last = how; p.turn = Mathf.DeltaAngle(p.angle, Ride.Angle(slot)); if (how == 3) p.turn -= Mathf.Sign(p.turn) * 360;
            (p.round, p.rise) = how switch { 0 => (1.1f, 0f), 1 => (-.6f, .6f), 2 => (0f, .9f), _ => (-.8f, 1.4f) }; p.time = how == 3 ? 3.4f : 1.5f + Mathf.Abs(p.turn) / 60;
        }
        /// <summary>0 = right beside the way ahead, 1 = further to the side, 2 = outermost.</summary>
        static int Ring(int slot) => slot / 2;
        /// <summary>Chance picks one monster, and it goes over to a free place. If there is none for it, nothing happens until the next time: the fuller the field, the rarer the changes. If there is a free one closer to the middle it takes that; otherwise one just as close on the other side, or one step further out. So a few monsters stay before the rider, and who has gone out comes back the next time.</summary>
        void Change()
        {
            var l = mon.Where(p => p.There).ToList(); if (l.Count == 0) return; var a = l[Random.Range(0, l.Count)]; var free = Enumerable.Range(0, 5).Where(k => !Taken(k)).ToList();
            var to = free.Where(k => Ring(k) < Ring(a.slot)).ToList(); if (to.Count == 0) to = free.Where(k => Ring(k) <= Ring(a.slot) + 1).ToList(); if (to.Count == 0) return;
            int slot = to[Random.Range(0, to.Count)]; Go(a, slot, Random.Range(0, Ride.Angle(slot) * a.angle < 0 ? 4 : 3));
        }
        readonly int[] now = new int[5];
        void Gather()
        {
            for (int i = 0; i < 5; i++) now[i] = -1; bool row = false; var there = 0; foreach (var c in field.cards.Values) if (c && !c.dying && c.rec.ctrl == player && c.rec.seq >= 0) { if (c.IsMonster) now[Mathf.Min(c.rec.seq, 4)] = c.rec.uid; else if (c.rec.loc == Loc.Sp && c.rec.seq < 6) there |= 1 << c.rec.seq; }
            for (int i = 0; i < 5; i++) if (mon[i].There && mon[i].uid != now[i]) mon[i].uid = -1; count = now.Count(u => u != -1);
            for (int i = 0; i < 5; i++) if (now[i] != -1 && !mon[i].There) { var p = mon[i]; int slot = First(i); p.uid = now[i]; p.slot = slot; p.way = 1; p.angle = Ride.Angle(slot); p.far = Ride.Round(unit); p.high = 0; p.speed = Vector3.zero; p.at = p.was = Sway(i, p.angle, p.far); still = 0; }
            for (int i = 0; i < 6; i++) row |= lies[i] != ((there >> i & 1) != 0); if (!row) return; int n = 0, k = 0; for (int i = 0; i < 5; i++) if ((there >> i & 1) != 0) n++; for (int i = 0; i < 6; i++) { bool on = (there >> i & 1) != 0; if (on) { wantX[i] = i == 5 ? Ride.At(false, 5, unit, reach).x : RowX(k++, n); if (!lies[i]) { x[i] = wantX[i]; vx[i] = 0; } } lies[i] = on; } still = 0;
        }
        float RowX(int k, int n) => (k - (n - 1) / 2f) * .48f * unit;

        // ------------------------------------------------------------------ how they move
        /// <summary>How far one may stray, by how many there are.</summary>
        static float Free(int n) => n <= 1 ? 1 : n == 2 ? .75f : n == 3 ? .55f : n == 4 ? .42f : .34f;
        Vector3 Sway(int seq, float angle, float far)
        {
            float free = Free(count) * Loose, w = wave + seq * 7.7f; angle += free * (13 * Mathf.Sin(.53f * w + seq) + 8 * Mathf.Sin(.91f * w + seq * 2.3f)); far += free * (.45f * Mathf.Sin(.41f * w + seq * 1.7f) + .25f * Mathf.Sin(.83f * w + seq * 3.1f)); return Ride.Around(angle, far, unit, reach);
        }
        /// <summary>For the tests: always as if on the move.</summary>
        public static bool Always;
        /// <param name="stir">how much the places sway, 0 to 1</param> <param name="fast">so fast that they also change places</param> <param name="pace">metres a second</param> <param name="calm">1 = they sway as they like, 0 = hold still, something happens</param> <param name="far">from the bike to the middle line of this half</param> <param name="leads">the changes of place are decided here</param>
        public void Tick(float dt, float stir, bool fast, float pace, float calm, float far, bool leads)
        {
            if (Always) { fast = true; stir = 1; } if (Mathf.Abs(reach - far) > .0005f) still = 0; reach = far; still += dt; loose = Mathf.MoveTowards(loose, stir, dt / 1.7f); if (loose > 0) still = 0; flow = Mathf.MoveTowards(flow, calm, dt * 3); up = Mathf.MoveTowards(up, calm > .05f ? 1 : 0, dt * 2.5f); wave += dt * flow * (.8f + Mathf.Min(pace, 8) * .1f); Gather(); if (dt <= 0) return;
            if (leads && fast && loose > .8f && calm > .5f && count > 0 && !mon.Any(p => p.There && p.Goes) && (due -= dt) < 0) { due = Random.Range(15f, 25f); Change(); }
            for (int i = 0; i < 5; i++)
            {
                var p = mon[i]; if (!p.There) continue; if (p.Goes) { still = 0; p.way = Mathf.Min(1, p.way + dt / p.time * (calm < .05f ? 2.2f : 1)); float e = Fx.Ease(p.way); p.angle = p.angle0 + p.turn * e; p.far = Mathf.Lerp(p.far0, Ride.Round(unit), e) + p.round * Mathf.Sin(p.way * Mathf.PI) * Mathf.Sin(p.way * Mathf.PI); } else { p.angle = Ride.Angle(p.slot); p.far = Ride.Round(unit); }
                p.at = Sway(i, p.angle, p.far); p.high = Loose * up * (.04f + .26f * Free(count)) * (.5f - .5f * Mathf.Cos(.7f * (wave + i * 5.3f))) + (p.Goes ? p.rise * Mathf.Sin(p.way * Mathf.PI) : 0); var v = (p.at - p.was) / dt; p.was = p.at; p.speed = Vector3.Lerp(p.speed, Vector3.ClampMagnitude(v, 4), 1 - Mathf.Exp(-dt * 5));
            }
            for (int i = 0; i < 6; i++) if (lies[i] && Mathf.Abs(x[i] - wantX[i]) > .0005f) { still = 0; x[i] = Mathf.SmoothDamp(x[i], wantX[i], ref vx[i], .22f, 40, dt); }
        }

        // ------------------------------------------------------------------ what the cards ask
        /// <summary>The place of a card, seen from this half. Also for one that is only about to be laid: where it will be.</summary>
        public Vector3 Spot(bool monster, int seq)
        {
            if (monster) { seq = Mathf.Clamp(seq, 0, 4); return Ride.Local(player, mon[seq].There ? mon[seq].at : Sway(seq, Ride.Angle(First(seq)), Ride.Round(unit)), reach); }
            if (seq < 0 || seq > 5) seq = 5; var p = Ride.At(false, seq, unit, reach); if (seq < 5) { if (lies[seq]) p.x = x[seq]; else { int before = 0, n = 1; for (int i = 0; i < 5; i++) if (lies[i]) { n++; if (i < seq) before++; } p.x = RowX(before, n); } } return Ride.Local(player, p, reach);
        }
        /// <summary>How far this field reaches to one side of its middle just now (1 = to the right), monsters and laid cards.</summary>
        public float Wide(float side) { float w = .5f; foreach (var p in mon) if (p.There) w = Mathf.Max(w, side * p.at.x + .6f * Mathf.Max(1, unit / 1.1f)); for (int i = 0; i < 6; i++) if (lies[i]) w = Mathf.Max(w, side * x[i] + .3f * unit); return w; }
        /// <summary>It is right before the rider at the moment, or a large one reaches in there.</summary> <param name="aside">how far the whole field is pushed to the side (Ride.Aside)</param>
        public bool Before(int seq, float tall, float aside) => seq >= 0 && seq < 5 && mon[seq].There && mon[seq].at.z > 0 && Mathf.Abs(mon[seq].at.x + aside) < .4f + Mathf.Min(.35f, tall * .2f);
        /// <summary>How high it is just now, only for figures: whatever lies on the ground stays there.</summary>
        public float High(int seq) => seq >= 0 && seq < 5 && mon[seq].There ? mon[seq].high : 0;
        /// <summary>How fast it may rise and sink, metres a second.</summary>
        public float Climb(int seq) => seq >= 0 && seq < 5 && mon[seq].Goes ? 3 : .9f;
        /// <summary>Into which direction it looks: a little to where it goes, and it leans into it.</summary>
        public Quaternion Turn(bool monster, int seq, bool figure)
        {
            if (!monster || seq < 0 || seq > 4 || !mon[seq].There) return Quaternion.identity; var v = mon[seq].speed; if (Loose <= 0 && v.sqrMagnitude < 1e-4f) return Quaternion.identity; float k = Loose, yaw = Mathf.Clamp(Mathf.Atan2(v.x, 2.6f + v.z) * Mathf.Rad2Deg * 1.3f, -38, 38) + 5 * Mathf.Sin(.6f * (wave + seq * 4.1f)) * k;
            return figure ? Quaternion.Euler(5 * k * up + Mathf.Clamp(v.z * 5, -7, 9), yaw, Mathf.Clamp(-v.x * 10, -15, 15)) : Quaternion.Euler(0, yaw * .6f, 0);
        }
    }
}
