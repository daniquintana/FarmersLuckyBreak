using System.Collections.Generic;

namespace FarmersLuckyBreak
{
    /// <summary>
    /// Settings saved in config.json. Everything is on by default.
    /// A checkbox only ALLOWS a boost: it still runs only while its quest is active.
    /// </summary>
    public sealed class ModConfig
    {
        /// <summary>Master switch. Off means no boost and no pop-up at all.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Corner pop-ups on or off.</summary>
        public bool ShowPopups { get; set; } = true;

        /// <summary>
        /// Write counts of what the boosts do to stats.json in the mod folder (testing only, no personal data).
        /// On in this beta. Set to false for the final release.
        /// </summary>
        public bool LogStats { get; set; } = false;

        /// <summary>One checkbox per boost kind.</summary>
        public Dictionary<BoostKind, bool> Boosts { get; set; } = new();

        public ModConfig()
        {
            this.FillMissing();
        }

        /// <summary>Make sure every boost kind has a checkbox value (true when missing).</summary>
        public void FillMissing()
        {
            this.Boosts ??= new Dictionary<BoostKind, bool>();
            foreach (BoostKind kind in BoostInfo.All)
            {
                if (!this.Boosts.ContainsKey(kind))
                    this.Boosts[kind] = true;
            }
        }

        public bool IsAllowed(BoostKind kind)
        {
            return this.Enabled && (!this.Boosts.TryGetValue(kind, out bool on) || on);
        }

        public bool GetBoost(BoostKind kind)
        {
            return !this.Boosts.TryGetValue(kind, out bool on) || on;
        }

        public void SetBoost(BoostKind kind, bool value)
        {
            this.Boosts[kind] = value;
        }

        public void Reset()
        {
            this.Enabled = true;
            this.ShowPopups = true;
            this.Boosts = new Dictionary<BoostKind, bool>();
            this.FillMissing();
        }
    }
}
