using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Lays two rooms on top of each other: both headsets have seen the same points, each in its own room. Up is the same for both (gravity),
    /// so what is missing is one turn and one shift.
    /// </summary>
    public static class Overlay
    {
        /// <summary>From the room of b to the room of a. y of the shift is only how far the two floors disagree.</summary>
        public struct Fit
        {
            public bool ok; public float yaw, rms, spread; public Vector3 shift;
            public Quaternion Turn => Quaternion.Euler(0, yaw, 0);
            public Pose ToA(Pose b) { var p = Turn * b.position + shift; p.y = b.position.y; return new Pose(p, Turn * b.rotation); }
            public Pose ToB(Pose a) { var i = Quaternion.Inverse(Turn); var p = i * (a.position - shift); p.y = a.position.y; return new Pose(p, i * a.rotation); }
        }

        /// <summary>Best turn and shift over all pairs. Pairs that do not fit the others (a fist slipped, a controller was out of sight) are left out.</summary>
        public static Fit Solve(List<(Vector3 a, Vector3 b)> pairs)
        {
            var use = pairs; var f = Once(use);
            for (int round = 0; round < 3 && f.ok; round++)
            {
                float limit = Mathf.Max(.012f, f.rms * 2.2f); var turn = f.Turn; var shift = f.shift; var left = pairs.FindAll(p => Off(p, turn, shift) < limit);
                if (left.Count == use.Count || left.Count < pairs.Count * .6f || left.Count < 2) break; use = left; f = Once(use);
            }
            return f;
        }
        static float Off((Vector3 a, Vector3 b) p, Quaternion turn, Vector3 shift) { var d = p.a - (turn * p.b + shift); d.y = 0; return d.magnitude; }
        static Fit Once(List<(Vector3 a, Vector3 b)> pairs)
        {
            var f = new Fit(); if (pairs.Count < 2) return f; Vector3 ma = Vector3.zero, mb = Vector3.zero; foreach (var (a, b) in pairs) { ma += a; mb += b; } ma /= pairs.Count; mb /= pairs.Count;
            float c = 0, s = 0, wide = 0; foreach (var (a, b) in pairs) { Vector3 p = a - ma, q = b - mb; c += p.x * q.x + p.z * q.z; s += p.x * q.z - p.z * q.x; wide += p.x * p.x + p.z * p.z; }
            f.spread = Mathf.Sqrt(wide / pairs.Count); if (f.spread < .05f || c * c + s * s < 1e-8f) return f; f.yaw = Mathf.Atan2(s, c) * Mathf.Rad2Deg; f.shift = ma - f.Turn * mb;
            float e = 0; var turn = f.Turn; foreach (var p in pairs) { float d = Off(p, turn, f.shift); e += d * d; } f.rms = Mathf.Sqrt(e / pairs.Count); f.ok = true; return f;
        }
    }

    /// <summary>
    /// The host's side of "fist against fist": the own fists over time and those of the guest, whose clock runs differently and whose messages arrive late.
    /// The right fist of one player rests on the left fist of the other, so every moment gives two common points. The triggers may be held long before:
    /// the room is set when all four fists are quiet for a moment and it can be true - as wide and as high here as there, the two came towards each other,
    /// and nobody would have walked through the other. Walking away with the triggers still held changes nothing any more.
    /// Every new try starts from nothing; only within one touch a more exact answer replaces a worse one.
    /// </summary>
    public class FistTrack
    {
        public const float Rest = .32f, Calm = .05f, Wide = .15f, High = .15f, Floor = 3, Worst = .05f, Came = .12f, Past = 8f, Long = 1.2f;
        struct Two { public float t, at; public Vector3 l, r; }
        float off; readonly List<Two> mine = new List<Two>(), theirs = new List<Two>(); float next, best = 99, pulled = -1, restFrom = -1, wrongFor; bool parted; Overlay.Fit kept;
        /// <summary>All four fists are held, quiet, and can be on each other.</summary>
        public bool Touching { get; private set; }
        /// <summary>The room has been set since the triggers were pulled.</summary>
        public bool Set { get; private set; }
        /// <summary>What is still missing, for the players to read: hold still, or fists level and right opposite each other.</summary>
        public enum Need : byte { None, Still, Even } public Need Why { get; private set; }
        /// <summary>For the log: how wide the fists of both are apart, and what does not fit.</summary>
        public string Told { get; private set; } = "";
        /// <summary>How much higher the same point is here than in the room of the other one.</summary>
        public float Floors { get; private set; }
        public void Clear() { mine.Clear(); theirs.Clear(); Release(); }
        /// <summary>Somebody let go: the next touch sets the room anew.</summary>
        void Release() { Again(); pulled = -1; }
        void Again() { Touching = Set = parted = false; best = 99; next = wrongFor = 0; restFrom = -1; }

        public void Mine(float now, Vector3 l, Vector3 r) { mine.Add(new Two { t = now, l = l, r = r }); if (mine[0].t < now - Past - 1) mine.RemoveRange(0, mine.Count / 5); }
        /// <summary>A message of the guest: their clock, their fists. closed: all four fists are held up and closed. True when there is a new and better answer.</summary>
        public bool Theirs(float now, float clock, Vector3 l, Vector3 r, bool closed, out Overlay.Fit fit)
        {
            fit = default; if (mine.Count == 0 || now - mine[mine.Count - 1].t > .3f) { theirs.Clear(); Release(); return false; }
            theirs.Add(new Two { t = clock, at = now, l = l, r = r }); if (theirs[0].at < now - Past - .5f) theirs.RemoveAll(x => x.at < now - Past);
            if (!closed) { Release(); return false; } if (pulled < 0) pulled = now;
            var m = mine[mine.Count - 1];
            if (Set)
            {
                // apart again: this touch is over. Through each other: they had only stopped on the way, the answer was wrong
                float gap = Gap(kept, m, theirs[theirs.Count - 1]); if (gap > .15f) parted = true; wrongFor = gap < -.15f ? wrongFor + .025f : 0; if (wrongFor > .15f) Again(); else if (parted) { Touching = false; return false; }
            }
            Why = Need.None; Floors = (m.l.y + m.r.y - l.y - r.y) / 2; float a = Flat(m.l - m.r), b = Flat(l - r); bool fits = a > .1f && Mathf.Abs(a - b) < Wide && Mathf.Abs(m.l.y - r.y - (m.r.y - l.y)) < High && Mathf.Abs(m.l.y + m.r.y - l.y - r.y) < Floor * 2; Told = $"Breite {a * 100:0} und {b * 100:0} cm, schief {(m.l.y - r.y - (m.r.y - l.y)) * 100:0} cm, Fehler {off * 100:0.0} cm";
            float stir = fits ? Mathf.Max(Stir(mine, now - Rest, x => x.t), Stir(theirs, now - Rest, x => x.at)) : 99; if (stir > Calm) { Why = fits ? Need.Still : Need.Even; Touching = false; restFrom = -1; return false; }
            if (restFrom < 0) restFrom = now; if (now < next) return false; next = now + .08f; var f = Solve(now - Rest, out float late); off = f.rms; if (!f.ok || !Can(f, now, late)) { Why = f.ok ? Need.Still : Need.Even; Touching = false; return false; }
            Touching = true; float worth = f.rms + stir * .3f + .003f / Mathf.Max(.1f, f.spread); if (worth > best * .85f) return false; best = worth; Set = true; kept = f; fit = f; return true;
        }
        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        /// <summary>How far the fists moved in this time; 99 when there is too little to say.</summary>
        static float Stir(List<Two> l, float from, System.Func<Two, float> when)
        {
            int k = l.Count; while (k > 0 && when(l[k - 1]) >= from) k--; int n = l.Count - k; if (k == 0 || n < 5) return 99; Vector3 a = Vector3.zero, b = Vector3.zero; for (int i = k; i < l.Count; i++) { a += l[i].l; b += l[i].r; } a /= n; b /= n;
            float far = 0; for (int i = k; i < l.Count; i++) far = Mathf.Max(far, (l[i].l - a).magnitude, (l[i].r - b).magnitude); return far;
        }
        /// <summary>Seen from the host: how far the guest's fists are in front of the own ones; below zero they would be behind them.</summary>
        static float Gap(Overlay.Fit f, Two m, Two g) { var side = m.r - m.l; side.y = 0; var ahead = Vector3.Cross(side.normalized, Vector3.up); return Vector3.Dot(ahead, f.Turn * ((g.l + g.r) / 2) + f.shift - (m.l + m.r) / 2); }
        /// <summary>If the rooms lay like this: did the two come towards each other just before, and never through each other? Fists that already rested on each other count when the triggers are pulled then, or when all four stay quiet for long enough.</summary>
        bool Can(Overlay.Fit f, float now, float late)
        {
            float far = 0, deep = 0, early = Early(); var ahead = Vector3.Cross((mine[mine.Count - 1].r - mine[mine.Count - 1].l).normalized, Vector3.up); ahead.y = 0;
            for (int i = 0; i < theirs.Count; i += 2) { var x = theirs[i]; if (x.at < now - Past || !At(x.t + early - late, out var l, out var r)) continue; float gap = Vector3.Dot(ahead, f.Turn * ((x.l + x.r) / 2) + f.shift - (l + r) / 2); far = Mathf.Max(far, gap); if (x.at > now - 1.2f) deep = Mathf.Min(deep, gap); }
            return deep > -.12f && (far > Came || pulled > restFrom - Rest - .15f || now - restFrom > Long);
        }
        float Early() { float e = float.MaxValue; foreach (var x in theirs) e = Mathf.Min(e, x.at - x.t); return e; }

        /// <summary>Tries out how late the messages were: with the right delay both movements fit best.</summary>
        Overlay.Fit Solve(float from, out float delay)
        {
            var good = new Overlay.Fit(); delay = .03f; float early = Early(), cost = float.MaxValue;
            for (int k = 0; k <= 14; k++)
            {
                float late = k * .01f; var pairs = new List<(Vector3, Vector3)>(); foreach (var x in theirs) if (x.at >= from && At(x.t + early - late, out var l, out var r)) { pairs.Add((l, x.r)); pairs.Add((r, x.l)); }
                if (pairs.Count < 10) continue; var f = Overlay.Solve(pairs); float c = f.rms + Mathf.Abs(late - .03f) * .004f; if (f.ok && c < cost) { cost = c; good = f; delay = late; }
            }
            if (good.rms > Worst) good.ok = false; return good;
        }
        int seek;
        bool At(float t, out Vector3 l, out Vector3 r)
        {
            l = r = Vector3.zero; if (mine.Count < 2 || t < mine[0].t || t > mine[mine.Count - 1].t) return false; if (seek >= mine.Count - 1 || mine[seek].t > t) seek = 0; while (seek < mine.Count - 2 && mine[seek + 1].t < t) seek++;
            Two a = mine[seek], b = mine[seek + 1]; if (b.t - a.t > .25f) return false; float k = Mathf.InverseLerp(a.t, b.t, t); l = Vector3.Lerp(a.l, b.l, k); r = Vector3.Lerp(a.r, b.r, k); return true;
        }
    }

    /// <summary>
    /// When four hands meet, the cameras easily lose one of them or take the friend's hand for the own one. For a moment the last good place counts on;
    /// as long as the other hand is still seen, the lost one goes along with it.
    /// </summary>
    public class FistHold
    {
        const float Keep = 1.3f, Open = .25f, Leap = .1f, Trust = .35f; public readonly Rig.FistState[] now = new Rig.FistState[2];
        readonly Vector3[] speed = new Vector3[2], odd = new Vector3[2]; readonly float[] gone = new float[2], loose = new float[2], oddFor = new float[2];
        public void Tick(Rig.FistState[] raw, float dt)
        {
            if (dt <= 0) return; var was = new[] { now[0], now[1] }; var good = new bool[2]; for (int i = 0; i < 2; i++)
            {
                var f = raw[i]; good[i] = f.seen; if (!f.seen) continue;
                // a leap no arm makes: another hand was taken for this one. It is only believed when it stays there
                if (was[i].seen && Vector3.Distance(f.at, was[i].at) > Leap + 5 * dt + Mathf.Min(.25f, gone[i])) { oddFor[i] = Vector3.Distance(f.at, odd[i]) < Leap ? oddFor[i] + dt : 0; odd[i] = f.at; good[i] = oddFor[i] > Trust; } if (good[i]) oddFor[i] = 0;
            }
            for (int i = 0; i < 2; i++)
            {
                if (good[i])
                {
                    var f = raw[i]; if (was[i].seen && gone[i] <= 0) speed[i] = Vector3.Lerp(speed[i], (f.at - was[i].at) / dt, .3f); else speed[i] = Vector3.zero; gone[i] = 0; loose[i] = f.closed ? 0 : loose[i] + dt; if (!f.closed && was[i].closed && loose[i] < Open) f.closed = true; now[i] = f; continue;
                }
                if (!was[i].seen) continue; gone[i] += dt; int o = 1 - i; if (gone[i] > Keep) { now[i].seen = now[i].closed = false; continue; } now[i].at = was[i].at + (good[o] && was[o].seen ? raw[o].at - was[o].at : speed[i] * dt * Mathf.Clamp01(1 - gone[i] / .12f));
            }
        }
        public void Clear() { now[0] = now[1] = default; gone[0] = gone[1] = 0; }
    }
}
