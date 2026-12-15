# Unseen Desire

A screen-reader accessibility mod for Persona 5 Royal (PC, Steam).

Unseen Desire reads what Persona 5 Royal shows through your screen reader (NVDA, JAWS and others, through Prism): the menus, the
dialogue, the battles, the shops, the Velvet Room, the confidants, the cutscenes and more, with descriptions of what is on screen. It
also adds sounds and keys to find your way in the real world, the Palaces and Mementos: a scanner of what is around you, a guide
beacon, walking there by itself, wall sounds, the Third Eye's colours, and a map you can move through. It works with the game in all
nine of its languages: English, French, Italian, German, Spanish, Japanese, Korean, Simplified and Traditional Chinese.

## Playing it

Get the installer from the mod's page: https://heavenay.com/unseenDesire/ - it installs the mod and Reloaded II, extracts the game
files the mod reads from your own copy of the game, and updates the mod later. Its README and the page say how far the mod has been
played, the keys, and what to expect. Reports and questions: the Heavenay Discord, linked from the page, or this repository's issues.

## This repository

The mod's source code and everything it is built from:

- `p5r.accessibility` - the mod itself, a Reloaded II mod in C# (.NET 9) that runs inside the game: the screen readers, the
  navigation (walk maps in `navmesh`), the battle layer, the descriptions, the sounds.
- `installer` - the installer's source (WinForms, read by NVDA).
- `database` - the data the mod ships (descriptions in `scenes`, `gamedata`, `field_moments`, `battle_moments`; its words in nine
  languages in `gamedata\mod_words.txt`), the tools that build and check it (`tools`), and the notes on how the game works and how
  the mod reads it: `CODE_MAP.md` (the map of the code and the architecture), `RESEARCH_METHODS.md`, `RE_FINDINGS.md`, `TOOLS.md`.
- `CLAUDE.md` - the guide Claude Code works from on this project.

Building: the .NET 9 SDK, then

    dotnet build p5r.accessibility\p5r.accessibility.csproj -c Debug

The project's output path is Reloaded II's Mods folder (`$(RELOADEDIIMODS)`): a build installs the mod there. The game data the mod
reads comes from the player's own game (the mod extracts it on its first start).

## Licence

Unseen Desire is free software under the GNU General Public License, version 3 (`LICENSE`). The projects it uses and their licences:
`installer\THIRD-PARTY.txt`.

Unseen Desire is a fan-made accessibility tool. It is not made or endorsed by Atlus or SEGA. Persona 5 Royal is their game: you need
your own copy.
