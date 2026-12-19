using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace FarmersLuckyBreak
{
    /// <summary>One day on which at least one boost was active.</summary>
    public sealed class DayEntry
    {
        public int Year { get; set; }
        public string Season { get; set; } = "";
        public int Day { get; set; }
        public List<string> Boosts { get; set; } = new();
        public List<string> Quests { get; set; } = new();
    }

    /// <summary>What is saved in stats.json.</summary>
    public sealed class StatsData
    {
        public string ModVersion { get; set; } = "";
        public Dictionary<string, int> Counters { get; set; } = new();
        public List<DayEntry> Days { get; set; } = new();
    }

    /// <summary>
    /// Counts what the boosts do and saves it to stats.json in the mod folder.
    /// It holds only counts and in-game dates, nothing personal. Turn it off with LogStats in config.json.
    /// </summary>
    internal static class Stats
    {
        private static IModHelper? helper;
        private static ModConfig? config;
        private static StatsData data = new();
        private static bool dirty;

        public static bool Enabled => helper != null && config != null && config.LogStats;

        public static void Init(IModHelper modHelper, ModConfig modConfig, string version)
        {
            helper = modHelper;
            config = modConfig;

            data = modHelper.Data.ReadJsonFile<StatsData>("stats.json") ?? new StatsData();
            data.Counters ??= new Dictionary<string, int>();
            data.Days ??= new List<DayEntry>();
            data.ModVersion = version;
        }

        public static void Add(string key, int amount = 1)
        {
            if (!Enabled)
                return;

            data.Counters.TryGetValue(key, out int current);
            data.Counters[key] = current + amount;
            dirty = true;
        }

        /// <summary>Record the boosts that are active today. Days with no boost are not recorded.</summary>
        public static void LogDay(IEnumerable<BoostKind> boosts, IEnumerable<string> quests)
        {
            if (!Enabled)
                return;

            List<string> boostNames = boosts.Select(b => b.ToString()).ToList();
            if (boostNames.Count == 0)
                return;

            DayEntry? last = data.Days.LastOrDefault();
            if (last != null && last.Year == Game1.year && last.Season == Game1.currentSeason && last.Day == Game1.dayOfMonth)
                return; // same day loaded again

            data.Days.Add(new DayEntry
            {
                Year = Game1.year,
                Season = Game1.currentSeason,
                Day = Game1.dayOfMonth,
                Boosts = boostNames,
                Quests = quests.ToList()
            });

            foreach (string name in boostNames)
                Add("days_active." + name);

            dirty = true;
        }

        public static void Save()
        {
            if (!Enabled || !dirty)
                return;

            helper!.Data.WriteJsonFile("stats.json", data);
            dirty = false;
        }
    }
}
