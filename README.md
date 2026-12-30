# Crucible

**Version 0.6.1 — early beta**

A screen-reader mod for **SpellRogue**. It speaks the menus, fights, map, shops
and spell book through NVDA, JAWS or another screen reader (via
[Prism](https://github.com/ethindp/prism)), or the Windows voice if none is
running, so the game can be played by keyboard without sight. Sibling project
to [Jisei](https://github.com/EarthboundPromoter/Jisei) (Shogun Showdown),
[Chronophone](https://github.com/EarthboundPromoter/Chronophone)
(Time Break Chronicles),
[Vigil](https://github.com/EarthboundPromoter/Vigil) (Roadwarden),
[Beholder](https://github.com/EarthboundPromoter/Beholder) (SKALD),
[Words of Power](https://github.com/EarthboundPromoter/Words-of-Power-II)
(Rift Wizard 3),
[Citizen Speaker](https://github.com/EarthboundPromoter/Citizen-Speaker) and
[Sleeptalker](https://github.com/EarthboundPromoter/Sleeptalker)
(Citizen Sleeper 1 and 2).

**Please note:** Crucible came together quickly and is out early because it is
already playable. It has rough edges, and polishing it may take a while. Only
the first act has been played with it so far. See "What's tested and what
isn't" below.

## About SpellRogue

From the [Steam store page](https://store.steampowered.com/app/1990110/SpellRogue/):

> SpellRogue is the ultimate tactical turn-based roguelike! Draft from over 350
> powerful spells to assemble the perfect combination and crush your enemies in
> 70+ unique encounters. Face brutal choices, adapt to impossible odds, and
> strike back at the horrors that destroyed the world.

## Requirements

- **SpellRogue** (Steam, Windows).
- A keyboard. Playing by controller isn't supported yet.
- **NVDA**, **JAWS** or another screen reader Prism supports, started before
  the game. Without one, the Windows voice is used.
- The [BepInEx 5](https://github.com/BepInEx/BepInEx) mod loader. It comes
  with Crucible, so there is nothing else to download.

## Installing

**With the installer.** Download `CrucibleInstaller.exe` from the
[latest release](https://github.com/EarthboundPromoter/Crucible/releases/latest)
and run it, with the game closed. It finds the game through Steam, or you can
choose the game folder yourself. It adds BepInEx if it isn't there, and leaves
it alone if you already have BepInEx 5 for other mods. Run it again later to
update Crucible or to uninstall it.

The installer is not code-signed, so Windows may show "Windows protected your
PC" when you run it. Choose More info, then Run anyway.

**By hand.** Extract `Crucible-0.6.1.zip` from the same release into the game
folder, the one containing `SpellRogue.exe`. Merge folders if asked. If you
already have BepInEx 5, extract only the `BepInEx\plugins\Crucible` folder.

Either way, you'll hear "Crucible 0.6.1" when the game starts. Updating keeps
your settings.

**Uninstalling.** Run the installer and choose Uninstall. It asks whether to
remove your settings too, and removes BepInEx only if it added it and no other
mod is using it. To uninstall by hand, delete the `BepInEx\plugins\Crucible`
folder. If you use no other mods, you can also delete the `BepInEx` folder,
`winhttp.dll`, `doorstop_config.ini` and `.doorstop_version`.

## How it works

The arrows move through what's on screen, Tab jumps between groups, and Enter
presses what you're on. In a fight, left and right go along a row and up and
down change rows: your run, you and the enemies, dice, spells, rituals,
potions, and the turn buttons. The mod says what the game shows, when the game
shows it, and gives no advice.

- **Playing a die.** Press Enter on a die to pick it up, and you're taken to
  your spells. Each says whether that die is valid, what the spell does and
  what it still needs: "1. Flame Hunger. Valid. Roll 2 dice, 1 through 3.
  Countdown 2. 3 of 3 charges". Press Enter to place it. A number key places
  a die straight into that spell.
- **Taking a die back.** With nothing in hand, press Enter on a spell to take
  back the last die you put in it, where the game allows that.
- **Previews.** When the game shows what a spell would do, it's read as you
  land on the spell or target: "Heart of the Forest takes 19, 81 after".
- **Turns** open with your dice and what each enemy is about to do. After that
  you hear what changes: hits, blocks, statuses, new dice and deaths.
- **The map** is in rows, with the way ahead upwards. Each tile says what it
  is, whether you can go there and what it leads to. R sums up the routes from
  a tile: "Elite Battle 0 to 2, Shop 1 to 2". Nothing hidden by the fog is
  given away.
- **The spell book** is where you arrange spells and spend shards. Your
  equipped spells are in a row, with your inventory in a row below. Press Enter
  on a spell for a menu: move it, buy an upgrade, or disenchant it for the
  price it names. To move it, go to any slot in either row and press Enter.
- **Cards.** Ctrl+Down and Ctrl+Up step through whatever you're on, one line at
  a time: each effect of a spell, or an enemy's health, intents and statuses
  with what they mean.
- **Terms.** K explains the words on whatever you're on, such as Rupture or
  Depleted.

## Keys

| What it does | Key |
|---|---|
| Move | Arrows |
| First, last in the row | Home, End |
| Next, previous line of this card | Ctrl+Down, Ctrl+Up |
| Next group, previous group | Tab, Shift+Tab |
| Press, pick up or place a die, confirm a target | Enter |
| Put a die down, cancel, close | Backspace |
| Explain the terms on this item | K |
| The game's full card for a spell | Shift+K |
| Say where you are again | L |
| Earlier messages, older and newer | Comma, Period |
| The keys that work right now | F1 or Shift+H |
| **In a fight** | |
| Place the held or focused die in spell 1 to 9 | 1 to 9 |
| Enemy intents | I |
| Your Block | Ctrl+B |
| Your rituals | Ctrl+R |
| Your dice | V |
| Repeat the preview | P |
| Mark an enemy as the default target | M |
| End the turn | E |
| Reset the turn | Z |
| **On the map** | |
| Routes from this tile | R |
| Previous, next tile that isn't a plain battle or event | Left bracket, Right bracket |
| Limit those to tiles you can reach, or not | Backslash |
| Mark a tile, so others say whether they lead to it | Slash |
| **During a run** | |
| Spell book | B |
| Read spell 1 to 9 without moving | Ctrl+1 to Ctrl+9 |
| Your health and statuses | H |
| Your health alone | Ctrl+H |
| Your gold | Ctrl+G |

Escape is still the game's: it opens the pause menu or cancels. The game's use
of Space and Enter to end the turn is switched off, so only E or the button
does it.

## Settings

`BepInEx\config\crucible.cfg` appears after the first launch and explains every
setting. Each kind of speech can be turned off, including enemy intents at the
start of the turn and previews as you move, and every mod key can be changed.
Changes apply the next time you start the game.

## What's tested and what isn't

Played with NVDA and working: starting and continuing a run, the first act
through its boss, fights, potions, rewards, choosing spells and artifacts, the
shop, the sanctuary, events, the spell book with its upgrades and its menu,
losing a run and its summary, and the options.

Built but not yet heard in play:

- everything past the start of the second act, and winning a run;
- rituals;
- the glow on map tiles that lead to act 4;
- the list of past runs, and your run read from beside an open window;
- the map keys other than R;
- any screen reader other than NVDA.

Known rough spots:

- The codex, daily run and credits are read in a general way, with little made
  for them.
- Some artifacts take effect without being announced, and so do enemies
  changing places.
- A button that has only a picture may be read as "button without a name".

## Reporting issues

Include what you were doing, what the mod said (or didn't), and
`BepInEx\LogOutput.log` from the game folder. That log is replaced each time
the game starts, so copy it before you play again.

Reach the author on Discord, or open an
[issue](https://github.com/EarthboundPromoter/Crucible/issues).

## License and credits

Released under the [MIT License](LICENSE). It contains no game assets or game
content, and isn't affiliated with or endorsed by the developer.

- **SpellRogue** by Guidelight Games, published by Ghost Ship Publishing, on
  [Steam](https://store.steampowered.com/app/1990110/SpellRogue/).
- The controls are built on the key-graph from **Bradley Renshaw**'s
  [wotr-access](https://github.com/bradjrenshaw/wotr-access) (zlib), and the
  map keys are modelled on his
  [Say the Spire 2](https://github.com/bradjrenshaw/say-the-spire2). Thank
  you, Bradley.
- [BepInEx](https://github.com/BepInEx/BepInEx) by the BepInEx team
  (LGPL-2.1).
- [Prism](https://github.com/ethindp/prism) by Ethin Probst and contributors
  (MPL-2.0), for speech. It includes the NVDA Controller Client by NV Access
  (LGPL-2.1).
- The installer is adapted from
  [Chronophone](https://github.com/EarthboundPromoter/Chronophone)'s. It uses
  [miniz](https://github.com/richgel999/miniz) by Rich Geldreich and
  contributors (MIT) to read zip files.

The libraries ship unmodified. See
[THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
