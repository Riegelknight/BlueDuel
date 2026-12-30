using System.Collections;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Obelisk: the card stays on the field, he himself towers behind the player who controls him, solid, for the opponent to see, and goes along wherever the player goes. Only with his 3D model; without it he stands on the field like every other monster, and so does a second one.
    /// Standing he is twice as tall as the Lava Golem (head at 11.5 m, the wings higher still) and stands a little further back.
    /// After the duel the one of the winner stays, the one of the loser goes when its card burns up.
    /// He takes the place of a Lava Golem: as long as he is there, it stands on the field and its cage is open.
    /// </summary>
    public class Colossus
    {
        public const int Obelisk = 10000000; const float Tall = 9.8f, Behind = 6f; static readonly Color Blue = Stage.Hex("5a9cff", 1.6f);
        readonly MonoBehaviour host; readonly FieldView field; readonly int player; Transform root; Monster body; int uid = -1; Vector3 at; bool walks;
        public Colossus(MonoBehaviour host, FieldView field, int player) { this.host = host; this.field = field; this.player = player; }
        /// <summary>He fights for his card.</summary>
        public Monster Of(int card) => card == uid && body && body.Dissolve < .5f ? body : null; public bool Here => root;

        /// <param name="card">the card whose body stands behind this player, -1 = none</param>
        /// <param name="guard">its card lies in defence: he crouches, one fist on the ground</param>
        public void Tick(int card, Vector3 head, bool guard = false)
        {
            var rides = field.Saddle(player); var to = rides?.position ?? new Vector3(head.x, field.Base(player), head.z);      // on a motorbike he belongs to that and not to the head
            if (card != uid) { if (root) host.StartCoroutine(Going(root, body)); root = null; body = null; uid = card; if (card >= 0) { at = to; root = new GameObject("Obelisk").transform; host.StartCoroutine(DuelView.Safe(Coming(root))); } }
            if (!root) return; if (body) body.Defend(guard); float off = Vector3.Distance(at, to); if (off > .08f) walks = true; else if (off < .015f) walks = false; if (walks) at = Vector3.Lerp(at, to, 1 - Mathf.Exp(-Time.deltaTime * 7)); if (rides != null) at = to;      // the same way the golem goes along
            var turn = field.Half(player).rotation * Quaternion.Euler(0, player == 0 ? 0 : 180, 0); root.SetPositionAndRotation(at - turn * Vector3.forward * Behind, turn); if (body && field.Split) { var d = Camera.main ? Camera.main.transform.position - root.position : Vector3.one * 99; d.y = 0; body.Through = d.magnitude < 4.5f; }      // somebody rides through his legs: they can look through him
        }
        /// <summary>The ground breaks open, and he comes up out of it. He may be gone again before that is through.</summary>
        IEnumerator Coming(Transform mine)
        {
            bool Still() => mine && mine == root; GameObject p = null; AnimationClip[] a = null; yield return Library.LoadModel(Obelisk, (x, y) => { p = x; a = y; }); if (!p) yield break; if (!Still()) { Library.Release(Obelisk); yield break; }
            var m = body = Monster.Create(p, a, mine, Library.Meters(Obelisk), Tall, Obelisk, true); m.gameObject.AddComponent<Returns>(); m.Dissolve = 1; var pit = new Sheet(Sheet.Pit, Parts.Disc, mine, new Vector3(0, .012f, 0), new Vector3(Tall * .46f, 1, Tall * .46f), Blue, Blue * .4f, new Vector4(7, 0, 0, 0), 0).Order(2);
            Sfx.Play("rock", mine.position); yield return Fx.Over(.5f, t => { if (Still()) pit.Age = t; });
            if (Still()) { Sfx.Play("roar", mine.position); Sfx.Play("boom", mine.position); m.StartCoroutine(DuelView.Safe(m.Rise(Blue, 2.2f))); } for (int i = 0; i < 9 && Still(); i++) { Fx.Burst(mine.TransformPoint(new Vector3(Random.Range(-2.8f, 2.8f), .1f, Random.Range(-1.5f, 1.5f))), Blue, 20, 2.6f, .08f, .5f, 1f); yield return new WaitForSeconds(.2f); }
            if (Still()) { Fx.Ring(mine.position + Vector3.up * .03f, 6.2f, Blue, 1.1f); yield return new WaitForSeconds(.4f); } yield return Fx.Over(.8f, t => { if (mine) pit.Age = Mathf.Min(pit.Age, 1 - t); }); pit.Kill();
        }
        static IEnumerator Going(Transform r, Monster m) { if (m) { Sfx.Play("destroy", r.position); yield return Fx.Over(1.1f, t => { if (m) m.Dissolve = Mathf.Max(m.Dissolve, t); }); } if (r) Object.Destroy(r.gameObject); }
        class Returns : MonoBehaviour { void OnDestroy() => Library.Release(Obelisk); }
        public void Dispose() { if (root) Object.Destroy(root.gameObject); root = null; body = null; uid = -1; }
    }
}
