using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;

namespace Mono
{
    /// <summary>
    /// Tallies each player's score on the end screen, one player at a time, counting up.
    /// </summary>
    public class ScoreTallyUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI tallyText;
        [SerializeField] private float delayBeforeTally = 1f;
        [SerializeField] private float secondsPerPlayer = 1.2f;

        private readonly StringBuilder _builder = new();

        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            if (!GameResult.HasResult || GameResult.Players.Count == 0)
            {
                tallyText.text = "No scores were recorded.";
                return;
            }

            tallyText.text = string.Empty;
            StartCoroutine(Tally());
        }

        private IEnumerator Tally()
        {
            yield return new WaitForSeconds(delayBeforeTally);

            var players = GameResult.Players;
            var finishedLines = string.Empty;
            var total = 0;
            var bestScore = -1;
            var bestPlayer = -1;

            foreach (var player in players)
            {
                //Count this player's score up from zero.
                for (var elapsed = 0f; elapsed < secondsPerPlayer; elapsed += Time.deltaTime)
                {
                    var shownScore = Mathf.RoundToInt(player.Score * (elapsed / secondsPerPlayer));
                    tallyText.text = finishedLines + FormatPlayer(player, shownScore);
                    yield return null;
                }

                finishedLines += FormatPlayer(player, player.Score);
                tallyText.text = finishedLines;
                total += player.Score;

                if (player.Score > bestScore)
                {
                    bestScore = player.Score;
                    bestPlayer = player.PlayerIndex;
                }
            }

            yield return new WaitForSeconds(0.5f);

            _builder.Clear();
            _builder.Append(finishedLines);
            _builder.Append('\n');
            if (players.Count > 1)
            {
                _builder.Append("<b>Team total: ").Append(total.ToString("N0")).Append("</b>\n");
                _builder.Append("Top bear: Player ").Append(bestPlayer + 1);
            }
            else
            {
                _builder.Append("<b>Final score: ").Append(total.ToString("N0")).Append("</b>");
            }
            tallyText.text = _builder.ToString();
        }

        private static string FormatPlayer(GameResult.PlayerResult player, int shownScore)
        {
            return $"<b>Player {player.PlayerIndex + 1}</b>   {shownScore:N0} points\n" +
                   $"<size=70%>{Count(player.Kills, "child", "children")} mauled, " +
                   $"{Count(player.BarriersBroken, "barrier", "barriers")} smashed</size>\n";
        }

        private static string Count(int amount, string singular, string plural)
        {
            return $"{amount} {(amount == 1 ? singular : plural)}";
        }
    }
}
