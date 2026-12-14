using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DuelChaos.View
{
    // A short hash of the game-logic sources (the Engine and the runtime View code; not Editor code, not tests). The LAN runs the duel in lockstep on every
    // machine, so two builds with other logic desync even when their cards.json match; the host refuses a client whose identity differs (LanHandshake).
    //   Nobody bumps a number: the hash follows the text. In the Editor it is computed live from the source files. A player build cannot read its sources, so
    //   the build step (BuildIdentityStep) writes the same value to Resources/BuildIdentity.bytes before every build, and the player reads that.
    //   The hashed text is fixed: files sorted by path (ordinal), "path US text RS" for each, text with "\n" for every kind of line ending and no byte order mark.
    public static class BuildIdentity
    {
        public const string ResourceName = "BuildIdentity";
        private const char Field = '\u001f', Record = '\u001e';
        private static string current;

        public static string Current
        {
            get
            {
                if (current != null) return current;
#if UNITY_EDITOR
                return current = FromSources(Application.dataPath);
#else
                var file = Resources.Load<TextAsset>(ResourceName);
                return current = Resolve(file == null ? null : file.text);
#endif
            }
        }

        // path = relative to the Assets folder, with "/".
        public static string Of(IEnumerable<(string path, string text)> files)
        {
            var text = new StringBuilder();
            foreach (var file in files.OrderBy(f => f.path, StringComparer.Ordinal))
                text.Append(file.path).Append(Field).Append(file.text.TrimStart('﻿').Replace("\r\n", "\n").Replace('\r', '\n')).Append(Record);
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
                var hex = new StringBuilder();
                for (int i = 0; i < 8; i++) hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        public static bool IsGameLogic(string pathUnderAssets)
        {
            string path = pathUnderAssets.Replace('\\', '/');
            if (!path.EndsWith(".cs", StringComparison.Ordinal)) return false;
            foreach (string root in new[] { "Scripts/Engine/", "Scripts/View/" })
                if (path.StartsWith(root, StringComparison.Ordinal)) return !path.Substring(root.Length - 1).Contains("/Editor/");
            return false;
        }

        public static string FromSources(string assetsFolder)
        {
            string scripts = Path.Combine(assetsFolder, "Scripts");
            var files = Directory.Exists(scripts) ? Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories) : new string[0];
            return Of(files.Select(f => (path: Path.GetRelativePath(assetsFolder, f).Replace('\\', '/'), text: File.ReadAllText(f))).Where(f => IsGameLogic(f.path)));
        }

        // The text of the build's identity file. A file that is missing or damaged gives an identity that no other build has, so such builds never join each other.
        public static string Resolve(string resourceText)
        {
            string text = resourceText == null ? "" : resourceText.Trim();
            bool good = text.Length == 16 && text.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
            return good ? text : "missing-" + Guid.NewGuid().ToString("N");
        }
    }
}
