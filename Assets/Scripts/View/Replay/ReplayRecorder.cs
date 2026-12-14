using System;
using DuelChaos.Engine;

namespace DuelChaos.View
{
    // Records the duel of a LAN or online game as a ReplayLog: the setup at the start (the decks, the names, the seed), every command the machine runs (DuelSync hands
    // them over, refused ones too), and, when the duel ends, who won and how. The file is saved then. One recorder for one duel; it lives only as long as the duel.
    public sealed class ReplayRecorder
    {
        private readonly ReplayLog log;
        private bool saved;

        public ReplayLog Log => log;

        public ReplayRecorder(DuelMode mode, DuelSetup setup, int seed)
        {
            log = new ReplayLog
            {
                Build = BuildIdentity.Current,
                Catalog = CatalogFingerprint.Current,
                RecordedAt = DateTime.UtcNow.ToString("o"),
                Tag = mode == DuelMode.Tag,
                PhaseWindows = DuelController.PhaseWindowsEnabled,
                Seed = seed,
                LifePoints = mode == DuelMode.Tag ? DuelController.StartingLifePointsTag : DuelController.StartingLifePoints,
                MinDeckSize = DuelEngine.MinDeckSize,
            };
            foreach (var deck in setup.Seats)
                log.Seats.Add(new ReplaySeat { Name = deck.Player != "" ? deck.Player : deck.Name, Main = new System.Collections.Generic.List<string>(deck.Main), Extra = new System.Collections.Generic.List<string>(deck.Extra) });
        }

        public void Add(DuelCommand command)
        {
            if (!saved) log.Commands.Add(command);
        }

        // The duel is over: the result goes into the log and the file is written (once).
        public string Finish(DuelEngine engine)
        {
            if (saved) return "";
            saved = true;
            log.Finish(engine);
            return ReplayStore.Save(log);
        }
    }
}
