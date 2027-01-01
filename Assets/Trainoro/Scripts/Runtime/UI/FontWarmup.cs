using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// KI-225: the fonts draw a letter into their texture the first time it is shown, and read its spacing from the font file.
    /// Thirteen new letters stopped the League page for 0.4 s on the phone. So all letters of the game are made once
    /// while the game loads.
    /// </summary>
    public static class FontWarmup
    {
        /// <summary>Most used first, so that they share one texture.</summary>
        public const string Letters = "etaoinsrhldcumpgfybwvkxjqzETAOINSRHLDCUMPGFYBWVKXJQZ0123456789 .,$%+-/:!?()'\"·×–—…→äöüÄÖÜß•" +
                                      "&#*;<=>@[\\]^_`{|}~°±²½áçé÷ΔΣ“„‹−";
        /// <summary>Not in Noto Sans: they come from the fallback font.</summary>
        public const string Signs = "●▲▼■✓↔≈≤≥⌂";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Make()
        {
            var regular = TMP_Settings.defaultFontAsset;
            if (regular == null) return;
            float t = Time.realtimeSinceStartup;
            foreach (var font in new[] { regular, regular.fontWeightTable[7].regularTypeface })
            {
                if (font == null) continue;
                font.TryAddCharacters(Letters, true); // all in one call: each call reads the whole spacing table again
                foreach (char c in Signs) font.HasCharacter(c, true, true);
            }
            if (Debug.isDebugBuild) Debug.Log($"[DevStats] letters made in {(Time.realtimeSinceStartup - t) * 1000f:0} ms");
        }
    }
}
