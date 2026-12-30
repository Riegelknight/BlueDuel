using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Both rooms become one. Bluetooth is connected first, then the two players walk up to each other and put fist against fist (both hands). The triggers
    /// may be held on the way; the room is set when all four fists rest on each other for a moment. Letting go and doing it again sets it anew, at any time before the duel. Only when that does not work:
    /// both set the same two points in the room with the controllers, one after the other or both at once. Blue is set by the right controller of the host and the left one of the guest,
    /// red by the other two: the same hands that meet at the fist bump. Every point can be set again until the own place is confirmed.
    /// The two headsets may disagree by more than half a metre about where the floor is. Both ways find that out too and put it right (Rig.Level).
    /// The host does the sums and tells the guest the result, so both always have the same answer.
    /// </summary>
    public class Meet
    {
        public enum Way : byte { Fists, Spots }
        enum Kind : byte { Hands, State, Place, Open, Spots, Floor, Table, Shut, Wish }
        const float PerSecond = 40;
        readonly Game game; readonly FistTrack track = new FistTrack(); readonly FistHold fists = new FistHold(); public Way way { get; private set; }
        float nextSend, nextState, missFor, closedFor; bool touching, set, foeClosed; FistTrack.Need need; string why = ""; bool foeSure; float foeAt = -9, foeEye, foeTall, nextNote;
        /// <summary>0 = the blue point, 1 = the red one.</summary>
        Vector3?[] spots = new Vector3?[2], foeSpots = new Vector3?[2]; Pose foeFrame = Pose.identity; bool foeAligned;
        public Meet(Game g) { game = g; }

        static byte[] Make(Kind k, Action<BinaryWriter> body) => Proto.Make(Msg.Meet, w => { w.Write((byte)k); body(w); });
        static void V(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static void F(BinaryWriter w, Pose p) { w.Write(p.position.x); w.Write(p.position.z); w.Write(p.rotation.eulerAngles.y); }
        static Pose F(BinaryReader r) { var v = new Vector3(r.ReadSingle(), 0, r.ReadSingle()); return new Pose(v, Quaternion.Euler(0, r.ReadSingle(), 0)); }
        public static byte[] Hands(float clock, bool closed, Vector3 l, Vector3 r, bool aligned, Pose frame, float eye = 1.65f, bool sure = false) => Make(Kind.Hands, w => { w.Write(clock); w.Write(eye); w.Write(sure); w.Write(closed); V(w, l); V(w, r); w.Write(aligned); F(w, frame); });
        public static byte[] Marks(Vector3? blue, Vector3? red, float eye = 1.65f, bool sure = false) => Make(Kind.Spots, w => { foreach (var p in new[] { blue, red }) { w.Write(p.HasValue); V(w, p ?? Vector3.zero); } w.Write(eye); w.Write(sure); });

        /// <summary>During a duel the room stays as it is. Only somebody whose app has started anew in the middle of it has to find into it again.</summary>
        bool Fixed => game.InDuel && game.SamePoint && !again; bool again;
        /// <summary>In the middle of a duel, because the field stands wrong (options): one player asks for it, and only when the other one has asked as well the page for the fist bump opens for both. Asking once more takes it back. Whoever closes the page leaves everything as it was.</summary>
        public void Again() { if (!game.InDuel || !game.Online || game.Rival != null || again) return; Wants = !Wants; game.link.Send(Wish(Wants)); Agreed(); }
        /// <summary>This player waits for the other one to agree; the other one waits for this one.</summary>
        public bool Wants { get; private set; } public bool FoeWants { get; private set; }
        /// <summary>Both are lining up anew in the middle of the duel: whatever hangs on the common room and belongs to the other one stays away until it is right again.</summary>
        public bool Anew => again;
        public static byte[] Wish(bool on) => Make(Kind.Wish, x => x.Write(on));
        void Agreed() { if (!Wants || !FoeWants) return; Forget(); way = Way.Fists; Reset(); again = true; game.ride.GetOff(); game.link.Log("Beide wollen neu ausrichten"); Go(); game.link.Log($"Ausrichtseite offen: {game.menu.Page}"); }
        /// <summary>Nobody waits for anybody any more: it has begun, or the connection or the duel is a new one.</summary>
        public void Forget() { Wants = FoeWants = false; }
        void Closes() { if (!again || game.menu.Page == Page.Align) return; again = false; game.link.Log($"Neu ausrichten hier geschlossen, Seite {game.menu.Page}"); game.link.Send(Make(Kind.Shut, x => { })); }
        /// <summary>This player wants to line up (again): the page opens for both.</summary>
        public void Open(Way w) { if (Fixed || game.InDuel && w == Way.Spots) return; game.SetReady(false); way = w; Reset(); game.link.Send(Make(Kind.Open, x => { x.Write((byte)w); })); Go(); }
        /// <summary>The page opens by itself: just connected, or the common room was lost.</summary>
        public void Begin() { way = Way.Fists; Reset(); Go(); }
        void Go() => game.menu.Show(game.InDuel ? Page.Align : Page.Room);
        /// <summary>A point is set or fists are held: something is being measured.</summary>
        public bool Begun => spots[0].HasValue || spots[1].HasValue || touching || Closed;
        /// <summary>This headset counts the room from another point now: own points and fists from before are worth nothing. The other player keeps theirs and sees that the ones here are missing.</summary>
        public void Slipped() { track.Clear(); fists.Clear(); touching = set = false; missFor = 0; tall = 0; if (!spots[0].HasValue && !spots[1].HasValue) return; spots = new Vector3?[2]; if (Points) game.link.Send(Marks(null, null, tall, false)); }
        public void Reset() { track.Clear(); spots = new Vector3?[2]; foeSpots = new Vector3?[2]; touching = set = foeClosed = false; missFor = 0; }

        // ------------------------------------------------------------------ messages
        public void Received(BinaryReader r)
        {
            switch ((Kind)r.ReadByte())
            {
                case Kind.Hands:
                {
                    float clock = r.ReadSingle(); foeEye = r.ReadSingle(); foeSure = r.ReadBoolean(); foeClosed = r.ReadBoolean(); Vector3 l = V(r), h = V(r); foeAligned = r.ReadBoolean(); foeFrame = F(r); foeAt = Clock.Now;
                    if (!game.link.Host || !Active) break; bool was = track.Set; if (track.Theirs(Clock.Now, clock, l, h, foeClosed && Ready, out var fit)) Finish(fit, was); break;
                }
                case Kind.Floor: { float down = r.ReadSingle(); if (!game.InDuel && !game.ground.Sure && !game.ride.Here) { game.rig.Level(down); game.ground.Shift(down); track.Clear(); tall -= down; game.link.Log($"Boden vom Mitspieler gemessen: um {down * 100:0} cm berichtigt, insgesamt {Rig.Floor * 100:0} cm"); } break; }
                case Kind.Table: { bool on = r.ReadBoolean(); var p = V(r); float yaw = r.ReadSingle(), wide = r.ReadSingle(), deep = r.ReadSingle(); foeTable = on ? new Ground.Slab { mid = p, yaw = yaw, wide = wide, deep = deep } : null; break; }
                case Kind.State: touching = r.ReadBoolean(); set = r.ReadBoolean(); foeClosed = r.ReadBoolean(); need = (FistTrack.Need)r.ReadByte(); foeAt = Clock.Now; break;
                case Kind.Place: { var f = F(r); bool better = r.ReadBoolean(); string code = r.ReadString(); float down = r.ReadSingle(); Done(f, code, better, down, r.ReadBoolean()); break; }
                case Kind.Open: { var w = (Way)r.ReadByte(); if (Fixed || game.InDuel && w == Way.Spots) break; if (w != way) { game.SetReady(false); way = w; Reset(); } if (game.menu.Page != (game.InDuel ? Page.Align : Page.Room)) Go(); break; }      // the same way already: what was set stays
                case Kind.Wish:
                {
                    bool on = r.ReadBoolean(); if (!game.InDuel || game.Rival != null) break; if (!on && again) { again = false; if (game.menu.Page == Page.Align) game.menu.Show(Page.Closed); break; }      // taken back in the same moment in which it began here
                    FoeWants = on; if (on) { Sfx.Play("tap"); game.rig.Buzz(.3f); } Agreed(); if (game.menu.Page == Page.Settings) game.menu.Show(Page.Settings); break;
                }
                case Kind.Shut: if (again) { game.link.Log("Neu ausrichten vom Mitspieler geschlossen"); again = false; if (game.menu.Page == Page.Align) game.menu.Show(Page.Closed); } break;
                case Kind.Spots: { Vector3? P() { bool on = r.ReadBoolean(); var v = V(r); return on ? v : (Vector3?)null; } var a = P(); var b = P(); foeTall = r.ReadSingle(); foeSure = r.ReadBoolean(); if (!Points) break; Sfx.Play("tap"); game.rig.Buzz(.3f); foeSpots = new[] { a, b }; Compare(); break; }
            }
        }

        // ------------------------------------------------------------------ what a headset has measured (Ground)
        Ground.Slab foeTable, told; bool tells;
        /// <summary>The own floor was measured and put right. The other headset stands on the same one: if it cannot measure, it goes along.</summary>
        public void Floored(float down) { track.Clear(); tall -= down; if (game.SamePoint && game.Rival == null) game.link.Send(Make(Kind.Floor, w => w.Write(down))); }
        /// <summary>While fists touch or points lie there the floor keeps still.</summary>
        public bool Busy => game.Rival == null && (touching || foeClosed || spots[0].HasValue || spots[1].HasValue);
        /// <summary>The table both sit at, here in this room: what the host sees counts, otherwise what the guest sees. null = there is none.</summary>
        public Ground.Slab Table
        {
            get
            {
                Ground.Slab a = game.ground.Table, b = null; if (foeTable != null) { var p = SharedSpace.ToWorld(new Pose(foeTable.mid, foeTable.Turn)); b = new Ground.Slab { mid = p.position, yaw = p.rotation.eulerAngles.y, wide = foeTable.wide, deep = foeTable.deep }; }
                foreach (var t in game.link.Host ? new[] { a, b } : new[] { b, a }) if (t != null && Ground.Off(t, game.rig.Stand) < .9f && Ground.Off(t, game.Foe) < .9f) return t; return null;
            }
        }
        /// <summary>New room, new numbers: the table is told once more.</summary>
        public void Retell() { tells = true; foeTable = null; }
        void TellTable()
        {
            var t = game.ground.Table; if (!game.SamePoint || game.InDuel || t == told && !tells) return; told = t; tells = false; var p = t == null ? Pose.identity : SharedSpace.ToShared(new Pose(t.mid, t.Turn));
            game.link.Send(Make(Kind.Table, w => { w.Write(t != null); V(w, p.position); w.Write(p.rotation.eulerAngles.y); w.Write(t?.wide ?? 0); w.Write(t?.deep ?? 0); }));
        }

        // ------------------------------------------------------------------ the sums, host only
        /// <summary>better: the same pull of the triggers gave a more exact answer, that happens silently.</summary>
        void Finish(Overlay.Fit f, bool better)
        {
            Pose mine, foe; Vector3 l = Fist(0), r = Fist(1); float down = 0, foeDown = 0; if (way == Way.Spots) PointFloors(f.shift.y, out down, out foeDown); else if (!better) Floors(f.shift.y, game.rig.Cam.transform.position.y, foeEye, out down, out foeDown);
            bool fresh = again && !better && !game.OnTable; if (game.InDuel && SharedSpace.Aligned && !fresh) { mine = SharedSpace.Frame; foe = f.ToB(mine); }      // whoever still knows the arena keeps it: it must not jump in the middle of a duel
            else if (game.InDuel && foeAligned && !fresh) { foe = foeFrame; mine = f.ToA(foe); }
            else
            {
                if (way == Way.Spots && Both(spots)) { l = spots[0].Value; r = spots[1].Value; } var side = r - l; side.y = 0; var mid = (l + r) / 2; mid.y = 0; mine = new Pose(mid, Quaternion.LookRotation(side.sqrMagnitude < .001f ? Vector3.forward : Vector3.Cross(side.normalized, Vector3.up), Vector3.up)); foe = f.ToB(mine);
            }
            game.link.Log($"Ausgerichtet ({way}): Abweichung {f.rms * 100:0.0} cm, Breite {f.spread:0.00} m, Boden {f.shift.y * 100:0} cm anders");
            string code = better ? SharedSpace.Code : Guid.NewGuid().ToString("N").Substring(0, 8); game.link.Send(Make(Kind.Place, w => { F(w, foe); w.Write(better); w.Write(code); w.Write(foeDown); w.Write(fresh); })); if (way == Way.Spots) Lower(foeSpots, foeDown); Done(mine, code, better, down, fresh);
        }
        void Compare()
        {
            missFor = 0; if (!Both(spots) || !Both(foeSpots)) return; float a = Apart(spots), b = Apart(foeSpots), least = Mathf.Min(a, b), high = Mathf.Abs(spots[0].Value.y - spots[1].Value.y - foeSpots[0].Value.y + foeSpots[1].Value.y);
            if (Mathf.Abs(a - b) > Mathf.Clamp(least * .25f, .07f, .2f) || high > .2f) { why = Txt.Of("spot.miss"); missFor = float.PositiveInfinity; Sfx.Play("negate"); return; }      // both read this; the points stay, setting one of them again is enough
            if (game.link.Host) Finish(Overlay.Solve(new List<(Vector3, Vector3)> { (spots[0].Value, foeSpots[0].Value), (spots[1].Value, foeSpots[1].Value) }), false);
        }
        /// <summary>The fists only tell how far the two floors disagree, not whose is right. Who seems to be a giant or a dwarf is wrong; if both could be true they meet half way.</summary>
        void Floors(float higher, float eye, float eyes, out float mine, out float foe)
        {
            Share(higher, game.ground.Sure, foeSure, eye, eyes, out mine, out foe);
        }
        /// <summary>higher: by how much the same real point lies higher in the own room than in the other one. A measured floor beats everything; two measured ones are left alone.</summary>
        public static void Share(float higher, bool sure, bool foeSure, float eye, float eyes, out float mine, out float foe)
        {
            mine = foe = 0; if (Mathf.Abs(higher) < .05f || sure && foeSure) return; bool any = sure || foeSure, me = any ? sure : Fine(eye), you = any ? foeSure : Fine(eyes);
            float k = me == you ? .5f : me ? 0 : 1;
            // a headset that was put on after lying around takes the height of the eyes for the floor: then that one is wrong, even if the other player sits
            if (!any && Mathf.Abs(higher) > .5f) { float a = Odd(eye), b = Odd(eyes); if (Mathf.Abs(a - b) > .1f) k = a > b ? 1 : 0; } mine = higher * k; foe = -higher * (1 - k);
        }
        /// <summary>How far these eyes are from where the eyes of somebody who sits or stands can be.</summary>
        static float Odd(float eye) => Mathf.Max(0, Mathf.Max(.9f - eye, eye - 2));
        static bool Fine(float eye) => eye > 1.35f && eye < 2;
        /// <summary>Both points lie on the floor: then they say for both where it is. Points on a table or in the air only tell how far the two floors disagree.</summary>
        void PointFloors(float higher, out float mine, out float foe)
        {
            if (game.ground.Sure || foeSure) { Floors(higher, tall, foeTall, out mine, out foe); return; }
            float a = (spots[0].Value.y + spots[1].Value.y) / 2, b = (foeSpots[0].Value.y + foeSpots[1].Value.y) / 2; bool me = Fine(tall), you = Fine(foeTall), low = tall - a > 1.3f, foeLow = foeTall - b > 1.3f;
            bool floor = Mathf.Abs(spots[0].Value.y - spots[1].Value.y) < .1f && (me || you ? me && low && Mathf.Abs(a) < .15f || you && foeLow && Mathf.Abs(b) < .15f : low && foeLow); if (floor) { mine = a - .02f; foe = b - .02f; } else Floors(higher, tall, foeTall, out mine, out foe);
        }
        /// <summary>The floor goes to another height, the points go along.</summary>
        static void Lower(Vector3?[] p, float down) { if (Mathf.Abs(down) > .03f) for (int i = 0; i < 2; i++) if (p[i].HasValue) p[i] -= Vector3.up * down; }
        /// <summary>down: how high the real floor lies here.</summary>
        void Done(Pose frame, string code, bool better, float down, bool fresh = false)
        {
            var old = SharedSpace.Frame; SharedSpace.Place(frame, code); if (better) return; if (game.InDuel) { game.ride.Relined(old); if (way == Way.Fists) polish = Clock.Now + 2.5f; } again = false; if (fresh) game.Relaid(); bool fists = way == Way.Fists;
            if (Mathf.Abs(down) > .03f) { game.rig.Level(down); game.ground.Shift(down); tall -= down; } if (!fists) Lower(spots, down); game.link.Log($"Raum steht ({way}), eigener Boden um {down * 100:0} cm berichtigt, insgesamt {Rig.Floor * 100:0} cm");
            Vector3 l = Fist(0) - Vector3.up * down, r = Fist(1) - Vector3.up * down; missFor = 0; set = true; game.rig.BuzzBoth(1, .3f); var gold = Look.Gold * 1.7f; var mid = (l + r) / 2;
            if (fists) { Sfx.Play("bell", mid); Sfx.Play("power", mid); foreach (var p in new[] { l, r }) { Fx.Burst(p, gold, 60, 1.1f, .02f, .04f); Fx.Ring(p, .5f, gold, .5f, game.rig.Cam.transform.position - p); } Fx.Ring(new Vector3(mid.x, .03f, mid.z), 5, gold, 1.4f); Fx.Ring(new Vector3(mid.x, .03f, mid.z), 2.5f, Look.Mint * 1.6f, .9f); }
            else { Sfx.Play("summon"); Fx.Ring(new Vector3(frame.position.x, .03f, frame.position.z), 4, gold, 1.2f); }
            game.Aligned();
        }

        // ------------------------------------------------------------------ two points in the room
        const float Beside = .2f; float tall; readonly Dot[] dots = new Dot[2], tips = new Dot[2]; static readonly Color[] tone = { Look.Hex("#2F86FF"), Look.Hex("#FF3030") };
        /// <summary>A ball of light exactly where a point was set, or on the tip of the controller that sets this colour.</summary>
        class Dot
        {
            Transform ball; float grown; readonly int n; readonly float size; public Dot(int n, float size) { this.n = n; this.size = size; }
            public void Tick(bool on, Vector3 at) { if (!on) { if (ball) UnityEngine.Object.Destroy(ball.gameObject); ball = null; grown = 0; return; } if (!ball) ball = Look.Prim(PrimitiveType.Sphere, null, at, Vector3.zero, tone[n]).transform; grown = Mathf.MoveTowards(grown, 1, Clock.Delta * 5); ball.position = at; ball.localScale = Vector3.one * (size * Mathf.Max(.01f, Fx.Ease(grown))); }
        }
        static bool Both(Vector3?[] p) => p[0].HasValue && p[1].HasValue;
        static float Apart(Vector3?[] p) => Vector3.ProjectOnPlane(p[1].Value - p[0].Value, Vector3.up).magnitude;
        bool Points => way == Way.Spots && game.Online && !game.link.Misfit && game.Rival == null && !game.InDuel;
        /// <summary>The colour of a controller; for the other player it is the other way round, because both stand face to face.</summary>
        int Tone(bool right) => right == game.link.Host ? 0 : 1;
        /// <summary>Each trigger sets the point of its controller, wherever its tip is. That goes on until the own place is confirmed, so both can still correct them while the field already lies there.</summary>
        void PointTick()
        {
            var rig = game.rig; bool seen = Points && !game.Ready && (game.menu.Page == Page.Room || game.menu.Page == Page.Closed), open = seen && game.menu.Page == Page.Room;
            for (int k = 0; k < 2; k++)
            {
                bool beam = k == 1; int n = Tone(beam != Rig.Swapped); var tip = beam ? rig.RightTip : rig.LeftTip; bool on = open && (beam ? rig.RightTracked : rig.LeftTracked); if (on && (beam ? rig.RightPinchDown && PokeButton.Aimed == null : rig.LeftPinchDown)) Mark(n, tip);
                tips[n] ??= new Dot(n, .022f); tips[n].Tick(on, tip); dots[n] ??= new Dot(n, .045f); dots[n].Tick(seen && spots[n].HasValue, spots[n] ?? Vector3.zero);
            }
        }
        void Mark(int n, Vector3 tip)
        {
            var other = spots[1 - n]; if (other.HasValue && Vector3.ProjectOnPlane(tip - other.Value, Vector3.up).magnitude < Beside) { why = Txt.Of("spot.near"); missFor = 5; Sfx.Play("negate"); return; }
            spots[n] = tip; Sfx.Play("place", tip); Fx.Ring(tip, .3f, tone[n] * 1.6f, .5f, game.rig.Cam.transform.position - tip); game.rig.BuzzBoth(.7f, .08f); game.link.Send(Marks(spots[0], spots[1], tall, game.ground.Sure)); Compare();
        }
        /// <summary>What is still missing: both colours for both players, grey as long as they are not set.</summary>
        string PointWords()
        {
            if (game.Ready || Both(spots) && Both(foeSpots)) return ""; string One(Vector3?[] p, int i) => $"<color={(!p[i].HasValue ? "#6B7888" : i == 0 ? "#5AA2FF" : "#FF5A5A")}>{Txt.Of(i == 0 ? "blue" : "red")}</color>"; string Row(string who, Vector3?[] p) => $"{who}: {One(p, 0)} {One(p, 1)}";
            return Txt.Of(Both(spots) ? "spot.wait" : "spot.do") + $"\n<size=75%>{Row(Txt.Of("you"), spots)}     {Row(game.link.PeerName == "" ? Txt.Of("foe") : game.link.PeerName, foeSpots)}</size>";
        }

        // ------------------------------------------------------------------ fists
        /// <summary>Before the duel the fists count until the first one has confirmed their place, unless a panel is open where a trigger means something else. During a duel only when somebody asked for it.</summary>
        bool Active => Polishes || way == Way.Fists && game.Online && !game.link.Misfit && game.Rival == null && !Fixed && !(game.SamePoint && (game.Ready || game.PeerReady)) && (game.InDuel ? game.menu.Page == Page.Align : game.menu.Page == Page.Room || game.menu.Page == Page.Closed);
        /// <summary>In a duel the page closes at the first good answer. For a moment more, while both still hold on, a calmer and more exact one is taken silently.</summary>
        bool Polishes => Clock.Now < polish && way == Way.Fists && game.InDuel && game.Online && game.Rival == null; float polish = -9;
        /// <summary>The point where the fists meet: seen from the player a little in front of the controllers, level with the floor, however they are turned.</summary>
        Vector3 Fist(int i)
        {
            var f = fists.now; Vector3 a = f[0].at, b = f[1].at, side = b - a, me = game.rig.Cam.transform.position; side.y = 0; var out_ = Vector3.Cross(side, Vector3.up); if (side.sqrMagnitude < .0025f) out_ = Vector3.ProjectOnPlane(game.rig.Cam.transform.forward, Vector3.up);
            var mid = (a + b) / 2 - me; if (Vector3.Dot(out_, mid) < 0) out_ = -out_; return f[i].at + out_.normalized * f[i].reach;
        }
        bool Seen => fists.now[0].seen && fists.now[1].seen;
        bool Closed => Seen && fists.now[0].closed && fists.now[1].closed;
        /// <summary>Both are closed and held out in front; hanging arms or hands at the hip mean nothing.</summary>
        bool Ready => Closed && Ahead(0) && Ahead(1);
        bool Ahead(int i) { var d = fists.now[i].at - game.rig.Cam.transform.position; float low = -d.y; d.y = 0; return low > -.2f && low < .8f && d.magnitude > .15f; }
        public void Tick()
        {
            Closes(); tall = Mathf.Max(tall - Clock.Delta * .005f, game.rig.Cam.transform.position.y); if (game.InDuel && way == Way.Spots) { way = Way.Fists; Reset(); } if (missFor > 0) missFor -= Clock.Delta; PointTick(); float now = Clock.Now, dt = Clock.Delta; fists.Tick(game.rig.Fists, dt);
            if (Active)
            {
                bool host = game.link.Host; if (Seen) track.Mine(now, Fist(0), Fist(1)); if (!Ready) { touching = set = false; polish = -9; } if (now - foeAt > .6f) foeClosed = false; closedFor = Ready && foeClosed ? closedFor + dt : 0;
                if (host) { if (now - foeAt > .4f) track.Clear(); touching = track.Touching; set = track.Set; need = track.Why; if (Ready && foeClosed && !set && now > nextNote) { nextNote = now + 2; game.link.Log($"Faeuste: beide halten, es fehlt {need}, Boden {track.Floors * 100:0} cm anders; {track.Told}; Ort bekannt: {game.rig.Placed(0)} {game.rig.Placed(1)} {game.rig.Placed(2)}", false); } if (now >= nextState) { nextState = now + .1f; game.link.Send(Make(Kind.State, w => { w.Write(touching); w.Write(set); w.Write(Ready); w.Write((byte)need); })); } }
                else if (Seen && now >= nextSend) { nextSend = now + 1 / PerSecond; game.link.Send(Hands(now, Ready, Fist(0), Fist(1), SharedSpace.Aligned, SharedSpace.Frame, game.rig.Cam.transform.position.y, game.ground.Sure)); }
                if (touching && !set && now >= buzz) { buzz = now + .06f; game.rig.BuzzBoth(.6f, .05f); }
            }
            else { touching = set = false; track.Clear(); } if (game.Rival == null) TellTable();
            if (game.Rival == null && (game.menu.Page == Page.Room && !game.InDuel || Active && (game.InDuel ? game.menu.Page == Page.Align : Closed))) Draw(dt); else Off();
        }

        // ------------------------------------------------------------------ what the player reads
        string Say()
        {
            if (game.notice != "" && game.notice == Txt.Of("place.near") && game.FarEnough) game.notice = ""; var l = game.link; string warn = game.notice != "" ? $"<size=80%><color=#FFC857>{game.notice}</color></size>\n" : ""; if (missFor > 0) return $"<color=#FF7A59>{why}</color>";
            if (!game.Online) return warn + Txt.Of(l.State == LinkState.Failed && !l.Wanted ? "room.failed" : "room.search") + (l.NeedsLocation && l.Searching > 10 ? $"\n<size=70%><color=#FFC857>{Txt.Of("bt.location")}</color></size>" : "");
            if (l.Misfit) return $"<color=#FF7A59>{Txt.Of("room.version")}</color>";
            if (!game.InDuel && !game.SameGame) return warn + Txt.Of("step.game", l.PeerName, Txt.Format);
            if (way == Way.Spots) return warn + PointWords();
            string s = Closed ? !Ready ? Txt.Of("meet.up") : touching ? Txt.Of("meet.still") : !foeClosed ? Txt.Of("meet.foe") : Txt.Of(need == FistTrack.Need.Even && closedFor > 1.2f ? "meet.touch" : "meet.still") + (closedFor > 8 ? $"\n<size=70%><color=#FFC857>{Txt.Of("meet.else")}</color></size>" : "") : game.SamePoint && !game.InDuel ? "" : Seen ? Txt.Of("meet.go", l.PeerName) : Txt.Of("meet.unseen"); if (set || Closed && game.SamePoint && !foeClosed) s = "";
            return warn + s + (game.InDuel ? $"\n<size=70%><color=#93A3B3>{Txt.Of("meet.back", Settings.Now.leftHanded ? "Y" : "B")}</color></size>" : "");
        }

        // ------------------------------------------------------------------ what it looks like
        float buzz, t, hum; Transform root, toy; TextMeshPro words; readonly Transform[] orb = new Transform[2], doll = new Transform[4]; LineRenderer bolt; static readonly Vector3[] zig = new Vector3[14];
        void Off() { if (!root) return; UnityEngine.Object.Destroy(root.gameObject); root = null; }
        void Draw(float dt)
        {
            var c = game.rig.Cam.transform; var at = Fx.Place(1.25f); t += dt;
            if (!root)
            {
                root = new GameObject("Begegnung").transform; words = Look.Text(root, at, new Vector2(1.25f, .36f), Fx.Small * 1.25f / 1.6f, "", Look.Paper); words.fontStyle = FontStyles.Bold; words.outlineWidth = .16f; words.outlineColor = Color.black; toy = new GameObject("Vorfuehrung").transform; toy.SetParent(words.transform, false); toy.localScale = Vector3.one * 160; toy.localPosition = new Vector3(0, -28, 0);      // text objects are a hundred times smaller inside
                t = 0;
                for (int i = 0; i < 2; i++) orb[i] = Look.Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * .02f, Look.Mint).transform; for (int i = 0; i < 4; i++) doll[i] = Look.Prim(PrimitiveType.Sphere, toy, Vector3.zero, Vector3.one * .03f, i < 2 ? Look.Mint : Look.Coral).transform;
                bolt = new GameObject("Blitz").AddComponent<LineRenderer>(); bolt.transform.SetParent(root, false); bolt.sharedMaterial = Look.Mat(Look.Gold); bolt.positionCount = zig.Length; bolt.enabled = false;
            }
            // the words stay in front of the player, but follow slowly
            var w = words.transform; w.position = Vector3.Distance(w.position, at) > 1.5f ? at : Vector3.Lerp(w.position, at, 1 - Mathf.Exp(-dt * 2.5f)); w.rotation = Quaternion.LookRotation(w.position - c.position);
            string s = Say(); if (words.text != s) words.text = s;
            // a small show of the movement below the words: fists meet, and the triggers are pulled
            bool show = way == Way.Fists && game.Online && !game.link.Misfit && !game.SamePoint && !Closed && missFor <= 0 && (game.InDuel || game.SameGame); toy.gameObject.SetActive(show); float k = Mathf.Repeat(t, 2.4f), near = Fx.Ease(Mathf.Clamp01(k / .9f)), size = Mathf.Clamp01(k * 5) * Mathf.Clamp01((2.3f - k) * 5);
            for (int i = 0; i < 4; i++) { float side = i % 2 == 0 ? -1 : 1, me = i < 2 ? -1 : 1; doll[i].localPosition = new Vector3(side * .06f, me * .012f, me * (.013f + .1f * (1 - near))); doll[i].localScale = Vector3.one * Mathf.Max(.001f, .026f * size * (k > .9f ? 1.3f : 1)); doll[i].GetComponent<Renderer>().sharedMaterial = Look.Mat(k > 1.1f ? Look.Gold : i < 2 ? Look.Mint : Look.Coral); }
            // the own fists glow, and between them it flashes as soon as the friend's fists rest on them
            for (int i = 0; i < 2; i++) { var f = fists.now[i]; orb[i].gameObject.SetActive(way == Way.Fists && f.seen && game.Online && (Closed || !game.SamePoint)); orb[i].position = Fist(i); orb[i].localScale = Vector3.one * (touching ? .045f + .006f * Mathf.Sin(t * 30) : f.closed ? .03f : .018f); orb[i].GetComponent<Renderer>().sharedMaterial = Look.Mat(touching ? Look.Gold : f.closed ? Look.Mint : Look.Paper); }
            bolt.enabled = touching && Seen; if (!bolt.enabled) return; Vector3 a = Fist(0), b = Fist(1); float wild = .035f; for (int i = 0; i < zig.Length; i++) { float q = i / (zig.Length - 1f); zig[i] = Vector3.Lerp(a, b, q) + UnityEngine.Random.insideUnitSphere * wild * Mathf.Sin(q * Mathf.PI); }
            bolt.SetPositions(zig); bolt.widthMultiplier = .009f; if (t > hum) { hum = t + .45f; Sfx.Play("charge", (a + b) / 2); }
        }
    }
}
