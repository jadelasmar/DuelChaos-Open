# Credits

Everything that ships in this repository and is not plain code. The code is MIT ([LICENSE](LICENSE)); the 40 sample cards are CC0 ([README.md](README.md)).

## Made for this project

- **UI art drawn by script**: the level mark `Assets/Art/UI/CardFrames/LevelPip.png` and the Quick-Play and Counter marks `Assets/Art/UI/Icons/Icon_Quick.png`, `Icon_Counter.png` are drawn by `Tools/make_card_icons.py`. MIT.
- **Card frames, art brackets, card backs and zone tiles** (`Assets/Art/UI/CardFrames/Frame_*.png`, `ArtBrackets_*.png`, `CardBacks`, `Board`): designed by the author; generation method not recorded. No script that produces them is kept in this repository. MIT.
- **Card icons** (attributes, monster types, Spell and Trap kinds; `Assets/Cards/Icons`, `Assets/Art/UI/Icons/Icon_Quick.png`, `Icon_Counter.png`; the level mark `Assets/Cards/Icons/LevelOrb.png`) and the **placeholder art** of cards without a picture (`Assets/Cards/Placeholders`): original glyphs drawn by `Tools/make_card_icons.py`. MIT.
- **Sounds**: none ship. Every sound event of the game is silent.

## Fonts

- **Barlow** (Regular, Medium, SemiBold, Bold), copyright 2017 The Barlow Project Authors (https://github.com/jpt/barlow). SIL Open Font License 1.1, text in `Assets/Fonts/OFL-Barlow.txt`.
- **Big Shoulders** (Bold, ExtraBold), copyright 2019 The Big Shoulders Project Authors (https://github.com/xotypeco/big_shoulders). SIL Open Font License 1.1, text in `Assets/Fonts/OFL-BigShoulders.txt`.
- **Liberation Sans** (the TextMesh Pro fallback font that Unity adds), copyright Google Corporation and Red Hat, Inc. SIL Open Font License 1.1, text in `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt`.

## Icons

The white line icons of the buttons (`Assets/Art/UI/Icons`: Back, Check, Chevron, Close, Copy, Dot, Filter, Minus, Paste, Plus, Search, Sort, Trash, Undo) are rendered from **Lucide** (https://lucide.dev). Back, Check, Chevron, Close, Minus, Plus, Search and Trash come from Lucide icons that are derived from **Feather**.

```
ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
```

```
The MIT License (MIT) (for the icons derived from Feather)

Copyright (c) 2013-present Cole Bemis

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Packages

- **PrimeTween** 1.5.1 (free version) by Kyrylo Kuzyk (https://github.com/KyryloKuzyk/PrimeTween), installed from the npm registry through `Packages/manifest.json`. Its licence allows free and commercial games in binary form; it does not allow redistributing the PrimeTween source, so this repository holds only the manifest line.
- Unity packages (Universal Render Pipeline, Input System, uGUI, TextMesh Pro, Test Framework): Unity Companion License, installed by Unity from `Packages/manifest.json`.
