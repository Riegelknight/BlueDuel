using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Duell
{
    /// <summary>Who has beaten whom how often. Every headset keeps it for itself, one line for each friend and each of the two games.</summary>
    [Serializable]
    public class Rivalry
    {
        [Serializable] public class Line { public string who = ""; public bool goat; public int won, lost, row; }
        public List<Line> lines = new List<Line>();
        /// <summary>The duel that is running against a friend. It stands in the file from the first card to the last: whoever kills the app in between finds it there again, and it counts as lost.</summary>
        public string openWho = ""; public bool openGoat, openHost; [NonSerialized] public bool live;
        public void Begin(string who, bool goat, bool host, bool goesOn) { if (openWho != "" && !live && !goesOn) Add(openWho, openGoat, false); openWho = who; openGoat = goat; openHost = host; live = true; Save(); }
        /// <summary>It is over without a winner, or already counted.</summary>
        public void Close() { live = false; if (openWho == "") return; openWho = ""; Save(); }
        /// <summary>One from the last time the app ran that nobody finished.</summary>
        public bool Unfinished => openWho != "" && !live;
        static Rivalry now; static string FilePath => Path.Combine(Application.persistentDataPath, "duelle.json");
        public static Rivalry Now
        {
            get
            {
                if (now != null) return now;
                try { if (File.Exists(FilePath)) now = JsonUtility.FromJson<Rivalry>(File.ReadAllText(FilePath)); } catch (Exception e) { Debug.LogWarning("[Duell] Duelle: " + e.Message); }
                return now ??= new Rivalry();
            }
        }
        /// <summary>Against this friend in this game; row: wins in a row, below zero: defeats in a row.</summary>
        public Line With(string who, bool goat) { var l = lines.Find(x => x.who == who && x.goat == goat); if (l == null) lines.Add(l = new Line { who = who, goat = goat }); return l; }
        public void Add(string who, bool goat, bool win)
        {
            var l = With(who, goat); if (win) { l.won++; l.row = Mathf.Max(1, l.row + 1); } else { l.lost++; l.row = Mathf.Min(-1, l.row - 1); } if (who == openWho) { openWho = ""; live = false; } Save();
        }
        void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); } catch (Exception e) { Debug.LogWarning("[Duell] Duelle: " + e.Message); }
        }
        /// <summary>"Du 3 : 2 Name", empty before the first duel.</summary>
        public static string Score(string who, bool goat) { var l = Now.With(who, goat); return l.won + l.lost == 0 ? "" : $"{Txt.Of("you")} {l.won} : {l.lost} {who}"; }
    }
}
