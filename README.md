# DuelChaos

A team card-duel game for Windows and Android, made in Unity. Two teams of two players share one pool of 16,000 Life Points per team (2v2), or two players duel with 8,000 each (1v1). Summon monsters, set traps, chain answers to each other's moves and bring the other team's Life Points to zero. The rules are in [Docs/rules.md](Docs/rules.md).

The game ships with 40 sample cards and three starter decks (Ground, Sky, Tide). Cards are data: most new cards need no code ([Docs/making-cards.md](Docs/making-cards.md)).

## Status

**Version 1.0, final.** This is a hobby project I built to play card duels with friends. I am now making a different card game, so **this repository is no longer worked on**: nothing more will be added, and issues and pull requests will not be answered. It is complete and playable as it is.

Everyone is free to use it: make your own cards (original work only, see Contributing), build it, and play with your friends. To change or extend it, fork it.

| | |
|---|---|
| Windows build | tested |
| LAN play (two or more PCs on one network) | tested |
| Android build (APK) | tested |
| Online play through a relay | tested |

Known issues and limits: [Docs/project-status.md](Docs/project-status.md).

## Build and run

1. Install Unity **6000.5.10f1** (Unity Hub), with Windows Build Support (and Android Build Support for the APK).
2. Open this folder as a project. The first import takes a few minutes.
3. Play in the Editor: open `Assets/Scenes/Duel1v1.unity` and press Play.
4. Build: menu **DuelChaos > Build > Windows Release** (or Windows Dev, Android Release APK, Android Dev APK). The output goes to `Builds/<platform>/`.
5. Check a build: run `DuelChaos.exe -smoketest` on a Dev build; the log says `SMOKETEST OK`.

Tests: the rules engine is plain C# and runs without Unity: `cd Tools/EngineTests && dotnet test` (.NET 8 SDK). The view tests run in the Unity Test Runner (EditMode and PlayMode).

## Play

- **LAN**: PLAY, then the LAN tab. One player chooses HOST (1v1 or 2v2); the others choose JOIN and pick the game from Games found, or enter the host's IP address under Advanced (the host's screen lists its addresses). Everybody picks a deck, and the host starts when all chairs are ready. Every player needs the same card set (the same build, or the same `cards.json`).
- **Online (optional)**: PLAY, then the Online tab, needs a relay server that you host yourself. Enter its address and its key in Online settings. The relay code is not part of this repository and will not be added, so online play needs a relay you write or host yourself. LAN play works without one.
- **Deck builder**: decks are local files. The three starter decks come back if you delete them.
- **Card Lab** (1v1 and 2v2): one screen, every seat played by you; put any card on the table and try its effect (main menu, or menu **DuelChaos > Card Lab** in the Editor).

## Contributing

This repository is not maintained, so pull requests will not be reviewed. Fork it and make it yours. If you change code, follow the conventions in [CLAUDE.md](CLAUDE.md) and run the engine tests.

Cards and art: **everything you add must be your own original work** (or under a licence that allows it here, credited in [Credits.md](Credits.md)). This repository holds no third-party card content: no card names, card texts or card pictures taken from another game. Contributions that copy them are not accepted.

Not affiliated with or endorsed by any commercial card game or its publisher.

## Licences

- **Code**: MIT, see [LICENSE](LICENSE).
- **The 40 sample cards** (`Assets/Cards/Data/cards.json`: names, texts, stats, effect settings) and the three starter decks: **CC0 1.0** (public domain dedication, https://creativecommons.org/publicdomain/zero/1.0/).
- Fonts, icons and pictures: their own licences, listed in [Credits.md](Credits.md).
