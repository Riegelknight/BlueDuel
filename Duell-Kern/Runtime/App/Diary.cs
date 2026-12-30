using System;
using System.Collections.Generic;
using UnityEngine;

namespace Duell
{
    /// <summary>
    /// Writes into the log of the game what otherwise only the system knows: errors, stutter, memory running out, when the app started and when it was put aside.
    /// The Quest of the user gives nothing else away. A frame costs one comparison; there is something to write only when something went wrong.
    /// </summary>
    public class Diary
    {
        public const float Long = .045f, Window = 10, Slow = 60; const int Most = 30;      // a picture that takes three times as long as it should; seconds per line; pictures per second
        readonly Action<string> write; readonly Func<string> where; readonly HashSet<string> known = new HashSet<string>(); bool busy; float calm = 3, time, worst; int frames, late, rubbish; string at = "";

        public Diary(Action<string> write, Func<string> where) { this.write = write; this.where = where; rubbish = GC.CollectionCount(0); }

        /// <summary>An error is written once with the places it came from, not every time it comes again.</summary>
        public void Seen(string text, string trace, LogType type)
        {
            if (busy || type == LogType.Log || type == LogType.Warning || known.Count >= Most) return; string first = Line(text); if (!known.Add(first)) return; busy = true;
            try { string from = ""; int n = 0; foreach (var l in (trace ?? "").Split('\n')) { if (l.Trim() == "" || l.StartsWith("UnityEngine.Debug")) continue; from += " | " + l.Trim(); if (++n == 4) break; } if (from.Length > 600) from = from.Substring(0, 600); write($"FEHLER ({where()}): {first}{from}"); if (known.Count == Most) write("Weitere Fehler werden nicht mehr notiert"); } finally { busy = false; }
        }
        static string Line(string s) { s = (s ?? "").Trim(); int i = s.IndexOf('\n'); if (i >= 0) s = s.Substring(0, i); return s.Length > 300 ? s.Substring(0, 300) : s; }

        /// <summary>real: how long the last picture really took.</summary>
        public void Frame(float real)
        {
            if (calm > 0) { calm -= Mathf.Min(real, .1f); return; }      // just started or just put on again
            time += real; frames++; if (real > Long) { late++; if (real > worst) { worst = real; at = where(); } } if (time < Window) return;
            float rate = frames / time; int gc = GC.CollectionCount(0); if (late > 0 || rate < Slow) write($"Ruckler: {late} in {time:0} s, laengster {worst * 1000:0} ms{(late > 0 ? " (" + at + ")" : "")}, {rate:0} Bilder/s, aufgeraeumt {gc - rubbish}x"); Fresh(gc);
        }
        void Fresh(int gc) { time = worst = 0; frames = late = 0; at = ""; rubbish = gc; }

        public void Pause(bool on) { write(on ? "Pause" : "Weiter"); Fresh(GC.CollectionCount(0)); calm = 3; }
    }
}
