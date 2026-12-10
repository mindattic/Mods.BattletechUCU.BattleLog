# Mods.BattletechUCU.MechCommander.BattleLog

A ModTek/Harmony mod for **BATTLETECH UCU**: a battle log window at the lower left, one sentence per event (every shot with its hit chance, location and damage; every move with its distance; orders; crits, destroyed parts, deaths; rounds) for every side. Part of the owner's **MechCommander** mods (2026-12-10).

## Naming (owner's rule, 2026-12-10)
- Repo, GitHub `mindattic/Mods.BattletechUCU.MechCommander.BattleLog`, game Mods folder, DLL, log, mod.json Name, C# namespace: `Mods.BattletechUCU.MechCommander.BattleLog` (one name, no hyphen). Harmony ID `mindattic.Mods.BattletechUCU.MechCommander.BattleLog`.
- Version = the UCU release it is built for: first line of `TARGET_VERSION.txt`, equal to mod.json `Version`.
- **Hard rule:** the only file in `dist\` is `MechCommander.BattleLog.<UCU release>.zip` holding `Mods.BattletechUCU.MechCommander.BattleLog\{dll, mod.json}`. Every build writes it; commit it with each release.

## Works with every MechCommander mod, in any combination (owner's rule, 2026-12-10)
- No reference to, and no `DependsOn` on, another mod. Other mods reach this one through `src/BattleLogApi.cs` (public static: `SetPlayerNames(string, Func<object,string>)`, `SetPlayerColours(string, Func<object,string>)`, `Post(string, string)`), found by its full type name at runtime. **Never change those signatures** (`GameFileTests.ApiContractIsUnchanged`). SeamlessCoop's `BattleLogBridge.cs` is the caller.
- Read-only in battle: listen to the game's messages and postfix-read values; never change combat state, so co-op stays deterministic.

## Layout
- `src/Main.cs` entry point and settings; `src/LogRules.cs` all wording, the line book and fading (pure, unit-tested); `src/BattleLogApi.cs` the public hook; `src/Patches/CombatFeed.cs` the battle listeners and patches; `src/Patches/LogWindow.cs` the IMGUI window; `src/Patches/Look.cs` the game's palette and font.
- `build.ps1` builds against an installed UCU and deploys to `<GameDir>\Mods\Mods.BattletechUCU.MechCommander.BattleLog`. `tests/` (NUnit): rules, patch targets against UCU's DLL, the API contract, the package.

## Where the facts come from (UCU 2.4.4-5B)
- Orders: `InvocationStackSequenceCreated.InvocationMessage` (AttackInvocation, AbstractActorMovementInvocation `Waypoints`/`MoveType`, MechJumpInvocation `FinalDestination`, ...).
- Hit chance: not stored; `ToHit.GetToHitChance` is caught while `AttackDirector.AttackSequence.GenerateHitInfo(weapon, groupIdx, weaponIdx, ...)` runs.
- Hits: `AttackSequenceResolveDamageMessage.hitInfo` (`numberOfShots`, `hitLocations` (0 / 65536 = miss), `secondaryTargetIds`). Damage: postfix on `TakeWeaponDamage(hitInfo, hitLocation, weapon, damageAmount, directStructureDamage, hitIndex, damageType)` of Mech, Vehicle, Turret, Building. A weapon's lines are written on `AttackSequenceWeaponCompleteMessage`.
- Notices: `FloatieMessage` (`nature`, `text`, `affectedObjectGuid`). Rounds: `OnRoundBegin` + `TurnDirector.CurrentRound`.

## Rules
- UCU's game code is closed: decompile `BattleTech_Data\Managed\Assembly-CSharp.dll` with ilspycmd; never commit decompiled code or game DLLs.
- A patch must never stop the game: catch, log to `Mods.BattletechUCU.MechCommander.BattleLog.log`, carry on.
- Don't reference Newtonsoft.Json; settings go through `src/SettingsReader.cs`.
- The window looks like the game (Look.cs); no hotkeys: every control is a mouse action.
