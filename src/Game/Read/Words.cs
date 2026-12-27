using System;
using System.Collections.Generic;
using Wiz;
using Wiz.Utility;

namespace AccessMod
{
    /// <summary>The game's own names for the pictures it puts inside text.</summary>
    internal static class Words
    {
        private static Dictionary<string, Func<string>> _names;

        public static string ForIcon(string sprite)
        {
            try
            {
                if (_names == null) _names = Collect();
                if (!_names.TryGetValue(sprite.ToLowerInvariant(), out var name)) return null;
                var word = name();
                return string.IsNullOrEmpty(word) ? null : word;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("[words] no name for " + sprite + ": " + e);
                return null;
            }
        }

        /// <summary>Names are read each time, so a change of language takes effect.</summary>
        private static Dictionary<string, Func<string>> Collect()
        {
            var names = new Dictionary<string, Func<string>>();
            foreach (var entry in Entries.LoadAll(alsoLoadExcluded: true))
            {
                if (!(entry is IFeatureEntry feature)) continue;
                names[((Entry)feature).name.ToLowerInvariant()] = () => feature.NameLoc.Get();
            }
            foreach (var feature in AbstractDataTable<FeaturesTable>.I.featureDefinitions)
            {
                if (string.IsNullOrEmpty(feature.key)) continue;
                var title = feature.titleLoc;
                names[feature.key.ToLowerInvariant()] = () => title.Get();
            }
            // "Artifact" and "Artifacts" share one picture. The word with the picture's own name is the one it stands for.
            foreach (var feature in AbstractDataTable<FeaturesTable>.I.featureDefinitions)
            {
                if (string.IsNullOrEmpty(feature.key) || string.IsNullOrEmpty(feature.tmpSpriteName)) continue;
                var title = feature.titleLoc;
                var sprite = feature.tmpSpriteName.ToLowerInvariant();
                if (!names.ContainsKey(sprite)) names[sprite] = () => title.Get();
            }
            Plugin.Log.LogInfo("[words] " + names.Count + " picture names");
            return names;
        }
    }
}
