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
    public enum Page { Closed, Main, Room, Align, Deck, Settings, Arm, Help, Files, Bike }

    /// <summary>All menu pages. The MENU key on the arm device opens and closes them.</summary>
    public class Menu
    {
        readonly Game game; Panel panel; public Panel Plate => panel; TextMeshPro info; public Page Page { get; private set; }
        public Menu(Game g) { game = g; }
        public void Toggle() { if (Page == Page.Closed) Show(Page.Main); else Show(Page.Closed); }

        PokeButton Key(float x, float y, float w, string s, Color c, Action a, float h = .046f, float size = .015f) => panel.Key(x, y, w, h, s, c, a, size);
        void Info(float y, float h, float size = .0145f, float w = .4f, TextAlignmentOptions al = TextAlignmentOptions.TopLeft) => info = panel.Text(-w / 2, y, w, h, size, "", Look.Paper, al);
        /// <summary>No page has an X: the way out is always the same key at the bottom left, and the menu key closes everything.</summary>
        void Open(string title, Vector2 size, Page p)
        {
            Pose? at = panel != null && panel.root ? new Pose(panel.root.position, panel.root.rotation) : (Pose?)null; Close(); Page = p; panel = new Panel(title, size);
            if (at.HasValue) panel.At(at.Value.position, at.Value.rotation); else panel.Place(game.rig.Cam.transform, 0, .46f, .1f); Low();
        }
        /// <summary>5D's, while a duel runs: the page lies low and comes along.</summary>
        void Low() { if (Cockpit.On) { var s = Cockpit.Seat(panel.size); panel.At(s.position, s.rotation); } }
        void Close() { way = null; fan?.Dispose(); fan = null; panel?.Dispose(); panel = null; info = null; desk?.Dispose(); desk = null; }
        /// <summary>The key B outside a duel: the same way as the key "back" of the open page. In the common room there is none, leaving it is always pressed on purpose.</summary>
        public void GoBack() { if (desk != null) desk.GoBack(); else if (way is Page p) { Sfx.Play("draw"); Show(p); } else if (Page == Page.Main || Page == Page.Files) Show(Page.Closed); }
        Page? way;
        void Back(Page p = Page.Main) { way = p; Key(-panel.size.x / 2 + .07f, -panel.size.y / 2 + .035f, .11f, Txt.Of("back"), Look.Slate, () => Show(p)); }

        public void Show(Page p)
        {
            if (p == Page.Room && game.InDuel) return; if (Page == Page.Room && p != Page.Room) game.SendAway();      // the duel has begun already; and without its two keys the AI does not stay behind
            if (Page == Page.Deck && p != Page.Deck) game.RestDeck(); if (p != Page.Closed && p != Page.Room) game.shelf.Hide();
            if (p == Page.Closed) { Close(); Page = p; return; }
            switch (p)
            {
                case Page.Main: Main(); break; case Page.Room: Room(); break; case Page.Align: Align(); break; case Page.Deck: DeckPage(); break; case Page.Settings: SettingsPage(); break;
                case Page.Arm: Arm(); break; case Page.Help: Help(); break; case Page.Files: Files(); break; case Page.Bike: BikePage(); break;
            }
            Tick();
        }

        DiskFan fan;
        /// <summary>Outside a duel there is no panel: a few cards rise from the duel disk. The decks are not among them: they open by pressing the deck in the disk.</summary>
        void OnDisk()
        {
            Close(); Page = Page.Main; fan = new DiskFan(game.arm); bool on = game.link.Wanted && !game.Leaving; if (on || game.ride.Here) fan.Add(Txt.Of("d.leave"), Look.Red, game.Disconnect);
            if (on) fan.Add(Txt.Of("d.room"), Look.Green, () => Show(Page.Room)); else { fan.Add(Txt.Of("d.multi"), Look.Blue, game.Open); fan.Add(Txt.Of("d.bot"), Look.Amber, game.OpenRival); }
            fan.Add(Txt.Of("d.settings"), Look.Slate, () => Show(Page.Settings));
        }
        void Main()
        {
            if (!game.InDuel) { OnDisk(); return; }
            // in a duel only two things: the way out, red, one press and one is out, and the options. A rematch is offered by the window at the end
            bool bike = game.MayRide; float up = bike ? .0325f : 0; Open(Txt.Of("title"), new Vector2(.44f, .25f + 2 * up), Page.Main); Key(0, .05f + up, .38f, Txt.Of("room.leave"), Look.Red, game.Disconnect, .056f, .018f);
            if (bike) Key(0, up - .015f, .38f, Txt.Of(game.ride.On ? "bike.off" : "bike.on"), Look.Slate, () => { if (game.ride.On) game.ride.GetOff(); else game.ride.GetOn(); Show(Page.Closed); });
            Key(0, -.015f - up, .38f, Txt.Of("settings"), Look.Slate, () => Show(Page.Settings)); info = panel.Text(-.08f, -.09f - up, .28f, .04f, .013f, "", Look.Paper, TextAlignmentOptions.Center); Back(Page.Closed);
        }
        void Room()
        {
            // no panel: between the players there has to be room for the fists. Words float in front (see Meet), the choices stand on the disk
            Close(); Page = Page.Room; room = RoomState; fan = new DiskFan(game.arm);
            // the AI stands in front of the player at once, the own steps make the field larger or smaller; it needs a yes and a no, nothing else
            if (game.Rival != null) { fan.Add(Txt.Of("d.cancel"), Look.Red, game.Disconnect); fan.Add(Txt.Of("d.start"), Look.Green, () => game.SetReady(true)); return; }
            if (!game.Online) { fan.Add(Txt.Of("d.cancel"), Look.Red, game.Disconnect); return; } fan.Add(Txt.Of("d.leave"), Look.Red, game.Disconnect);
            if (game.SameGame && game.SamePoint) fan.Add(Txt.Of(game.Ready ? "d.unready" : "d.ready"), game.Ready ? Look.Slate : Look.Green, () => { game.SetReady(!game.Ready); Show(Page.Room); });
            // the two ways to line up, until the own place is confirmed
            bool points = game.meet.way == Meet.Way.Spots; if (game.SameGame && !game.Ready) fan.Add(Txt.Of(points ? "meet" : "d.spots"), Look.Slate, () => game.meet.Open(points ? Meet.Way.Fists : Meet.Way.Spots));
        }
        int room; int RoomState => (game.Online ? 1 : 0) | (game.SameGame ? 2 : 0) | (game.SamePoint ? 4 : 0) | (game.Ready ? 8 : 0) | (game.meet.way == Meet.Way.Spots ? 16 : 0);
        string RoomNote()
        {
            if (game.Rival != null) return game.notice != "" ? $"<color=#FFC857>{game.notice}</color>" : ""; var l = game.link; if (!game.Online) return $"<size=80%><color=#93A3B3>{l.LastLog}</color></size>"; string sc = Rivalry.Score(l.PeerName, Library.Goat); return $"<color=#6FE3C1>{l.PeerName}</color>  <size=80%><color=#93A3B3>{Mathf.RoundToInt(l.RttMs)} ms</color></size>" + (sc != "" ? "  " + sc : "");
        }

        // ------------------------------------------------------------------ common room: see Meet
        /// <summary>Only in a duel, for somebody whose app has started anew: fist against fist needs free space between the players, so there is no panel.</summary>
        void Align() { Close(); Page = Page.Align; }

        float nextAccess;
        public void Tick()
        {
            TickFiles(); if (fan != null) { if (Page == Page.Files) { fan.Tick(""); return; } if (Page == Page.Room && room != RoomState) { Show(Page.Room); return; } fan.Tick(Page == Page.Room ? RoomNote() : game.notice != "" ? $"<color=#FFC857>{game.notice}</color>" : Deck.WornName); return; }
            if (desk != null) { desk.Tick(); return; } if (panel == null || !panel.root) return; Low(); var cam = game.rig.Cam.transform; if (!Cockpit.On && Vector3.Distance(cam.position, panel.root.position) > 1.3f) panel.Place(cam);
            switch (Page)
            {
                case Page.Main: info.text = game.notice != "" ? $"<color=#FFC857>{game.notice}</color>" : game.InDuel ? $"<color=#93A3B3>{game.Away}</color>" : Deck.WornName; break;
                case Page.Arm: Drag(); break; case Page.Bike: game.ride.Try(); break; case Page.Help: if (byCtl != Controllers) Show(Page.Help); break;
            }
        }

        // ------------------------------------------------------------------ settings
        /// <summary>On the left what it is, on the right what it can be: both choices are there, the one that holds shines.</summary>
        void SettingsPage()
        {
            var s = Settings.Now; bool duel = game.InDuel, align = game.CanRealign; Open(Txt.Of("settings"), new Vector2(.46f, (duel && !align ? .464f : .506f) + (Library.Ride ? .042f : 0)), Page.Settings); float y = panel.size.y / 2 - .085f; const float h = .036f;
            void Set(Action a) { a(); Settings.Save(); if (Page == Page.Settings) Show(Page.Settings); }
            void Name(string t) => panel.Text(-.205f, y, .2f, h, .0145f, Txt.Of(t), Look.Paper, TextAlignmentOptions.Left);
            void Pair(string t, string a, string b, bool first, Action other)
            {
                Name(t); void One(float x, string n, bool on) => Key(x, y, .1f, n, on ? Look.Mint : Look.Slate, () => { if (!on) Set(other); }, h, .0135f); One(.056f, a, first); One(.16f, b, !first); y -= .042f;
            }
            void Switch(string t, bool on, Action other) => Pair(t, Txt.Of("on"), Txt.Of("off"), on, other);
            if (!duel && game.Follows) { panel.Text(-.205f, y, .41f, h, .0135f, Txt.Of("game.host", game.link.PeerName), Look.Dim, TextAlignmentOptions.Left); y -= .042f; }
            else if (!duel) { Name("set.game"); for (int k = 0; k < 3; k++) { int g = k == 0 ? 1 : k == 1 ? 0 : 2; bool on = Library.Game == g; Key(.0395f + k * .0685f, y, .067f, Txt.FormatName(g), on ? Look.Mint : Look.Slate, () => { if (!on) Set(() => game.Choose(g)); }, h, .0135f); } y -= .042f; }
            Pair("set.lang", "Deutsch", "English", s.german, () => { s.german = !s.german; CardFace.Forget(); game.arm.Relabel(); });
            Name("set.sound"); foreach (int k in new[] { -1, 1 }) Key(.108f + k * .077f, y, .05f, k < 0 ? "-" : "+", Look.Slate, () => Set(() => { s.sound = Mathf.Clamp01(Mathf.Round(s.sound * 5 + k) / 5f); Sfx.Play("summon"); }), h); panel.Text(.06f, y, .096f, h, .0135f, Mathf.RoundToInt(s.sound * 100) + " %", Look.Paper, TextAlignmentOptions.Center); y -= .042f;
            Switch("set.music", s.song, () => s.song = !s.song);
            // which arm, and right below how it sits there
            Pair("set.disk", Txt.Of("set.l"), Txt.Of("set.r"), !s.leftHanded, () => s.leftHanded = !s.leftHanded); Key(.108f, y, .204f, Txt.Of("set.fit"), Look.Slate, () => Show(Page.Arm), h, .0135f); y -= .042f;
            Switch("set.draw", s.autoDraw, () => s.autoDraw = !s.autoDraw); Switch("set.short", s.shortShows, () => s.shortShows = !s.shortShows);
            Key(duel ? .108f : .056f, y, duel ? .204f : .1f, Txt.Of("set.help"), Look.Slate, () => Show(Page.Help), h, .0135f); if (!duel) Key(.16f, y, .1f, Txt.Of("set.files"), Look.Slate, () => { Show(Page.Closed); CheckFiles(true); }, h, .0135f);
            if (Library.Ride) { y -= .042f; Key(0, y, .42f, Txt.Of("set.bike"), Look.Slate, () => Show(Page.Bike), h, .0135f); }
            // only if the field really stands wrong: nothing one gets to in passing, and it takes a second press
            if (align && game.Rival == null) { y -= .042f; bool waits = game.meet.Wants; Key(0, y, .42f, Txt.Of(waits ? "align.wait" : "set.align"), waits || game.meet.FoeWants ? Look.Amber : Look.Slate, () => { game.Realign(); if (Page == Page.Settings) Show(Page.Settings); }, h, .0135f); }
            else if (align) { y -= .042f; bool really = Clock.Now < alignAsked; Key(0, y, .42f, Txt.Of(really ? "align.sure" : "set.align"), really ? Look.Amber : Look.Slate, () => { if (Clock.Now >= alignAsked) { alignAsked = Clock.Now + 5; Show(Page.Settings); } else { alignAsked = 0; game.Realign(); } }, h, .0135f); }
            // out of the game for good: not in a duel, there the only way out is to leave the room
            Back(); if (!duel) Key(.108f, -panel.size.y / 2 + .035f, .204f, Txt.Of("quit"), Look.Red, game.Quit);
        }
        float alignAsked;
        bool Controllers => !Headset.Now.Hands || game.rig.DiskByController;
        /// <summary>Only what the player holds right now, in short words: on the left always the key or the movement, on the right always what it does.</summary>
        void Help() { byCtl = Controllers; Open(Txt.Of("set.help"), new Vector2(.38f, byCtl ? .33f : .28f), Page.Help); Info(.003f, byCtl ? .22f : .17f, .012f, .34f); info.lineSpacing = 18; info.text = string.Join("\n", (byCtl ? Txt.Of("help.ctl", Settings.Now.leftHanded ? "X" : "A", Settings.Now.leftHanded ? "Y" : "B") : Txt.Of("help.hands")).Split('\n').Select(l => l.Split('|')).Select(l => $"<color=#FFC857>{l[0]}</color><pos=43%>{l[1]}")); Back(Page.Settings); }

        /// <summary>The motorbike on the own bicycle: it stands there while the page is open, the hands stay where the real handlebar is.</summary>
        void BikePage()
        {
            Open(Txt.Of("set.bike"), new Vector2(.36f, .27f), Page.Bike); var s = Settings.Now; void Done() { s.bikeAhead = Mathf.Clamp(Mathf.Round(s.bikeAhead * 100) / 100, -.6f, .6f); s.bikeSize = Mathf.Clamp(Mathf.Round(s.bikeSize * 100) / 100, .6f, 1.5f); Settings.Save(); Debug.Log($"[Duell] Motorrad: {s.bikeAhead * 100:0} cm, {s.bikeSize * 100:0} %"); Show(Page.Bike); }
            void Row(float y, string t, string v, Action<int> step) { Key(-.13f, y, .05f, "-", Look.Slate, () => { step(-1); Done(); }); panel.Text(-.1f, y, .2f, .04f, .0145f, Txt.Of(t) + $"\n<size=85%><color=#93A3B3>{v}</color></size>", Look.Paper, TextAlignmentOptions.Center); Key(.13f, y, .05f, "+", Look.Slate, () => { step(1); Done(); }); }
            Row(.045f, "bike.ahead", $"{s.bikeAhead * 100 + 0f:0} cm", d => s.bikeAhead += d * .01f); Row(-.015f, "arm.size", $"{s.bikeSize * 100:0} %", d => s.bikeSize += d * .01f);
            Key(.085f, -.1f, .15f, Txt.Of("arm.reset"), Look.Slate, () => { s.bikeAhead = 0; s.bikeSize = 1; Done(); }); Back(Page.Settings);
        }

        bool coarse, moving, byCtl; Pose grip;
        /// <summary>Controllers, besides the keys: the free hand grips and the disk goes along with it until it lets go. Never with bare hands: there only the keys change a number, whatever the headset sees or loses.</summary>
        void Drag()
        {
            var rig = game.rig; bool on = rig.RightGrab && rig.LeftTracked && rig.DiskByController && !game.InDuel; var w = rig.RightWrist; var h = game.arm.hold; if (!on) { if (moving) { moving = false; ArmFit.Now.Save(); Sfx.Play("place", h.position); Show(Page.Arm); } else if (byCtl != rig.DiskByController) Show(Page.Arm); return; }
            if (!moving) { moving = true; var i = Quaternion.Inverse(w.rotation); grip = new Pose(i * (h.position - w.position), i * h.rotation); rig.Buzz(.5f, .04f); } game.arm.Moved(new Pose(w.position + w.rotation * grip.position, w.rotation * grip.rotation), ArmFit.Now, rig.DiskByController);
        }
        void Arm()
        {
            Open(Txt.Of("set.arm"), new Vector2(.47f, .45f), Page.Arm); byCtl = game.rig.DiskByController; var fit = ArmFit.Now; var part = fit.Of(byCtl); var off = ArmFit.Off(part, byCtl); float full = Headset.Now.Disk(byCtl).size; void Done() { fit.Save(); Show(Page.Arm); }
            void Row(float x, float y, string s, Action<int> step) { Key(x - .08f, y, .045f, "-", Look.Slate, () => { step(-1); Done(); }); panel.Text(x - .055f, y, .11f, .04f, .0135f, s, Look.Paper, TextAlignmentOptions.Center); Key(x + .08f, y, .045f, "+", Look.Slate, () => { step(1); Done(); }); }
            string[] ax = { "arm.along", "arm.across", "arm.up" };
            for (int i = 0; i < 3; i++) { int n = i; Row(-.115f, .135f - i * .054f, Txt.Of(ax[i]) + $"\n<size=75%><color=#93A3B3>{Mathf.Round(off.pos[n] * (n == 2 ? -1000 : 1000)) + 0f:0} mm</color></size>", d => part.pos[n] += d * (n == 2 ? -1 : 1) * (coarse ? .01f : .001f)); Row(.115f, .135f - i * .054f, Txt.Of("arm.turn", i + 1) + $"\n<size=75%><color=#93A3B3>{ArmFit.Turns(off.rot)[n]:0.#}°</color></size>", d => ArmFit.Turn(part, n, d * (coarse ? 10f : 1f))); }
            Row(-.115f, -.027f, Txt.Of("arm.size") + $"\n<size=75%><color=#93A3B3>{off.size * 100:0} %</color></size>", d => part.size = Mathf.Clamp(part.size + d * (coarse ? .05f : .01f) * full, .2f, 5));
            Key(.115f, -.19f, .205f, Txt.Of("arm.reset"), Look.Slate, () => { fit.Reset(byCtl); if (Settings.Now.foeLow < 9) { Settings.Now.foeLow = 99; Settings.Save(); } Done(); }); Key(.115f, -.027f, .205f, Txt.Of(coarse ? "arm.coarse" : "arm.fine"), Look.Slate, () => { coarse = !coarse; Show(Page.Arm); }, .046f, .013f); if (!game.InDuel && byCtl) panel.Text(-.215f, -.068f, .43f, .03f, .0125f, Txt.Of("arm.grab"), Look.Dim, TextAlignmentOptions.Center);
            // only what is in use right now is changed; both are written here, to be compared. Where there are only controllers there is nothing to tell apart
            if (Headset.Now.Hands)
            {
                panel.Text(-.215f, -.098f, .43f, .024f, .0125f, Txt.Of("arm.now", Txt.Of(byCtl ? "arm.ctl" : "arm.hand")), Look.Gold, TextAlignmentOptions.Center);
                panel.Text(-.215f, -.122f, .43f, .022f, .0115f, Txt.Of("arm.hand") + ":   " + ArmFit.Line(fit.hand, false), byCtl ? Look.Dim : Look.Paper, TextAlignmentOptions.Center); panel.Text(-.215f, -.144f, .43f, .022f, .0115f, Txt.Of("arm.ctl") + ":   " + ArmFit.Line(fit.controller, true), byCtl ? Look.Paper : Look.Dim, TextAlignmentOptions.Center);
            }
            else if (Headset.Now.LiftsRow) Row(0, -.118f, Txt.Of("arm.foe") + $"\n<size=75%><color=#93A3B3>{Mathf.Round((Settings.Now.Low - Headset.Now.Lifts) * -300) + 0f:0} cm / 3 m</color></size>", d => { Settings.Now.foeLow = Mathf.Clamp(Settings.Now.Low - d * (coarse ? 5 : 1) / 300f, -.4f, .4f); Settings.Save(); });
            Back(Page.Settings);
        }

        // ------------------------------------------------------------------ card pictures from the net once, and what lies in the Download folder
        /// <summary>What the slip over the disk says; until when, 0 = as long as the page with the choice is open.</summary>
        string fileText = ""; float fileUntil; bool busy, missing, hadAccess = true, wantsAccess; FileNote note;
        /// <summary>Only when something is missing: two cards on the disk, what it is about stands on the slip above them. Everything else goes on without it.</summary>
        void Files()
        {
            Close(); Page = Page.Closed; if (busy || hadAccess && !missing) return; Page = Page.Files; fan = new DiskFan(game.arm); fan.Add(Txt.Of("files.skip"), Look.Slate, () => Show(Page.Closed));
            if (!hadAccess) fan.Add(Txt.Of("files.allow"), Look.Green, () => { wantsAccess = true; ZipImport.AskAccess(); }); else fan.Add(Txt.Of("files.search"), Look.Green, () => CheckFiles(true));
        }
        /// <summary>At every start: unpack what lies in Download, then say what is still missing. Stays silent when all is there. The game can be played all the while: only the pictures and models that are not there yet are missing.</summary>
        public void CheckFiles(bool asked) { if (!busy && !game.InDuel) Runner.I.StartCoroutine(Check(asked)); }
        IEnumerator Check(bool asked)
        {
            busy = true; ZipImport.InDuel = () => game.InDuel; if (Page == Page.Files) Show(Page.Closed); fileText = ""; hadAccess = ZipImport.Access; if (hadAccess) wantsAccess = false; string report = ""; bool any = false;
            ZipImport.Tidy(Library.Root); if (hadAccess) foreach (var pack in new[] { ZipImport.Content, ZipImport.Cross, ZipImport.Holos, ZipImport.Own })
                foreach (var zip in ZipImport.Find(pack)) { any = true; yield return ZipImport.Take(pack, zip, Library.Root, s => report += s + "\n", ok => { if (ok) Library.FilesChanged(); }); }
            busy = false; ArtLoad.Start(() => game.InDuel, ArtEnd); bool art = Library.HasArt || ArtLoad.Running, mod = Library.HasModels; missing = !art || !mod; bool choose = missing || !hadAccess && asked;
            if (choose) report += !hadAccess ? Txt.Of("files.access") : Txt.Of("files.missing", string.Join(", ", new[] { art ? null : Txt.Of("files.art"), mod ? null : Txt.Of("files.models") }.Where(x => x != null)));
            else if (report == "") report = any ? Txt.Of("files.ready") : asked ? Txt.Of("files.none") : "";
            fileText = report.Trim(); fileUntil = Clock.Now + (fileText.Length < 24 ? 5 : fileText.Length < 60 ? 8 : 20); if (any) Sfx.Play("draw", game.arm.hold.position); if (choose && Page == Page.Closed && !game.InDuel && !game.shelf.Busy) { Show(Page.Files); fileUntil = 0; }
        }
        /// <summary>The pictures are all there, or why not. Right after the message of the files, never instead of the choice on the disk.</summary>
        void ArtEnd(string why) { if (busy || Page == Page.Files) return; fileText = why == "" ? Txt.Of("files.ready") : why; fileUntil = Clock.Now + (why == "" ? 5 : 10); }
        void TickFiles()
        {
            if (!hadAccess && !busy && (wantsAccess || Page == Page.Files) && Clock.Now > nextAccess) { nextAccess = Clock.Now + 1.5f; if (ZipImport.Access) CheckFiles(true); }
            if (!busy && fileText != "" && (fileUntil > 0 ? Clock.Now > fileUntil : Page != Page.Files)) fileText = ""; note ??= new FileNote(game.arm);
            bool pics = !busy && fileText == "" && ArtLoad.Running; note.Tick(busy ? ZipImport.Now : pics ? Txt.Of("files.unpack", Txt.Of("files.pics"), Mathf.FloorToInt(ArtLoad.Part * 100)) : fileText, busy ? ZipImport.Part : pics ? ArtLoad.Part : -1, game.InDuel || game.shelf.Busy, fan != null);
        }

        // ------------------------------------------------------------------ building decks with the hands: see DeckDesk
        DeckDesk desk;
        void DeckPage() { Close(); Page = Page.Deck; desk = new DeckDesk(game); }
    }
}
