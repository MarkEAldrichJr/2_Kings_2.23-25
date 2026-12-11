using TMPro;
using UnityEngine;

namespace Mono.UI
{
    /// <summary>
    /// The fonts, colors and sprites every screen shares. One asset, Resources/UI Theme, so
    /// runtime-made UI and the editor builders pick up the same look.
    /// </summary>
    [CreateAssetMenu(menuName = "2 Kings/UI Theme", fileName = "UI Theme")]
    public class UITheme : ScriptableObject
    {
        private const string ResourcePath = "UI Theme";
        private static UITheme _current;

        [Header("Fonts")]
        [Tooltip("Titles, numbers and pop-ups. Loud and slapstick.")]
        public TMP_FontAsset titleFont;
        [Tooltip("Everything that has to be read quickly: prompts, labels, lists.")]
        public TMP_FontAsset bodyFont;

        [Header("Colors")]
        public Color gold = new(0.98f, 0.80f, 0.25f);
        public Color goldDark = new(0.62f, 0.42f, 0.10f);
        public Color brown = new(0.36f, 0.22f, 0.11f);
        [Tooltip("Backing for panels and for text over the 3D world.")]
        public Color panel = new(0.13f, 0.08f, 0.05f, 0.82f);
        public Color panelEdge = new(0.62f, 0.42f, 0.10f, 0.9f);
        public Color text = new(1f, 0.95f, 0.84f);
        public Color mutedText = new(0.80f, 0.72f, 0.60f);
        public Color danger = new(0.90f, 0.22f, 0.16f);
        public Color shadow = new(0f, 0f, 0f, 0.55f);

        [Tooltip("One color per player, used for that player's score, pop-ups and victory card.")]
        public Color[] playerColors =
        {
            new(1f, 0.58f, 0.16f),
            new(0.30f, 0.72f, 1f),
            new(1f, 0.42f, 0.62f),
            new(0.48f, 0.86f, 0.34f)
        };

        [Header("Sprites")]
        [Tooltip("A rounded, nine-sliced rectangle for panels and bars.")]
        public Sprite panelSprite;
        [Tooltip("A filled circle.")]
        public Sprite circleSprite;
        [Tooltip("A circle outline, for radial timers.")]
        public Sprite ringSprite;
        [Tooltip("Dark at the edges, clear in the middle. Used for the low-faith warning.")]
        public Sprite vignetteSprite;

        public static UITheme Current
        {
            get
            {
                if (!_current) _current = Resources.Load<UITheme>(ResourcePath);
                if (!_current) _current = CreateInstance<UITheme>();
                return _current;
            }
        }

        public Color GetPlayerColor(int playerIndex)
        {
            if (playerColors == null || playerColors.Length == 0) return gold;
            return playerColors[Mathf.Abs(playerIndex) % playerColors.Length];
        }

        /// <summary>
        /// Rich text that colors a word in the theme's gold, for emphasis inside body text.
        /// </summary>
        public string Highlight(string word) => $"<color=#{ColorUtility.ToHtmlStringRGB(gold)}>{word}</color>";
    }
}
