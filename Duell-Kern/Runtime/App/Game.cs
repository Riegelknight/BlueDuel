using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Duell.Rules;
using TMPro;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Holds everything together. Start: passthrough with the device on the left arm, nothing else. Its MENU key opens the
    /// menu. Two headsets are joined by Bluetooth only, line up fist against fist and duel; or one player practises alone.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class Game : MonoBehaviour
    {
        const float PosesPerSecond = 36f, MinDistance = 1.5f;
        public Rig rig; public ArmDevice arm, foeArm; public Menu menu; public DeckShelf shelf; public DuelView view; public readonly BtLink link = new BtLink(); public Meet meet; public Ground ground; public Ride ride; Places places;
        Transform tip, foeRoot, foeRight; readonly HandSigns signs = new HandSigns(); Veil veil; OwnHands own; TextMeshPro foeTag;
        PlayerPose peer; bool peerSeen; float peerAt, nextPose, poseAgain; PlayerPose sentPose; bool leftSeen, rightSeen; ushort seq; Pose foeHead = Pose.identity, foeWrist = Pose.identity;

        // room
        public bool Practice { get; private set; } public bool InDuel => view != null;
        public string MyCode => SharedSpace.Aligned ? SharedSpace.Code : "";
        public string PeerCode { get; private set; } = ""; public bool PeerAligned { get; private set; }
        public bool Ready { get; private set; } public bool PeerReady { get; private set; }
        public string notice = "";
        List<int> peerMain, peerExtra; LineRenderer beam;
        internal DuelHost host; Pose arena; float half;
        // who leaves a running duel has lost it, and the other one is told. A lost connection decides nothing, however long it lasts: both may have gone out of reach of each other. After Lost seconds of that whoever leaves has not lost either
        const float Lost = 90; float awayFor; int verdict = -1;      // verdict: who won the last duel against a friend, -1 while one is running

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { new GameObject("Duell").AddComponent<Game>(); }

        void Awake()
        {
            QualitySettings.skinWeights = SkinWeights.FourBones; Application.targetFrameRate = 72; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Runner.I = gameObject.AddComponent<Runner>(); StartCoroutine(Sfx.Warm()); rig = Rig.Create(); Fx.Eye = rig.Cam.transform;
            var sun = new GameObject("Licht").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .57f, .6f);
            Rig.Told = n => link.Log(n, false); menu = new Menu(this); arm = new ArmDevice("Armgeraet", true, menu.Toggle, () => view?.BattleKey(), () => view?.EndKey());
            shelf = new DeckShelf(rig, arm, DeckChosen, slot => { EditSlot = slot; menu.Show(Page.Deck); }); arm.Touched += (z, _) => { if (view || z != Zone.Deck) return; if (menu.Page != Page.Room) menu.Show(Page.Closed); shelf.Toggle(); };
            tip = Look.Prim(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * .008f, Look.Mint).transform;
            foeRoot = new GameObject("Mitspieler").transform; foeArm = new ArmDevice("Armgeraet Mitspieler", false); foeArm.root.SetParent(foeRoot, false);
            foeTag = Look.Text(foeRoot, Vector3.zero, new Vector2(.6f, .08f), .045f, "", Look.Paper); foeRight = Look.Prim(PrimitiveType.Sphere, foeRoot, Vector3.zero, Vector3.one * .03f, Look.Coral).transform; foeRoot.gameObject.SetActive(false);
            arm.Struck += () => rig.BuzzBoth(1, .14f); places = new Places(this); ride = new Ride(this); meet = new Meet(this); ground = new Ground(rig) { Moved = d => meet.Floored(d), Log = s => link.Log(s) };

            rig.OriginMoved += OriginMoved;
            link.PoseReceived += p => { peer = p; ride.Heard(p); if (!peerSeen) Follow(1); peerSeen = true; peerAt = Clock.Now; };
            link.Connected += Connected; link.Received += Received;
            diary = new Diary(s => link.Log(s, false), Where); Application.logMessageReceived += diary.Seen; Application.lowMemory += Tight; link.Log($"== Start {Application.productName} {Application.version}, {SystemInfo.deviceModel}, {SystemInfo.operatingSystem}", false);
        }
        // ------------------------------------------------------------------ what went wrong stands in the log of the game
        Diary diary; string Where() => view ? "Duell, " + view.Doing : "Menue " + menu.Page; void Tight() => link.Log("Speicher knapp, " + Where(), false);
        DateTime? sleeps; void OnApplicationPause(bool on)
        {
            diary?.Pause(on); if (on) { slept++; sleeps = DateTime.UtcNow; return; } if (!(sleeps is DateTime s)) return; sleeps = null; double away = (DateTime.UtcNow - s).TotalSeconds; headWas = default; if (away > 2 && !InDuel && Rival == null && rig) Slipped($"Brille war {away:0} s aus");      // asleep it may have been carried anywhere, and it may count the room from another point now
        }
        void OnApplicationFocus(bool on) => link?.Log(on ? "Fokus da" : "Fokus weg", false); void OnApplicationQuit() { link.Log("Beendet", false); if (Running && Online) { Forfeit(); link.Send(Proto.Bare(Msg.Leave)); System.Threading.Thread.Sleep(200); } }
        IEnumerator Start() { yield return null; _ = Library.Pool; RestDeck(); yield return null; Sheet.Noise(); yield return null; yield return Probe.Run(s => link.Log(s, false)); StartCoroutine(Probe.Fall(this, s => link.Log(s, false))); StartCoroutine(Probe.Scene(this, s => link.Log(s, false))); StartCoroutine(Probe.Play(this, s => link.Log(s, false))); Shows.Own(""); yield return new WaitForSeconds(.6f); menu.CheckFiles(false); if (Rivalry.Now.Unfinished && !Rivalry.Now.openHost) yield return new WaitForSecondsRealtime(Lost); if (Rivalry.Now.Unfinished) Rivalry.Now.Add(Rivalry.Now.openWho, Rivalry.Now.openGoat, false); }      // a guest may come back in time and play on; the duel of a host is gone with its app

        // ------------------------------------------------------------------ common room
        void OriginMoved()
        {
            // in a duel both places are fixed: the room is never given up, it is only reckoned anew (KeepRoom)
            link.Log("System-Neuausrichtung", false); if (ride.On) { ride.Origin(); return; } if (!InDuel) ride.Leave(); if (InDuel) { keepFor = 1.5f; if (Clock.Now - leapAt < .3f) Leap(); link.Log("System-Neuausrichtung im Duell: der Raum bleibt"); return; }
            Slipped("System-Neuausrichtung");
        }
        /// <summary>Outside a duel: nothing is where it was. Whatever has been measured until now counts for nothing, also what was only half done: points set before and after must never be mixed.</summary>
        void Slipped(string why)
        {
            ride.Leave(); rig.Unlevel(); ground.Forget(); Abyss.ShutAll(); meet.Slipped();      // the system has looked for the floor anew, nothing is where it was
            if (Rival != null) { Rival.Again(); return; }
            if (!SharedSpace.Aligned) return;
            SharedSpace.Aligned = false; notice = Txt.Of("moved"); link.Log($"Ausrichtung verworfen ({why})"); SetReady(false); link.Send(Proto.Marker(false, "", Library.Game)); if (Online) meet.Begin();
        }
        // the system counts the room from another point all of a sudden: nobody can move like that from one picture to the next, so the leap of the head tells by how much everything has to go along
        Pose headWas, leapFrom, leapTo; float keepFor, leapAt = -9;
        void KeepRoom()
        {
            if (ride.On) { headWas = default; keepFor = 0; return; } if (!rig.Seated) return; var c = rig.Cam.transform; var now = new Pose(c.position, c.rotation); if (keepFor > 0) keepFor -= Clock.Delta;
            if (headWas.rotation.w != 0 || headWas.rotation.y != 0) { if (Vector3.Distance(now.position, headWas.position) > .12f + 4 * Clock.Delta || Mathf.Abs(Turned(headWas, now)) > 8 + 500 * Clock.Delta) { leapFrom = headWas; leapTo = now; leapAt = Clock.Now; if (InDuel && (keepFor > 0 || Vector3.Distance(now.position, headWas.position) > Ride.Lost)) Leap(); else if (!InDuel && Rival == null && (SharedSpace.Aligned || meet.Begun) && (Vector3.Distance(now.position, headWas.position) > .5f + 8 * Clock.Delta || Mathf.Abs(Turned(headWas, now)) > 40 + 800 * Clock.Delta)) { link.Log($"Raum gesprungen: {Vector3.Distance(now.position, headWas.position):0.00} m, {Turned(headWas, now):0} Grad"); Slipped("Sprung ohne Meldung"); } } }
            headWas = new Pose(c.position, c.rotation);
        }
        static float Turned(Pose a, Pose b) { Vector3 F(Pose p) => Vector3.ProjectOnPlane(p.rotation * Vector3.forward, Vector3.up); return Vector3.SignedAngle(F(a), F(b), Vector3.up); }
        void Leap()
        {
            ground.Forget(); leapAt = -9; keepFor = 0; float turn = Turned(leapFrom, leapTo), up = leapTo.position.y - leapFrom.position.y; var q = Quaternion.Euler(0, turn, 0); Vector3 a = leapFrom.position, b = leapTo.position; a.y = b.y = 0; Vector3 To(Vector3 p) => b + q * (p - a);
            SharedSpace.Frame = new Pose(To(SharedSpace.Frame.position), q * SharedSpace.Frame.rotation); Rival?.Shift(To, turn); ride.Shift(To, turn); if (Mathf.Abs(up) > .03f) rig.Level(up); link.Log($"Raum nachgefuehrt: {(b - a).magnitude:0.00} m, {turn:0} Grad, Boden {up * 100:0} cm");
        }
        /// <summary>The own headset has a common point now.</summary>
        public void Aligned()
        {
            // who has confirmed already keeps the place when the other one still corrects a point: it only gets its new numbers
            alignedAt = Clock.Now; slept = 0; meet.Retell(); notice = ""; bool stays = Ready && !InDuel && meet.way == Meet.Way.Spots; if (!InDuel && !stays) SetReady(false); link.Send(Proto.Marker(true, MyCode, Library.Game)); if (stays) TellPlace(places.spot); menu.Show(InDuel ? Page.Closed : Page.Room);
        }
        void TellPlace(Vector3 at) => link.Send(Proto.Ready(Ready, SharedSpace.ToShared(new Pose(at, Quaternion.identity)).position, sent.main, sent.extra));
        public bool SamePoint => Rival != null || !link.Misfit && SharedSpace.Aligned && PeerAligned && PeerCode == MyCode;
        public bool Online => link.State == LinkState.Connected;
        /// <summary>Metres between both players, 0 when not known.</summary>
        public float Distance { get { if (Rival != null) return Rival.From(rig.Stand); if (!SamePoint || !peerSeen || !peer.aligned) return 0; var a = SharedSpace.ToShared(new Pose(rig.Stand, Quaternion.identity)).position - Rig.Feet(peer.head); a.y = 0; return a.magnitude; } }
        public bool FarEnough => Distance >= Least; float Least => Table != null ? .7f : MinDistance;

        /// <summary>Both play the same of the two games. The host decides which one; the guest's headset follows by itself.</summary>
        public bool SameGame => !Online || PeerGame == Library.Game; public int PeerGame { get; private set; }
        /// <summary>Edison or Goat: the decks, the cards that can be chosen, the list and the rules all change together.</summary>
        public void Switch() => Choose(Library.Goat ? 0 : 1);
        /// <summary>One of the three games, see Library.Game.</summary>
        public void Choose(int which)
        {
            if (InDuel || which == Library.Game) return; if (Follows) { notice = Txt.Of("game.host", link.PeerName); Sfx.Play("negate"); return; } Change(which);
        }
        /// <summary>A guest does not choose.</summary>
        public bool Follows => Online && !link.Host; bool told;
        /// <summary>The guest takes over the game of the host, and with it their own deck for that game. During a practice duel this waits until its end.</summary>
        void Follow()
        {
            if (!Follows || !told || InDuel || SameGame) return; bool room = menu.Page != Page.Align && menu.Page != Page.Room; if (menu.Page == Page.Deck) menu.Show(Page.Closed); Change(PeerGame); notice = Txt.Of("game.follows", link.PeerName, Txt.Format, Deck.Worn.Empty ? Txt.Of("deck.none") : Deck.Worn.name); if (room) menu.Show(Page.Room);
        }
        void Change(int which)
        {
            SetReady(false); ride.Leave(); Settings.Now.goat = which == 1; Settings.Now.ride = which == 2; Settings.Save(); shelf.Hide(true); CardFace.Forget(); RestDeck(); if (Online) link.Send(Proto.Marker(SharedSpace.Aligned, MyCode, Library.Game));
            var c = rig.Cam.transform; var gold = Library.Goat ? Look.Gold : Look.Mint; Sfx.Play("summon"); rig.Buzz(.6f, .08f); Fx.Tell(Txt.Format, gold, Fx.Large, 1.6f); Fx.Ring(new Vector3(c.position.x, .02f, c.position.z), 3, gold * 1.4f, 1);
        }
        /// <summary>The virtual opponent, while there is one.</summary>
        public Rival Rival { get; private set; }
        /// <summary>No duel after all: it leaves.</summary>
        public void SendAway() { if (Rival == null || InDuel || Practice || ride.Here) return; Rival.Dispose(); Rival = null; ForgetPeer(); notice = ""; }
        /// <summary>Against the AI any deck will do, there only has to be one.</summary>
        bool AnyDeck()
        {
            if (Deck.Worn.main.Count > 0) return true; notice = needs = Txt.Of("deck.first"); Sfx.Play("negate"); rig.Buzz(.8f, .1f); return false;
        }
        /// <summary>Between two people nothing begins without a tournament legal deck. It takes one for each game, because the host chooses the game.</summary>
        bool HasDeck(bool both)
        {
            var l = new[] { false, true }.Where(g => (both || g == Library.Goat) && !Deck.Ready(g)).Select(g => g ? "Goat" : "Edison").ToList(); if (l.Count == 0) return true;
            notice = needs = Txt.Of("deck.illegal", string.Join(", ", l)); Sfx.Play("negate"); rig.Buzz(.8f, .1f); return false;
        }
        string needs = "";
        /// <summary>For the log: what the size of everything virtual depends on. The distance between the eyes scales the whole world, a wrong floor lifts or sinks it.</summary>
        void Measures(string when)
        {
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head); string eyes = d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.leftEyePosition, out var a) && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.rightEyePosition, out var b) ? $"{Vector3.Distance(a, b):0.0000}" : "unbekannt";
            link.Log($"Masse ({when}): Augen {rig.Cam.transform.position.y:0.00} hoch, Augenabstand {eyes}, Boden berichtigt {Rig.Floor:0.00}, Massstab {rig.Cam.transform.lossyScale.x:0.000}, Gegner {Distance:0.0} m weit, Feld {half:0.00}{Headset.Now.Facts}", false);
        }
        public void OpenRival() { if (!AnyDeck()) return; Headset.Now.Sense(); atTable = false; ForgetPeer(); notice = ""; Rival?.Dispose(); Rival = new Rival(rig, foeArm); Measures($"KI {Rival.Tall:0.00} m gross"); PeerReady = true; menu.Show(Page.Room); }
        public void Open() { if (!HasDeck(true)) return; if (BtLink.Allowed) Headset.Now.Sense();      /* two questions of the system at once: the second would get lost */  ForgetPeer(); notice = ""; Rival?.Dispose(); Rival = null; if (Leaving) Hang(); link.Open(); menu.Show(Page.Room); }
        /// <summary>A duel against a friend is running.</summary>
        bool Running => view && !Practice && !view.over; /// <summary>A few quiet words while the other headset is out of reach, otherwise empty.</summary>
        public string Away => view ? view.alert : ""; /// <summary>5D's: in a running duel the player may get off the motorbike and on again.</summary>
        public bool MayRide => view && !view.over && ride.Here;
        /// <summary>This player leaves a running duel: it counts as lost.</summary>
        void Forfeit() => view.decided?.Invoke(false);
        /// <summary>The duel is over here and now, this player has won it because the other one is gone.</summary>
        void Decide(int winner)
        {
            if (!Running) return; link.Log("Duell entschieden, weil einer weg ist: Spieler " + winner); if (host != null) { host.GiveUp(1 - winner); return; }
            var b = view.Won(winner); using var r = new BinaryReader(new MemoryStream(b)); r.ReadByte(); view.Receive(Msg.Frame, r);
        }
        /// <summary>Out of the room at once, also out of the middle of a duel. The other player is told, for that the connection lives a moment longer.</summary>
        public void Disconnect()
        {
            bool runs = Running, tell = runs && Online; if (runs) { if (awayFor >= Lost) Rivalry.Now.Close(); else Forfeit(); } if (view) EndView(); if (tell) { link.Send(Proto.Bare(Msg.Leave)); closeAt = Clock.Now + .4f; } else link.Close(); Rival?.Dispose(); Rival = null; ForgetPeer(); menu.Show(Page.Main);
        }
        /// <summary>The red key in the options: the other one is told, then the whole app closes.</summary>
        public void Quit() { Settings.Save(); Disconnect(); menu.Show(Page.Closed); Runner.After(.6f, Application.Quit); }
        float closeAt; public bool Leaving => closeAt > 0; void Hang() { closeAt = 0; link.Close(); if (Rival == null) ForgetPeer(); }
        void ForgetPeer() { foeArm.Wear(ArmFit.Standard); peerSeen = PeerAligned = PeerReady = Ready = false; PeerCode = ""; PeerGame = Library.Game; told = false; ride.Forget(); }

        public void SetReady(bool on)
        {
            var d = Deck.Worn; if (on && !SameGame) { notice = Txt.Of("game.differ"); return; }
            if (on && !(Rival != null ? AnyDeck() : HasDeck(false))) return; if (on && !SamePoint) { notice = Txt.Of("place.first"); return; } if (on && !ride.Here && !FarEnough) { TooNear(); return; }
            if (on) notice = ""; if (on) places.Confirm(rig.Stand); if (Ready == on) return; sent = d; if (Rival != null) { if (on) StartPractice(); return; } if (!on) unready = Clock.Now; Ready = on; if (!Library.Ride) TellPlace(rig.Stand); else { if (!ride.On && on) rideSpot = SharedSpace.ToShared(new Pose(rig.Stand, Quaternion.identity)); TellPlace(SharedSpace.ToWorld(rideSpot).position); } TryStart();
        }

        // ------------------------------------------------------------------ 5D's: the places say how large everything becomes; the duel begins as ever, and meanwhile the motorbikes come
        Pose rideSpot = Pose.identity; float rideFar;
        void Bikes()
        {
            if (!Library.Ride) return; if (!Practice && !Ready && !ride.Here) { ride.Now(); return; }      // this app was started anew in the middle of it
            if (ride.On || ride.Here && (!FarEnough || !Practice && !Ready)) { ride.Renew(); return; }      // somebody is on the move, or it is the same duel still: only what is broken comes anew
            Vector3 me = rig.Stand, other = Foe; if (!Practice) { var a = SharedSpace.ToWorld(rideSpot).position; if (Near(a, 1)) { me = a; other = SharedSpace.ToWorld(new Pose(peerSpot, Quaternion.identity)).position; } } ride.Call(me, other);      // after a handshake nobody has confirmed a place: then it is where they stand
        }
        bool Near(Vector3 p, float far) { p -= rig.Stand; p.y = 0; return p.magnitude < far; }

        // ------------------------------------------------------------------ the field stands wrong in the middle of a duel (options)
        public bool CanRealign => InDuel && !view.over && (Practice || Online && !link.Misfit); public bool OnTable => InDuel && arena.position.y > .3f;
        public void Realign()
        {
            if (!CanRealign) return; link.Log("Spielfeld neu ausrichten"); if (!Practice) { meet.Again(); return; } menu.Show(Page.Closed); if (ride.Here) { ride.Again(true); return; }
            float keep = half; if (atTable && ground.Table != null) Rival.Behind(Ground.Across(ground.Table, rig.Stand, rig.Cam.transform.forward)); else Rival.Again(); arena = RivalArena(); half = keep; view.Move(arena);
        }
        /// <summary>The fists have met anew because the field stood wrong: where they met is its middle now, and the host stands on the near side of it.</summary>
        public void Relaid() { arena = Pose.identity; if (view) view.Move(arena); }

        /// <summary>What was told to the other player as the own deck.</summary>
        Deck sent; float unready = -9; /// <summary>Which deck the workbench opens; the one in the disk stays where it is.</summary>
        public int EditSlot = -1;
        public void RestDeck() { if (view) return; var d = Deck.Worn; arm.ShowDeck(d, d.Seen); if (notice == needs) notice = ""; if (Ready && sent != d && Rival == null) { SetReady(false); notice = Txt.Of("ready.deck"); } }
        void DeckChosen(int slot)
        {
            bool was = Ready; if (Deck.Load(slot).Empty) return; SetReady(false); Deck.Equip(slot); RestDeck(); if (was) notice = Txt.Of("ready.deck");
        }

        // ------------------------------------------------------------------ messages
        void Connected()
        {
            peerSeen = false; PeerReady = false; Ready = false; told = false; fitTold = -1; bikeTold = Vector2.zero; meet.Forget(); link.Send(Proto.Marker(SharedSpace.Aligned, MyCode, Library.Game)); if (!InDuel) { ride.Leave(); meet.Begin(); } else if (!SharedSpace.Aligned) meet.Begin(); if (verdict >= 0) link.Send(Proto.Result(verdict)); if (!link.Host) return;
            // after an interruption the guest gets the arena and everything on the table once more
            if (host != null && view && !view.over && !Practice) { link.Send(Proto.Start(arena, half)); host.Resume(); } else if (verdict < 0) link.Send(Proto.Bare(Msg.Leave));      // nothing is running here any more: this app was closed in the middle of it
        }
        void Received(Msg m, BinaryReader r)
        {
            switch (m)
            {
                case Msg.Marker: PeerAligned = r.ReadBoolean(); PeerCode = r.ReadString(); PeerGame = r.ReadByte(); told = true; Follow(); if (!PeerAligned || !SameGame) { PeerReady = false; if (Ready) SetReady(false); } if (SharedSpace.Aligned && !SamePoint && menu.Page != Page.Align && menu.Page != Page.Room && !Practice) meet.Begin(); break;
                case Msg.Result: { int w = r.ReadByte(); if (Running) Decide(w); else if (Rivalry.Now.openWho != link.PeerName) break; else if (w > 1) Rivalry.Now.Close(); else if (!view && Rivalry.Now.Unfinished) Rivalry.Now.Add(Rivalry.Now.openWho, Rivalry.Now.openGoat, w == (Rivalry.Now.openHost ? 0 : 1)); break; }
                case Msg.Void: if (Running) view.Break(Txt.Of("over"), Txt.Of("error")); break;
                case Msg.Bike: ride.Fits(r.ReadSingle(), r.ReadSingle()); break;
                case Msg.Fit: { var x = Proto.ReadFit(r); if (Rival == null) foeArm.Wear(new ArmFit.Part { pos = x.pos, rot = x.rot, size = x.size }, x.hand); link.Log($"Sitz der Disk des Mitspielers: {ArmFit.Line(new ArmFit.Part { pos = x.pos, rot = x.rot, size = x.size })}"); break; }
                case Msg.Meet: if (Rival == null) meet.Received(r); break;
                case Msg.Ready: { var x = Proto.ReadReady(r); PeerReady = x.on; peerSpot = x.head; peerMain = x.main; peerExtra = x.extra; TryStart(); break; }
                case Msg.Start: { bool justNow = Clock.Now - unready < 2; if (!link.Host && !Running && (Ready || verdict < 0 || justNow)) { goesOn = !Ready && !justNow; (arena, half) = Proto.ReadStart(r); Practice = false; host = null; NewView(1); if (!SharedSpace.Aligned) meet.Begin(); } break; }      // the place was taken back in the same moment in which the host began: it has begun
                case Msg.Frame: case Msg.Ask: case Msg.Wait: case Msg.Sync: if (!link.Host && view && !Practice) view.Receive(m, r); break;
                case Msg.Answer: if (host != null && !Practice) { var a = Proto.ReadAnswer(r); host.Answer(1, a.question, a.picks, a.place, Proto.ReadSeats(r, a.picks.Length)); } break;
                case Msg.Hurry: if (view && !Practice) view.Hurry(false); break;
                case Msg.Hold: if (view && !Practice) { bool on = r.ReadBoolean(); view.FoeHolds(on, r.ReadInt32()); } break;
                case Msg.Played: if (host != null && !Practice) { int nr = r.ReadInt32(); host.Played(1, nr, r.ReadBoolean()); } break;
                case Msg.Leave:
                    if (!view || Practice) break;
                    Decide(link.Host ? 0 : 1);
                    break;
            }
        }

        // ------------------------------------------------------------------ duel
        /// <summary>Where the field lies between the two and how large it is. Everything grows evenly with their distance: the field and the space before the feet.</summary>
        public static (Pose, float) Arena(Vector3 me, Vector3 other)
        {
            me.y = other.y = 0; var d = other - me; return (new Pose((me + other) / 2, Quaternion.LookRotation(d.sqrMagnitude < .01f ? Vector3.forward : d)), d.magnitude * FieldView.Share);
        }
        /// <summary>Somebody sits at a table: the field lies on it. Everybody else plays on the floor.</summary>
        public Ground.Slab Table => Library.Ride ? null : Rival != null ? ground.Table : meet.Table; public Vector3 Foe => Rival != null ? Rival.Feet : Rig.Feet(foeHead); bool atTable;
        /// <summary>The field between two places in this room, on the table if there is one.</summary>
        public (Pose, float) Lay(Vector3 at, Vector3 other) { var t = Table; return t != null && Ground.Lay(t, at, other, Rival == null) is (Pose, float) x ? x : Arena(at, other); }
        /// <summary>Against the computer: it stands behind the table, and without one a few metres away as ever.</summary>
        void Sit() { if (Rival == null || view || ride.Here) return; var t = Library.Ride ? null : ground.Table; if (t != null == atTable) return; atTable = t != null; if (atTable) Rival.Behind(Ground.Across(t, rig.Stand, rig.Cam.transform.forward)); else Rival.Free(); }
        /// <summary>The real table hides what is virtual under and behind it: an invisible block that only writes depth.</summary>
        void Cover()
        {
            var t = view || menu.Page == Page.Room ? Table : null; if (cover && cover.activeSelf != (t != null)) cover.SetActive(t != null); if (t == null) return;
            if (!cover) { cover = GameObject.CreatePrimitive(PrimitiveType.Cube); cover.name = "Tisch"; Destroy(cover.GetComponent<Collider>()); var m = new Material(Shader.Find("Duell/Abyss")) { renderQueue = 1980 }; m.SetFloat("_Kind", 0); m.SetFloat("_Colors", 0); var r = cover.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            float high = t.mid.y - .006f; cover.transform.SetPositionAndRotation(new Vector3(t.mid.x, high / 2, t.mid.z), t.Turn); cover.transform.localScale = new Vector3(t.wide - .04f, high, t.deep - .04f);
        }
        GameObject cover; Vector3 peerSpot;
        void TryStart()
        {
            if (!link.Host || Leaving || !Ready || !PeerReady || !SamePoint || !SameGame || shaken && standFor < 1.5f && !ride.On || view && !view.over) return;
            if (Library.Ride) { if (shaken && !ride.On) { rideSpot = SharedSpace.ToShared(new Pose(rig.Stand, Quaternion.identity)); peerSpot = Rig.Feet(peer.head); } shaken = false; var x = rideSpot.position - peerSpot; x.y = 0; arena = Pose.identity; half = Ride.Size(x.magnitude * FieldView.Share); var o = sent ?? Deck.Worn; Practice = false; link.Send(Proto.Start(arena, half)); Run(o.main, o.extra, peerMain, peerExtra); return; }
            // the places both have confirmed count, not where somebody happens to stand right now; after a handshake there is nothing to confirm, then it is where they stand
            Vector3 a = SharedSpace.ToShared(new Pose(shaken ? rig.Stand : places.spot, Quaternion.identity)).position, b = shaken ? Rig.Feet(peer.head) : peerSpot; a.y = b.y = 0;
            if (Vector3.Distance(a, b) < Least) { if (!FarEnough) return; a = SharedSpace.ToShared(new Pose(rig.Stand, Quaternion.identity)).position; b = Rig.Feet(peer.head); a.y = b.y = 0; }      // confirmed too close to each other: then where they stand now
            shaken = false; { Pose p; (p, half) = Lay(Here(a), Here(b)); arena = SharedSpace.ToShared(p); } Vector3 Here(Vector3 s) => SharedSpace.ToWorld(new Pose(s, Quaternion.identity)).position;
            var d = sent ?? Deck.Worn; Practice = false; link.Send(Proto.Start(arena, half)); Run(d.main, d.extra, peerMain, peerExtra);
        }
        /// <summary>As between two people: from the own place to the place of the opponent.</summary>
        Pose RivalArena() { Pose p; (p, half) = Lay(rig.Stand, Rival.Feet); return SharedSpace.ToShared(p); }
        /// <summary>The words stand between the two already (Places).</summary>
        void TooNear() { if (Rival == null) notice = Txt.Of("place.near"); Sfx.Play("negate"); rig.Buzz(.8f, .1f); }
        public void StartPractice()
        {
            var d = Deck.Worn; if (!AnyDeck()) return;
            if (Rival == null) OpenRival(); if (!ride.Here && !FarEnough) { TooNear(); menu.Show(Page.Room); return; } notice = ""; Practice = true; arena = RivalArena(); if (!ride.On) rideFar = Distance; if (Library.Ride) half = Ride.Size(rideFar * FieldView.Share); var foe = Deck.Foe(); Run(d.main, d.extra, foe.main, foe.extra);
        }
        void Run(List<int> main, List<int> extra, List<int> main2, List<int> extra2)
        {
            host?.Stop(); int seed = Environment.TickCount ^ UnityEngine.Random.Range(0, int.MaxValue); List<int> Known(List<int> l) => l.Where(i => Library.Get(i) != null).ToList();
            var s = new DuelSetup { goat = Library.Goat, ride = Library.Ride, seed = seed, first = seed & 1 }; s.main[0] = Known(main); s.extra[0] = Known(extra); s.main[1] = Known(main2); s.extra[1] = Known(extra2);
            host = new DuelHost(Library.Pool, s, Practice); NewView(0); host.Start();
        }
        bool goesOn;
        void NewView(int me)
        {
            meet.Forget(); Bikes(); Abyss.Keep(); Abyss.ShutAll(); Gloom.Clear(); shelf.Hide(true); if (view) { view.Clear(true); Destroy(view.gameObject); } menu.Show(Page.Closed); Ready = PeerReady = false; notice = ""; awayFor = 0; if (!Practice) { verdict = -1; Rivalry.Now.Begin(link.PeerName, Library.Goat, me == 0, goesOn); } goesOn = false;
            Measures("Duell beginnt"); if (!Practice) link.Log($"Hoehen beim Start: eigene Augen {rig.Cam.transform.position.y:0.00}, eigener Arm {rig.LeftWrist.position.y:0.00}, Augen Mitspieler {peer.head.position.y:0.00}, Arm Mitspieler {peer.leftHand.position.y:0.00}, Boden berichtigt {Rig.Floor:0.00}, tiefer gezeichnet {Settings.Now.Low:0.00} je Meter, Abstand {Distance:0.0} m, Feld {half:0.00}, Augen im Stehen {stature[0]:0.00} und {stature[1]:0.00}"); farTold = Distance;
            view = DuelView.Create(rig, arm, foeArm, me, arena, half, Practice ? Rival.Size : 1, ride.Here ? ride : null); view.foeName = Practice ? Txt.Of("bot.name") : link.PeerName; view.foeHead = FoeHead; if (Practice) view.Bound(1 - me); else { view.Stands(me, stature[0]); view.Stands(1 - me, stature[1]); } view.foeTip = () => peer.right && !Practice ? new Pose(foeRight.position, foeRight.rotation) : (Pose?)null; if (Practice) { Rival.Begin(view); view.noted = Rival.Noted; view.sinks = Rival.Sink; view.foeFeet = () => Rival.Feet; } { string who = view.foeName; bool goat = Library.Goat; view.shake = !Practice; view.score = Rivalry.Score(who, goat); view.decided = win => { Measures("Duell entschieden"); if (!Practice) verdict = win ? me : 1 - me; Rivalry.Now.Add(who, goat, win); return Rivalry.Score(who, goat); }; view.drawn = () => { if (!Practice) { verdict = 2; Rivalry.Now.Close(); } }; }
            view.answer = b => { if (host == null) { link.Send(b); return; } if ((Msg)b[0] is Msg.Hurry or Msg.Hold) { if (!Practice) link.Send(b); return; } using var r = new BinaryReader(new MemoryStream(b)); if ((Msg)r.ReadByte() == Msg.Played) { int nr = r.ReadInt32(); host.Played(0, nr, r.ReadBoolean()); return; } var a = Proto.ReadAnswer(r); host.Answer(0, a.question, a.picks, a.place, Proto.ReadSeats(r, a.picks.Length)); };
            // against the AI the end is the end: it goes, nothing is left open, and the menu is the usual one
            view.finished = () => { bool p = Practice; EndView(); ride.Leave(); if (p) { Rival?.Dispose(); Rival = null; ForgetPeer(); } menu.Show(!p && link.Wanted ? Page.Room : Page.Closed); };
            view.again = () => { bool p = Practice; EndView(p); if (!p) { menu.Show(Page.Room); return; } StartPractice(); if (!view) { arm.Idle(true); foeArm.Idle(true); } };
        }
        void EndView(bool again = false) { host?.Stop(); host = null; Abyss.Keep(); if (!again) { Abyss.ShutAll(2.5f); Gloom.Clear(); } if (view) { view.Clear(again); Destroy(view.gameObject); } view = null; if (!Practice) Rivalry.Now.Close(); Practice = false; if (Rival != null) { Rival.End(); PeerReady = true; } Follow(); }
        public void GiveUp()
        {
            menu.Show(Page.Closed); if (!view || view.over) return; if (host != null) host.GiveUp(0); else { link.Send(Proto.Bare(Msg.Leave)); if (!Online) { Forfeit(); view.Break(Txt.Of("over"), Txt.Of("why.giveup")); } }
        }
        void PumpDuel()
        {
            if (host == null) return;
            for (int i = 0; i < 40 && host.outbox.TryDequeue(out var x); i++)
                if (x.to == 1) link.Send(x.data); else { using var r = new BinaryReader(new MemoryStream(x.data)); var m = (Msg)r.ReadByte(); if (view) view.Receive(m, r); }
            if (host.error != null && view && !view.over) { link.Log("FEHLER im Regelwerk: " + host.error); link.Send(Proto.Bare(Msg.Void)); view.Break(Txt.Of("over"), Txt.Of("error") + "\n<size=70%>" + host.error + "</size>"); }
        }

        // ------------------------------------------------------------------ the other player
        bool PeerVisible => link.State == LinkState.Connected && peerSeen && peer.aligned && SamePoint && Clock.Now - peerAt < 2f;
        Pose FoeHead()
        {
            if (Rival != null) return Rival.Head; if (!Practice && PeerVisible) return foeHead; if (ride.Here) return ride.FoeAway; var a = SharedSpace.ToWorld(arena); float s = view && view.me == 1 ? -1 : 1;
            return new Pose(new Vector3(a.position.x, 0, a.position.z) + a.rotation * new Vector3(0, 1.6f, s * (half + .45f)), a.rotation * Quaternion.Euler(0, s > 0 ? 180 : 0, 0));
        }
        Pose Mix(Pose a, Pose shared, float k) { shared.position += ride.Lead; var w = SharedSpace.ToWorld(shared); if (ride.Here) w.position.y += ride.Lift; w.position.y -= Settings.Now.Low * Vector3.ProjectOnPlane(w.position - Fx.Eye.position, Vector3.up).magnitude; return new Pose(Vector3.Lerp(a.position, w.position, k), Quaternion.Slerp(a.rotation, w.rotation, k)); }
        void Follow(float k)
        {
            foeHead = Mix(foeHead, peer.head, k); if (peer.left) foeWrist = Mix(foeWrist, peer.leftHand, leftSeen ? k : 1); if (peer.right) { var r = Mix(new Pose(foeRight.position, foeRight.rotation), peer.rightHand, rightSeen ? k : 1); foeRight.SetPositionAndRotation(r.position, r.rotation); } leftSeen = peer.left; rightSeen = peer.right;
        }

        // how high the eyes are when standing. No headset tells that; but where the two line up both stand on the same floor, so there the highest the eyes have been is the height. Whoever then climbs a dyke is still as tall
        readonly float[] stature = new float[2]; string statureOf; float floorThen;
        void Measure()
        {
            if (view || Practice || ride.Here || Rival != null || !SamePoint || !PeerVisible || !rig.Cam) return; if (statureOf != MyCode) { statureOf = MyCode; stature[0] = stature[1] = 0; floorThen = Rig.Floor; }
            float moved = Rig.Floor - floorThen; floorThen = Rig.Floor; if (moved != 0) for (int i = 0; i < 2; i++) if (stature[i] > 0) stature[i] -= moved;      // the floor was found somewhere else for both
            var mid = SharedSpace.Frame.position; void Look(int i, Vector3 eye) { if (new Vector2(eye.x - mid.x, eye.z - mid.z).sqrMagnitude < 4) stature[i] = Mathf.Max(stature[i], eye.y); } Look(0, rig.Cam.transform.position); Look(1, foeHead.position);
        }
        float farTold; int fitWorn = -1, fitTold = -1; bool fitCtl; float fitNext; Vector2 bikeTold;
        /// <summary>The disk sits by the setting and by what is in the hands; the other headset is told.</summary>
        void Seat()
        {
            bool ctl = rig.DiskByController; if (fitWorn != ArmFit.Changes || fitCtl != ctl) { if (fitCtl != ctl) fitTold = -1; arm.Wear(ArmFit.Now.Of(ctl), true); fitWorn = ArmFit.Changes; fitCtl = ctl; }
            if (link.State == LinkState.Connected && fitTold != fitWorn && Clock.Now > fitNext) { fitNext = Clock.Now + .5f; fitTold = fitWorn; var w = ArmFit.Now.Of(ctl); link.Send(Proto.Fit(w.pos, w.rot, w.size, true)); }
            var sits = new Vector2(Ride.Ahead, Ride.Size_); if (link.State == LinkState.Connected && bikeTold != sits && Clock.Now > fitNext) { fitNext = Clock.Now + .3f; bikeTold = sits; link.Send(Proto.Bike(sits.x, sits.y)); }
        }
        /// <summary>The player has set the height of the other disk anew: with what is needed to find out one day why it was not right by itself.</summary>
        void Heights()
        {
            float low = Settings.Now.Low; if (float.IsNaN(lowTold)) lowTold = lowSeen = low; if (low != lowSeen) { lowSeen = low; lowAt = Clock.Now; } if (lowSeen == lowTold || Clock.Now - lowAt < 3) return;
            link.Log($"Disk des Gegners verstellt: {lowTold * -300:0.0} -> {low * -300:0.0} cm je 3 m, {(Rival != null ? "KI" : !Online ? "allein" : link.Host ? "Host" : "Gast")}, Abstand {Distance:0.0} m, eigene Augen {rig.Cam.transform.position.y:0.00}, eigener Arm {rig.LeftWrist.position.y:0.00}, Augen Mitspieler {peer.head.position.y:0.00}, Arm Mitspieler {peer.leftHand.position.y:0.00}, Boden berichtigt {Rig.Floor:0.00}, gemeinsamer Punkt seit {(SamePoint && alignedAt > 0 ? (Clock.Now - alignedAt) / 60 : 0):0} min, Brille seitdem {slept} mal aus"); lowTold = low;
        }
        float lowTold = float.NaN, lowSeen, lowAt, alignedAt; int slept;
        void Update()
        {
            Heights(); if (Clock.Step <= 0) diary.Frame(Time.unscaledDeltaTime); if (Leaving && Clock.Now > closeAt) Hang(); if (ride.Here && !view && (!Library.Ride || Rival == null && !(Online && SamePoint))) ride.Leave(); ride.Tick(); rig.Tick(); KeepRoom(); Seat(); PokeButton.Disk = arm.root; PokeButton.Front_ = !Cockpit.On || !view ? null : menu.Page != Page.Closed ? menu.Plate : view.Plate; PokeButton.Point(rig); Buttons(); arm.Side(Rig.Swapped); foeArm.Side(Rival == null && peer.mirrored); arm.root.gameObject.SetActive(rig.LeftTracked); var c = rig.Cam.transform; if (rig.LeftTracked) arm.Follow(new Pose(c.position, c.rotation), rig.LeftWrist);
            tip.gameObject.SetActive(rig.RightTracked); tip.position = rig.RightTip; signs.Tick(rig); Beam(); menu.Tick(); shelf.Tick(); PokeButton.OneHand = menu.Page == Page.Arm; PokeButton.Tick(rig, arm.root); link.Update(); ground.Around = Rival == null && SamePoint ? SharedSpace.Frame.position : (Vector3?)null; ground.Tick(!view && !meet.Busy && !ride.Here); if (Running && !Practice && Mathf.Abs(Distance - farTold) > 4 && Distance > 0) { farTold = Distance; link.Log($"Abstand jetzt {farTold:0} m, Augen {rig.Cam.transform.position.y:0.0} und {foeHead.position.y:0.0} m hoch"); } Sit(); Cover(); meet.Tick(); Measure(); PumpDuel();
            if (link.State == LinkState.Connected && Clock.Now >= nextPose)
            {
                nextPose = Clock.Now + 1f / PosesPerSecond;
                var mine = new PlayerPose { seq = ++seq, aligned = SharedSpace.Aligned, left = rig.LeftTracked, right = rig.RightTracked, mirrored = Rig.Swapped, rides = ride.On, stands = ride.Here && !ride.On, yaw = ride.Here ? ride.Yaw : 0, places = view ? ride.Mine : 0, rise = ride.Rise, bike = ride.Here ? ride.Place.position : Vector3.zero, head = SharedSpace.ToShared(new Pose(c.position, c.rotation)), leftHand = SharedSpace.ToShared(rig.LeftWrist), rightHand = SharedSpace.ToShared(new Pose(rig.RightTip, rig.RightWrist.rotation)) };
                if (rig.Seated && (Clock.Now > poseAgain || Proto.Moved(mine, sentPose))) { sentPose = mine; poseAgain = Clock.Now + .15f; link.Send(Proto.PoseMsg(mine), true); }      // who stands still sends almost nothing
                if (Ready && PeerReady) TryStart();
            }
            if (Rival != null) { Rival.Tick(rig.Cam.transform.position); foeHead = Rival.Head; foeWrist = Rival.Wrist; }
            bool real = PeerVisible && Rival == null && !Practice && !meet.Anew; bool show = PeerVisible || Rival != null; if (foeRoot.gameObject.activeSelf != show) foeRoot.gameObject.SetActive(show);
            if (show)
            {
                if (Rival == null) Follow(1 - Mathf.Exp(-Clock.Delta * 25)); foeTag.text = view || Rival != null ? "" : link.PeerName; foeTag.transform.position = foeHead.position + Vector3.up * .28f; foeTag.transform.rotation = Quaternion.LookRotation(foeTag.transform.position - c.position);
                bool anew = Rival == null && meet.Anew; foeRight.gameObject.SetActive(Rival == null && peer.right && !anew); foeArm.root.gameObject.SetActive(Rival != null || peer.left && !anew); foeArm.Follow(foeHead, foeWrist, Rival != null ? Rival.Size : 1);
            }
            veil ??= new Veil(); { Pose? disk = real && peer.left ? foeWrist : (Pose?)null, free = real && peer.right ? new Pose(foeRight.position - foeRight.forward * .16f, foeRight.rotation) : (Pose?)null; veil.Tick(real, foeHead, peer.mirrored ? free : disk, peer.mirrored ? disk : free, stature[1] > 1.2f ? Mathf.Clamp(stature[1] / 1.68f, .85f, 1.12f) : 1); }
            own ??= new OwnHands(rig.Joints); { Pose? disk = rig.LeftTracked ? rig.LeftWrist : (Pose?)null, free = rig.RightTracked ? rig.RightWrist : (Pose?)null; own.Tick(new Pose(c.position, c.rotation), Rig.Swapped ? free : disk, Rig.Swapped ? disk : free, own.Size(stature[0], ride.Here ? 0 : c.position.y), arm.root.gameObject.activeInHierarchy ? arm.root.position : (Vector3?)null); }
            Shake(); places.Tick(!view && !ride.On && (menu.Page == Page.Room || menu.Page == Page.Closed) && (Rival != null || link.State == LinkState.Connected && SamePoint), c.position, rig.Stand, Rival != null ? Rival.Feet : Rig.Feet(foeHead), PeerVisible || Rival != null);
            if (view)
            {
                bool gone = !Practice && link.State != LinkState.Connected; bool quiet = Running && !gone && peerAt > 0 && Clock.Now - peerAt > 10; awayFor = Running && (gone || quiet) ? awayFor + Mathf.Min(Clock.Delta, .1f) : 0;
                view.alert = view.over ? "" : awayFor >= 1 ? Txt.Of(gone ? "lost" : "quiet") : !Practice && meet.FoeWants ? Txt.Of("align.foe") : ""; view.Hide(menu.Page != Page.Closed);
            }
        }
        // ------------------------------------------------------------------ the handshake after a duel: both right hands meet, then everyone goes to their place and the next one begins
        float shakeFor, shakeRest, standFor; bool shaken; Vector3 stood, stoodFoe;
        /// <summary>They have shaken hands and are on the way to their places.</summary>
        public bool Shaken => shaken && Ready;
        void Shake()
        {
            float dt = Clock.Delta; shakeRest -= dt; if (Rival != null || !PeerVisible || !SamePoint || !SameGame || view && !view.Ended) { shakeFor = 0; if (view && !view.over) shaken = false; return; }
            bool near = rig.RightTracked && peer.right && Vector3.Distance(rig.RightTip, foeRight.position) < .2f; shakeFor = near && view ? shakeFor + dt : 0;      // only for the next duel after this one
            if (shakeFor > .35f && shakeRest <= 0)
            {
                shakeRest = 3; if (view) EndView(); var at = (rig.RightTip + foeRight.position) / 2; var gold = Look.Gold * 1.6f; { Sfx.Play("power", at); Sfx.Play("bell", at); rig.Buzz(1, .2f); Fx.Burst(at, gold, 70, .9f, .02f, .03f); Fx.Ring(at, .7f, gold, .6f, rig.Cam.transform.position - at); Fx.Ring(new Vector3(at.x, .03f, at.z), 2.4f, gold, 1); }
                notice = ""; shaken = true; standFor = 0; if (!ride.On) ride.Leave(); if (!Ready) { var d = sent = Deck.Worn; Ready = true; link.Send(Proto.Ready(true, ride.On ? rideSpot.position : SharedSpace.ToShared(new Pose(rig.Cam.transform.position, Quaternion.identity)).position, d.main, d.extra)); } menu.Show(Page.Closed); var e = rig.Cam.transform; Fx.Say(e.position + e.forward * 1.2f + Vector3.up * .1f, Txt.Of("shake.go"), Look.Gold, .07f, 2.6f, .05f);
            }
            if (!shaken || !Ready) { shaken = false; return; }
            // both stand still, far enough apart: it begins
            Vector3 a = rig.Cam.transform.position, b = foeHead.position; a.y = b.y = 0; if ((a - stood).magnitude > .25f || (b - stoodFoe).magnitude > .25f || !FarEnough) { stood = a; stoodFoe = b; standFor = 0; } else standFor += dt;
        }
        /// <summary>Both controllers alike, so that it makes no difference which arm wears the disk. In a duel: A or X = yes, use this card, held = the bluff (Rig.Calling); B or Y = no, held = no to every question whether to react (Rig.Refusing). Everything else is a key on the disk.</summary>
        void Buttons()
        {
            if (rig.Down(Btn.Menu)) { menu.Toggle(); rig.UseKeys(); return; } bool a = rig.Down(Btn.A) || rig.Down(Btn.X), b = rig.BackDown;
            if (menu.Page != Page.Closed && view) { if (b && !(menu.Page == Page.Align && meet.Begun)) menu.Show(Page.Closed); rig.UseKeys(); return; }      // who holds their fists out easily touches B or Y
            if (shelf.Open) { if (a) shelf.Pick(); else if (b) shelf.Hide(); rig.UseKeys(); return; } if (!view) { rig.UseKeys(); if (b) menu.GoBack(); if ((menu.Page == Page.Room || menu.Page == Page.Closed && SamePoint) && (Online || Rival != null) && a && !(ride.On && Ready)) { SetReady(!Ready); menu.Show(Page.Room); } return; }
            if (b && view.Shut()) { rig.UseKeys(); return; }      // a press that closed something is no answer to a question as well
            if (rig.Tapped(Btn.A) || rig.Tapped(Btn.X)) view.YesKey(); else if (rig.Tapped(Btn.B) || rig.Tapped(Btn.Y) || rig.MiddleTapped) view.NoKey();
        }
        /// <summary>A short ray out of the right controller; it reaches to the key it means.</summary>
        void Beam()
        {
            if (!beam) { beam = new GameObject("Strahl").AddComponent<LineRenderer>(); beam.sharedMaterial = Look.Mat(Look.Mint); beam.startWidth = .0016f; beam.endWidth = .0008f; beam.positionCount = 2; } beam.enabled = rig.Beam.HasValue; if (!(rig.Beam is Ray r)) return;
            beam.SetPosition(0, r.origin); beam.SetPosition(1, PokeButton.Aimed != null ? PokeButton.AimedAt : r.GetPoint(.3f));
        }
        void OnDestroy() { if (diary != null) Application.logMessageReceived -= diary.Seen; Application.lowMemory -= Tight; Rival?.Dispose(); host?.Stop(); link.Close(); }
    }
}
