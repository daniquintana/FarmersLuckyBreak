using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.GarbageCans;
using StardewValley.GameData.Locations;
using StardewValley.GameData.WildTrees;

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
            "Data/Crops",
            "Data/WildTrees"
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
            else if (e.NameWithoutLocale.IsEquivalentTo("Data/WildTrees"))
                e.Edit(this.EditWildTrees, AssetEditPriority.Late);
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
            bool trash = this.tracker.IsActive(BoostKind.Trash);
            bool qi = this.tracker.IsActive(BoostKind.QiBeans);
            if (!trash && !qi)
                return;

            GarbageCanData data = asset.GetData<GarbageCanData>();

            if (trash)
                data.DefaultBaseChance = (float)Raise(data.DefaultBaseChance, 0.10); // 20% -> 30%

            if (qi)
            {
                // Qi's Crop: the Qi Bean roll in the garbage cans goes up by half (25% -> 37.5%).
                BoostQiBeans(data.BeforeAll);
                BoostQiBeans(data.AfterAll);
                if (data.GarbageCans != null)
                {
                    foreach (GarbageCanEntryData entry in data.GarbageCans.Values)
                        BoostQiBeans(entry.Items);
                }
            }
        }

        private static readonly Regex QiRoll = new(@"(DROP_QI_BEANS\s*,\s*RANDOM\s+)([0-9]*\.?[0-9]+)", RegexOptions.IgnoreCase);

        private static void BoostQiBeans(List<GarbageCanItemData>? items)
        {
            if (items == null)
                return;

            foreach (GarbageCanItemData item in items)
            {
                if (item.Condition == null || !item.Condition.Contains("DROP_QI_BEANS", StringComparison.OrdinalIgnoreCase))
                    continue;

                item.Condition = QiRoll.Replace(item.Condition, m =>
                {
                    double chance = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    return m.Groups[1].Value + Math.Min(0.75, chance * 1.5).ToString("0.###", CultureInfo.InvariantCulture);
                });
            }
        }

        // ---------- Data/WildTrees: Robin's Project ----------

        private void EditWildTrees(IAssetData asset)
        {
            if (!this.tracker.IsActive(BoostKind.Hardwood))
                return;

            // Mahogany and Mystic trees give 7-11 hardwood, with the boost 8-11.
            var trees = asset.AsDictionary<string, WildTreeData>().Data;
            foreach (WildTreeData tree in trees.Values)
            {
                if (tree.ChopItems == null)
                    continue;

                foreach (WildTreeChopItemData item in tree.ChopItems)
                {
                    if (item.ItemId == "(O)709" && item.ForStump == false && item.MinStack == 7)
                        item.MinStack = 8;
                }
            }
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

            // Ore (Clint): every ore roll of these monsters goes up by half (10% -> 15%, Ghost gold 20% -> 30%, Dust Spirit coal 50% -> 75%).
            if (this.tracker.WantsOre("(O)378"))
            {
                foreach (string name in new[] { "Metal Head", "Hot Head", "Spiker" })
                    ScaleDrop(monsters, name, "378", 1.5);
            }

            if (this.tracker.WantsOre("(O)380"))
            {
                foreach (string name in new[] { "Metal Head", "Hot Head", "Spiker", "Stone Golem" })
                    ScaleDrop(monsters, name, "380", 1.5);
            }

            if (this.tracker.WantsOre("(O)384"))
                ScaleDrop(monsters, "Ghost", "-6", 1.5); // "-6" is gold ore in the old drop lists

            if (this.tracker.WantsOre("(O)382"))
            {
                foreach (string name in monsters.Keys.ToList())
                {
                    ScaleDrop(monsters, name, "382", 1.5, 0.5);
                    ScaleDrop(monsters, name, "-4", 1.5, 0.5); // "-4" is coal in the old drop lists
                }
            }
        }

        /// <summary>Multiply every chance of one item in a monster's drop list.</summary>
        private static void ScaleDrop(IDictionary<string, string> monsters, string monster, string itemId, double factor, double maxOriginal = 1.0)
        {
            if (!monsters.TryGetValue(monster, out string? raw))
                return;

            string[] fields = raw.Split('/');
            if (fields.Length <= 6)
                return;

            string[] tokens = fields[6].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool changed = false;
            for (int i = 0; i + 1 < tokens.Length; i += 2)
            {
                if (tokens[i] == itemId && double.TryParse(tokens[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double chance) && chance <= maxOriginal)
                {
                    tokens[i + 1] = Math.Max(chance, Math.Min(MaxChance, chance * factor)).ToString("0.###", CultureInfo.InvariantCulture);
                    changed = true;
                }
            }

            if (!changed)
                return;

            fields[6] = string.Join(" ", tokens);
            monsters[monster] = string.Join("/", fields);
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
