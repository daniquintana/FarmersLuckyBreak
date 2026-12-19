using System;
using System.Collections.Generic;
using System.Globalization;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.GarbageCans;
using StardewValley.GameData.Locations;

namespace FarmersLuckyBreak
{
    /// <summary>
    /// Boosts that are one number in the game's data (forage chance, garbage cans, monster drops,
    /// crop harvest, artifact spots). The data is edited only while the quest is active and is
    /// reloaded whenever the set of active quests changes.
    /// </summary>
    internal sealed class DataEdits
    {
        private const double MaxChance = 0.95; // never 100%

        private static readonly string[] EditedAssets =
        {
            "Data/Locations",
            "Data/GarbageCans",
            "Data/Monsters",
            "Data/Crops"
        };

        private readonly QuestTracker tracker;

        public DataEdits(IModHelper helper, QuestTracker tracker)
        {
            this.tracker = tracker;

            helper.Events.Content.AssetRequested += this.OnAssetRequested;
            tracker.Changed += () =>
            {
                foreach (string asset in EditedAssets)
                    helper.GameContent.InvalidateCache(asset);
            };
        }

        private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
        {
            if (e.NameWithoutLocale.IsEquivalentTo("Data/Locations"))
                e.Edit(this.EditLocations, AssetEditPriority.Late);
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/GarbageCans"))
                e.Edit(this.EditGarbageCans, AssetEditPriority.Late);
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/Monsters"))
                e.Edit(this.EditMonsters, AssetEditPriority.Late);
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/Crops"))
                e.Edit(this.EditCrops, AssetEditPriority.Late);
        }

        // ---------- Data/Locations: forage chances and Gunther's artifact spots ----------

        private void EditLocations(IAssetData asset)
        {
            var locations = asset.AsDictionary<string, LocationData>().Data;

            Dictionary<string, double> forage = this.tracker.ResolveBonus(new[] { BoostKind.Foraging }, s => s.ForageBonus);
            if (forage.Count > 0)
            {
                foreach (LocationData location in locations.Values)
                {
                    if (location.Forage == null)
                        continue;

                    foreach (SpawnForageData entry in location.Forage)
                    {
                        if (entry.ItemId != null && forage.TryGetValue(entry.ItemId, out double bonus))
                            entry.Chance = Raise(entry.Chance, bonus);
                    }
                }
            }

            if (this.tracker.IsActive(BoostKind.Bones) && locations.TryGetValue("Default", out LocationData? fallback) && fallback.ArtifactSpots != null)
            {
                foreach (ArtifactSpotDropData spot in fallback.ArtifactSpots)
                {
                    // The Fragments of the Past entry: bone fragments while Gunther's order is active (20% -> 30%).
                    if (spot.ItemId == "(O)881" && spot.Condition != null && spot.Condition.Contains("PLAYER_SPECIAL_ORDER_ACTIVE Current Gunther"))
                        spot.Chance = Raise(spot.Chance, 0.10);
                }
            }
        }

        // ---------- Data/GarbageCans: Community Clean-up ----------

        private void EditGarbageCans(IAssetData asset)
        {
            if (!this.tracker.IsActive(BoostKind.Trash))
                return;

            GarbageCanData data = asset.GetData<GarbageCanData>();
            data.DefaultBaseChance = (float)Raise(data.DefaultBaseChance, 0.10); // 20% -> 30%
        }

        // ---------- Data/Monsters: bug meat and bone fragment drops ----------

        private void EditMonsters(IAssetData asset)
        {
            var monsters = asset.AsDictionary<string, string>().Data;

            if (this.tracker.IsActive(BoostKind.Bugs))
            {
                RaiseDrop(monsters, "Bug", "684", 0.10);   // Bug Meat 76% -> 86%
                RaiseDrop(monsters, "Grub", "684", 0.10);  // 60% -> 70%
                RaiseDrop(monsters, "Fly", "684", 0.05);   // 90% -> 95%
            }

            if (this.tracker.IsActive(BoostKind.Bones))
            {
                RaiseDrop(monsters, "Skeleton", "881", 0.05);   // Bone Fragments 50/40/20 -> 55/45/25
                RaiseDrop(monsters, "Lava Lurk", "881", 0.05);
            }
        }

        private static void RaiseDrop(IDictionary<string, string> monsters, string monster, string itemId, double bonus)
        {
            if (!monsters.TryGetValue(monster, out string? raw))
                return;

            string[] fields = raw.Split('/');
            if (fields.Length <= 6)
                return;

            // Field 6 is the drop list: "itemId chance itemId chance ..."
            string[] tokens = fields[6].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < tokens.Length; i += 2)
            {
                if (tokens[i] == itemId && double.TryParse(tokens[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double chance))
                    tokens[i + 1] = Raise(chance, bonus).ToString("0.###", CultureInfo.InvariantCulture);
            }

            fields[6] = string.Join(" ", tokens);
            monsters[monster] = string.Join("/", fields);
        }

        // ---------- Data/Crops: extra harvest chance ----------

        private void EditCrops(IAssetData asset)
        {
            Dictionary<string, double> bonuses = this.tracker.ResolveBonus(new[] { BoostKind.Crops, BoostKind.QiBeans }, s => s.ExtraHarvestBonus);
            if (bonuses.Count == 0)
                return;

            var crops = asset.AsDictionary<string, CropData>().Data;
            foreach (CropData crop in crops.Values)
            {
                if (string.IsNullOrEmpty(crop.HarvestItemId))
                    continue;

                string harvest = ItemRegistry.QualifyItemId(crop.HarvestItemId);
                if (bonuses.TryGetValue(harvest, out double bonus))
                    crop.ExtraHarvestChance = Raise(crop.ExtraHarvestChance, bonus);
            }
        }

        /// <summary>Add points to a chance, but never above 95% (and never lower a chance that is already higher).</summary>
        private static double Raise(double current, double bonus)
        {
            return Math.Max(current, Math.Min(MaxChance, current + bonus));
        }
    }
}
