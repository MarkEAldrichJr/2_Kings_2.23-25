using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mono.UI
{
    /// <summary>
    /// One player's card on the victory screen. ScoreTallyUI copies a template card per player and fills it in.
    /// </summary>
    public class VictoryCard : MonoBehaviour
    {
        [Tooltip("Tinted with the player's color.")]
        public Image header;
        public TextMeshProUGUI playerLabel;
        public TextMeshProUGUI scoreText;
        public TextMeshProUGUI statsText;
        [Tooltip("Stamped onto the card once every score has been counted.")]
        public RectTransform award;
        public TextMeshProUGUI awardTitle;
        public TextMeshProUGUI awardLine;
    }
}
