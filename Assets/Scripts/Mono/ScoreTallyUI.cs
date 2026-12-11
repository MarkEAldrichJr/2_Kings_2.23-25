using System;
using System.Collections;
using System.Collections.Generic;
using Mono.UI;
using TMPro;
using UnityEngine;

namespace Mono
{
    /// <summary>
    /// The victory screen: a card per player that counts their score up, then stamps a joke award
    /// on each card, then the team total.
    /// </summary>
    public class ScoreTallyUI : MonoBehaviour
    {
        [Tooltip("Copied for every player. Kept inactive.")]
        [SerializeField] private VictoryCard cardTemplate;
        [SerializeField] private TextMeshProUGUI totalText;
        [SerializeField] private float delayBeforeTally = 0.8f;
        [SerializeField] private float secondsPerPlayer = 1.2f;
        [SerializeField] private float secondsPerAward = 0.7f;

        public struct Award
        {
            public string Title;
            public string Line;
        }

        private readonly struct AwardKind
        {
            public readonly string Title;
            public readonly Func<GameResult.PlayerResult, int> Stat;
            public readonly Func<int, string> Line;

            public AwardKind(string title, Func<GameResult.PlayerResult, int> stat, Func<int, string> line)
            {
                Title = title;
                Stat = stat;
                Line = line;
            }
        }

        private static readonly AwardKind[] AwardKinds =
        {
            new("BOTTOMLESS PIT", p => p.DevourKills, n => $"Ate {Children(n)}. Still peckish."),
            new("CHILD CANNON", p => p.ProjectileKills, n => $"Fired {Children(n)} at other children."),
            new("BELLY FLOP CHAMPION", p => p.SlamKills, n => $"Flattened {Children(n)} from a great height."),
            new("CLAWS FOR CONCERN", p => p.SwipeKills, n => $"Swiped {Children(n)} into next week."),
            new("DEMOLITION BEAR", p => p.BarriersBroken, n => $"Reduced {Plural(n, "barrier", "barriers")} to splinters.")
        };

        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            cardTemplate.gameObject.SetActive(false);
            totalText.text = string.Empty;

            if (!GameResult.HasResult || GameResult.Players.Count == 0)
            {
                totalText.text = "No scores were recorded.";
                return;
            }

            StartCoroutine(Tally());
        }

        private IEnumerator Tally()
        {
            var players = GameResult.Players;
            var theme = UITheme.Current;
            var cards = new List<VictoryCard>();

            foreach (var player in players)
            {
                var card = Instantiate(cardTemplate, cardTemplate.transform.parent);
                card.name = $"Card P{player.PlayerIndex + 1}";
                card.header.color = theme.GetPlayerColor(player.PlayerIndex);
                card.playerLabel.text = $"PLAYER {player.PlayerIndex + 1}";
                card.scoreText.text = "0";
                card.statsText.text = string.Empty;
                card.award.gameObject.SetActive(false);
                cards.Add(card);
            }

            yield return new WaitForSeconds(delayBeforeTally);

            //Each card pops in and counts its score up.
            for (var i = 0; i < players.Count; i++)
            {
                var card = cards[i];
                var player = players[i];
                card.gameObject.SetActive(true);

                for (var elapsed = 0f; elapsed < secondsPerPlayer; elapsed += Time.deltaTime)
                {
                    var t = elapsed / secondsPerPlayer;
                    card.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(t * 5f));
                    card.scoreText.text = Mathf.RoundToInt(player.Score * t).ToString("N0");
                    yield return null;
                }

                card.transform.localScale = Vector3.one;
                card.scoreText.text = player.Score.ToString("N0");
                card.statsText.text = FormatStats(player);
            }

            //Then the awards are stamped on, one card at a time.
            var awards = PickAwards(players);
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                card.awardTitle.text = awards[i].Title;
                card.awardLine.text = awards[i].Line;
                card.award.gameObject.SetActive(true);

                for (var elapsed = 0f; elapsed < 0.25f; elapsed += Time.deltaTime)
                {
                    var t = elapsed / 0.25f;
                    card.award.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, t * t);
                    card.award.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-18f, -4f, t));
                    yield return null;
                }
                card.award.localScale = Vector3.one;
                card.award.localRotation = Quaternion.Euler(0f, 0f, -4f);

                yield return new WaitForSeconds(secondsPerAward);
            }

            var total = 0;
            foreach (var player in players) total += player.Score;
            totalText.text = players.Count > 1
                ? $"TEAM TOTAL  {theme.Highlight(total.ToString("N0"))}"
                : $"FINAL SCORE  {theme.Highlight(total.ToString("N0"))}";
        }

        private static string FormatStats(GameResult.PlayerResult player)
        {
            return $"{Children(player.Kills)} mauled\n" +
                   $"{Plural(player.BarriersBroken, "barrier", "barriers")} smashed\n" +
                   $"<size=80%><color=#CCB899>{player.SwipeKills} swiped  ·  {player.SlamKills} slammed\n" +
                   $"{player.DevourKills} eaten  ·  {player.ProjectileKills} fired</color></size>";
        }

        /// <summary>
        /// One award per player. With more than one player the top scorer is Top Bear. Everyone
        /// else gets the award for what they did most of, compared with the other bears, preferring
        /// awards nobody has yet. Bears that did nothing get a consolation prize.
        /// </summary>
        public static Award[] PickAwards(IReadOnlyList<GameResult.PlayerResult> players)
        {
            var awards = new Award[players.Count];
            var hasAward = new bool[players.Count];
            var given = new HashSet<string>();

            if (players.Count > 1)
            {
                var best = 0;
                for (var i = 1; i < players.Count; i++)
                    if (players[i].Score > players[best].Score) best = i;

                if (players[best].Score > 0)
                {
                    awards[best] = new Award { Title = "TOP BEAR", Line = "Most points. Elisha's favorite. Allegedly." };
                    hasAward[best] = true;
                }
            }

            for (var i = 0; i < players.Count; i++)
            {
                if (hasAward[i]) continue;

                var bestKind = -1;
                var bestValue = 0f;
                for (var k = 0; k < AwardKinds.Length; k++)
                {
                    var stat = AwardKinds[k].Stat(players[i]);
                    if (stat <= 0) continue;

                    var everyone = 0;
                    foreach (var player in players) everyone += AwardKinds[k].Stat(player);

                    //Share of what every bear did of this, then sheer count to break ties.
                    var value = (float)stat / everyone + stat * 0.0001f;
                    if (given.Contains(AwardKinds[k].Title)) value -= 1f;
                    if (bestKind >= 0 && value <= bestValue) continue;

                    bestKind = k;
                    bestValue = value;
                }

                if (bestKind >= 0)
                {
                    var kind = AwardKinds[bestKind];
                    awards[i] = new Award { Title = kind.Title, Line = kind.Line(kind.Stat(players[i])) };
                    given.Add(kind.Title);
                }
                else
                {
                    awards[i] = players[i].Kills == 0
                        ? new Award { Title = "CONSCIENTIOUS OBJECTOR", Line = "Mauled nobody. The boys send their thanks." }
                        : new Award { Title = "PARTICIPATION BEAR", Line = "Was there. Technically." };
                }
            }

            return awards;
        }

        private static string Children(int amount) => Plural(amount, "child", "children");

        private static string Plural(int amount, string singular, string plural) =>
            $"{amount:N0} {(amount == 1 ? singular : plural)}";
    }
}
