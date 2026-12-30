using System;
using System.IO;
using UnityEngine;

namespace Duell
{
    /// <summary>The few things a player can change. Kept on the headset.</summary>
    [Serializable]
    public class Settings
    {
        /// <summary>leftHanded: the disk sits on the right arm, the left hand plays.</summary>
        public bool german = true, leftHanded, autoDraw, shortShows, starter = true;
        /// <summary>Music under the duel. Off unless somebody wants it. (It was on and called "music" before: the new name makes the old choice not count.)</summary>
        public bool song;
        public float sound = 0.8f;
        public int deck;
        /// <summary>How much lower everything on the other player is drawn (see Headset.Lifts); 99 = nobody has set it.</summary>
        public float foeLow = 99; public float Low => foeLow > 9 ? Headset.Now.Lifts : foeLow;
        /// <summary>Which game is played: false = Edison (2010), true = Goat (2005). Each has its own decks, cards, list and rules.</summary>
        public bool goat; public int goatDeck;
        /// <summary>5D's: Edison with its decks and rules, but both players ride and each takes an own half of the field along (Ride).</summary>
        public bool ride;
        /// <summary>How the motorbike sits on the real bicycle: metres to the front, and its size about the point on the ground below the head, so that the wheels never leave the ground. Counted from the standard (Ride.Ahead0, Size0).</summary>
        public float bikeAhead, bikeSize = 1;
        /// <summary>The chosen deck of the chosen game.</summary>
        public int Slot { get => goat ? goatDeck : deck; set { if (goat) goatDeck = value; else deck = value; } }

        static Settings now;
        static string FilePath => Path.Combine(Application.persistentDataPath, "einstellungen.json");
        public static Settings Now
        {
            get
            {
                if (now != null) return now;
                try { if (File.Exists(FilePath)) now = JsonUtility.FromJson<Settings>(File.ReadAllText(FilePath)); }
                catch (Exception e) { Debug.LogWarning("[Duell] Einstellungen: " + e.Message); }
                return now ??= new Settings();
            }
        }
        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Now, true)); }
            catch (Exception e) { Debug.LogWarning("[Duell] Einstellungen: " + e.Message); }
        }
    }
}
