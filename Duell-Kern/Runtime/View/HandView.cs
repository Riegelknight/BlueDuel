using System.Collections.Generic;
using System.Linq;
using Duell.Rules;
using UnityEngine;

namespace Duell
{
    /// <summary>The own hand stands as a fan in the room, at the height of the duel disk and on the side of the free hand; the opponent's hand stands beside their disk in the same way and shows its backs.</summary>
    public class HandView
    {
        public class Item { public int uid; public CardObj card; public Vector3 pos, seat; public Quaternion rot; public bool held, fresh; public float dim, rise; }
        public readonly List<Item> items = new List<Item>(); readonly bool mine; float width; Quaternion yaw = Quaternion.identity, body = Quaternion.identity; Vector3 anchor; float shift, aim, high, brow, calm, calmFor, lowFor, awayFor, backFor, goneFor, moveFor; Quaternion turned = Quaternion.identity; bool placed, known, turning, away, going, nods;
        public Item hover; /// <summary>Out of sight while a pile is looked through.</summary>
        public bool hidden; /// <summary>Grey and a little lower while a pile is looked through: still there, but out of the way and not to be taken.</summary>
        public bool pale; float paleNow; /// <summary>The same as long as the log is open or a card is read that does not belong to this hand.</summary>
        public bool other; bool Grey => pale || other; /// <summary>While a card of the hand is to be chosen: the ones that fit. They stand out a little, the others turn grey.</summary>
        public HashSet<int> only;
        public HandView(bool mine, float size = 1) { this.mine = mine; width = .059f; this.size = size; }
        /// <summary>As wide as the cards on the disk of the same player, so both grow together.</summary>
        public float Width { set => width = value / size; }
        /// <summary>1 = a person. For someone larger everything is worked out as for a person and then grown with the room around it.</summary>
        readonly float size;
        /// <summary>The middle of the fan.</summary>
        public Vector3 Middle => (anchor + yaw * new Vector3(0, -.30f, .43f)) * size;
        /// <summary>A place above the outer end of the fan, still within sight: for cards that are only shown. more: further out in degrees; y, z: as seen from the eyes.</summary>
        public Vector3 Outside(int side, float more, float y, float z) => anchor + Vector3.up * Mathf.Max(0, -.1f - shift) + body * Quaternion.Euler(0, (Mathf.Min(aside + 14, 52) + more) * side, 0) * new Vector3(0, y, z);
        /// <summary>For what is put around the fan: how it is tilted, how wide it is, how far its ends hang down.</summary>
        public Quaternion Face => Quaternion.LookRotation(yaw * new Vector3(0, -.42f + shift * 1.4f, 1)); public float Wide => Mathf.Max(0, items.Count - 1) * Mathf.Min(width * 1.08f, .46f / Mathf.Max(1, items.Count)) + width;

        /// <summary>from: where a new card starts (deck on the arm), it then flies into the fan.</summary>
        public void Sync(Board b, int player, System.Func<Vector3> from, HashSet<int> hide = null)
        {
            var now = b.In(Loc.Hand, player).OrderBy(c => c.seq).ToList();
            foreach (var i in items.Where(i => !now.Any(c => c.uid == i.uid)).ToList()) { i.card.Dispose(); items.Remove(i); if (hover == i) hover = null; }
            foreach (var c in now)
            {
                if (hide != null && hide.Contains(c.uid)) continue; var it = items.Find(i => i.uid == c.uid);
                if (it == null) { it = new Item { uid = c.uid, card = new CardObj(null, width, c.id), pos = from() / size, rot = yaw, fresh = true }; items.Add(it); }
                it.card.Set(c.id);
            }
            items.Sort((x, y) => Seq(now, x.uid).CompareTo(Seq(now, y.uid)));
        }
        static int Seq(List<Rec> l, int uid) { int i = l.FindIndex(c => c.uid == uid); return i < 0 ? 99 : i; }

        /// <summary>How far to the side the fan stands, in degrees; about there the free hand rests.</summary>
        const float Aside = 50, Most = 78; float aside = Aside, asideTo = Aside;
        /// <summary>The fan never stands inside the disk: when the blades reach over to that side, it moves further out.</summary>
        float Clear(System.Func<Vector3, bool> disk, float gap, int side)
        {
            bool Hits(float a, float more) { var q = body * Quaternion.Euler(0, a * side, 0); float half = (items.Count - 1) / 2f * gap + width / 2 + more; for (int i = 0; i <= 6; i++) for (int y = -1; y <= 1; y++) if (disk(anchor + q * new Vector3(Mathf.Lerp(-half, half, i / 6f), -.30f + y * .05f, .43f))) return true; return false; }
            if (disk == null || items.Count == 0) return asideTo; if (!Hits(asideTo, .01f) && (asideTo <= Aside || Hits(asideTo - 9, .03f))) return asideTo; for (float a = Aside; a < Most; a += 3) if (!Hits(a, .03f)) return a; return Most;
        }
        /// <summary>
        /// The fan stands still in the room: beside the player on the side of the free hand, at the height of the disk, with the field free in between. It is set out by the field, not by the glance and not by the arm:
        /// neither looking around nor moving the disk stirs it. It comes along calmly only when the player really walks away, turns the back to the field, or holds the disk at another height for good.
        /// </summary>
        /// <param name="eye">head of the player who holds the cards</param><param name="side">1 = the right hand plays, -1 = the left one</param><param name="level">the disk, if it is seen</param><param name="ahead">the far end of the field</param>
        public void Tick(Vector3 eye, Quaternion look, Vector3? finger, Ray? beam = null, int side = 1, Vector3? level = null, Vector3? ahead = null, System.Func<Vector3, bool> disk = null)
        {
            if (size != 1) { eye /= size; level /= size; ahead /= size; if (disk != null) { var real = disk; disk = p => real(p * size); } }
            float dt = Time.deltaTime; Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up); var f = Flat(look * Vector3.forward); var glance = f.sqrMagnitude < .06f ? body : Quaternion.LookRotation(f);
            if (!placed) { anchor = eye; brow = eye.y; } var there = glance; if (ahead is Vector3 g) { var way = Flat(g - anchor); there = way.sqrMagnitude > .25f ? Quaternion.LookRotation(way) : away ? glance : body; }
            // only who stands with the back to the field for a while has the cards on the other side
            float off = Quaternion.Angle(body, glance); if (away && Quaternion.Angle(there, glance) < 40) { backFor += dt; if (backFor > .6f) { away = false; backFor = awayFor = 0; } } else { backFor = 0; awayFor = off > 80 ? awayFor + dt : 0; if (awayFor > 2) { away = true; turned = glance; awayFor = 0; } } var want = away ? turned : there;
            // the height of the disk counts once it is held still; lowering the arm changes nothing
            bool raised = level.HasValue && eye.y - level.Value.y < .7f && Flat(level.Value - eye).magnitude > .17f; if (raised && Mathf.Abs(level.Value.y - calm) < .03f) calmFor += dt; else { calmFor = 0; if (raised) calm = level.Value.y; }
            float Fit(float y) => Mathf.Clamp(y, eye.y - .66f, eye.y - .32f); if (!placed) aim = high = level is Vector3 l ? Fit(l.y + .04f) : eye.y - .42f;
            if (calmFor > (known ? .7f : .2f)) { float to = Fit(calm + .04f); if (!known || Mathf.Abs(to - aim) > .06f) aim = to; known = true; } lowFor = Mathf.Abs(Fit(aim) - aim) > .04f ? lowFor + dt : 0; if (lowFor > .7f) aim = Fit(aim);
            float gone = Flat(eye - anchor).magnitude, turn = Quaternion.Angle(body, want); if (!placed) { body = want; placed = true; }
            // a hand that is just reaching into the fan finds it where it was
            bool near = false; if (finger is Vector3 p0 && items.Count > 0) { var q = Quaternion.Inverse(yaw) * (p0 - anchor); near = Mathf.Abs(q.x) < Wide / 2 + .07f && Mathf.Abs(q.y + .30f) < .13f && Mathf.Abs(q.z - .43f) < .15f && gone < .4f; }
            if (turn > 12) turning = true; else if (turn < 1) turning = false; goneFor = gone > .22f ? goneFor + dt : 0; if (goneFor > .3f || gone > .45f) going = true; else if (gone < .02f) going = false; if (Mathf.Abs(eye.y - brow) > .08f) nods = true; else if (Mathf.Abs(eye.y - brow) < .01f) nods = false;
            if (!near) { if (turning) body = Quaternion.Slerp(body, want, 1 - Mathf.Exp(-dt * 3.5f)); if (going) anchor = Vector3.Lerp(anchor, new Vector3(eye.x, anchor.y, eye.z), 1 - Mathf.Exp(-dt * 4)); high = Mathf.Lerp(high, aim, 1 - Mathf.Exp(-dt * 4)); if (nods) brow = Mathf.Lerp(brow, eye.y, 1 - Mathf.Exp(-dt * 4)); }
            anchor.y = high + .30f; shift = Mathf.Clamp(anchor.y - brow, -.4f, .06f); yaw = body * Quaternion.Euler(0, aside * side, 0);
            int n = items.Count; float gap = Mathf.Min(width * 1.08f, .46f / Mathf.Max(1, n)); { float to = Clear(disk, gap, side); moveFor = !near && Mathf.Abs(to - asideTo) > .5f ? moveFor + dt : 0; if (moveFor > (to > asideTo ? .8f : 3)) { asideTo = to; moveFor = 0; } } aside = Mathf.Lerp(aside, asideTo, 1 - Mathf.Exp(-dt * 4)); var before = hover; hover = null; paleNow = Mathf.MoveTowards(paleNow, Grey ? 1 : 0, dt * 4); if (Grey) { finger = null; beam = null; }
            // the chosen card rises: its place in the fan counts as well, otherwise it would slip away from under the finger or the beam, fall back, rise again ...
            if (mine && finger.HasValue && !hidden) { float best = .055f; foreach (var i in items) for (int w = 0; w < (i == before ? 2 : 1); w++) { if (i.held) continue; var d = Quaternion.Inverse(i.rot) * (finger.Value - (w == 0 ? i.pos : i.seat)); if (Mathf.Abs(d.x) < Mathf.Max(gap, .05f) && Mathf.Abs(d.y) < width * .9f && Mathf.Abs(d.z) < .09f) { float s = Mathf.Abs(d.x) + Mathf.Abs(d.z) * .3f - (i == before ? .008f : 0); if (s < best) { best = s; hover = i; } } } }
            // the hand is among the cards: the one beside it rises, taking it is up to the trigger or thumb and finger
            if (mine && hover == null && finger.HasValue && !hidden && n > 0) { var q = Quaternion.Inverse(yaw) * (finger.Value - anchor); if (Mathf.Abs(q.x) < (n - 1) / 2f * gap + .05f && q.y > -.375f && q.y < -.225f && q.z > .32f && q.z < .54f) { var c = items[Mathf.Clamp(Mathf.RoundToInt(q.x / gap + (n - 1) / 2f), 0, n - 1)]; if (!c.held) hover = c; } }
            // from a little further away the controller points at the card
            if (mine && hover == null && beam is Ray r && !hidden)
            {
                float best = 1; foreach (var i in items) for (int w = 0; w < (i == before ? 2 : 1); w++) { if (i.held) continue; var q = Quaternion.Inverse(i.rot); var o = q * (r.origin - (w == 0 ? i.pos : i.seat)); var d = q * r.direction; if (d.z < .2f) continue; float t = -o.z / d.z; if (t < 0 || t > 1) continue; var p = o + d * t; if (Mathf.Abs(p.x) > Mathf.Max(gap, width) * .52f + .012f || Mathf.Abs(p.y) > width * .8f + .012f) continue; float s = Mathf.Abs(p.x) - (i == before ? .008f : 0); if (s < best) { best = s; hover = i; } }
            }
            for (int k = 0; k < n; k++)
            {
                var i = items[k]; if (i.card.root.gameObject.activeSelf == hidden) i.card.root.gameObject.SetActive(!hidden); if (i.held) continue; float x = (k - (n - 1) / 2f), a = x * Mathf.Min(4.5f, 30f / Mathf.Max(1, n)); bool up = i == hover;
                i.dim = Mathf.MoveTowards(i.dim, only != null && !only.Contains(i.uid) ? .8f : 0, dt * 4); i.rise = Mathf.MoveTowards(i.rise, only != null && only.Contains(i.uid) ? .014f : 0, dt * .08f); i.card.Pale(Mathf.Max(paleNow, i.dim)); var local = new Vector3(x * gap, -.30f + i.rise - paleNow * .05f - Mathf.Abs(x) * Mathf.Abs(x) * .0018f + (up ? .03f : 0), .43f - (up ? .035f : 0) - k * .0015f);
                var pos = anchor + yaw * local; var rot = Face * Quaternion.Euler(0, 0, -a);
                float s = 1 - Mathf.Exp(-dt * (i.fresh ? 7 : 16)); i.pos = Vector3.Lerp(i.pos, pos, s); i.seat = i.pos - (up ? yaw * new Vector3(0, .03f, -.035f) * Mathf.Clamp01(1 - Vector3.Distance(i.pos, pos) / .046f) : Vector3.zero); i.rot = Quaternion.Slerp(i.rot, rot, s); if (i.fresh && Vector3.Distance(i.pos, pos) < .02f) i.fresh = false;
                i.card.root.SetPositionAndRotation(i.pos * size, i.rot); i.card.root.localScale = Vector3.one * width * size * (up ? 1.18f : 1);
            }
        }
        /// <summary>All cards burn away one after another; afterwards the hand is empty to look at.</summary>
        public System.Collections.IEnumerator Vanish(Color edge, float time, float gap)
        {
            var l = items.Where(i => i.card.root).ToList(); foreach (var i in l) i.card.EdgeColor(edge); float all = time + gap * l.Count; for (float t = 0; t < all; t += Time.deltaTime) { for (int k = 0; k < l.Count; k++) { float d = Mathf.Clamp01((t - k * gap) / time); if (d > 0 && l[k].card.root) { l[k].card.Dissolve = d; if (d < 1 && Random.value < .3f) Fx.Burst(l[k].card.root.position, edge, 1, .15f, .012f, .04f, 2f); } } yield return null; } hidden = true;
        }
        public void Dispose() { foreach (var i in items) i.card.Dispose(); items.Clear(); }
    }
}
