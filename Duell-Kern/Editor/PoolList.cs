using System.IO;
using System.Linq;
using Duell.Rules;
using UnityEditor;

namespace Duell.EditorTools
{
    /// <summary>All cards of both games as a table, to put sample decks together: copies allowed, how well the game knows the card alone, length of the text, 3D model.</summary>
    public static class PoolList
    {
        public static void Run()
        {
            var models = System.IO.Compression.ZipFile.OpenRead(ModelPack.ZipFile).Entries.Select(d => Path.GetFileNameWithoutExtension(d.Name)).Where(s => int.TryParse(s, out _)).Select(int.Parse).ToHashSet(); bool was = Settings.Now.goat;
            foreach (bool goat in new[] { false, true })
            {
                Settings.Now.goat = goat; var played = File.ReadAllLines(Path.GetFullPath("../Duell-Kern/Resources/Gespielt" + (goat ? "-Goat" : "") + ".txt")).Select(l => l.Trim()).ToHashSet();
                File.WriteAllLines("_buildlogs/karten-" + (goat ? "goat" : "edison") + ".tsv", Library.All.Where(c => c.id > 0).Select(c => string.Join("\t", c.name, Library.Limit(c.id), Library.Pool.ScriptOf(c).Auto, (c.NameIn(true) ?? ""), c.frame, c.type, c.attr, c.level, c.atk, c.def, models.Contains(c.id) ? "3D" : "-", played.Contains(c.name) ? "gespielt" : "-", (c.desc ?? "").Length, (c.desc ?? "").Replace("\n", " ").Replace("\r", ""))));
            }
            Settings.Now.goat = was; EditorApplication.Exit(0);
        }
    }
}
