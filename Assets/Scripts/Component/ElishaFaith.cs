using Unity.Entities;

namespace Component
{
    /// <summary>
    /// Elisha's faith. The rates are percentages of FaithMax per second; set them on FaithAuthoring.
    /// </summary>
    public struct ElishaFaith : IComponentData
    {
        public float FaithMax;
        public float CurrentFaith;
        public float RegenPercentPerSecond;
        public float HighFaithRegenPercentPerSecond;
        /// <summary>Fraction of FaithMax (0 to 1) above which the high regen rate applies.</summary>
        public float HighFaithThreshold;
        public float DrainPercentPerChild;
        public float MaxDrainPercentPerSecond;
        /// <summary>Seconds since a child last mocked him. Drives his fear pose and stopping.</summary>
        public float TimeSinceLastDamage;
    }
}
