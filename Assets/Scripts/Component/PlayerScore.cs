using Unity.Entities;

namespace Component
{
    /// <summary>
    /// Lives on each bear. Tallied at the city gate.
    /// </summary>
    public struct PlayerScore : IComponentData
    {
        public int PlayerIndex;
        public int Score;
        public int Kills;
        public int BarriersBroken;

        //Kills by attack, for the victory screen's awards.
        public int SwipeKills;
        public int SlamKills;
        public int DevourKills;
        public int ProjectileKills;
    }

    public static class ScoreValues
    {
        public const int SwipeKill = 100;
        public const int SlamKill = 150;
        public const int DevourKill = 200;
        public const int ProjectileKill = 250;
        public const int BarrierBroken = 300;
    }
}
