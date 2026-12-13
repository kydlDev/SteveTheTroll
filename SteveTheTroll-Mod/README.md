# SteveTheTroll

**Tame real trolls, put them to work, and wear a troll costume while they do it.**

You craft a pair of plush Fluffy Slippers. Wear them near a wild troll for a minute and it becomes yours. Your trolls
follow you,
fight for you, fell trees, break rocks and ore veins, carry the loot home in a backpack and empty it into depots they
build themselves.
Build a Troll Hub to give them a base far from your bed. Add the Troll Mascot costume and the Troll Club for the full
set and run
with up to 5 trolls at your side.

## Why install it

- A new companion system: tamed trolls that are stronger than the wild ones, never hurt your house or your ship, and
  defend you.
- Automatic resource gathering: wood, ore and scrap collected for you, including things a normal axe or pickaxe
  cannot break
  (Yggdrasil shoots, ancient and scorched trees, Timberwood, giant remains, petrified Gammeltrolls).
- Trolls that scale to how you play: one near you with the slippers, up to 5 with the full costume, 15 living in total.
- Hubs for far-away bases: trolls work, unload and heal at a hub up to 2000 m from your bed.
- Everything has an in-game menu (F6) and can be switched off in the config, part by part.

## What you craft

- **Fluffy Slippers** (workbench 1): 5 Troll hide, 4 Deer hide, 6 Blueberries. Utility slot: armor 5 (+1 per quality, up
  to quality 4),
  frost resistance. A little plush troll sits on each foot. Every upgrade costs 2 Troll hide + 2 Blueberries.
- **Troll Mascot costume**: head, suit and trousers.
- **Troll Club**: a whole tree trunk as a weapon.
- **Troll Hub**: a big building made with the hammer (category KY-Items).
- **Troll Halter and Seat** (workbench level 3): 15 Wolf pelt, 15 Linen thread, 10 Iron, 10 Round log. Lets you ride a tamed troll; it is never used up.

The slipper recipe shows up as soon as you pick up one of its materials. The costume and the club come after the
slippers: their recipes
appear once you have put the slippers on for the first time. Press **F6** for the KY hub, the one menu of all KydlDev
mods.
SteveTheTroll adds tabs to it: the slippers in 3D with their stats, the costume, your trolls, their work list, hubs and
settings. The tabs open as you progress: Costume after the set bonus has been active once, Troll Hub after your first hub is
built, My trolls / Troll work / Trolls after your first tamed troll.
Needs the **KydlCore** mod, version 1.2.4 or newer (installed automatically by the mod manager).

## What the slippers do

### Taming

Wear the slippers near a wild troll for a minute and it becomes yours, named Steve 1, Steve 2, ... You can rename them.

Tamed trolls have 3x the health and damage, move and swing 25 % faster, are immune to fire, frost, lightning, poison and
spirit damage
and resist pierce and slash. How many you can have:

- One near you with the slippers alone.
- Up to 5 near you with the whole costume.
- Never more than 15 living tamed trolls in total per player.

In water from 1.5 m deep they wade three times as fast as they walk; in very deep water they swim up to three times
their running speed
and catch up when they fall behind. In water a following troll keeps 15 m away from you, so you have room to steer your
boat. Tamed
trolls never damage a ship.

### More trolls near home

If you have no tamed troll and walk 200 m or more from your bed, one wild troll appears 50 m in front of you (even without the slippers), once each time you cross that distance. Trolls that follow you keep about 3 m from you and from each other. A follow order ends after 30 seconds without another command (`FollowSeconds`), and the troll goes back to guarding and farming. A troll also takes on a hostile creature that comes within 15 m of it or of you, even when the creature has not gone for anyone yet (see Rage below).

With the slippers on, wild trolls spawn 200 - 500 m from your bed in any land biome (never closer to the house), up to 2
at a time; with
the whole costume up to 6. Ashlands and the Deep North count too when your bed is there. Without the costume's set power
every troll
spawned this way carries a club; with the set power half of them come unarmed. This is how you find trolls to tame.

### Farming

A tamed troll fells trees and breaks rocks and ore veins on its own and picks up wood, ores and scrap within 50 m into a
backpack of
4 chests. Choose what it should go for in the menu (Troll work tab), or let it follow its own priority list. While a
troll is in the
Ashlands, Mistlands or Deep North, the Troll work list also offers Blackwood, Black marble, Timberwood and Gold ore.

### Orders

Press **Mouse 4** (config `[Trolls] AttackKey`) while looking at:
On a gamepad hold LT and LB and press Y (config `[Trolls] AttackPad`, `None` = off). Controller support is offered, but it has not been tested with a real controller yet (only with simulated button presses in the test lab).

- a creature: your nearest troll attacks it,
- a tree, rock or ore vein: it breaks it,
- nothing: it starts farming.

The My trolls tab lists your trolls with their distance and buttons to call them (a far troll is brought next to you) or
to kill one
(asks first; its backpack drops).

### Depots

A troll with a full backpack stops what it is doing and walks home to unload. It empties the backpack into troll depots
that it builds
15 - 50 m from your bed, or from the outer edge of their hub (stacks of chests, up to 5 high; uneven ground is levelled first). If it cannot find a spot it
tries again
soon, and the depot is cleaned up once you have emptied it.

### Keeping out of your way

Tamed trolls keep out of a 5 m circle around you, whether they follow you or not. Every walk of a troll stops at the edge of the
circle or goes round it, so they do not run into you and get stuck. You can still walk closer to a troll: a troll you walked up
to that wants to move backs out to the edge instead of coming closer, and a troll that is fighting a creature is not held back.
A troll within 4 m of you pauses what it is doing, whether or not you look at it. Trolls that follow you keep about 3 m
from each other.

### Stuck trolls

When the game finds no path (a cliff in a meadow, up or down), the last step of that recovery is the ledge walk: the troll walks the straight line to its goal itself over the ground, for up to 80 m and 40 m of height difference. It applies to every walk (tree, rock, far place, hub).

A troll that makes no progress towards what it walks to (a tree, a far farm place or its hub) for 3 seconds works its
way out:

1. If a tree, rock, log or creature blocks it, it goes into a rage for 5 seconds and smashes it. It never touches
   anything a player built and never a
   tamed creature; it walks around those.
2. If that did not help it turns 90 degrees and walks up to 10 m, then recalculates its route.
3. If it is stuck again soon after, it walks an L-shaped detour (10 m sideways, 10 m back towards its goal) over ground
   that is level, dry and free.
4. Two such rounds in a row without success make it give up that one tree for 120 seconds and pick another one (every
   other tree stays available;
   the second round turns the other way first). A troll never gives up its hub: it keeps trying, turning the other way
   each round.
5. Two trolls that meet head on both turn right, so they pass each other.
   Resting, swinging, being knocked back and standing still on purpose do not count as stuck.

### Protection

Trolls defend you within 50 m. A troll that is hit answers with ground slams, then goes back to work.

**Rage.** When any hostile creature (bosses too) comes within 15 m of a troll or of you, the troll goes into a rage: it
runs and swings 1.5 times as fast, uses its secondary attack, does not follow you and shows a red outline. The rage lasts 10
seconds, 5 more while an enemy is still near or a new one comes near, at most 30 seconds. When its time is up and no
enemy is left (or after 30 seconds) the troll is calm for 30 seconds: it still defends you at its normal speed but
cannot rage again. Then the troll goes on with what it did before (follow, farming, guarding).

**Flying enemies.** Creatures that hover more than 3.5 m above the ground (Gjall, Fallen Valkyrie and others) are fought
differently: a troll without a club throws a stone at them (up to 28 m, 80 damage, the stone always arrives). A troll with a
club walks under them and swings up (reach 4 m, up to 9 m high, 120 damage); a swing at something hovering higher misses.
Both keep the target locked while it is alive. All numbers are in the F7 menu.

### Fortress walls

Trolls with 2 stars break the walls of the Ashlands fortresses: when a wall stands between them and an enemy, when you
send one at a
wall with Mouse 4, or when you hit a wall yourself and they are near (they join in).

### Home

Take the slippers off (or log out) and your trolls go home and wait 15 m from the bed (or at their hub). Within 15 m of
your bed
trolls never swing, so the house stays whole. Near the bed they heal quickly.

### Map and Trolls tab

Every tamed troll has a pin on the map at its last known place. The Trolls tab shows each troll's health, stars,
attacks, resistances,
position, how full its backpack is and its distance from its hub (or from your bed when it has no hub).

## The Troll Mascot costume and the Troll Club

Head, suit and trousers plus the **Troll Club** (a whole tree trunk). Slippers + the 3 pieces = the set **Steve The
Troll**:

- +50 % movement speed
- +25 % carry weight
- -50 % stamina usage
- 75 % less stagger
- up to 5 tamed trolls near you

The Costume tab appears once you have crafted all four costume items.

**Troll Club:** 150 blunt, 50 chop, 50 pickaxe (+35 / +20 / +20 per upgrade, quality 4: 255 / 110 / 110), strong
knockback,
durability 500. Secondary attack: a wide horizontal swing for double damage. At any quality it fells Yggdrasil shoots,
scorched trees
and Timberwood trees and breaks giant remains and petrified Gammeltrolls; fortress walls are too much even for the club.

## Riding a troll

With the **Troll Halter and Seat** in your inventory, press the alternative interact key on one of your own tamed trolls: the halter and a seat basket go on the troll and you sit in the basket. The same key (or the Use key) gets you off again.

- Steer with the movement keys and the camera. Shift or autorun makes the troll run (it needs no stamina); S or block stops autorun.
- Left mouse button: a swing with the troll's weapon. Right mouse button: the overhead chop.
- You sit on the seat the whole time: it moves with the troll's back when it breathes, walks or swings, and you move and lean with it.
- A ridden troll does only what its rider says: no farming, no guard duty, no walk back to its hub. Your other trolls still guard you. When you get off it goes back to work.
- The camera stays level and steady while you ride, also when the troll swings its club (`[TrollRiding] CameraSteady`, on by default).
- One rider per troll, and you can only ride your own trolls. The item stays in your inventory (after a death it is in your tombstone).
- Other players do not see the halter and the seat yet (they see you on the troll's back).

## Troll Hubs

A hub is a base for your trolls far from your bed. You can build one with the hammer once the Steve The Troll set bonus
has been
active (50 wood, 20 copper ore, 20 tin ore, 20 resin, 50 stone); look for the HUB sign icon in the KY-Items category.
Removing a hub with the hammer gives back what it cost.

- Up to 10 hubs per player, at least 2000 m apart. Each serves a circle with a radius of 2000 m (4000 m across), measured from the hub's outer edge.
- Every hub distance on this page counts from the hub's outer edge (the building reaches about 15 m from its middle), not from its middle.
- Trolls go to their hub when you log out or take the slippers off, unload there and heal there like at the bed.
- A troll that ends up under or inside the hub's stone platform is put on top of it, so it can walk down the stairs again. Trolls you call to you land on the platform when you stand on it.
- A troll uses the hub you assigned in the **Troll Hub** tab (F6), or the nearest one within 2000 m (
  `[TrollHub] AutoAssign`).
- No wild creatures spawn within 50 m of a hub's outer edge, the same protected base area a workbench gives (`[TrollHub] NoSpawnRadius`, 0 = off, restart after a change).
- Each hub has a sign (HUB 1, 2, 3 ...). Rename and style it with the pen in the tab or with E on the sign.
- A troll with a hub does not farm further than 1950 m from it. If it ends up more than 2000 m away (and you have not
  told it to
  follow you) it walks back until it is inside 1950 m, then goes back to work. It only stops for a new follow order or
  when it or you
  are attacked.
- With hubs on and the set bonus active, trolls inside a hub circle are 50 % faster than vanilla (instead of 25 %).
  Trolls with no hub
  within 2250 m work at half speed.

## How to use

- Craft the slippers at the workbench and put them on (that also unlocks the costume recipes). Find a wild troll and
  stay near it for a minute.
- **F6** opens / closes the KY hub (KydlCore), Esc closes it.
- **Mouse 4** orders your nearest troll.

## Configuration

`BepInEx/config/com.kydldev.SteveTheTroll.cfg` (or the in-game config manager):

| Section  | Setting          | Default | What it does                                                                                                                                                                                         |
|----------|------------|---------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| General  | Enable Mod       | true    | Switches the whole mod on / off while playing                                                                                                                                                        |
| General  | Enable Slippers  | true    | The Fluffy Slippers and the mini trolls on the feet. Off: the Slippers tab goes away at once; the item is added at game start, so turning it on needs a restart                                      |
| General  | Enable Costume   | true    | The Troll Mascot costume, club and set power. Off: the Costume tab goes away at once; turning it on needs a restart                                                                                  |
| General  | Enable Trolls    | true    | Taming and farming of real trolls, backpack, depots, map pins, extra trolls. Off: the troll tabs and the background troll work stop at once, the rest after a restart; turning it on needs a restart |
| General  | Enable Troll Hub  | true    | Troll hubs. Off: trolls use the bed and the Troll Hub tab goes away at once; turning it on needs a restart                                                                                           |
| General  | Enable Riding    | true    | The Troll Halter and Seat (riding a tamed troll). Off: riding stops at once; turning it on needs a restart                                                                                         |
| Trolls   | AttackKey        | Mouse 4 | Orders your nearest troll                                                                                                                                                                            |
| Trolls   | AttackRange      | Metres30| How far the attack key reaches, for the creature you look at and for the troll that gets the order: `Metres30` (30 m), `Metres20` or `Metres15`                                                      |
| Trolls   | AttackPad        | LT + LB + Y | Gamepad combo that orders your nearest troll (`None` = off)                                                                                                                                  |
| TrollTamed | FollowSeconds  | 30      | A troll that follows you this many seconds without another command goes back to guarding and farming (0 = never)                                                                                    |
| TrollTamed | RageRange      | 15      | A troll rages when a hostile creature comes this close (metres) to the troll, or to you while the troll is within 20 m of you (`RageOwnerRange`) (0 = no rage). The other `Rage...` settings in the same section set the times, speed and the red outline (`RageAuraWidth`, `RageAuraRed` / `Green` / `Blue`, `RageAuraThroughWalls`, `RageAuraPulse`, `RageAuraPulseSpeed`; an optional red light `RageAuraIntensity` / `Size` / `Height`; `RageAuraPreview` spawns a raging test troll in front of you)               |
| TrollRiding | CameraSteady  | true    | A level, steady camera while riding: no roll with the leaning seat, no sideways jerk when the troll swings its club. Off = the game's own camera                                                    |
| TrollHub | NoSpawnRadius    | 50      | No wild creatures spawn this close (metres) to a hub's outer edge (0 = off, restart after a change)                                                                                                  |
| Trolls   | Two star trolls break fortress walls | true | Your tamed trolls with two stars break Ashlands fortress walls. Off: they leave them alone                                                                                                  |
| Trolls   | Trolls mine Petrified Gammeltroll | true | Your tamed trolls break and mine the Petrified Gammeltroll. Off: they leave it alone                                                                                                          |
| Trolls   | RageAura                         | Normal        | The red outline around a raging troll: `Normal` (4 px), `Thin` (2 px) or `Off` (no outline)                                    |
| TrollHub | AutoAssign       | true    | A troll without a chosen hub uses the nearest one within 2000 m                                                                                                                                      |
| DebugLog | Enable           | false   | Detailed lines in the BepInEx log for bug reports                                                                                                                                                    |

Edits to the file are picked up while the game runs.

## Translation

The mod's texts are English. KydlCore 1.2.4 writes an `English.json` into `BepInEx/config/SteveTheTroll/translation/`. To translate, put a `<GameLanguage>.json` next to it (for example `German.json`) with the same keys; a key you leave out stays English, and a language without a file shows English everywhere. Nothing else is shipped.

## Where the mod keeps its files

Each world's troll history is in `BepInEx/config/SteveTheTroll/trolls-history/<world>/trolls.json`. A file from an older version is moved there the first time that world is loaded.

## Multiplayer

Every player and the server need the mod, in exactly the same version (and the same KydlCore version); a different
version is refused when joining. Each player's trolls belong to that player and work around that player's bed or hubs.

## Bug reports

Turn on `[DebugLog] Enable`, reproduce the problem, and attach `BepInEx/LogOutput.log`.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev
