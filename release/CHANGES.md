# Changes

## v2.4.6-5B (for UCU 2.4.6-5B, 2026-12-11)
- Built for UCU 2.4.6-5B (a launcher and graphics release). Its game code was compared with 2.4.5-5B: nothing the mods use changed, so no code changed.
- **The log window is the same panel as the co-op PARTY list** (Shared's FloatingPanel): transparent with the mouse away, a white outline and header when pointed at, snaps to an edge when dropped near one, a corner button that sends it to the next corner, and a BATTLE LOG + tab when collapsed. Where you placed it is kept.

## Renamed (2026-12-10)
- The MechCommander part is gone from every name: the mod is now `Mods.BattletechUCU.BattleLog` (repo, folder, DLL, log, namespace) and the download `BattleLog.<UCU release>.zip`. Installing it removes the Mods.BattletechUCU.MechCommander.BattleLog folder.

## v2.4.4-5B (first release)
- A battle log window at the lower left: every shot with its weapon, mount, hit chance, what it struck and the damage by location; every move with its distance; orders, crits, destroyed parts, falls, injuries, deaths, buffs, debuffs and rounds; every side in its colour.
- The window: drag the header to move, the corner to resize, – to collapse to a tab. Solid with a border while you move it, transparent with no border once you let go. Hover and scroll the wheel to read back; older lines fade out toward the top. Place, size and collapse are remembered.
- With MechCommander SeamlessCoop installed: lines name the player commanding each Mech, in their seat colour, and Mech hand-overs are reported. Each mod works without the other.
