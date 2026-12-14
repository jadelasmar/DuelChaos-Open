using System;
using System.Text;
using UnityEngine;

namespace DuelChaos.View
{
    // The room code as the player types it, and the two things a host does with it: copy it, share the invitation.
    public static class OnlineShare
    {
        private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // the relay's alphabet: no I, O, 0, 1

        public static string Invitation(string code) => $"Join my {GameInfo.Name} room: {code}";

        // What a join field should hold after the player typed or pasted `text`: upper case, only the relay's letters, at most 5. A pasted invitation
        // ("Join my DuelChaos room: K7QPM") gives the code in it, not the first letters of the sentence.
        public static string CleanCode(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.ToUpperInvariant();
            foreach (string word in text.Split(new[] { ' ', '\t', '\r', '\n', ':', ',', '.', '!', '"' }, StringSplitOptions.RemoveEmptyEntries))
                if (word.Length == 5 && IsCode(word) && text.Trim().Length > 5) return word;
            var clean = new StringBuilder();
            foreach (char c in text)
                if (Letters.IndexOf(c) >= 0 && clean.Length < 5) clean.Append(c);
            return clean.ToString();
        }

        private static bool IsCode(string word)
        {
            foreach (char c in word) if (Letters.IndexOf(c) < 0) return false;
            return true;
        }

        // The clipboard (it works on Android too).
        public static void Copy(string text) => GUIUtility.systemCopyBuffer = text;

        // Share: the phone's share sheet where there is one, otherwise the invitation goes to the clipboard. True = the share sheet opened.
        public static bool Share(string code)
        {
            string text = Invitation(code);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var chooser = new AndroidJavaClass("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                    using (var pick = chooser.CallStatic<AndroidJavaObject>("createChooser", intent, "Share the room"))
                        activity.Call("startActivity", pick);
                    return true;
                }
            }
            catch (Exception) { /* no share sheet: the clipboard below */ }
#endif
            Copy(text);
            return false;
        }
    }
}
