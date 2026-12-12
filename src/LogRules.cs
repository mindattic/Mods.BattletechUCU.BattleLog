using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Mods.BattletechUCU.BattleLog
{
    /// <summary>How a unit moved.</summary>
    public enum Move { Walk, Sprint, Reverse, Jump, Close }

    /// <summary>The orders reported besides moves and attacks.</summary>
    public enum Order { Done, Reserve, Brace, SensorLock, StartUp, StandUp, Eject, Vent }

    /// <summary>One line of the log and its colour ("RRGGBB", or null for the default).</summary>
    public sealed class Entry
    {
        public string Text;
        public string Colour;
    }

    /// <summary>The lines, oldest first; the oldest drop off past Max. Version counts every change.</summary>
    public sealed class LogBook
    {
        readonly List<Entry> _lines = new List<Entry>();
        readonly object _gate = new object();
        public int Max = 400;
        public int Version { get; private set; }

        /// <summary>Adds a line. skipRepeat drops it when it repeats the last line (the game repeats some notices); real
        /// repeats, such as two identical lasers missing the same target, are kept.</summary>
        public void Add(string text, string colour = null, bool skipRepeat = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            lock (_gate)
            {
                if (skipRepeat && _lines.Count > 0 && _lines[_lines.Count - 1].Text == text) return;
                _lines.Add(new Entry { Text = text, Colour = colour });
                if (_lines.Count > Max) _lines.RemoveRange(0, _lines.Count - Max);
                Version++;
            }
        }

        public void Clear() { lock (_gate) { _lines.Clear(); Version++; } }

        public List<Entry> Snapshot() { lock (_gate) return _lines.ToList(); }

        public int Count { get { lock (_gate) return _lines.Count; } }
    }

    /// <summary>
    /// The log's wording, in plain sentences (owner's examples, 2026-12-10: "Griffin fires Left Arm-mounted PPC with 77% hit
    /// chance and strikes Commando in Center Torso." / "Commando receives 331 energy weapon damage to Center Torso.").
    /// Pure: no game or Unity types, so it is unit-tested.
    /// </summary>
    public static class LogRules
    {
        public static readonly LogBook Book = new LogBook();

        /// <summary>A game enum name as words: "CenterTorsoRear" -> "Center Torso (rear)", "LeftArm" -> "Left Arm".</summary>
        public static string Spaced(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            bool rear = name.EndsWith("Rear", StringComparison.Ordinal) && name.Length > 4;
            if (rear) name = name.Substring(0, name.Length - 4);
            var sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) sb.Append(' ');
                sb.Append(name[i]);
            }
            return sb + (rear ? " (rear)" : "");
        }

        /// <summary>"Gideonkain's Atlas" when a player commands it (CampaignCoop / CareerCoop), else the unit's own name.</summary>
        public static string Unit(string player, string unit) => string.IsNullOrEmpty(player) ? unit : player + "'s " + unit;

        /// <summary>0.774 -> "77%".</summary>
        public static string Percent(float chance) => ((int)Math.Round(Math.Max(0, Math.Min(1, chance)) * 100)).ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>Damage as a number: whole when it is (20), else one decimal (12.5).</summary>
        public static string Num(float f) =>
            Math.Abs(f - Math.Round(f)) < 0.05 ? ((int)Math.Round(f)).ToString(CultureInfo.InvariantCulture) : f.ToString("0.#", CultureInfo.InvariantCulture);

        static string Plural(int n, string one, string many) => n == 1 ? one : many;

        /// <summary>The attack order: "Griffin targets Commando with 4 weapons, aiming at the Center Torso (Precision Strike)."</summary>
        public static string TargetLine(string attacker, string target, int weapons, string calledLocation, bool precision)
        {
            string s = attacker + " targets " + target;
            if (weapons > 0) s += " with " + weapons + Plural(weapons, " weapon", " weapons");
            if (!string.IsNullOrEmpty(calledLocation)) s += ", aiming at the " + Spaced(calledLocation);
            if (precision) s += " (Precision Strike)";
            return s + ".";
        }

        /// <summary>
        /// One weapon's shots: "Griffin fires Left Arm-mounted PPC with 77% hit chance and strikes Commando in Center Torso."
        /// / "... and misses Commando." / "Atlas fires Left Torso-mounted LRM 20 with 62% hit chance at Commando: 14 of 20 strike."
        /// </summary>
        public static string ShotLine(string attacker, string mount, string weapon, float? chance, string target, int shots, int hits, string firstHit)
        {
            string fires = attacker + " fires " + (string.IsNullOrEmpty(mount) ? "" : Spaced(mount) + "-mounted ") + weapon +
                           (chance.HasValue ? " with " + Percent(chance.Value) + " hit chance" : "");
            if (shots <= 1)
                return hits > 0 ? fires + " and strikes " + target + (string.IsNullOrEmpty(firstHit) ? "." : " in " + Spaced(firstHit) + ".")
                                : fires + " and misses " + target + ".";
            if (hits <= 0) return fires + " and misses " + target + " with all " + shots + " shots.";
            return fires + " at " + target + ": " + hits + " of " + shots + " strike.";
        }

        /// <summary>A melee attack: "Atlas punches Commando with 85% hit chance and strikes Left Arm." Kind is the game's MeleeAttackType.</summary>
        public static string MeleeLine(string attacker, string kind, string weapon, float? chance, string target, bool hit, string location)
        {
            string verb;
            switch (kind)
            {
                case "Punch": verb = "punches " + target; break;
                case "Kick": verb = "kicks " + target; break;
                case "Stomp": verb = "stomps on " + target; break;
                case "Tackle": verb = "tackles " + target; break;
                case "Charge": verb = "charges " + target; break;
                case "DFA": verb = "drops on " + target + " (Death From Above)"; break;
                default: verb = "strikes at " + target + (string.IsNullOrEmpty(weapon) ? "" : " with " + weapon); break;
            }
            string s = attacker + " " + verb + (chance.HasValue ? " with " + Percent(chance.Value) + " hit chance" : "");
            return hit ? s + " and strikes " + (string.IsNullOrEmpty(location) ? target : Spaced(location)) + "." : s + " and misses.";
        }

        /// <summary>
        /// "Commando receives 50 energy weapon damage to Center Torso." / "... receives 56 missile weapon damage: Left Torso 16,
        /// Center Torso 24, Right Torso 16." A stray shot (it hit something other than the target) says so.
        /// </summary>
        public static string DamageLine(string target, string kind, IList<KeyValuePair<string, float>> parts, bool stray)
        {
            if (parts == null || parts.Count == 0) return null;
            float total = parts.Sum(p => p.Value);
            string what = Num(total) + (string.IsNullOrEmpty(kind) ? " damage" : " " + kind + " weapon damage");
            string s = (stray ? "Stray shot: " : "") + target + " receives " + what;
            if (parts.Count == 1) return s + (string.IsNullOrEmpty(parts[0].Key) ? "." : " to " + Spaced(parts[0].Key) + ".");
            return s + ": " + string.Join(", ", parts.Select(p => (string.IsNullOrEmpty(p.Key) ? "structure" : Spaced(p.Key)) + " " + Num(p.Value)).ToArray()) + ".";
        }

        /// <summary>"Griffin sprints 142 m." / "Atlas closes 80 m on Commando."</summary>
        public static string MoveLine(string unit, Move move, float metres, string target = null)
        {
            string m = ((int)Math.Round(metres)).ToString(CultureInfo.InvariantCulture) + " m";
            switch (move)
            {
                case Move.Sprint: return unit + " sprints " + m + ".";
                case Move.Reverse: return unit + " reverses " + m + ".";
                case Move.Jump: return unit + " jumps " + m + ".";
                case Move.Close: return unit + " closes " + m + (string.IsNullOrEmpty(target) ? "." : " on " + target + ".");
                default: return unit + " moves " + m + ".";
            }
        }

        /// <summary>"Griffin braces." / "Atlas sensor-locks Commando." / "Locust ends its turn."</summary>
        public static string OrderLine(string unit, Order order, string target)
        {
            switch (order)
            {
                case Order.Done: return unit + " ends its turn.";
                case Order.Reserve: return unit + " reserves its turn for a later phase.";
                case Order.Brace: return unit + " braces.";
                case Order.SensorLock: return unit + " sensor-locks " + (target ?? "a target") + ".";
                case Order.StartUp: return unit + " starts up.";
                case Order.StandUp: return unit + " stands up.";
                case Order.Eject: return unit + "'s pilot ejects!";
                case Order.Vent: return unit + " vents heat.";
                default: return null;
            }
        }

        /// <summary>The game's floating notices as a sentence: ("Commando", "LEFT ARM DESTROYED") -> "Commando: Left arm destroyed."</summary>
        public static string StatusLine(string unit, string notice)
        {
            if (string.IsNullOrEmpty(notice)) return null;
            string t = notice.Trim();
            if (t.Length == 0) return null;
            if (!t.Any(char.IsLower)) t = t.Substring(0, 1) + t.Substring(1).ToLowerInvariant();
            if (char.IsLetter(t[t.Length - 1])) t += ".";
            return string.IsNullOrEmpty(unit) ? t : unit + ": " + t;
        }

        public static string RoundLine(int round) => "Round " + round;

        /// <summary>
        /// How opaque a line is (owner, 2026-12-10): the newest line is added at the top and pushes older ones down. A line
        /// stays solid until it nears the bottom edge, then fades out over the fade zone (FadeZone, sized from the window
        /// height the player drags), and is fully transparent as its middle reaches the bottom edge. top = the line's top
        /// relative to the text area's top (px), height = its height, window = the text area's height. Lines at or past
        /// the bottom are 0 and not drawn (trimmed).
        /// </summary>
        public static float Fade(float top, float height, float window)
        {
            if (window <= 0) return 0;
            float mid = top + height * 0.5f;
            return Math.Max(0, Math.Min(1, (window - mid) / FadeZone(height, window)));
        }

        /// <summary>The height (px) over which a line fades out at the bottom: a quarter of the window, at least two lines,
        /// never more than the whole window. A taller window fades over more pixels, a short one over fewer.</summary>
        public static float FadeZone(float lineHeight, float window) =>
            Math.Max(1f, Math.Min(window, Math.Max(window * 0.25f, lineHeight * 2)));

        /// <summary>The export's file name: "Battle Log 2026-12-10 21-05-33.txt" (no characters Windows refuses).</summary>
        public static string ExportFileName(DateTime when) =>
            "Battle Log " + when.ToString("yyyy-MM-dd HH-mm-ss", System.Globalization.CultureInfo.InvariantCulture) + ".txt";

        /// <summary>
        /// The export (owner, 2026-12-10: "export of the logs in a .txt file"): a heading, then every line of the battle
        /// oldest first, as the battle happened, one per line, with Windows line ends.
        /// </summary>
        public static string ExportText(IList<Entry> lines, DateTime when, string version)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("BATTLE LOG (BattletechUCU BattleLog v").Append(version).Append(")\r\n");
            sb.Append("Exported ").Append(when.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))
              .Append(", ").Append(lines == null ? 0 : lines.Count).Append(" lines\r\n\r\n");
            if (lines != null)
                foreach (Entry e in lines)
                {
                    if (e == null || string.IsNullOrEmpty(e.Text)) continue;
                    if (e.Text.StartsWith("Round ", StringComparison.Ordinal) && sb.Length > 0) sb.Append("\r\n");
                    sb.Append(e.Text.Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
                }
            return sb.ToString();
        }

        /// <summary>
        /// The scroll bar's thumb (owner, 2026-12-10: a scroll bar to review the whole battle): (top offset, height) inside a
        /// track of trackHeight px, for content of total px seen through view px, scrolled back by scroll px from the newest
        /// line (the top). The thumb is at least minThumb px tall. Everything fits: the thumb fills the track.
        /// </summary>
        public static (float top, float height) Thumb(float trackHeight, float view, float total, float scroll, float minThumb)
        {
            if (trackHeight <= 0) return (0, 0);
            if (total <= view || view <= 0) return (0, trackHeight);
            float h = Math.Max(Math.Min(minThumb, trackHeight), trackHeight * view / total);
            float range = total - view;
            float t = Math.Max(0, Math.Min(1, scroll / range));
            return (t * (trackHeight - h), h);
        }

        /// <summary>The scroll position (px back from the newest line) for a thumb whose top is at thumbTop in the track.</summary>
        public static float ScrollFor(float thumbTop, float trackHeight, float thumbHeight, float view, float total)
        {
            float free = trackHeight - thumbHeight;
            if (total <= view || free <= 0) return 0;
            return Math.Max(0, Math.Min(1, thumbTop / free)) * (total - view);
        }

        /// <summary>The weapon category as a damage word ("energy", "ballistic", "missile", "support", "melee"), or null.</summary>
        public static string DamageKind(bool energy, bool ballistic, bool missile, bool support, bool melee) =>
            energy ? "energy" : ballistic ? "ballistic" : missile ? "missile" : melee ? "melee" : support ? "support" : null;
    
        /// <summary>The battle log's section of the startup NEWS popup (owner, 2026-12-10: the loaded mods' instructions in
        /// one popup at startup; Shared's ModNews). No keys: every control is a click or the mouse wheel.</summary>
        public static (string title, string text) RulesPopup(string version) =>
            ("BATTLE LOG v" + version,
             "Every shot, hit chance, location, damage and move, one line each, at the lower left; the newest on top, pushing older ones down; they fade out as they reach the bottom edge.\n\n"
             + "\u2022 Point at the log to scroll it with the mouse wheel or drag its scroll bar back through the whole battle; NEWEST jumps back to the latest line.\n"
             + "\u2022 EXPORT saves the whole battle's log as a .txt file on your desktop.\n"
             + "\u2022 Drag its top bar to move it, its corner to resize it; the dash collapses it to a tab.\n"
             + "\u2022 Older lines fade out as they reach the bottom. Your side is white, allies blue, enemies red.\n"
             + "\u2022 With CampaignCoop or CareerCoop installed, each player's Mechs carry the player's name and seat colour.");
    }
}
