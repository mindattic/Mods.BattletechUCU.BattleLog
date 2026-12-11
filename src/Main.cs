using System;
using System.IO;
using System.Reflection;
using HarmonyLib;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.BattleLog
{
    /// <summary>ModTek entry point (mod.json DLLEntryPoint). Loads settings and applies every Harmony patch in this assembly.</summary>
    public static class Main
    {
        public const string HarmonyId = "mindattic.Mods.BattletechUCU.BattleLog";

        public static ModSettings Settings { get; private set; } = new ModSettings();

        /// <summary>The mod's version: the UCU release it is built for ("2.4.4-5B", TARGET_VERSION.txt via the csproj).</summary>
        public static string ModVersion
        {
            get
            {
                var a = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(Main).Assembly, typeof(AssemblyInformationalVersionAttribute));
                return a?.InformationalVersion ?? typeof(Main).Assembly.GetName().Version.ToString();
            }
        }

        public static void Init(string modDirectory, string settingsJson)
        {
            Log.Open(Path.Combine(modDirectory, "Mods.BattletechUCU.BattleLog.log"));
            ShopAmmo.Install();
            try
            {
                if (!string.IsNullOrEmpty(settingsJson))
                {
                    var read = new ModSettings();
                    foreach (string name in SettingsReader.Apply(read, SettingsReader.Parse(settingsJson)))
                        Log.Info("setting \"" + name + "\" is unknown or has the wrong type; ignored");
                    Settings = read;
                }
            }
            catch (Exception e)
            {
                Log.Error("settings could not be read, using defaults", e);
                Settings = new ModSettings();
            }
            LogRules.Book.Max = Math.Max(50, Settings.MaxLines);
            var news = LogRules.RulesPopup(Main.ModVersion);
            ModNews.Add("BattleLog", news.title, news.text); // its section of the startup NEWS popup
            Log.Info("Mods.BattletechUCU.BattleLog loaded v" + Main.ModVersion + " | ShowEnemies=" + Settings.ShowEnemies +
                     " ShowMoves=" + Settings.ShowMoves + " ShowStatus=" + Settings.ShowStatus + " ShowRounds=" + Settings.ShowRounds + " MaxLines=" + Settings.MaxLines);
            try
            {
                new Harmony(HarmonyId).PatchAll(Assembly.GetExecutingAssembly());
                Log.Info("patches applied");
            }
            catch (Exception e)
            {
                // A failed patch must never stop the game: log it and play on without the log.
                Log.Error("patching failed; the game runs without the battle log", e);
            }
        }
    }

    /// <summary>The "Settings" object of mod.json.</summary>
    public sealed class ModSettings
    {
        /// <summary>Report what enemy units do, not only your side.</summary>
        public bool ShowEnemies = true;
        /// <summary>Report moves with their distance ("Griffin sprints 142 m.").</summary>
        public bool ShowMoves = true;
        /// <summary>Report crits, destroyed parts and weapons, falls, injuries, deaths, buffs and debuffs.</summary>
        public bool ShowStatus = true;
        /// <summary>A line at the start of each round.</summary>
        public bool ShowRounds = true;
        /// <summary>How many lines the log keeps for one battle (the oldest go first past it): enough for the whole battle.</summary>
        public int MaxLines = 50000;
    }
}
