using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Where the real floor is, and the top of a table somebody sits at. The headset itself measures (Headset.Ray, Quest only); outside of duels a few rays a frame go where the player looks. Nobody has to do anything for it,
    /// and as long as nothing certain was seen everything stays as the system says.
    /// </summary>
    public class Ground
    {
        /// <summary>A table: the middle of its top, its direction, how wide (x) and deep (z) it is.</summary>
        public class Slab { public Vector3 mid; public float yaw, wide, deep; public Quaternion Turn => Quaternion.Euler(0, yaw, 0); }
        struct Spot { public Vector3 p; public float at; }
        const float Fresh = 20, Step = .05f, Every = .4f, Far = 4.5f; const int PerFrame = 3;
        readonly Rig rig; readonly List<Spot> spots = new List<Spot>(); readonly System.Random rnd = new System.Random(); float next, guess = 99, lostFor; int seenSo; bool was; Slab maybe;
        public Ground(Rig rig) { this.rig = rig; }
        /// <summary>The floor was really measured since the system last moved it.</summary>
        public bool Sure { get; private set; }
        public Slab Table { get; private set; }
        /// <summary>The floor was put right by so many metres.</summary>
        public Action<float> Moved; public Action<string> Log;

        /// <summary>Where the two lined up. From then on only what lies close to it counts as the floor: they walk apart afterwards, and a ditch, a kerb or a dyke on the way must not lift or sink the field for both.</summary>
        public Vector3? Around; const float Close = 2.5f;

        /// <summary>The system has looked for the floor anew: nothing seen so far counts any more.</summary>
        public void Forget() { spots.Clear(); Sure = false; Table = maybe = null; guess = 99; }
        /// <summary>The floor went to another height for some other reason: what was seen goes along.</summary>
        public void Shift(float down) { for (int i = 0; i < spots.Count; i++) { var s = spots[i]; s.p.y -= down; spots[i] = s; } if (Table != null) Table.mid.y -= down; if (maybe != null) maybe.mid.y -= down; guess = 99; }

        public void Tick(bool on)
        {
            if (!on || !Headset.Now.Senses) { was = false; return; } if (!was) { was = true; spots.Clear(); guess = 99; next = Clock.Now + Every; }
            var c = rig.Cam.transform; float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            for (int i = 0; i < PerFrame; i++) { var d = (c.rotation * new Vector3(R(-.8f, .8f), R(-1, .4f), 1)).normalized; if (d.y < -.12f && Headset.Now.Ray(new Ray(c.position, d), Far, out var hit)) spots.Add(new Spot { p = hit, at = Clock.Now }); }
            if (Clock.Now < next) return; next = Clock.Now + Every; spots.RemoveAll(s => Clock.Now - s.at > Fresh); Floor(c.position); Look_(c.position, c.forward);
        }

        // ------------------------------------------------------------------ the floor
        void Floor(Vector3 eye)
        {
            var l = new List<Vector3>(spots.Count); foreach (var s in spots) if (Around is not Vector3 m || new Vector2(s.p.x - m.x, s.p.z - m.z).sqrMagnitude < Close * Close) l.Add(s.p); float? at = FloorOf(l, eye.y); if (at == null) { guess = 99; return; }
            bool same = Mathf.Abs(at.Value - guess) < .02f; guess = at.Value; seenSo = same ? seenSo + 1 : 0; if (!same || Sure && Mathf.Abs(guess) > .05f && seenSo < 5) return;      // a floor that was already right does not move for one hasty look
            if (Mathf.Abs(guess) < .02f) { Sure = true; return; }      // twice the same
            float down = guess; rig.Level(down); Shift(down); Sure = true; Log?.Invoke($"Boden gemessen: um {down * 100:0} cm berichtigt, insgesamt {Rig.Floor * 100:0} cm"); Moved?.Invoke(down);
        }
        /// <summary>The lowest height at which much is level: a floor lies under everything else. What is seen near the height of the eyes is furniture. null = not enough seen.</summary>
        public static float? FloorOf(List<Vector3> seen, float eye)
        {
            const float bin = .01f; const int n = 300; var h = new int[n]; float top = Mathf.Max(eye - .95f, .12f), low = top - n * bin; foreach (var p in seen) { int k = (int)((p.y - low) / bin); if (p.y >= low && k >= 0 && k < n) h[k]++; }
            int Near(int k) { int s = 0; for (int i = Mathf.Max(0, k - 2); i <= Mathf.Min(n - 1, k + 2); i++) s += h[i]; return s; }
            int most = 0; for (int k = 0; k < n; k++) most = Mathf.Max(most, Near(k)); if (most < 60) return null; int need = Mathf.Max(60, most / 5);
            for (int k = 0; k < n; k++)
            {
                if (Near(k) < need) continue; int best = k; for (int i = k; i < Mathf.Min(n, k + 6); i++) if (Near(i) > Near(best)) best = i;
                float mid = low + (best + .5f) * bin, sum = 0; int m = 0; foreach (var p in seen) if (Mathf.Abs(p.y - mid) < .03f) { sum += p.y; m++; } float y = sum / m;
                return y > .12f && m < 250 ? (float?)null : y;      // higher than the system thinks: could be a bed or a step, that needs far more to be believed
            }
            return null;
        }

        // ------------------------------------------------------------------ the table
        void Look_(Vector3 eye, Vector3 front)
        {
            // only for somebody who sits: who stands plays on the floor as ever
            Slab t = null; if (Sure && eye.y < (Table != null ? 1.45f : 1.35f)) { var l = new List<Vector3>(spots.Count); foreach (var s in spots) l.Add(s.p); t = TableOf(l, eye, front, Table != null); }
            if (t == null) { maybe = null; if (Table != null && (lostFor += Every) > 4) Table = null; return; }
            lostFor = 0; if (Table != null) { if (Vector3.Distance(Table.mid, t.mid) > .06f || Mathf.Abs(Table.wide - t.wide) > .08f || Mathf.Abs(Table.deep - t.deep) > .08f) Table = t; return; }
            if (maybe != null && Vector3.Distance(maybe.mid, t.mid) < .15f) { Table = t; Log?.Invoke($"Tisch gemessen: {t.wide:0.00} x {t.deep:0.00} m, {t.mid.y:0.00} m hoch"); } maybe = t;
        }
        /// <summary>A level top of the height of a table, large enough for a field, right in front of the player. held: it was one already, then a glance to the side does not take it away.</summary>
        public static Slab TableOf(List<Vector3> seen, Vector3 eye, Vector3 front, bool held = false)
        {
            const float bin = .01f; const int n = 36; const float low = .64f;      /* tables are 70 to 78 cm high; a bed with its blanket and a sofa lie below that */ var h = new int[n]; var near = new List<Vector3>();
            foreach (var p in seen) { if (p.y < low || p.y >= low + n * bin || p.y > eye.y - .2f || new Vector2(p.x - eye.x, p.z - eye.z).magnitude > 2.4f) continue; near.Add(p); h[Mathf.Min(n - 1, (int)((p.y - low) / bin))]++; }
            int best = -1, most = 79; for (int k = 0; k < n; k++) { int s = 0; for (int i = Mathf.Max(0, k - 2); i <= Mathf.Min(n - 1, k + 2); i++) s += h[i]; if (s > most) { most = s; best = k; } } if (best < 0) return null;
            float y = low + (best + .5f) * bin, sum = 0; int m = 0;
            // a blanket, a sofa, a bed: soft and wavy, much lies a little above or below. A table top is one plane with little close to it
            int flat = 0, about = 0; foreach (var p in seen) { if (new Vector2(p.x - eye.x, p.z - eye.z).magnitude > 2.4f) continue; float d = Mathf.Abs(p.y - y); if (d < .03f) flat++; else if (d < .15f) about++; } if (about > flat * .6f) return null; var cells = new HashSet<Vector2Int>(); foreach (var p in near) if (Mathf.Abs(p.y - y) < .03f) { sum += p.y; m++; cells.Add(new Vector2Int(Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.z / Step))); } y = sum / m;
            // one piece: from the seen place nearest to the player on
            var me = new Vector2(eye.x, eye.z); Vector2 At(Vector2Int c) => new Vector2(c.x, c.y) * Step; Vector2Int first = default; float least = 99; foreach (var c in cells) { float d = (At(c) - me).magnitude; if (d < least) { least = d; first = c; } }
            var one = new List<Vector2>(); var todo = new Queue<Vector2Int>(); todo.Enqueue(first); cells.Remove(first);
            while (todo.Count > 0) { var c = todo.Dequeue(); one.Add(At(c)); for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++) { var o = new Vector2Int(c.x + x, c.y + z); if (cells.Remove(o)) todo.Enqueue(o); } }
            if (one.Count < 60) return null;
            // the smallest rectangle around it; a few stray places at the rim do not count
            Slab got = null; float small = 1e9f; var u = new float[one.Count]; var v = new float[one.Count]; int cut = one.Count / 50;
            for (int a = 0; a < 90; a += 3)
            {
                float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad); for (int i = 0; i < one.Count; i++) { u[i] = one[i].x * c - one[i].y * s; v[i] = one[i].x * s + one[i].y * c; } Array.Sort(u); Array.Sort(v);
                float u0 = u[cut], u1 = u[u.Length - 1 - cut], v0 = v[cut], v1 = v[v.Length - 1 - cut], w = u1 - u0 + Step, d = v1 - v0 + Step; if (w * d >= small) continue; small = w * d; float um = (u0 + u1) / 2, vm = (v0 + v1) / 2;
                got = new Slab { mid = new Vector3(um * c + vm * s, y, -um * s + vm * c), yaw = a, wide = w, deep = d };
            }
            if (Mathf.Min(got.wide, got.deep) < .5f || one.Count * Step * Step < small * .4f) return null;
            if (Within(got, eye) > .2f || small > 3.2f) return null;      // who lies in the middle of it is in bed
            var to = got.mid - eye; to.y = 0; front.y = 0; if (Off(got, eye) > (held ? .9f : .6f) || !held && Vector3.Dot(to, front) <= 0) return null; return got;
        }
        /// <summary>How far somebody is over it, counted from the nearest edge, 0 beside it.</summary>
        public static float Within(Slab t, Vector3 p) { var l = Quaternion.Inverse(t.Turn) * (p - t.mid); return Mathf.Max(0, Mathf.Min(t.wide / 2 - Mathf.Abs(l.x), t.deep / 2 - Mathf.Abs(l.z))); }
        /// <summary>Metres from somebody to the edge of the table, 0 above it.</summary>
        public static float Off(Slab t, Vector3 p) { var l = Quaternion.Inverse(t.Turn) * (p - t.mid); return new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - t.wide / 2), Mathf.Max(0, Mathf.Abs(l.z) - t.deep / 2)).magnitude; }

        /// <summary>The field on a table: along the edge that fits best to the way between the players, as large as the top and the way allow, and never over the edge. null = it would be too small.</summary>
        public static (Pose, float)? Lay(Slab t, Vector3 me, Vector3 other, bool middle)
        {
            var way = other - me; way.y = 0; if (way.sqrMagnitude < .01f) return null; float turn = Mathf.Round(Mathf.DeltaAngle(t.yaw, Quaternion.LookRotation(way).eulerAngles.y) / 90) * 90; bool cross = Mathf.Abs(Mathf.Abs(turn) - 90) < 1; float wide = cross ? t.deep : t.wide, deep = cross ? t.wide : t.deep;
            float unit = Mathf.Min(deep / 2.3f, wide / 3.2f, way.magnitude * FieldView.Share, .6f); if (unit < .15f) return null; var q = Quaternion.Euler(0, t.yaw + turn, 0);
            var want = Quaternion.Inverse(q) * ((middle ? (me + other) / 2 : me) - t.mid); float x = wide / 2 - 1.6f * unit, z = deep / 2 - 1.15f * unit; return (new Pose(t.mid + q * new Vector3(Mathf.Clamp(want.x, -x, x), 0, Mathf.Clamp(want.z, -z, z)), q), unit);
        }
        /// <summary>Where the opponent of the computer stands: behind the table, and never right in front of the player: so close it looks like a giant.</summary>
        const float Apart = 2.8f; public static Vector3 Across(Slab t, Vector3 me, Vector3 front)
        {
            float turn = Mathf.Round(Mathf.DeltaAngle(t.yaw, Quaternion.LookRotation(new Vector3(front.x, 0, front.z)).eulerAngles.y) / 90) * 90; var q = Quaternion.Euler(0, t.yaw + turn, 0); bool cross = Mathf.Abs(Mathf.Abs(turn) - 90) < 1; float wide = cross ? t.deep : t.wide, deep = cross ? t.wide : t.deep;
            float x = (Quaternion.Inverse(q) * (me - t.mid)).x; var p = t.mid + q * new Vector3(Mathf.Clamp(x, -wide / 2, wide / 2), 0, deep / 2 + .55f); p.y = 0; var way = p - me; way.y = 0; if (way.magnitude < Apart) p += q * Vector3.forward * (Apart - way.magnitude); return p;
        }
    }
}
