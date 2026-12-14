using UnityEngine;

namespace DuelChaos.View
{
    // Decides which music plays when (the rules from Jad):
    //   duel -> one of duel_1, duel_2, duel_3 (random) | life points clearly high or low -> duel_advantage / duel_disadvantage
    //   win / lose -> duel_win / duel_lose (played once)
    // There is no "Match Theme": a duel track is used instead.
    public static class MusicDirector
    {
        public enum Mood { Normal, Advantage, Disadvantage }

        // Advantage = your LP is at least this many times the opponent's (Disadvantage = the other way round).
        // It switches back to Normal only when the gap closes to ReturnRatio, so the music does not flip at the border.
        public const float EnterRatio = 1.5f, ReturnRatio = 1.25f;

        private static readonly string[] DuelTracks = { AudioEvents.Duel1, AudioEvents.Duel2, AudioEvents.Duel3 };
        private static string duelTrack = AudioEvents.Duel1;
        private static Mood mood = Mood.Normal;
        private static bool inDuel;

        // The mood for these life points, given the current one (pure maths, tested without any sound).
        public static Mood MoodFor(int mine, int theirs, Mood current)
        {
            if (mine >= theirs * EnterRatio && mine > theirs) return Mood.Advantage;
            if (theirs >= mine * EnterRatio && theirs > mine) return Mood.Disadvantage;
            if (current == Mood.Advantage && mine >= theirs * ReturnRatio) return Mood.Advantage;
            if (current == Mood.Disadvantage && theirs >= mine * ReturnRatio) return Mood.Disadvantage;
            return Mood.Normal;
        }

        // A duel begins: pick one of the three duel tracks at random.
        public static void StartDuel()
        {
            inDuel = true;
            mood = Mood.Normal;
            duelTrack = DuelTracks[Random.Range(0, DuelTracks.Length)];
            AudioLibrary.PlayMusic(duelTrack);
        }

        // Life points changed (or a turn changed): switch to the advantage / disadvantage music (or back to the duel track) if the mood
        // changed. "mine" is TEAM 1's life points, whoever is looking at the screen (hot-seat players swap places every turn).
        public static void UpdateLife(int mine, int theirs)
        {
            if (!inDuel) return;
            var next = MoodFor(mine, theirs, mood);
            if (next == mood) return;
            mood = next;
            AudioLibrary.PlayMusic(CurrentTrack());
        }

        // The duel is over. localWon = the local player won (hot-seat: always true, someone won, so the winner's jingle plays).
        public static void EndDuel(bool won)
        {
            inDuel = false;
            AudioLibrary.PlayMusic(won ? AudioEvents.DuelWin : AudioEvents.DuelLose, loop: false);
        }

        public static string CurrentTrack() =>
            mood == Mood.Advantage ? AudioEvents.DuelAdvantage : mood == Mood.Disadvantage ? AudioEvents.DuelDisadvantage : duelTrack;
    }
}
