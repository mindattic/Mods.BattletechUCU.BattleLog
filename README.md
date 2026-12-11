# BattletechUCU BattleLog

A battle log for **BATTLETECH UCU** (Unofficial Community Update), part of the **BattletechUCU** mods. It writes everything that happens in a battle as plain sentences:

```
Round 3
Gideonkain's Griffin targets Commando with 3 weapons, aiming at the Center Torso.
Gideonkain's Griffin fires Left Arm-mounted PPC with 77% hit chance and strikes Commando in Center Torso.
Commando receives 50 energy weapon damage to Center Torso.
Atlas (Dekker) fires Left Torso-mounted LRM 20 with 62% hit chance at Commando: 14 of 20 strike.
Commando receives 56 missile weapon damage: Left Torso 16, Center Torso 24, Right Torso 16.
Commando: Left arm destroyed.
Locust sprints 168 m.
```

- **Every shot:** the weapon and where it is mounted, the hit chance the game rolled against, what it struck, and the damage each target took by location (after cover and terrain). Volleys say how many of their shots struck; stray shots that hit something else are marked.
- **Every move** with its distance in metres (walk, sprint, reverse, jump, closing for melee), and orders: attack targets with called shots and Precision Strike, brace, sensor lock, reserve, done, start up, stand up, eject.
- **Notices:** crits, destroyed locations and weapons, falls, pilot injuries, deaths, buffs and debuffs, and the start of each round.
- **Every side**, in its colour: your units white, allies blue-grey, enemies red.

## The window

It starts at the lower left. With the mouse away it is **transparent**, so only the lines show over the battlefield. Point at it and it gets a white outline and a header: **drag the header** to move it (dropped near an edge, it snaps against it), **drag the corner grip** to resize it, the **corner button** sends it to the next corner, and **–** collapses it to a small **BATTLE LOG +** tab (click the tab to open it again, or drag it). It is the same panel as the co-op mods' PARTY list. **Hover and use the mouse wheel** to scroll back; each new line is added at the top and pushes the older ones down. Lines stay solid until they near the bottom edge, then fade out and are gone at the edge. The fade zone is a quarter of the window height (at least two lines), so it follows the size you drag the window to. The log keeps the **whole battle**: drag the **scroll bar** on its right edge (or click its track to page) to review everything since the first shot; **NEWEST** jumps back. **EXPORT** in the header saves the whole battle as a `.txt` on your desktop ("Battle Log <date> <time>.txt", oldest line first). Its place, size and collapse are remembered.

## With other BattletechUCU mods

Every BattletechUCU mod works alone and in any combination. With **[BattletechUCU CampaignCoop](https://github.com/mindattic/Mods.BattletechUCU.CampaignCoop)** or **[CareerCoop](https://github.com/mindattic/Mods.BattletechUCU.CareerCoop)** installed too, the log names the player commanding each Mech ("Gideonkain's Griffin"), in that player's seat colour, and reports Mechs changing hands. Neither mod needs the other: the co-op mod finds this mod's public `BattleLogApi` at runtime, and sends nothing if it isn't there.

## Install

Download `dist/Mods.BattletechUCU.BattleLog.2.4.6-5B.zip` and unzip it into `BATTLETECH-UCU\Mods\` (it holds the folder `Mods.BattletechUCU.BattleLog`). Or build it: `build.ps1` (or `build.cmd`) builds against your UCU install and installs it. It uses [BattletechUCU Shared](https://github.com/mindattic/Mods.BattletechUCU.Shared) beside this folder (cloned there if missing), the one build every BattletechUCU mod shares; its nightly UCU watch keeps this mod on UCU's newest release.

## Settings (`mod.json`)

| Setting | Default | |
|---|---|---|
| `ShowEnemies` | `true` | Report what enemy units do |
| `ShowMoves` | `true` | Report moves with their distance |
| `ShowStatus` | `true` | Crits, destroyed parts, falls, injuries, deaths, buffs, debuffs |
| `ShowRounds` | `true` | A line at the start of each round |
| `MaxLines` | `50000` | How many lines the log keeps for one battle (enough for the whole battle) |

The log only reads the battle: it changes nothing, so co-op battles stay in step.

## NexusMods

The NexusMods page is in [`nexus/`](nexus/): `summary.txt` (the short summary) and `description.bbcode` (the page). Requirement: BATTLETECH UCU 2.4.6-5B with Mod support.
