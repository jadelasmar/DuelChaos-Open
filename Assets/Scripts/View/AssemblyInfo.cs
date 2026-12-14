using System.Runtime.CompilerServices;

// The EditMode tests of the screen read the internal helpers of the board (the card menu, the hover texts).
[assembly: InternalsVisibleTo("DuelChaos.View.EditModeTests")]
[assembly: InternalsVisibleTo("DuelChaos.View.PlayModeTests")]
