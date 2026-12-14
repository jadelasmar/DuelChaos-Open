# UI art

Origins and licences are in `Credits.md`, and this file says the same: the level mark and the Quick-Play and Counter marks are drawn by `Tools/make_card_icons.py` (MIT); the line icons are Lucide (ISC); the card frames, art brackets, card backs and zone tiles are designed by the author; generation method not recorded (MIT). PNGs are transparent and rendered at 2x (a 300 x 436 card is 600 x 872 px). Import settings come from `CardImportSettings`.

## CardFrames/
`Frame_*` and `ArtBrackets_*`: designed by the author; generation method not recorded. `LevelPip.png`: drawn by `Tools/make_card_icons.py`.
- `Frame_<Type>.png`: the empty frame for Normal, Effect, Fusion, Ritual, Token, Spell and Trap. Only the rim, a see-through top bar and a solid bottom bar; the middle is transparent and the card art lies under the frame. The rects in `ui-layout.json` match the parts.
- `ArtBrackets_<Type>.png`: corner brackets over the card art, same rect as `art` in `ui-layout.json`.
- `LevelPip.png`: one level mark (drawn by `Tools/make_card_icons.py`); the card viewer repeats it along the level row.

Layer order on a card (bottom to top): art, frame, brackets, level marks, texts.

## Icons/
256 px transparent PNGs.
- `Icon_Quick`, `Icon_Counter`: the Quick-Play and Counter marks of the card viewer (`Tools/make_card_icons.py`).
- White line icons that a button tints: Back, Check, Chevron, Close, Copy, Dot, Filter, Minus, Paste, Plus, Search, Sort, Trash, Undo (Lucide, see `Credits.md`).

## CardBacks/
Designed by the author; generation method not recorded.
Seven backs: SteelRings (default), EmberSun, FrostLattice, VoidEye, VerdantChevron, RoyalCrest, CrimsonPulse.
- `Back_<Name>.png`: the full back.
- `Back_<Name>_NoCore.png` + `Back_<Name>_Core.png`: the same back split so the centre gem can pulse on its own (Core is 96 x 96 at 1x, centred at (150, 218) on the card). The idle effect is a shader over the back, not baked in.

## Board/
`Slot_Selectable.png` and `Zone_*`: designed by the author; generation method not recorded.
- `Slot_Selectable.png`: the glow of a zone you can pick.
- `Zone_<Kind>.png` (Monster, SpellTrap, Field, Grave, Deck, Fusion, Banished): empty-zone tiles with an engraved symbol, 174 x 242 at 1x with 12 px of transparent padding.
- No board background picture: the backdrop is made in code (`BackdropView`).

## ui-layout.json
Rects of every frame part at 1x, origin top-left of the card (namePlate, nameText, gem, level, artWindow, art, textBox, typeLine, body, serial, statPlate) and each type's palette. Unity UI anchors are bottom-left: `y_unity = 436 - y - h`.
