# Project status

## State

- No sign-in and no server. The app starts at the main menu: PLAY (LAN; Online needs a relay address and key the player enters in Online settings), DECK BUILDER, REPLAYS, SETTINGS, and the CARD LAB 1V1 / 2V2 entries.
- Decks are local files (`<persistent data>/Decks`). Every launch copies a starter deck (Ground, Sky, Tide: `Assets/Resources/StarterDecks/*.json`) there when no deck with its id is in the folder, so a deleted starter deck comes back; the deck builder offers the whole 40-card pool. A 2v2 table seats four players; two may play the same deck.
- The Card Lab is in every build. A release build shows a LAB button on your life plate (CLEAR, DRAW 5); a development build shows DEV (STYLE, DEBUG, CLEAR, DRAW 5). The DEBUG panel, the Board Style tuner and the measuring tools stay development-only.
- Card icons (attributes, monster types, spell and trap kinds, level) are original glyphs drawn by `Tools/make_card_icons.py`.
- No sounds ship: every sound event is silent, quietly (`PublicGameTests`).
- The 40 cards have no pictures yet: the art window shows a plain generated placeholder in the card's attribute colour with its attribute or Spell / Trap icon (`Assets/Cards/Placeholders`, drawn by `Tools/make_card_icons.py`), the same in the deck builder, the card viewer and on the board. A picture in `Assets/Cards/Art/<code>.jpg` replaces it.
- Tests: engine tests (`dotnet test` in `Tools/EngineTests`) and the EditMode and PlayMode suites. Tested by hand: a Windows build, an Android Dev APK on a phone, LAN play, and online play through a self-hosted relay.
- Online play needs a relay server you host yourself. The relay code is not part of this repository and will not be added (the project is finished and no longer worked on). The seven tests that need a real relay (`RealRelayTests`, `RelaySpikeTests`) are Explicit and say why.
- Build check: `DuelChaos > Build > Windows Dev`, then run the exe with `-smoketest`; the log says `SMOKETEST OK`.

## Known issues

- **A hand shown by a card is not mirrored to other machines yet; the full-information lockstep path is unaffected.** The `RevealHand` trait makes a hand visible on the machine that runs the engine, but no event tells the other machines of a filtered online duel, so their copy keeps the hand hidden. Duels where every machine runs the engine (the full-information lockstep path) show the hand correctly. Test: `MirrorTests.A_mirror_learns_a_hand_that_a_card_shows` (ignored until the hand-shown event exists).

## Known limits

- The player builds (not the Editor) show six old compiler warnings: obsolete `FindObjectsByType` calls in the development-only measuring code (`MenuTiming`, `PerfRun`) and one unreachable line in a release build (`DuelController.Start`).

Rule code that no card of the 40 uses yet. It stays because it is generic, but nothing in the sample set exercises it in play:

- **`CardDeclared` message**: the log line and the mirror carry it, but the rule behind it (a card names another card that then cannot be played) was removed; no card declares a name.
- **LastingRule modes `graveyardToBanished` and `payPerAttack`**: cards sent to the Graveyard are banished instead; each attack costs Life Points. Covered by block tests, used by no card.
