using System;
using System.IO;
using UnityEngine;

namespace Duell
{
    public enum LinkState { Idle, Searching, Connected, Failed }

    /// <summary>C# side of DuellBt.java plus the measurements that decide whether Bluetooth is good enough.</summary>
    public class BtLink
    {
        public LinkState State { get; private set; }
        public bool Host { get; private set; }
        public string Via { get; private set; } = "";
        public string LastLog { get; private set; } = "";
        public string PeerName { get; private set; } = "";
        /// <summary>The other headset has another version of the game: the two would not understand each other, so nothing begins.</summary>
        public bool Misfit { get; private set; }
        public float RttMs { get; private set; } = -1f;
        public float WorstRttMs { get; private set; }
        public int PosesPerSecond { get; private set; }
        /// <summary>Longest pause between two poses in the last second: what the eye sees as stutter.</summary>
        public float WorstGapMs { get; private set; }
        public bool Wanted { get; private set; }

        public event Action Connected;
        public event Action<PlayerPose> PoseReceived;
        /// <summary>Everything about the duel itself; the reader stands behind the message type.</summary>
        public event Action<Msg, BinaryReader> Received;

        const float Silence = 6f, RetryAfter = 2f;
        float lastRx, lastPose, nextPing, nextStat, retryAt, gap;
        int poses;
        uint pingId;
        readonly float[] pingTimes = new float[64];
        static string logFile;

        AndroidJavaClass java;
        AndroidJavaObject activity;

        /// <summary>0: nobody has a part yet, whoever finds the other first is the guest. 1 host, 2 guest: kept after a lost connection, because the duel runs on the host.</summary>
        int part; bool noSearch; float since, begun;
        /// <summary>Seconds this headset has been looking for the other player.</summary>
        public float Searching => State == LinkState.Searching ? Time.realtimeSinceStartup - since : 0;
        /// <summary>Before Android 12 a search for Bluetooth devices counts as location; being found needs no question at all.</summary>
        static string[] Needs => ZipImport.Android < 31 ? new[] { "android.permission.ACCESS_FINE_LOCATION" } : new[] { "android.permission.BLUETOOTH_SCAN", "android.permission.BLUETOOTH_CONNECT", "android.permission.BLUETOOTH_ADVERTISE" };
        /// <summary>Bluetooth is allowed already, nothing will be asked.</summary>
        public static bool Allowed => Array.TrueForAll(Needs, UnityEngine.Android.Permission.HasUserAuthorizedPermission);
        public void Open()
        {
            Host = false; Wanted = true; part = 0; noSearch = false; since = Time.realtimeSinceStartup;
            Log("== Mehrspieler");
#if UNITY_ANDROID && !UNITY_EDITOR
            string[] need = Needs;
            if (!Array.TrueForAll(need, UnityEngine.Android.Permission.HasUserAuthorizedPermission))
            {
                State = LinkState.Searching;
                int open = need.Length;
                var cb = new UnityEngine.Android.PermissionCallbacks();
                Action<string> done = _ =>
                {
                    if (--open > 0 || !Wanted) return;
                    if (Array.TrueForAll(need, UnityEngine.Android.Permission.HasUserAuthorizedPermission)) Begin();
                    else if (ZipImport.Android < 31) { noSearch = true; Log("Keine Standort-Erlaubnis: nur gefunden werden"); Begin(); } else { State = LinkState.Failed; Wanted = false; Log("FEHLER: Bluetooth-Berechtigung fehlt"); }
                };
                cb.PermissionGranted += done; cb.PermissionDenied += done;
                UnityEngine.Android.Permission.RequestUserPermissions(need, cb);
                return;
            }
#endif
            Begin();
        }

        void Begin()
        {
            begun = Time.realtimeSinceStartup; retryAt = 0f; RttMs = -1f; WorstRttMs = 0f; PeerName = ""; Misfit = false;
            if (Application.platform != RuntimePlatform.Android)
            {
                State = LinkState.Failed; Wanted = false; Log("Bluetooth gibt es nur auf dem Headset");
                return;
            }
            if (java == null)
            {
                java = new AndroidJavaClass("com.duell.DuellBt");
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                activity = up.GetStatic<AndroidJavaObject>("currentActivity");
            }
            java.CallStatic("start", activity, part == 0 && noSearch ? 1 : part);
            State = LinkState.Searching;
            NeedsLocation = part != 1 && java.CallStatic<bool>("locationOff", activity);
        }
        /// <summary>Pico 4: the search finds nothing while the headset's location switch is off.</summary>
        public bool NeedsLocation { get; private set; }

        public void Close()
        {
            Wanted = false; State = LinkState.Idle; PeerName = ""; Misfit = false; RttMs = -1f;
            java?.CallStatic("stop");
        }

        /// <summary>newestOnly: replaces an unsent older one (poses). Otherwise delivered in order.</summary>
        public void Send(byte[] data, bool newestOnly = false)
        {
            if (State != LinkState.Connected || java == null) return;
            java.CallStatic("send", (sbyte[])(Array)data, newestOnly);
        }

        public void Update()
        {
            if (java == null) return;
            float now = Time.realtimeSinceStartup;
            for (string s = java.CallStatic<string>("pollLog"); !string.IsNullOrEmpty(s); s = java.CallStatic<string>("pollLog")) Log(s);
            if (!Wanted) return;

            var was = State;
            State = (LinkState)java.CallStatic<int>("state");
            if (State == LinkState.Connected && was != LinkState.Connected)
            {
                Via = java.CallStatic<string>("via"); Host = java.CallStatic<bool>("hosting"); part = Host ? 1 : 2;
                lastRx = lastPose = now; nextPing = now; nextStat = now + 1f; poses = 0; gap = 0f;
                Send(Proto.Hello(SystemInfo.deviceName));
                Connected?.Invoke();
            }
            if (State == LinkState.Connected)
            {
                for (var b = java.CallStatic<sbyte[]>("poll"); b != null && b.Length > 0; b = java.CallStatic<sbyte[]>("poll"))
                {
                    lastRx = now;
                    try { Handle((byte[])(Array)b, now); }
                    catch (Exception e) { Log("Defekte Nachricht: " + e.Message); }
                }
                if (now >= nextPing)
                {
                    nextPing = now + 0.25f;
                    pingTimes[++pingId % 64] = now;
                    Send(Proto.Ping(Msg.Ping, pingId));
                }
                if (now >= nextStat)
                {
                    nextStat = now + 1f;
                    PosesPerSecond = poses; WorstGapMs = Mathf.Max(gap, (now - lastPose) * 1000f); poses = 0; gap = 0f;
                    if (WorstRttMs > 250 || WorstGapMs > 500) Log($"Verbindung stockt: Antwort {WorstRttMs:0} ms, Luecke {WorstGapMs:0} ms, {PosesPerSecond} Posen/s", false);      // only what stands out: this writes to a file
                    WorstRttMs = 0f;
                }
                if (now - lastRx > Silence) { Log("Gegenseite antwortet nicht mehr"); State = LinkState.Failed; java.CallStatic("stop"); }
            }
            // Android puts a search aside that finds nothing for half an hour: who is apart for so long begins a new one now and then
            if (State == LinkState.Searching && part != 0 && now - begun > 900) { Log("Suche wird erneuert"); Begin(); }
            if (State == LinkState.Failed || State == LinkState.Idle)
            {
                if (retryAt == 0f) retryAt = now + RetryAfter;
                else if (now >= retryAt) { Log("Neuer Versuch ..."); Begin(); }
            }
        }

        void Handle(byte[] b, float now)
        {
            using var r = new BinaryReader(new MemoryStream(b));
            switch ((Msg)r.ReadByte())
            {
                case Msg.Hello:
                    { int v = r.ReadByte(); Misfit = v != Proto.Version; if (Misfit) Log("Andere Spielversion beim Gegenueber: " + v + " statt " + Proto.Version); }
                    PeerName = r.ReadString(); Log("Mitspieler: " + PeerName); break;
                case Msg.Ping: Send(Proto.Ping(Msg.Pong, r.ReadUInt32())); break;
                case Msg.Pong:
                    RttMs = (now - pingTimes[r.ReadUInt32() % 64]) * 1000f;
                    WorstRttMs = Mathf.Max(WorstRttMs, RttMs); break;
                case Msg.Pose:
                    if (Misfit) break; gap = Mathf.Max(gap, (now - lastPose) * 1000f); lastPose = now; poses++;
                    PoseReceived?.Invoke(Proto.ReadPose(r)); break;
                default: if (!Misfit) Received?.Invoke((Msg)b[0], r); break;
            }
        }

        public void Log(string s, bool show = true)
        {
            if (show) LastLog = s;
            Debug.Log("[Duell] " + s);
            try
            {
                if (logFile == null) { logFile = Path.Combine(Application.persistentDataPath, "bluetooth_test.txt"); var old = new FileInfo(logFile); if (old.Exists && old.Length > 500000) old.Delete(); }
                File.AppendAllText(logFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + s + "\n");
            }
            catch (IOException) { }
        }
    }
}
