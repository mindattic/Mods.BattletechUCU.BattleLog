using System;
using System.Collections.Generic;

using Mods.BattletechUCU.MechCommander.Shared;

namespace Mods.BattletechUCU.MechCommander.BattleLog
{
    /// <summary>
    /// The public hook other MechCommander mods use (owner's rule, 2026-12-10: every mod works alone and in any combination).
    /// Nothing references this mod: a mod looks this type up by its full name at runtime and calls it by reflection; when
    /// this mod isn't installed it finds nothing and sends nothing. Keep these signatures: changing one breaks that link.
    ///   SetPlayerNames(source, actor => player name or null)   lines read "Gideonkain's Atlas fires ..."
    ///   SetPlayerColours(source, actor => "RRGGBB" or null)    the unit's lines in that player's colour
    ///   Post(source, line)                                      one line in the log (e.g. "Gideonkain takes command of Atlas.")
    /// The actor is the game's AbstractActor, passed as object. A provider that throws is ignored for that line.
    /// </summary>
    public static class BattleLogApi
    {
        static readonly Dictionary<string, Func<object, string>> Names = new Dictionary<string, Func<object, string>>();
        static readonly Dictionary<string, Func<object, string>> Colours = new Dictionary<string, Func<object, string>>();

        /// <summary>The colour of lines other mods post.</summary>
        public const string PostedColour = "F5A31A";

        public static string Version => Main.ModVersion;

        public static void SetPlayerNames(string source, Func<object, string> playerOfActor)
        {
            lock (Names) { if (playerOfActor == null) Names.Remove(source ?? ""); else Names[source ?? ""] = playerOfActor; }
            Log.Info("player names from " + source);
        }

        public static void SetPlayerColours(string source, Func<object, string> colourOfActor)
        {
            lock (Colours) { if (colourOfActor == null) Colours.Remove(source ?? ""); else Colours[source ?? ""] = colourOfActor; }
            Log.Info("player colours from " + source);
        }

        public static void Post(string source, string line) => LogRules.Book.Add(line, PostedColour);

        internal static string PlayerOf(object actor) => Ask(Names, actor);

        internal static string ColourOf(object actor)
        {
            string c = Ask(Colours, actor);
            return c != null && c.Length == 6 ? c : null;
        }

        static string Ask(Dictionary<string, Func<object, string>> from, object actor)
        {
            if (actor == null) return null;
            Func<object, string>[] all;
            lock (from) { if (from.Count == 0) return null; all = new Func<object, string>[from.Count]; from.Values.CopyTo(all, 0); }
            foreach (var f in all)
            {
                try { string s = f(actor); if (!string.IsNullOrEmpty(s)) return s; }
                catch { }
            }
            return null;
        }
    }
}
