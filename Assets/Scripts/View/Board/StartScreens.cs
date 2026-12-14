using System;
using UnityEngine;

namespace DuelChaos.View
{
    public enum StartScreen { None, ModePicker, LanMenu, Settings, DeckBuilder, Replays }

    // Which start screen is on display, so a reload of the scene for a new screen shape (DuelController.FollowScreenSize) can open the same one again
    // instead of the mode picker. Back in a LAN or online room asks for the Play page the same way (LanLobbyView.BackToPlayPage). Every other reload (a finished
    // duel, Leave in a room) goes back to the mode picker.
    public static class StartScreens
    {
        public static StartScreen Open;   // set by the constructor of each start screen, None once a duel begins
        private static StartScreen resume;
        public static string PoolDeckId;   // the deck the builder has open (and had last), so a reload for a new screen shape opens the same one
        public static readonly System.Collections.Generic.List<string> DeckNotices = new System.Collections.Generic.List<string>();   // deck files the store could not read: shown in the builder until dismissed, kept over a reload for a new shape
        private static string selectedRow, resumeRow;   // the row selected on the mode picker, and the one a reload keeps

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Open = resume = StartScreen.None; selectedRow = resumeRow = PoolDeckId = null; DeckNotices.Clear(); }

        // Called just before the scene is reloaded for a new shape.
        public static void RememberForReload() { resume = Open; resumeRow = selectedRow; }

        // The mode picker reports its selection here.
        public static void SelectRow(string id) => selectedRow = id;

        // A screen opened from a row goes back to the mode picker on that row.
        public static void KeepSelectedRow() => resumeRow = selectedRow;

        // The screen to reopen after a reload, once.
        public static StartScreen TakeResume()
        {
            var which = resume;
            resume = StartScreen.None;
            return which;
        }

        // The row that was selected on the start screen when the scene was reloaded for a new shape, once (null = none).
        public static string TakeResumeRow()
        {
            var id = resumeRow;
            resumeRow = null;
            return id;
        }

        public static void Show(StartScreen which, RectTransform screen, Action<DuelMode> chosen)
        {
            switch (which)
            {
                case StartScreen.Settings: new ModePicker(screen, chosen).OpenSettings(); break;
                case StartScreen.LanMenu: new LanLobbyView(screen, chosen); break;
                case StartScreen.DeckBuilder: new DeckBuilderView(screen, chosen, PoolDeckId); break;
                case StartScreen.Replays: new ReplaysView(screen, chosen); break;
                default: new ModePicker(screen, chosen); break;
            }
        }

    }
}
