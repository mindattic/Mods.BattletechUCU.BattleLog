using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BattleTech;
using BattleTech.UI;
using HarmonyLib;
using UnityEngine;

using Mods.BattletechUCU.Shared;

namespace Mods.BattletechUCU.BattleLog.Patches
{
    /// <summary>
    /// Turns what happens in a battle into log lines. Read-only: it listens to the game's own messages and reads values the
    /// game computes, and changes nothing, so co-op battles (which run every order on every player's game) stay in step.
    /// Sources:
    ///  - orders: InvocationStackSequenceCreated (attack targets, moves with their path length, brace, done, ...);
    ///  - each weapon: its hit chance (ToHit.GetToHitChance while AttackSequence.GenerateHitInfo runs), its hits
    ///    (AttackSequenceResolveDamageMessage's WeaponHitInfo), the damage each hit did (TakeWeaponDamage on Mech, Vehicle,
    ///    Turret, Building), written when the weapon is done (AttackSequenceWeaponCompleteMessage);
    ///  - notices: the game's floating text (crits, destroyed parts, falls, injuries, deaths, buffs, debuffs);
    ///  - rounds: OnRoundBegin.
    /// </summary>
    internal static class Feed
    {
        sealed class Shot
        {
            public bool HasInfo;
            public WeaponHitInfo Info;
            public readonly Dictionary<string, List<KeyValuePair<int, float>>> Damage = new Dictionary<string, List<KeyValuePair<int, float>>>();
        }

        static CombatGameState _combat;
        static readonly Dictionary<long, float> Chances = new Dictionary<long, float>();
        static readonly Dictionary<long, Shot> Shots = new Dictionary<long, Shot>();
        static long _scope = -1;
        static bool _failed;

        static long Key(int sequence, int group, int weapon) => ((long)sequence << 24) | ((long)(group & 0xFFF) << 12) | (uint)(weapon & 0xFFF);

        internal static void Start(CombatGameState combat)
        {
            if (combat?.MessageCenter == null) return;
            _combat = combat;
            _failed = false;
            Chances.Clear(); Shots.Clear();
            LogRules.Book.Clear();
            MessageCenter mc = combat.MessageCenter;
            void On(MessageCenterMessageType type, ReceiveMessageCenterMessage handler) { mc.RemoveSubscriber(type, handler); mc.AddSubscriber(type, handler); }
            On(MessageCenterMessageType.InvocationStackSequenceCreated, OnOrder);
            On(MessageCenterMessageType.OnAttackSequenceResolveDamage, OnResolve);
            On(MessageCenterMessageType.OnAttackSequenceWeaponComplete, OnWeaponDone);
            On(MessageCenterMessageType.OnAttackSequenceEnd, OnSequenceEnd);
            On(MessageCenterMessageType.FloatieMessage, OnFloatie);
            On(MessageCenterMessageType.OnRoundBegin, OnRound);
            string contract = Safe(() => combat.ActiveContract?.Name);
            LogRules.Book.Add("Battle start" + (string.IsNullOrEmpty(contract) ? "" : ": " + contract), BattleLogApi.PostedColour);
            LogWindow.Ensure();
            Log.Info("listening to the battle");
        }

        static string Safe(Func<string> f) { try { return f(); } catch { return null; } }

        static void Guard(string what, Action a)
        {
            if (_failed) return;
            try { a(); }
            catch (Exception e) { _failed = true; Log.Error("battle log: " + what + " failed; the log stops for this battle", e); }
        }

        // ------------------------------------------------------------------ names and colours

        internal static string Name(ICombatant c)
        {
            if (c == null) return "something";
            string name = c.DisplayName;
            if (c is AbstractActor a)
            {
                string player = BattleLogApi.PlayerOf(a);
                if (!string.IsNullOrEmpty(player)) return LogRules.Unit(player, name);
                string callsign = Safe(() => a.GetPilot()?.Callsign);
                if (!string.IsNullOrEmpty(callsign)) name += " (" + callsign + ")";
            }
            return name;
        }

        /// <summary>A player's colour (CampaignCoop / CareerCoop), else your side white, allies blue-grey, enemies red, the rest grey.</summary>
        internal static string Colour(ICombatant c)
        {
            if (c is AbstractActor a) { string p = BattleLogApi.ColourOf(a); if (p != null) return p; }
            Team team = c?.team;
            if (team == null || _combat == null) return "B4B8BC";
            if (team.IsLocalPlayer) return "E8E8E8";
            if (_combat.HostilityMatrix.IsLocalPlayerEnemy(team)) return "FF7A6B";
            if (_combat.HostilityMatrix.IsLocalPlayerFriendly(team)) return "9FC6FF";
            return "B4B8BC";
        }

        static bool Shown(ICombatant c) =>
            Main.Settings.ShowEnemies || c?.team == null || _combat == null || !_combat.HostilityMatrix.IsLocalPlayerEnemy(c.team);

        static void Add(ICombatant about, string line, bool skipRepeat = false) { if (line != null && Shown(about)) LogRules.Book.Add(line, Colour(about), skipRepeat); }

        static string HitLocation(ICombatant target, int location)
        {
            if (target is Mech) return ((ArmorLocation)location).ToString();
            if (target is Vehicle) return ((VehicleChassisLocations)location).ToString();
            return null;
        }

        static string Mount(Weapon w)
        {
            if (w?.parent is Mech) return ((ChassisLocations)w.Location).ToString();
            if (w?.parent is Vehicle) return ((VehicleChassisLocations)w.Location).ToString();
            return null;
        }

        static string Kind(Weapon w)
        {
            WeaponCategoryValue c = w?.WeaponCategoryValue;
            return c == null ? null : LogRules.DamageKind(c.IsEnergy, c.IsBallistic, c.IsMissile, c.IsSupport, c.IsMelee);
        }

        static bool Missed(int location) => location == 0 || location == 65536;

        // ------------------------------------------------------------------ orders

        static void OnOrder(MessageCenterMessage message) => Guard("an order", () =>
        {
            InvocationMessage order = (message as InvocationStackSequenceCreated)?.InvocationMessage;
            if (order == null || _combat == null) return;
            switch (order)
            {
                case AttackInvocation a:
                {
                    AbstractActor actor = _combat.FindActorByGUID(a.SourceGUID);
                    var sub = a.subAttackInvocations != null && a.subAttackInvocations.Count > 0 ? a.subAttackInvocations[0] : null;
                    if (actor == null || sub == null) return;
                    ICombatant target = _combat.FindCombatantByGUID(sub.targetGUID);
                    int weapons = a.subAttackInvocations.Sum(s => s.invocationWeapons?.weaponIDs?.Count ?? 0);
                    string called = sub.calledShotLocation == 0 ? null : HitLocation(target, sub.calledShotLocation);
                    Add(actor, LogRules.TargetLine(Name(actor), Name(target), weapons, called, a.isMoraleAttack));
                    break;
                }
                case MechJumpInvocation j:
                {
                    AbstractActor actor = _combat.FindActorByGUID(j.MechGUID);
                    if (actor != null && Main.Settings.ShowMoves) Add(actor, LogRules.MoveLine(Name(actor), Move.Jump, Vector3.Distance(actor.CurrentPosition, j.FinalDestination)));
                    break;
                }
                case AbstractActorMovementInvocation m:
                {
                    AbstractActor actor = _combat.FindActorByGUID(m.ActorGUID);
                    if (actor == null || !Main.Settings.ShowMoves) return;
                    float metres = PathLength(actor.CurrentPosition, m.Waypoints);
                    Move kind = m.MoveType == MoveType.Sprinting ? Move.Sprint : m.MoveType == MoveType.Backward ? Move.Reverse
                              : m.MoveType == MoveType.Jumping ? Move.Jump : m.MoveType == MoveType.Melee ? Move.Close : Move.Walk;
                    string target = kind == Move.Close && !string.IsNullOrEmpty(m.MeleeTargetGUID) ? Name(_combat.FindCombatantByGUID(m.MeleeTargetGUID)) : null;
                    Add(actor, LogRules.MoveLine(Name(actor), kind, metres, target));
                    break;
                }
                case ReserveActorInvocation r: Simple(r.targetGUID, r.ReserveAction == ReserveActorAction.DONE ? Order.Done : Order.Reserve, null); break;
                case MechStartupInvocation s: Simple(s.MechGUID, Order.StartUp, null); break;
                case MechStandInvocation st: Simple(st.MechGUID, Order.StandUp, null); break;
                case SensorLockInvocation l: Simple(l.SourceGUID, Order.SensorLock, l.TargetGUID); break;
                case MoraleDefendInvocation b: Simple(b.SourceGUID, Order.Brace, null); break;
                case EjectInvocation e: Simple(e.SourceGUID, Order.Eject, null); break;
            }
        });

        static void Simple(string actorGuid, Order order, string targetGuid)
        {
            AbstractActor actor = string.IsNullOrEmpty(actorGuid) ? null : _combat.FindActorByGUID(actorGuid);
            if (actor == null) return;
            string target = string.IsNullOrEmpty(targetGuid) ? null : Name(_combat.FindCombatantByGUID(targetGuid));
            Add(actor, LogRules.OrderLine(Name(actor), order, target));
        }

        /// <summary>The path's length: its waypoints, plus the step from where the unit stands to the nearer end.</summary>
        static float PathLength(Vector3 start, List<WayPoint> points)
        {
            if (points == null || points.Count == 0) return 0;
            float sum = 0;
            for (int i = 1; i < points.Count; i++) sum += Vector3.Distance(points[i - 1].Position, points[i].Position);
            return sum + Mathf.Min(Vector3.Distance(start, points[0].Position), Vector3.Distance(start, points[points.Count - 1].Position));
        }

        // ------------------------------------------------------------------ weapons

        internal static void BeginChance(int sequence, int group, int weapon) => _scope = Key(sequence, group, weapon);
        internal static void EndChance() => _scope = -1;
        internal static void SawChance(float chance) { if (_scope >= 0) Chances[_scope] = chance; }

        internal static void SawDamage(ICombatant target, WeaponHitInfo info, int location, float damage)
        {
            if (target == null || damage <= 0) return;
            long key = Key(info.attackSequenceId, info.attackGroupIndex, info.attackWeaponIndex);
            if (!Shots.TryGetValue(key, out Shot shot)) Shots[key] = shot = new Shot();
            if (!shot.Damage.TryGetValue(target.GUID, out var list)) shot.Damage[target.GUID] = list = new List<KeyValuePair<int, float>>();
            list.Add(new KeyValuePair<int, float>(location, damage));
        }

        static void OnResolve(MessageCenterMessage message) => Guard("a hit", () =>
        {
            if (!(message is AttackSequenceResolveDamageMessage m)) return;
            WeaponHitInfo info = m.hitInfo;
            long key = Key(info.attackSequenceId, info.attackGroupIndex, info.attackWeaponIndex);
            if (!Shots.TryGetValue(key, out Shot shot)) Shots[key] = shot = new Shot();
            shot.Info = info; shot.HasInfo = true;
        });

        static void OnWeaponDone(MessageCenterMessage message) => Guard("a weapon", () =>
        {
            if (!(message is AttackSequenceWeaponCompleteMessage m) || _combat == null) return;
            AttackDirector.AttackSequence seq = _combat.AttackDirector?.GetAttackSequence(m.sequenceId);
            if (seq == null) return;
            long key = Key(m.sequenceId, m.groupIdx, m.weaponIdx);
            Weapon weapon = seq.GetWeapon(m.groupIdx, m.weaponIdx);
            Shots.TryGetValue(key, out Shot shot);
            float? chance = Chances.TryGetValue(key, out float c) ? c : (float?)null;
            AbstractActor attacker = seq.attacker;
            ICombatant target = seq.chosenTarget;

            int shots = 0, hits = 0;
            string first = null;
            if (shot != null && shot.HasInfo)
            {
                WeaponHitInfo info = shot.Info;
                shots = info.numberOfShots;
                for (int i = 0; i < shots && info.hitLocations != null && i < info.hitLocations.Length; i++)
                {
                    bool stray = info.secondaryTargetIds != null && i < info.secondaryTargetIds.Length && !string.IsNullOrEmpty(info.secondaryTargetIds[i]);
                    if (stray || Missed(info.hitLocations[i])) continue;
                    hits++;
                    if (first == null) first = HitLocation(target, info.hitLocations[i]);
                }
            }
            else if (shot != null) hits = shot.Damage.TryGetValue(target?.GUID ?? "", out var d) ? d.Count : 0;

            string weaponName = Safe(() => weapon?.UIName?.ToString()) ?? weapon?.Name ?? "a weapon";
            if (seq.isMelee || weapon?.Type == WeaponType.Melee)
                Add(attacker, LogRules.MeleeLine(Name(attacker), seq.meleeAttackType.ToString(), weaponName, chance, Name(target), hits > 0, first));
            else
                Add(attacker, LogRules.ShotLine(Name(attacker), Mount(weapon), weaponName, chance, Name(target), Math.Max(1, shots), hits, first));

            if (shot != null)
            {
                string kind = Kind(weapon);
                foreach (var pair in shot.Damage)
                {
                    ICombatant hit = _combat.FindCombatantByGUID(pair.Key);
                    var parts = pair.Value.GroupBy(p => p.Key)
                        .Select(g => new KeyValuePair<string, float>(HitLocation(hit, g.Key), g.Sum(x => x.Value))).ToList();
                    Add(hit, LogRules.DamageLine(Name(hit), kind, parts, hit != null && target != null && hit.GUID != target.GUID));
                }
            }
            Shots.Remove(key);
            Chances.Remove(key);
        });

        static void OnSequenceEnd(MessageCenterMessage message)
        {
            if (!(message is AttackSequenceEndMessage m)) return;
            long low = Key(m.sequenceId, 0, 0), high = Key(m.sequenceId + 1, 0, 0);
            foreach (long k in Shots.Keys.Where(k => k >= low && k < high).ToList()) Shots.Remove(k);
            foreach (long k in Chances.Keys.Where(k => k >= low && k < high).ToList()) Chances.Remove(k);
        }

        // ------------------------------------------------------------------ notices and rounds

        static readonly HashSet<FloatieMessage.MessageNature> Notices = new HashSet<FloatieMessage.MessageNature>
        {
            FloatieMessage.MessageNature.CriticalHit, FloatieMessage.MessageNature.ComponentDestroyed, FloatieMessage.MessageNature.LocationDestroyed,
            FloatieMessage.MessageNature.PilotInjury, FloatieMessage.MessageNature.Fall, FloatieMessage.MessageNature.Death,
            FloatieMessage.MessageNature.Buff, FloatieMessage.MessageNature.Debuff, FloatieMessage.MessageNature.Suppression,
            FloatieMessage.MessageNature.Inspiration, FloatieMessage.MessageNature.Removal,
        };

        static void OnFloatie(MessageCenterMessage message) => Guard("a notice", () =>
        {
            if (!Main.Settings.ShowStatus || !(message is FloatieMessage f) || !Notices.Contains(f.nature) || _combat == null) return;
            ICombatant unit = string.IsNullOrEmpty(f.affectedObjectGuid) ? null : _combat.FindCombatantByGUID(f.affectedObjectGuid);
            Add(unit, LogRules.StatusLine(unit == null ? null : Name(unit), Safe(() => f.text?.ToString())), skipRepeat: true); // the game repeats some notices
        });

        static void OnRound(MessageCenterMessage message) => Guard("a round", () =>
        {
            if (Main.Settings.ShowRounds && _combat?.TurnDirector != null) LogRules.Book.Add(LogRules.RoundLine(_combat.TurnDirector.CurrentRound), BattleLogApi.PostedColour);
        });
    }

    /// <summary>Starts the log for each battle (a new one, a loaded save, a co-op join).</summary>
    [HarmonyPatch(typeof(CombatSelectionHandler), "Init")]
    internal static class BattleStartPatch
    {
        static void Postfix(CombatGameState Combat)
        {
            try { Feed.Start(Combat); }
            catch (Exception e) { Log.Error("could not start the battle log", e); }
        }
    }

    /// <summary>The hit chance the game rolls against, caught as it is worked out for each weapon (it isn't kept).</summary>
    [HarmonyPatch(typeof(AttackDirector.AttackSequence), "GenerateHitInfo")]
    internal static class HitChanceScopePatch
    {
        static void Prefix(AttackDirector.AttackSequence __instance, int groupIdx, int weaponIdx)
        {
            try { Feed.BeginChance(__instance.id, groupIdx, weaponIdx); } catch { }
        }

        static void Postfix() => Feed.EndChance();
    }

    [HarmonyPatch(typeof(ToHit), nameof(ToHit.GetToHitChance))]
    internal static class HitChancePatch
    {
        static void Postfix(float __result)
        {
            try { Feed.SawChance(__result); } catch { }
        }
    }

    /// <summary>The damage each hit really did, after the game's own adjustments (cover, design masks, ...).</summary>
    [HarmonyPatch]
    internal static class DamagePatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type t in new[] { typeof(Mech), typeof(Vehicle), typeof(Turret), typeof(Building) })
            {
                MethodInfo m = AccessTools.DeclaredMethod(t, "TakeWeaponDamage");
                if (m != null) yield return m;
            }
        }

        static void Postfix(object __instance, WeaponHitInfo hitInfo, int hitLocation, float damageAmount, float directStructureDamage)
        {
            try { Feed.SawDamage(__instance as ICombatant, hitInfo, hitLocation, damageAmount + directStructureDamage); } catch { }
        }
    }
}
