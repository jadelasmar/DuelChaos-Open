using System.Collections.Generic;
using System.IO;
using System.Linq;
using DuelChaos.Engine;

namespace DuelChaos.Tests.Support
{
    // The cards the game ships (Assets/Cards/Data/cards.json), for the engine tests: with dotnet test and in the Unity test runner.
    public static class SampleCards
    {
        private static CardData[] all;

        public static CardData[] All => all ?? (all = Parse(File.ReadAllText(PathOfFile())));

        public static CardData Data(string code) => All.Single(card => card.image_code == code);

        public static Card Make(string code) => CardBuilder.FromData(Data(code));

        public static IEnumerable<string> Codes => All.Select(card => card.image_code);

        private static string PathOfFile()
        {
            for (var folder = new DirectoryInfo(Directory.GetCurrentDirectory()); folder != null; folder = folder.Parent)
            {
                string path = Path.Combine(folder.FullName, "Assets", "Cards", "Data", "cards.json");
                if (File.Exists(path)) return path;
            }
            throw new FileNotFoundException("Assets/Cards/Data/cards.json was not found above the test folder.");
        }

        private static CardData[] Parse(string json)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<CardFile>(json).cards;
#else
            return System.Text.Json.JsonSerializer.Deserialize<CardFile>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).cards;
#endif
        }
    }
}
