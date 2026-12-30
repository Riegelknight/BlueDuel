using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// The way of somebody through the real room: where they are, how fast, and to which side they move. Only the way counts, never where the head looks or the hands point.
    /// Direction: from the place they were a stretch ago to where they are now; swaying on skates, nodding and leaning are shorter than that stretch and turn nothing.
    /// </summary>
    public class Track
    {
        const float Pull = 6, Step = .1f, Slow = .35f, Brisk = 1.5f, Long = 6; float back; bool round; readonly List<Vector3> trail = new List<Vector3>(); float want, turning, shown;
        public Vector3 at, speed; public float yaw;
        /// <summary>Metres a second along the ground, calm enough to be read. Standing is 0.</summary>
        public float Pace => shown < .3f ? 0 : shown;
        public Quaternion Turn => Quaternion.Euler(0, yaw, 0);
        /// <summary>1: it goes where its front looks, -1: it rolls backwards; in between while it turns round.</summary>
        public float Way(float front) => speed.magnitude < .15f ? 1 : Mathf.Clamp(Vector3.Dot(speed.normalized, Quaternion.Euler(0, front, 0) * Vector3.forward) * 2.5f, -1, 1);
        public void Begin(Vector3 p, float yaw) { back = 0; round = false; p.y = 0; at = p; speed = Vector3.zero; this.yaw = want = yaw; turning = shown = 0; trail.Clear(); trail.Add(p); }
        /// <summary>steers: the direction follows from the way. Otherwise somebody else says it (the other headset).</summary>
        public void Tick(Vector3 p, float dt, bool steers = true)
        {
            p.y = 0; if ((p - at).sqrMagnitude > 9) { var y = yaw; Begin(p, y); return; }
            for (float left = Mathf.Min(dt, .3f); left > 1e-5f;) { float d = Mathf.Min(left, .02f); left -= d; var off = p - at; at += (speed + 2 * Pull * off) * d; speed += Pull * Pull * off * d; }      // follows without staying behind at an even pace
            shown = Mathf.Lerp(shown, speed.magnitude, 1 - Mathf.Exp(-dt * 3)); if (!steers) return; if (Way(yaw) < -.5f) back += -Vector3.Dot(speed, Turn * Vector3.forward) * dt; else if (Way(yaw) > .5f) back = 0; if (trail.Count == 0 || (at - trail[trail.Count - 1]).sqrMagnitude > Step * Step) { trail.Add(at); if (trail.Count > 60) trail.RemoveAt(0); }
            float reach = Mathf.Clamp(shown * .7f, .8f, 3.5f), sum = 0; var last = at; for (int i = trail.Count - 1; i >= 0; i--)
            {
                sum += (last - trail[i]).magnitude; last = trail[i]; if (sum < reach) continue; var way = at - last; if (shown < Slow || way.magnitude < reach * .6f) break;
                float to = Quaternion.LookRotation(way).eulerAngles.y; if (round || Mathf.Abs(Mathf.DeltaAngle(yaw, to)) < (back > .5f ? 75 : 100)) { want = to; break; }
                // backwards: slowly it rolls backwards and keeps its front, after a while its rear leads the way. Only who gets brisk or goes on like that for long turns it round, in one wide swing
                if (Back(1.6f) && (shown > Brisk || back > Long)) { round = true; want = to; } else if (back > 2) { var rear = Lately(2.6f); if (rear.magnitude > 1.4f) want = Quaternion.LookRotation(-rear).eulerAngles.y; } break;
            }
            yaw = Mathf.SmoothDampAngle(yaw, want, ref turning, round ? .6f : .35f, round ? 120 : 150, Mathf.Max(dt, 1e-4f)); if (round && Mathf.Abs(Mathf.DeltaAngle(yaw, want)) < 20) { round = false; back = 0; }
        }
        /// <summary>The last so many metres of the way lead away from where the front is.</summary>
        bool Back(float far) => Lately(far).magnitude > far * .85f;
        /// <summary>From where they were so many metres of way ago to here.</summary>
        Vector3 Lately(float far) { float sum = 0; var last = at; for (int i = trail.Count - 1; i >= 0; i--) { sum += (last - trail[i]).magnitude; last = trail[i]; if (sum >= far) return at - last; } return Vector3.zero; }
        /// <summary>The numbers of the room have changed, not the place in it.</summary>
        public void Shift(Func<Vector3, Vector3> to, float turn) { at = to(at); speed = Quaternion.Euler(0, turn, 0) * speed; yaw += turn; want += turn; for (int i = 0; i < trail.Count; i++) trail[i] = to(trail[i]); }
    }

    /// <summary>
    /// The 5D's game: Edison on the move, on skates for example. Both confirm their places as usual, and the duel begins. Meanwhile a virtual motorbike comes driving to each of them and stops beside them. It throws the own half of the field before it, and nobody has to get on:
    /// the cards can be played from beside it. Who stands on it for a moment is on it. From then on it goes along with the way of the player, shows the speed and takes the own half of the field along.
    /// How that works: the whole virtual world hangs on the motorbike (Rig.Carry). For everything else in the game the player still stands in one place, own cards, menus and effects stay where they are; only the other player with bike and field moves past.
    /// The common room of both (SharedSpace) stays fixed to the real one and is counted anew every picture. The computer never rides: it stays where it stands, with its bike beside it.
    /// </summary>
    public class Ride
    {
        enum Step { Off, Coming, Waits, On }
        const float Seat = .5f, Rest = .9f, Beside = 3.8f; readonly Game game; readonly Rig rig; Step step; float t, restFor, ground, tall, pushed; Pose home = Pose.identity, room = Pose.identity, told = Pose.identity; Vector3 slide; Bike bike, foeBike; Arrival comes, foeComes; Road road;
        readonly Track mine = new Track(), foe = new Track(); bool foeOn, foeHere, foeTold, late; float reach = -1; float foeYaw, foeAt, side = 1; Pose foeShown, foeSpot; bool foeKnown;
        public Ride(Game g) { game = g; rig = g.rig; }

        // ------------------------------------------------------------------ the bike on the real bicycle: only two numbers, to the front and the size
        const float Ahead0 = 0, Size0 = 1; float foeAhead = Ahead0, foeSize = Size0, triedAt = -9; Bike trial; Quaternion trialTurn;
        public static float Ahead => Ahead0 + Settings.Now.bikeAhead; public static float Size_ => Size0 * Settings.Now.bikeSize;
        /// <summary>What the other headset says about its bike.</summary>
        public void Fits(float ahead, float size) { foeAhead = Mathf.Clamp(ahead, -1, 1); foeSize = Mathf.Clamp(size, .5f, 2); }
        Pose Sits(Pose p, bool own) { p.position += p.rotation * Vector3.forward * (own ? Ahead : game.Rival != null ? Ahead0 : foeAhead); return p; }
        void Scale() { if (bike != null && bike.Wreck == null) bike.root.localScale = Vector3.one * Size_; if (foeBike != null && foeBike.Wreck == null) foeBike.root.localScale = Vector3.one * (game.Rival != null ? Rival.Size : foeSize); }
        /// <summary>While the page for it is open and no bike is there: one to try, below the player, looking where they looked at the beginning.</summary>
        public void Try() { if (Here) return; triedAt = Clock.Now; if (trial == null) { var f = Vector3.ProjectOnPlane(rig.Cam.transform.forward, Vector3.up); trialTurn = f.sqrMagnitude < .01f ? Quaternion.identity : Quaternion.LookRotation(f); trial = new Bike(true, Red); trial.Mine(true); } var p = Sits(new Pose(rig.Stand, trialTurn), true); trial.root.SetPositionAndRotation(p.position, p.rotation); trial.root.localScale = Vector3.one * Size_; }
        void Tried() { if (trial != null && (Here || Clock.Now - triedAt > .15f)) { trial.Dispose(); trial = null; } }

        /// <summary>The bike is there or on its way. On: the player is on it.</summary>
        public bool Here => step != Step.Off; public bool On => step == Step.On; public float Pace => mine.Pace;
        /// <summary>The own bike in the common room: where it stands (or comes to), and its direction.</summary>
        public Pose Place => SharedSpace.ToShared(home); public float Yaw => Place.rotation.eulerAngles.y;
        /// <summary>Who has set up the game rides the red one, the other one the black one: on both headsets alike.</summary>
        bool Red => game.Rival != null || game.link.Host;
        bool fast; /// <summary>So fast that an own monster lets one look through while it is before the rider.</summary>
        public bool Fast => fast;
        /// <summary>How fast this player is, in metres a second.</summary>
        public float Speed(bool own) => own ? On && bike.Wreck == null ? mine.Pace : 0 : foeOn && foeBike?.Wreck == null ? foe.Pace : 0;
        /// <summary>How much their places go about (Herd): it begins below walking pace and is complete at 9 km/h. Rushes: from 10 km/h on the monsters also change places.</summary>
        public float Stir(bool own) => Mathf.Clamp01(Mathf.InverseLerp(.5f, 2.6f, Speed(own))); readonly bool[] rush = new bool[2]; public bool Rushes(bool own) { int i = own ? 0 : 1; return rush[i] = Speed(own) > (rush[i] ? 2.4f : 2.8f); }
        /// <summary>The places of the monsters (Herd.Code): the own ones for the other headset, and what that one says about its own.</summary>
        public int Mine, Theirs;
        /// <summary>How lively the monsters of this player are (Monster.Haste): standing 1, walking about 1.4, on a bicycle 2, never more than 2.4.</summary>
        public float Haste(bool own) => 1 + 1.4f * (1 - Mathf.Exp(-Speed(own) / 4));

        /// <summary>The duel begins: from far away the bikes come to both players and stop beside them (Arrival.Park).</summary>
        public void Call(Vector3 me, Vector3 other)
        {
            if (Here && !On) Leave(); if (step != Step.Off) return; tall = Mathf.Clamp(rig.Cam.transform.position.y, 1.2f, 2.1f); Rig.Bright = true; late = foeTold = false; ground = foeUp = foeRise = 0; reach = -1; pushed = 0; home = Arrival.Park(me, other); Send(); game.link.Log("Motorrad kommt");
            var p = Arrival.Park(other, me); foeSpot = SharedSpace.ToShared(p); foeShown = Flat(p); foeHere = foeKnown = true; foeOn = false; foeComes = new Arrival(game.Rival != null ? .7f : 0);
        }
        void Send() { step = Step.Coming; restFor = t = 0; slide = Vector3.zero; bike?.Dispose(); bike = new Bike(true, Red); near = false; comes = new Arrival(); }
        /// <summary>Its player has lost: the bike breaks out and rolls over (Wreck).</summary>
        public void Crash(bool own, int seed = 0)
        {
            if (own ? bike == null : foeBike == null) return; if (own && step == Step.Coming) step = Step.Waits; if (!own) foeComes = null; (own ? bike : foeBike).Crash(road ??= new Road(), own ? k => { if (k > 0) rig.BuzzBoth(k, .12f); } : (Action<float>)null, seed);
        }
        public Wreck Wreck(bool own) => (own ? bike : foeBike)?.Wreck; public bool Down(bool own) => Wreck(own)?.Done ?? true;
        /// <summary>The next duel: whose bike lies broken on the ground gets a new one. The own one is there at once when the player is on the move, otherwise it comes.</summary>
        public void Renew()
        {
            if (foeBike?.Wreck != null) { foeBike.Dispose(); foeBike = null; if (!foeOn) foeComes = new Arrival(.7f); } if (bike?.Wreck == null) return; if (!On) { Send(); return; }
            bike.Dispose(); bike = new Bike(true, Red); Scale(); bike.root.SetPositionAndRotation(Sits(home, true).position, home.rotation); bike.Mine(true); Sfx.Play("power", home.position); Fx.Ring(home.position + Vector3.up * .02f, 3.2f, Look.Gold * 1.6f, .9f);
        }
        public void Leave()
        {
            foeHere = foeOn = foeKnown = false; foeBike?.Dispose(); foeBike = null; foeComes = null; road?.Dispose(); road = null; if (step == Step.Off) return; bool was = On; step = Step.Off; bike?.Dispose(); bike = null; fast = false; pushed = 0; Rig.Bright = false;
            if (was || !Rig.Carried.Equals(Pose.identity)) { if (was && told.Equals(SharedSpace.Frame)) SharedSpace.Frame = room; else SharedSpace.Frame = Flat(Mul(Inv(Rig.Carried), SharedSpace.Frame)); rig.Carry(Pose.identity); } game.link.Log("Motorrad weg");
        }
        /// <summary>The numbers of the room have changed, not the place in it. While somebody rides that is seen by itself (Leaps).</summary>
        public void Shift(Func<Vector3, Vector3> to, float turn) { if (Here && !On) home = new Pose(to(home.position), Quaternion.Euler(0, turn, 0) * home.rotation); }

        // ------------------------------------------------------------------ getting off and on again in the middle of a duel (menu)
        /// <summary>The bike stays where it is and its half of the field with it: all is as before getting on, the player walks about freely. Who goes away a little and stands on it again is on it again.</summary>
        public void GetOff() { if (!On || bike.Wreck != null) return; home.position += slide; slide = Vector3.zero; fast = false; step = Step.Waits; restFor = t = 0; near = true; bike.Mine(false); bike.Stopped(); Sfx.Play("place", home.position); game.link.Log("Vom Motorrad abgestiegen"); }
        float lined = -9;
        /// <summary>The common room has been lined up anew in the middle of the duel. What belongs to the other one stays where it was seen for the blink until their headset tells its new numbers; the own bike and field do not move at all.</summary>
        public void Relined(Pose old) { if (!Here) return; lined = Clock.Now; var d = Mul(Inv(SharedSpace.Frame), old); foeSpot = Mul(d, foeSpot); float turn = Mathf.DeltaAngle(0, d.rotation.eulerAngles.y); foe.Shift(p => d.position + d.rotation * p, turn); foeYaw += turn; }
        bool near;      // just got off and still standing on it
        /// <summary>From wherever the player is: the bike vanishes from its place and is beneath them, looking where they look, and they are on it at once.</summary>
        public void GetOn()
        {
            if (!Here || On || bike.Wreck != null) return; var f = Vector3.ProjectOnPlane(rig.Cam.transform.forward, Vector3.up); if (bike.root.gameObject.activeSelf) Fx.Ring(home.position + Vector3.up * .02f, 1.6f, Look.Mint * 1.4f, .6f);
            home = new Pose(Flat(new Pose(rig.Stand, Quaternion.identity)).position, f.sqrMagnitude < .01f ? home.rotation : Quaternion.LookRotation(f)); comes = null; Mount(rig.Cam.transform.position);
        }

        static Pose Mul(Pose a, Pose b) => new Pose(a.position + a.rotation * b.position, a.rotation * b.rotation); static Pose Inv(Pose a) { var q = Quaternion.Inverse(a.rotation); return new Pose(q * -a.position, q); }
        static Pose Flat(Pose p) { p.position.y = 0; return p; }

        // ------------------------------------------------------------------ first thing in every picture, before the hands are read
        Pose headWas, leapFrom, leapTo; bool sawHead; float leapAt = -9, originAt = -9, blind;      // how long the headset has not known where it is
        public void Tick()
        {
            Tried(); float dt = Clock.Delta; if (step == Step.Off && !foeHere) { if (road != null) Leave(); return; }
            road ??= new Road(); Scale(); if (step == Step.Coming && comes.Tick(bike, Sits(home, true), dt, road)) { step = Step.Waits; bike.Stopped(); Fx.Ring(home.position + Vector3.up * .02f, 2.6f, Look.Mint * 1.5f, .8f); } else if (step == Step.Waits) Waiting(dt); else if (step == Step.On) Riding(dt); Foe(dt); if (foeBike != null && game.Rival == null && game.meet.Anew) foeBike.root.gameObject.SetActive(false); road.Tick();
        }
        void Riding(float dt)
        {
            var c = rig.Cam.transform; var eye = Mul(Inv(Rig.Carried), new Pose(c.position, c.rotation)); if (!told.Equals(SharedSpace.Frame)) room = Flat(Mul(Inv(Rig.Carried), SharedSpace.Frame));      // both have lined up anew
            if (!rig.Seated) { blind += dt; Hang(); return; } Leaps(eye, dt + blind); blind = 0; bool holds = game.menu.Page == Page.Align; if (held && !holds) Again(false); held = holds; if (!holds) { mine.Tick(eye.position, dt); Climb(eye.position.y, dt); }      // while the fists are measured the world has to stand still in the room
            fast = mine.Pace > (fast ? 1.7f : 2.3f);
            Hang(); road.Follow(); slide *= Mathf.Exp(-dt * 2.5f); if (bike.Wreck != null) { bike.Wreck.Tick(Sits(new Pose(home.position + slide, home.rotation), true), dt); return; } bike.root.position = Sits(home, true).position + slide; bike.root.rotation = home.rotation; bike.root.rotation = home.rotation * bike.Drive(mine.Pace, mine.yaw, dt, road, mine.Way(mine.yaw)); bike.Show(mine.Pace, fast);
        }
        bool held;
        void Hang()
        {
            var was = Flat(told); var b = new Pose(new Vector3(mine.at.x, ground, mine.at.z), mine.Turn); rig.Carry(Mul(home, Inv(b))); told = SharedSpace.Frame = Flat(Mul(Rig.Carried, room)); if (game.Rival == null) return;
            var d = Mul(told, Inv(was)); game.Rival.Shift(p => { p = d.position + d.rotation * p; p.y = -ground; return p; }, Mathf.DeltaAngle(0, d.rotation.eulerAngles.y));      // the computer stays where it stands in the room
        }
        void Waiting(float dt)
        {
            if (bike.Wreck != null) { bike.Wreck.Tick(Sits(home, true), dt); return; } bike.Stand(Sits(home, true), dt, road); var off = rig.Stand - home.position; off.y = 0; float far = off.magnitude; t += dt; if (far > Seat + .3f) near = false; if (t > 1.6f && far < 1.5f && !near) { t = 0; Fx.Ring(home.position + Vector3.up * .02f, 1.6f, Look.Mint * 1.4f, .9f); }
            if (game.menu.Page == Page.Align) near = true; restFor = far < Seat && !near ? restFor + dt : 0; bike.Charge(restFor / Rest); if (restFor >= Rest) Mount(rig.Cam.transform.position);
        }
        /// <summary>At once, without the way there: this app was started anew in the middle of the duel.</summary>
        public void Now() { if (On) return; var f = Vector3.ProjectOnPlane(rig.Cam.transform.forward, Vector3.up); if (step == Step.Off) Call(rig.Stand, game.Distance > 1 ? game.Foe : rig.Stand + (f.sqrMagnitude < .01f ? Vector3.forward : f.normalized) * 5); late = true; foeComes = null; home.position = rig.Stand; Mount(rig.Cam.transform.position); }
        void Mount(Vector3 eye)
        {
            // the world may still hang where the last ride has left it: it stays so, everything goes on from there
            step = Step.On; held = false; sawHead = false; near = false; var at = rig.Stand; at.y = 0; slide = home.position - at; home.position = at; var back = Inv(Rig.Carried); ground = -Rig.Carried.position.y; room = Flat(Mul(back, SharedSpace.Frame)); told = SharedSpace.Frame; mine.Begin(back.position + back.rotation * at, (back.rotation * home.rotation).eulerAngles.y); bike.root.gameObject.SetActive(true); bike.Mine(true); Hang();
            tall = Mathf.Clamp(Mathf.Max(tall, eye.y), 1.2f, 2.1f); Sfx.Play("power", at); Sfx.Play("bell", at); rig.BuzzBoth(1, .25f); Fx.Ring(at + Vector3.up * .02f, 3.2f, Look.Gold * 1.6f, .9f); game.link.Log("Auf dem Motorrad");
        }
        float foeUp, foeRise;
        /// <summary>How much higher than where the duel began the own ground is now, in metres (told to the other headset), and how much higher the other bike and field are than the own ones.</summary>
        public float Rise => Here ? ground : 0; public float Lift => (foeHere ? foeUp : 0) - Rise;
        /// <summary>Uphill and downhill: the ground goes along with the eyes, but not when somebody only bends their knees. On the move that is taken for a slope much sooner than when standing.</summary>
        void Climb(float eye, float dt)
        {
            float off = eye - ground - tall, low = Mathf.Lerp(.45f, .12f, Mathf.InverseLerp(.8f, 2.2f, mine.Pace)); if (off > .1f) ground += (off - .1f) * (1 - Mathf.Exp(-dt * 5)); else if (off < -low) ground += (off + low) * (1 - Mathf.Exp(-dt * 5)); else if (mine.Pace > 1) ground += off * (1 - Mathf.Exp(-dt * .15f));
        }
        /// <summary>The headset counts the room from another point all of a sudden: nobody moves like that from one picture to the next. The bike stays with the player; if the system says that it has moved the room, the common room goes along as well.
        /// A leap of many metres means that the headset has lost its way and counts from somewhere new, even if it does not say so.</summary>
        public const float Lost = 5;
        Vector3 pace_;      // the way that was driven in the moment of the leap is no part of it
        void Leaps(Pose eye, float dt)
        {
            if (sawHead && (Vector3.ProjectOnPlane(eye.position - headWas.position, Vector3.up).magnitude > .12f + 14 * dt || Mathf.Abs(Turned(headWas, eye)) > 10 + 600 * dt)) { leapFrom = headWas; leapFrom.position += pace_ * dt; leapTo = eye; leapAt = Clock.Now; mine.Shift(To, Turned(leapFrom, leapTo)); ground += leapTo.position.y - leapFrom.position.y; float far = Vector3.ProjectOnPlane(leapTo.position - leapFrom.position, Vector3.up).magnitude; if (far > 1) game.link.Log($"Brille springt waehrend der Fahrt: {far:0.0} m, {Turned(leapFrom, leapTo):0} Grad", false); if (far > Lost || Clock.Now - originAt < 1.5f) Moved(); }
            else if (sawHead && dt > 0) pace_ = Vector3.Lerp(pace_, Vector3.ProjectOnPlane(eye.position - headWas.position, Vector3.up) / dt, .5f);
            sawHead = true; headWas = eye;
        }
        static float Turned(Pose a, Pose b) { Vector3 F(Pose p) => Vector3.ProjectOnPlane(p.rotation * Vector3.forward, Vector3.up); return Vector3.SignedAngle(F(a), F(b), Vector3.up); }
        Vector3 To(Vector3 p) { Vector3 a = leapFrom.position, b = leapTo.position; a.y = b.y = 0; float y = p.y; p.y = 0; p = b + Quaternion.Euler(0, Turned(leapFrom, leapTo), 0) * (p - a); p.y = y; return p; }
        void Moved() { room = Flat(new Pose(To(room.position), Quaternion.Euler(0, Turned(leapFrom, leapTo), 0) * room.rotation)); originAt = leapAt = -9; game.link.Log("Raum waehrend der Fahrt nachgefuehrt"); }
        /// <summary>The system says that it has moved the room, a moment before or after it can be seen.</summary>
        public void Origin() { if (!On) return; originAt = Clock.Now; if (Clock.Now - leapAt < .3f) Moved(); }
        /// <summary>The player wants the field straight before them again. A bike without its rider drives up anew.</summary>
        /// <param name="look">to where they look right now; otherwise the direction stays</param>
        public void Again(bool look) { if (!On) { if (!Here) return; home = Arrival.Park(rig.Stand, foeKnown ? foeShown.position : game.Foe); Send(); return; } var c = rig.Cam.transform; var back = Inv(Rig.Carried); var f = back.rotation * Vector3.ProjectOnPlane(c.forward, Vector3.up); var p = Mul(back, new Pose(c.position, Quaternion.identity)).position; ground = p.y - tall; mine.Begin(p, look && f.sqrMagnitude > .01f ? Quaternion.LookRotation(f).eulerAngles.y : mine.yaw); if (game.Rival == null) foeKnown = false; }

        // ------------------------------------------------------------------ the other player
        /// <summary>News from the other headset: where they are and to which side their bike looks.</summary>
        public void Heard(PlayerPose p)
        {
            float now = Clock.Now; if (step == Step.Off || now - lined < .25f) return; if (p.stands || p.rides) Theirs = p.places; if (p.stands)
            {
                foeTold = true; foeRise = p.rise; foeOn = false; if (!foeHere) foeComes = late ? null : new Arrival(); foeHere = foeKnown = true; foeSpot = new Pose(p.bike, Quaternion.Euler(0, p.yaw, 0)); return;
            }
            if (!p.rides) { if (foeTold) foeHere = foeOn = foeKnown = false; return; }      // the other headset may begin a moment later
            foeTold = true; foeRise = p.rise;
            bool new_ = !foeOn; if (new_) foeUp = foeRise; foeOn = foeHere = true; foeComes = null; foeYaw = p.yaw; if (new_ || !foeKnown || now - foeAt > 2) foe.Begin(p.head.position, p.yaw); else foe.Tick(p.head.position, now - foeAt, false); foeAt = now; if (!foeKnown) { foeKnown = true; foeShown = SharedSpace.ToWorld(new Pose(foe.at, Quaternion.Euler(0, foeYaw, 0))); }
        }
        public void Forget() { foeHere = foeOn = foeKnown = false; }
        /// <summary>What reaches us is already a moment old, and at full speed that is half a metre: so far they have come since.</summary>
        public Vector3 Lead => !foeOn || !foeKnown || game.Rival != null ? Vector3.zero : foe.speed * Mathf.Min(.5f, Clock.Now - foeAt + Mathf.Clamp(game.link.RttMs / 2000, 0, .15f));
        void Foe(float dt)
        {
            if (!foeHere) { if (foeBike != null) { foeBike.Dispose(); foeBike = null; } return; } if (foeOn && !foeKnown) return; if (foeBike == null) { foeBike = new Bike(false, !Red); Scale(); }
            foeUp = Mathf.Lerp(foeUp, foeRise, 1 - Mathf.Exp(-dt * 8)); if (!foeOn) { var p = Flat(SharedSpace.ToWorld(foeSpot)); p.position.y = Lift; foeShown = p; foeKnown = true; p = Sits(p, false); if (foeBike.Wreck != null) { foeBike.Wreck.Tick(p, dt); return; } if (foeComes == null) foeBike.Stand(p, dt, road); else if (foeComes.Tick(foeBike, p, dt, road)) { foeComes = null; foeBike.Stopped(); } return; }
            var w = SharedSpace.ToWorld(new Pose(foe.at + Lead, Quaternion.Euler(0, foeYaw, 0))); w.position.y = Lift; bool far = (w.position - foeShown.position).sqrMagnitude > 25; float k = far ? 1 : 1 - Mathf.Exp(-dt * 12); foeShown = new Pose(Vector3.Lerp(foeShown.position, w.position, k), Quaternion.Slerp(foeShown.rotation, w.rotation, far ? 1 : 1 - Mathf.Exp(-dt * 8)));
            if (foeBike.Wreck != null) { foeBike.Wreck.Tick(Sits(foeShown, false), dt); return; } foeBike.root.gameObject.SetActive(true); foeBike.root.SetPositionAndRotation(Sits(foeShown, false).position, foeShown.rotation); foeBike.root.rotation = foeShown.rotation * foeBike.Drive(foe.Pace, foeYaw, dt, road, foe.Way(foeYaw)); foeBike.Show(foe.Pace, false);
        }

        /// <summary>Where the head of the other one is thought to be while nothing is heard of them.</summary>
        public Pose FoeAway => foeKnown ? new Pose(foeShown.position + Vector3.up * 1.6f, foeShown.rotation) : new Pose(home.position + home.rotation * new Vector3(Beside, 1.6f, 0), home.rotation);

        // ------------------------------------------------------------------ the two halves of the field
        /// <summary>Half the width of the way that stays free between the monsters, in metres.</summary>
        public const float Lane = .6f; /// <summary>As on the common field everything grows with the distance the players have taken, without an end; only very small it never gets.</summary>
        public static float Size(float half) => Mathf.Max(half, .6f);
        /// <summary>From the bike to the middle line of its half: the monsters stand a little before that. That much when there is room.</summary>
        public static float Reach(float unit) => 1.6f + 1.26f * unit; /// <summary>From the middle line to the near edge of the laid cards.</summary>
        public static float Row(float unit) => 1.1f * unit;
        /// <summary>The same as it is now. When both bikes look at each other the halves meet in the middle between them, as on the common field.</summary>
        public float Far(float unit) => reach < 0 ? Reach(unit) : reach;
        /// <summary>1: the other bike comes towards this one or stands so, not far beside the own line.</summary>
        float Facing(out float gap) { gap = 0; if (!foeKnown) return 0; var off = Quaternion.Inverse(home.rotation) * (foeShown.position - home.position - slide); gap = off.z; return Mathf.Clamp01(Mathf.InverseLerp(110, 145, Quaternion.Angle(foeShown.rotation, home.rotation))) * Mathf.Clamp01(Mathf.InverseLerp(5, 3.2f, Mathf.Abs(off.x))) * Mathf.Clamp01(Mathf.InverseLerp(.5f, 1.5f, off.z)); }
        void Meet(float unit) { float full = Reach(unit), face = Facing(out float gap), want = Mathf.Lerp(full, Mathf.Clamp(gap / 2, 1.35f, full), face); reach = reach < 0 ? want : Mathf.Lerp(reach, want, 1 - Mathf.Exp(-Time.deltaTime * 2.5f)); }
        /// <summary>Where the places of this player lie. Seen from their half everything is as on the common field: player 0 on the negative side, looking to the front.</summary>
        public Pose Half(int player, int me, float unit)
        {
            if (player == me || reach < 0) Meet(unit); var b = player == me ? new Pose(home.position + slide, home.rotation) : foeKnown ? foeShown : new Pose(home.position + home.rotation * new Vector3(Beside, 0, 0), home.rotation); b.position.y = player == me ? 0 : Lift; b.position += home.rotation * Vector3.right * (player == me ? Aside : pushed / 2);
            return new Pose(b.position + b.rotation * Vector3.forward * Far(unit), b.rotation * Quaternion.Euler(0, player == 0 ? 0 : 180, 0));
        }
        /// <summary>Where this player sits on their motorbike: on the ground, looking where it goes, whatever the head does. Null while they are on foot.</summary>
        public Pose? Saddle(bool own) => own ? On ? new Pose(new Vector3(home.position.x + slide.x, 0, home.position.z + slide.z), home.rotation) : (Pose?)null : foeOn && foeKnown ? new Pose(new Vector3(foeShown.position.x, Lift, foeShown.position.z), foeShown.rotation) : (Pose?)null;
        /// <summary>How far the own field is pushed to the side at the moment, to the right in metres.</summary>
        public float Aside => -pushed / 2;
        /// <summary>Side by side both fields would stand in each other. They push each other outwards then, each by the same amount and only as far as their monsters and laid cards really reach just now; when the bikes part both come back before them. Both headsets reckon the same.</summary>
        public void Apart(Herd own, Herd foes, float unit)
        {
            float need = 0; if (foeKnown)
            {
                // from the middle of the one to the middle of the other
                Vector3 a = home.position + slide, b = foeShown.position; var off = Quaternion.Inverse(home.rotation) * (b + foeShown.rotation * Vector3.forward * Far(unit) - a) - Vector3.forward * Far(unit); if (Mathf.Abs(off.x) > .4f) side = Mathf.Sign(off.x); float turn = Quaternion.Angle(foeShown.rotation, home.rotation), same = Mathf.Clamp01(Mathf.InverseLerp(70, 35, turn)) * Mathf.Clamp01(Mathf.InverseLerp(3.6f, 1.8f, Mathf.Abs(off.z)));
                if (turn > 90) same = (1 - Facing(out _)) * Mathf.Clamp01(Mathf.InverseLerp(110, 145, turn)) * Mathf.Clamp01(Mathf.InverseLerp(1.5f * unit, 1.1f * unit, Mathf.Abs(off.z + 1.5f * unit)));      // towards each other: only when one lies in the other
                if (same > 0) need = Mathf.Clamp(own.Wide(side) + foes.Wide(turn > 90 ? side : -side) + .2f - side * off.x, 0, 4.6f * Mathf.Max(1, unit / 1.1f)) * same;
            }
            pushed = Mathf.Lerp(pushed, need * side, 1 - Mathf.Exp(-Time.deltaTime * 2.5f));
        }
        /// <summary>The five places for monsters, in the order in which they are filled: to the left before the rider, to the right, then further to the sides: three on the left and two on the right, like on the disk. Degrees from the way ahead.</summary>
        public static float Angle(int slot) => slot switch { 0 => -31, 1 => 31, 2 => -56, 3 => 56, _ => -81 }; public static float Round(float unit) => 1.6f + 1.3f * unit;
        /// <summary>Seen from the rider, x to the right, z to the front. far: how far away the middle line is (Far). When both stand close, face to face, the half circle becomes flatter, so that it stays on its own side.</summary>
        public static Vector3 Around(float angle, float round, float unit, float far) => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * round, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * round * Mathf.Min(1, (far - .3f * unit) / (Round(unit) * .857f)));
        /// <summary>A place around the bike. Laid cards (0 to 4, five of them) lie in a row right before it, the field spell (5) beside them.</summary>
        public static Vector3 At(bool monster, int slot, float unit, float far) => monster ? Around(Angle(slot), Round(unit), unit, far) : new Vector3((slot == 5 ? -1.5f : (slot - 2) * .48f) * unit, 0, far - .86f * unit);
        /// <summary>The same as seen from the half of this player, where everything counts as on the common field: player 0 on the negative side, looking to the front.</summary>
        public static Vector3 Local(int player, Vector3 at, float far) { float s = player == 0 ? -1 : 1; return new Vector3(-s * at.x, at.y, -s * (at.z - far)); }
        public static Vector3 Spot(int player, bool monster, int slot, float unit, float far) => Local(player, At(monster, slot, unit, far), far);
    }
}
