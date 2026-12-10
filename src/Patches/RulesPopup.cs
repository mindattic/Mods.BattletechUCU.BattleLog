using System;
using System.Reflection;
using BattleTech.UI;
using HarmonyLib;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.BattleLog.Patches
{
    /// <summary>
    /// The battle log explains itself once, in the game's own popup, the first time a battle starts (kept in Unity's
    /// PlayerPrefs). Only a window on this player's screen: nothing in the battle changes.
    /// </summary>
    internal static class RulesPopup
    {
        const string SeenKey = "Mods.BattletechUCU.BattleLog.RulesSeen";
        static readonly MethodInfo AddButton = AccessTools.Method(typeof(GenericPopupBuilder), "AddButton");

        internal static void ShowOnce()
        {
            try
            {
                if (PlayerPrefs.GetInt(SeenKey, 0) == 1) return;
                PlayerPrefs.SetInt(SeenKey, 1);
                PlayerPrefs.Save();
                var a = (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(RulesPopup).Assembly, typeof(AssemblyInformationalVersionAttribute));
                var rules = LogRules.RulesPopup(a?.InformationalVersion ?? "?");
                GenericPopupBuilder popup = GenericPopupBuilder.Create(rules.title, "<align=left>" + rules.text + "</align>");
                // AddButton(content, onPress, closeOnPress, hotkey): its last parameter is an InControl type, so by reflection.
                AddButton?.Invoke(popup, new object[] { "OK", null, true, null });
                popup.CancelOnEscape().AddFader().Render();
            }
            catch (Exception e) { Log.Error("could not show the battle log's rules popup", e); }
        }
    }
}
