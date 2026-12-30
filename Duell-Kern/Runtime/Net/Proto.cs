using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Duell
{
    public enum Msg : byte { Hello = 1, Pose = 2, Ping = 3, Pong = 4, Marker = 5, Ready = 6, Start = 7, Frame = 8, Ask = 9, Answer = 10, Wait = 11, Leave = 12, Resume = 13, Sync = 14, Played = 15, Hurry = 16, Meet = 17, Hold = 18, Fit = 19, Result = 20, Void = 21, Bike = 22 }

    /// <summary>Head and hands of one player, in the shared room frame (see SharedSpace).</summary>
    public struct PlayerPose
    {
        public ushort seq;
        public bool aligned, left, right;
        /// <summary>This player is left-handed: the disk sits on the right arm. leftHand is always the hand with the disk.</summary>
        public bool mirrored;
        public Pose head, leftHand, rightHand;
        /// <summary>On the motorbike (Ride), or it stands somewhere (or comes there) without its player; the direction it looks in the common room, and its place there.</summary>
        public bool rides, stands; public float yaw; public Vector3 bike; /// <summary>How much higher the own ground is now than where the duel began.</summary>
        public float rise; /// <summary>Which place each of the own monsters has around the bike (Herd.Code).</summary>
        public int places;
    }

    /// <summary>Compact binary messages: head and both hands take 34 bytes (millimetres, rotations in 32 bits); a hand nobody sees is left out.</summary>
    public static class Proto
    {
        public const byte Version = 24;

        public static byte[] Make(Msg m, Action<BinaryWriter> body)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((byte)m); body(w); w.Flush();
            return ms.ToArray();
        }

        public static byte[] Hello(string name) => Make(Msg.Hello, w => { w.Write(Version); w.Write(name); });
        /// <summary>How the disk sits on the arm of this player; told when the connection stands and whenever it changes.</summary>
        /// <summary>How the bike of this player sits under them: the other one sees them on it the same way.</summary>
        public static byte[] Bike(float ahead, float size) => Make(Msg.Bike, w => { w.Write(ahead); w.Write(size); });
        public static byte[] Fit(Vector3 pos, Vector3 rot, float size, bool hand) => Make(Msg.Fit, w => { for (int i = 0; i < 3; i++) w.Write(pos[i]); for (int i = 0; i < 3; i++) w.Write(rot[i]); w.Write(size); w.Write(hand); });
        public static (Vector3 pos, Vector3 rot, float size, bool hand) ReadFit(BinaryReader r) { Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); var p = V(); var q = V(); float size = Mathf.Clamp(r.ReadSingle(), .2f, 7); return (p, q, size, r.BaseStream.Position < r.BaseStream.Length && r.ReadBoolean()); }
        public static byte[] Ping(Msg m, uint id) => Make(m, w => w.Write(id));
        /// <summary>The common room this headset is in (a word made up when both lined up, "" = none yet) and which game this player has chosen (Library.Game).</summary>
        public static byte[] Marker(bool aligned, string code, int game) => Make(Msg.Marker, w => { w.Write(aligned); w.Write(code ?? ""); w.Write((byte)game); });
        public static byte[] Marker(bool aligned, string code, bool goat) => Marker(aligned, code, goat ? 1 : 0);
        /// <summary>The player stands where the duel shall happen. on = false takes it back.</summary>
        public static byte[] Ready(bool on, Vector3 head, List<int> main, List<int> extra) => Make(Msg.Ready, w =>
        {
            w.Write(on); Write(w, new Pose(head, Quaternion.identity));
            foreach (var l in new[] { main, extra }) { w.Write((byte)l.Count); foreach (int i in l) w.Write(i); }
        });
        public static (bool on, Vector3 head, List<int> main, List<int> extra) ReadReady(BinaryReader r)
        {
            bool on = r.ReadBoolean(); var head = Read(r).position;
            List<int> L() { int n = r.ReadByte(); var l = new List<int>(n); for (int i = 0; i < n; i++) l.Add(r.ReadInt32()); return l; }
            var main = L(); return (on, head, main, L());
        }
        /// <summary>Arena in the shared room: middle, direction from the host to the guest, half length.</summary>
        public static byte[] Start(Pose arena, float half) => Make(Msg.Start, w => { Write(w, arena); w.Write(half); });
        public static (Pose arena, float half) ReadStart(BinaryReader r) { var p = Read(r); return (p, r.ReadSingle()); }
        /// <summary>place: where the played card shall lie, 0 to 4, or 255.</summary>
        public static byte[] Answer(int question, int[] picks, int place = -1, int[] seats = null) => Make(Msg.Answer, w => { w.Write(question); w.Write((byte)(place < 0 ? 255 : place)); w.Write((byte)picks.Length); foreach (int i in picks) w.Write((ushort)i); if (seats != null) foreach (int s in seats) w.Write((byte)s); });
        public static (int question, int[] picks, int place) ReadAnswer(BinaryReader r) { int q = r.ReadInt32(); int place = r.ReadByte(); var a = new int[r.ReadByte()]; for (int i = 0; i < a.Length; i++) a[i] = r.ReadUInt16(); return (q, a, place); }
        /// <summary>The places the chosen monsters were laid on, if the answer has any. Read right after it.</summary>
        public static int[] ReadSeats(BinaryReader r, int n) { if (n == 0 || r.BaseStream.Length - r.BaseStream.Position < n) return null; var a = new int[n]; for (int i = 0; i < n; i++) a[i] = r.ReadByte(); return a; }
        /// <summary>The other player is asked. Why stays their secret.</summary>
        public static byte[] Wait() => Bare(Msg.Wait);
        /// <summary>The rules run ahead of the pictures. Sync asks a player to answer when everything up to here has been seen, Played is that answer and says whether their hand is up.</summary>
        /// <summary>The turn player already goes on: whatever still plays comes to its end quickly.</summary>
        public static byte[] Hurry() => Make(Msg.Hurry, w => { });
        /// <summary>This player reads a card, or looks at what the other one has just activated: the game waits on both headsets. uid = the card from the field that is in the hand, -1 = none. Told again every second, so a lost end does no harm.</summary>
        public static byte[] Hold(bool on, int uid = -1) => Make(Msg.Hold, w => { w.Write(on); w.Write(uid); });
        public static byte[] Sync(int nr) => Make(Msg.Sync, w => w.Write(nr));
        public static byte[] Played(int nr, bool hand) => Make(Msg.Played, w => { w.Write(nr); w.Write(hand); });
        /// <summary>The last duel is decided: this player has won it. Told after an interruption, so that nobody goes on playing a duel that is over for the other one.</summary>
        public static byte[] Result(int winner) => Make(Msg.Result, w => w.Write((byte)winner));
        public static byte[] Bare(Msg m) => Make(m, w => { });
        public static byte[] PoseMsg(PlayerPose p) => Make(Msg.Pose, w =>
        {
            w.Write(p.seq);
            // the places are told in millimetres, that reaches 32 m; who is further away tells whole metres first
            bool far = Mathf.Abs(p.head.position.x) > 28 || Mathf.Abs(p.head.position.z) > 28; w.Write((byte)((p.aligned ? 1 : 0) | (p.left ? 2 : 0) | (p.right ? 4 : 0) | (p.mirrored ? 8 : 0) | (p.rides ? 16 : 0) | (far ? 32 : 0) | (p.stands ? 64 : 0)));
            if (p.rides || p.stands) { w.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(p.yaw, 360) * 182)); w.Write((ushort)p.places); w.Write((byte)(p.places >> 16)); w.Write(Whole(p.rise * 100)); } if (p.stands) { w.Write(Whole(p.bike.x * 50)); w.Write(Whole(p.bike.z * 50)); } if (far) { short x = Whole(p.head.position.x), z = Whole(p.head.position.z); w.Write(x); w.Write(z); var b = new Vector3(x, 0, z); p.head.position -= b; p.leftHand.position -= b; p.rightHand.position -= b; }
            Small(w, p.head); if (p.left) Small(w, p.leftHand); if (p.right) Small(w, p.rightHand);
        });

        public static PlayerPose ReadPose(BinaryReader r)
        {
            var p = new PlayerPose { seq = r.ReadUInt16() };
            int f = r.ReadByte();
            p.aligned = (f & 1) != 0; p.left = (f & 2) != 0; p.right = (f & 4) != 0; p.mirrored = (f & 8) != 0; p.rides = (f & 16) != 0; p.stands = (f & 64) != 0; if (p.rides || p.stands) { p.yaw = r.ReadUInt16() / 182f; p.places = r.ReadUInt16() | r.ReadByte() << 16; p.rise = r.ReadInt16() / 100f; } if (p.stands) { float x = r.ReadInt16() / 50f; p.bike = new Vector3(x, 0, r.ReadInt16() / 50f); } var b = (f & 32) != 0 ? new Vector3(r.ReadInt16(), 0, r.ReadInt16()) : Vector3.zero;
            p.head = Small(r); p.leftHand = p.left ? Small(r) : Pose.identity; p.rightHand = p.right ? Small(r) : Pose.identity; p.head.position += b; p.leftHand.position += b; p.rightHand.position += b;
            return p;
        }
        /// <summary>10 bytes: the place, and of the rotation the three smaller numbers with 10 bits each (a sixth of a degree); the largest follows from them.</summary>
        static void Small(BinaryWriter w, Pose p)
        {
            w.Write(Mm(p.position.x)); w.Write(Mm(p.position.y)); w.Write(Mm(p.position.z)); var q = p.rotation.normalized; int big = 0; for (int i = 1; i < 4; i++) if (Mathf.Abs(q[i]) > Mathf.Abs(q[big])) big = i;
            float sign = q[big] < 0 ? -1 : 1; uint b = (uint)big; for (int i = 0; i < 4; i++) if (i != big) b = b << 10 | (uint)Mathf.RoundToInt(Mathf.Clamp01(q[i] * sign * .70710678f + .5f) * 1023); w.Write(b);
        }
        static Pose Small(BinaryReader r)
        {
            var v = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 1000f; uint b = r.ReadUInt32(); int big = (int)(b >> 30); var q = new Quaternion(); float sum = 0;
            for (int i = 3; i >= 0; i--) if (i != big) { q[i] = ((b & 1023) / 1023f - .5f) * 1.41421356f; sum += q[i] * q[i]; b >>= 10; } q[big] = Mathf.Sqrt(Mathf.Max(0, 1 - sum)); return new Pose(v, q.normalized);
        }
        /// <summary>Worth sending: something moved by a few millimetres or half a degree.</summary>
        public static bool Moved(PlayerPose a, PlayerPose b)
        {
            bool M(Pose x, Pose y) => (x.position - y.position).sqrMagnitude > 1e-5f || Quaternion.Angle(x.rotation, y.rotation) > .5f;
            return a.aligned != b.aligned || a.left != b.left || a.right != b.right || a.mirrored != b.mirrored || a.rides != b.rides || a.stands != b.stands || a.places != b.places || Mathf.Abs(a.rise - b.rise) > .015f || a.stands && (a.bike - b.bike).sqrMagnitude > 1e-4f || (a.rides || a.stands) && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) > .5f || M(a.head, b.head) || a.left && M(a.leftHand, b.leftHand) || a.right && M(a.rightHand, b.rightHand);
        }

        static short Whole(float m) => (short)Mathf.Clamp(Mathf.RoundToInt(m), short.MinValue, short.MaxValue);
        static short Mm(float m) => (short)Mathf.Clamp(Mathf.RoundToInt(m * 1000f), short.MinValue, short.MaxValue);
        static short Unit(float v) => (short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f);
        static void Write(BinaryWriter w, Pose p)
        {
            w.Write(Mm(p.position.x)); w.Write(Mm(p.position.y)); w.Write(Mm(p.position.z));
            w.Write(Unit(p.rotation.x)); w.Write(Unit(p.rotation.y)); w.Write(Unit(p.rotation.z)); w.Write(Unit(p.rotation.w));
        }
        static Pose Read(BinaryReader r)
        {
            var v = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 1000f;
            var q = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f);
            return new Pose(v, Quaternion.Dot(q, q) < 0.01f ? Quaternion.identity : q.normalized);
        }
    }

    /// <summary>
    /// The room both players share. Each headset keeps where its middle lies in the own room; see Meet for how both find it. Up is the same for
    /// everyone (gravity), the floor stays the own floor.
    /// </summary>
    public static class SharedSpace
    {
        public static bool Aligned;
        public static Pose Frame = Pose.identity;
        /// <summary>Both headsets got the same word when they lined up: they are in the same room.</summary>
        public static string Code = "";

        public static void Place(Pose frame, string code)
        {
            var f = Vector3.ProjectOnPlane(frame.rotation * Vector3.forward, Vector3.up); frame.position.y = 0;
            Frame = new Pose(frame.position, f.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(f, Vector3.up)); Code = code; Aligned = true;
        }
        public static Pose ToShared(Pose w)
        {
            var inv = Quaternion.Inverse(Frame.rotation);
            return new Pose(inv * (w.position - Frame.position), inv * w.rotation);
        }
        public static Pose ToWorld(Pose s) => new Pose(Frame.position + Frame.rotation * s.position, Frame.rotation * s.rotation);
    }
}
