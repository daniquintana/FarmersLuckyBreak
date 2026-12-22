using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Internal;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;

namespace FarmersLuckyBreak
{
    /// <summary>
    /// The code changes (Harmony patches). Every patch first checks that its boost is active,
    /// so with no matching quest the game behaves exactly as normal.
    /// </summary>
    internal static class Patches
    {
        private static QuestTracker Tracker = null!;
        private static IMonitor Monitor = null!;
        private static MethodBase? FishMethod;

        /// <summary>True while a re-roll is running, so the re-roll does not trigger the patch again.</summary>
        private static bool Busy;

        // Gem node stone id -> the gem it gives
        private static readonly Dictionary<string, string> GemStoneToItem = new()
        {
            { "8", "(O)66" },   // Amethyst
            { "10", "(O)68" },  // Topaz
            { "12", "(O)60" },  // Emerald
            { "6", "(O)70" },   // Jade
            { "4", "(O)64" },   // Ruby
            { "14", "(O)62" }   // Aquamarine
        };

        public static void Init(QuestTracker tracker, IMonitor monitor)
        {
            Tracker = tracker;
            Monitor = monitor;
        }

        public static void Apply(Harmony harmony)
        {
            // Fishing: up to 2 re-rolls on the fish pick.
            TryPatch("fishing re-roll", () =>
            {
                FishMethod = AccessTools.Method(
                    typeof(GameLocation),
                    "GetFishFromLocationData",
                    new[] { typeof(string), typeof(Vector2), typeof(int), typeof(Farmer), typeof(bool), typeof(bool), typeof(GameLocation), typeof(ItemQueryContext) });
                harmony.Patch(FishMethod, postfix: new HarmonyMethod(typeof(Patches), nameof(FishPostfix)));
            });

            // Gems: up to 2 re-rolls on the gem pick of a gem node in the Mines.
            TryPatch("gem re-roll", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), nameof(MineShaft.getRandomGemRichStoneForThisLevel));
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(GemPostfix)));
            });

            // Monsters: 1 in 5 of the other monsters turn into the quest monster.
            TryPatch("monster swap", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), nameof(MineShaft.getMonsterForThisLevel));
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(MonsterPostfix)));
            });

            // Ghosts: ectoplasm drop 9.5% -> 13%.
            TryPatch("ghost drop", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(Ghost), nameof(Ghost.getExtraDropItems));
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(GhostTranspiler)));
            });

            // Slimes: prismatic slime chance 1.2% -> 1.8%.
            TryPatch("prismatic slime", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), "populateLevel");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(PopulateLevelTranspiler)));
            });

            // Stone: boulders in the Mines 0.5% -> 0.75%.
            TryPatch("mine boulders", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), "populateLevel");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(BoulderTranspiler)));
            });

            // Hardwood: brown-green slimes 10% -> 15%, Mines barrels and crates about 3% -> 4.5%.
            // (Mahogany and Mystic trees are a game data edit, see DataEdits.)
            TryPatch("hardwood slimes", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(GreenSlime), nameof(GreenSlime.getExtraDropItems));
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(SlimeHardwoodPostfix)));
            });

            TryPatch("hardwood barrels", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(BreakableContainer), nameof(BreakableContainer.releaseContents));
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(BarrelHardwoodPostfix)));
            });

            // Ore (Clint): every ore chance goes up by half. See the Decisions sheet.
            TryPatch("ore nodes in the Mines", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), "createLitterObject");
                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(typeof(Patches), nameof(LitterPrefix)),
                    postfix: new HarmonyMethod(typeof(Patches), nameof(LitterPostfix)),
                    transpiler: new HarmonyMethod(typeof(Patches), nameof(LitterTranspiler)));
            });

            TryPatch("ore from plain rocks", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), nameof(MineShaft.checkStoneForItems));
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(RockTranspiler)));
            });

            TryPatch("copper slimes", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(MineShaft), nameof(MineShaft.getMonsterForThisLevel));
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(CopperSlimeTranspiler)));
            });

            TryPatch("ore nodes in the Quarry", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(Mountain), "quarryDayUpdate");
                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(typeof(Patches), nameof(QuarryPrefix)),
                    postfix: new HarmonyMethod(typeof(Patches), nameof(QuarryPostfix)));
            });

            TryPatch("ore nodes in the Volcano", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(VolcanoDungeon), "chooseStoneTypeIndexOnly");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(VolcanoTranspiler)));
            });

            // Pierre's Prime Produce: +5 points on the gold quality chance.
            TryPatch("gold quality", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(Crop), nameof(Crop.harvest));
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(Patches), nameof(GoldQualityTranspiler)));
            });

            // Qi's Crop: every Qi Bean drop chance goes up by half.
            TryPatch("Qi Beans from shaking trees", () =>
                harmony.Patch(AccessTools.Method(typeof(Tree), nameof(Tree.shake)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiShakeTranspiler))));
            TryPatch("Qi Beans from felling trees", () =>
                harmony.Patch(AccessTools.Method(typeof(Tree), "performTreeFall"), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiFallTranspiler))));
            TryPatch("Qi Beans from stumps, logs and boulders", () =>
                harmony.Patch(AccessTools.Method(typeof(ResourceClump), nameof(ResourceClump.destroy)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiClumpTranspiler))));
            TryPatch("Qi Beans from stones", () =>
                harmony.Patch(AccessTools.Method(typeof(GameLocation), nameof(GameLocation.OnStoneDestroyed)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiStoneTranspiler))));
            TryPatch("Qi Beans from monsters", () =>
                harmony.Patch(AccessTools.Method(typeof(Monster), nameof(Monster.InitializeForLocation)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiMonsterTranspiler))));
            TryPatch("Qi Beans from barrels and crates", () =>
                harmony.Patch(AccessTools.Method(typeof(BreakableContainer), nameof(BreakableContainer.releaseContents)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiContainerTranspiler))));
            TryPatch("Qi Beans from fishing treasure", () =>
                harmony.Patch(AccessTools.Method(typeof(FishingRod), nameof(FishingRod.openTreasureMenuEndFunction)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiTreasureTranspiler))));
            TryPatch("Qi Beans from Volcano chests", () =>
                harmony.Patch(AccessTools.Method(typeof(VolcanoDungeon), nameof(VolcanoDungeon.PopulateChest)), transpiler: new HarmonyMethod(typeof(Patches), nameof(QiVolcanoChestTranspiler))));

            // Prismatic Shards: Iridium Nodes 3.5% -> 5% and Mystic Stones 25% -> 35%.
            TryPatch("prismatic shards", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(GameLocation), "breakStone");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(StonePostfix)));
            });

            // Wood: +0.20 on the wood multiplier.
            TryPatch("wood", () =>
            {
                MethodInfo radial = AccessTools.Method(
                    typeof(Game1),
                    "createRadialDebris",
                    new[] { typeof(GameLocation), typeof(int), typeof(int), typeof(int), typeof(int), typeof(bool), typeof(int), typeof(bool), typeof(Color?) });
                harmony.Patch(radial, prefix: new HarmonyMethod(typeof(Patches), nameof(WoodDebrisPrefix)));

                MethodInfo plain = AccessTools.Method(
                    typeof(Game1),
                    "createDebris",
                    new[] { typeof(int), typeof(int), typeof(int), typeof(int), typeof(GameLocation) });
                harmony.Patch(plain, prefix: new HarmonyMethod(typeof(Patches), nameof(WoodDebrisPrefix)));
            });
        }

        private static void TryPatch(string name, Action patch)
        {
            try
            {
                patch();
            }
            catch (Exception ex)
            {
                Monitor.Log($"Could not apply the {name} patch, so that boost is off. {ex.Message}", LogLevel.Warn);
            }
        }

        // ---------- Fishing ----------

        public static void FishPostfix(
            ref Item __result,
            string locationName,
            Vector2 bobberTile,
            int waterDepth,
            Farmer player,
            bool isTutorialCatch,
            bool isInherited,
            GameLocation location,
            ItemQueryContext itemQueryContext)
        {
            bool entered = false;
            try
            {
                if (Busy || isInherited || isTutorialCatch || player == null || !player.IsLocalPlayer || FishMethod == null)
                    return;
                if (!Tracker.IsActive(BoostKind.Fishing))
                    return;

                Stats.Add("fishing.picks_while_active");
                if (Tracker.WantsItem(BoostKind.Fishing, __result))
                {
                    Stats.Add("fishing.wanted_on_first_roll");
                    return;
                }

                entered = true;
                Busy = true;
                for (int i = 0; i < 2; i++)
                {
                    Stats.Add("fishing.rerolls");
                    object?[] args = { locationName, bobberTile, waterDepth, player, isTutorialCatch, isInherited, location, itemQueryContext };
                    Item? next = FishMethod.Invoke(null, args) as Item;
                    if (next == null)
                        continue;

                    __result = next;
                    if (Tracker.WantsItem(BoostKind.Fishing, next))
                    {
                        Stats.Add("fishing.wanted_after_reroll");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Fishing boost failed: {ex}", LogLevel.Error);
            }
            finally
            {
                if (entered)
                    Busy = false;
            }
        }

        // ---------- Gems ----------

        public static void GemPostfix(MineShaft __instance, ref string __result, int level)
        {
            bool entered = false;
            try
            {
                if (Busy || !Tracker.IsActive(BoostKind.Gems))
                    return;

                Stats.Add("gems.picks_while_active");
                if (GemWanted(__result))
                {
                    Stats.Add("gems.wanted_on_first_roll");
                    return;
                }

                entered = true;
                Busy = true;
                for (int i = 0; i < 2; i++)
                {
                    Stats.Add("gems.rerolls");
                    string next = __instance.getRandomGemRichStoneForThisLevel(level);
                    __result = next;
                    if (GemWanted(next))
                    {
                        Stats.Add("gems.wanted_after_reroll");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Gem boost failed: {ex}", LogLevel.Error);
            }
            finally
            {
                if (entered)
                    Busy = false;
            }
        }

        private static bool GemWanted(string stoneId)
        {
            return GemStoneToItem.TryGetValue(stoneId, out string? gemId)
                && Tracker.WantsItem(BoostKind.Gems, ItemRegistry.Create(gemId));
        }

        // ---------- Monster swap ----------

        public static void MonsterPostfix(MineShaft __instance, ref Monster __result, int level, int xTile, int yTile)
        {
            bool entered = false;
            try
            {
                if (Busy || __result == null)
                    return;

                List<QuestSource> sources = Tracker.MonsterSources();
                if (sources.Count == 0)
                    return;

                Stats.Add("monsters.spawned_while_active");

                Monster current = __result;
                if (sources.Any(s => s.WantsMonster(current)))
                {
                    Stats.Add("monsters.already_the_quest_monster");
                    return;
                }

                // 1 in 5 for each quest, and never more than 2 in 5 in total.
                double chance = Math.Min(0.4, 1.0 - Math.Pow(0.8, sources.Count));
                if (Game1.random.NextDouble() >= chance)
                    return;

                Stats.Add("monsters.swap_tried");
                QuestSource target = sources[Game1.random.Next(sources.Count)];
                bool swapped = false;

                entered = true;
                Busy = true;

                // Ask the floor for another monster a few times. A floor that cannot spawn the
                // quest monster never gives one, so nothing changes there.
                for (int i = 0; i < 12; i++)
                {
                    Monster? next = __instance.getMonsterForThisLevel(level, xTile, yTile);
                    if (next != null && target.WantsMonster(next))
                    {
                        __result = next;
                        swapped = true;
                        Stats.Add("monsters.swapped");
                        Stats.Add("monsters.swapped_to." + next.Name);
                        break;
                    }
                }

                if (!swapped)
                    Stats.Add("monsters.swap_found_nothing");
            }
            catch (Exception ex)
            {
                Monitor.Log($"Monster boost failed: {ex}", LogLevel.Error);
            }
            finally
            {
                if (entered)
                    Busy = false;
            }
        }

        // ---------- Prismatic Shards ----------

        /// <summary>
        /// After a stone breaks, give a small extra chance of a Prismatic Shard so the total chance
        /// reaches the boosted number. Iridium Node 3.5% -> 5%, Mystic Stone 25% -> 35%.
        /// </summary>
        public static void StonePostfix(GameLocation __instance, string __0, int __1, int __2, Farmer __3)
        {
            try
            {
                if (!Tracker.IsActive(BoostKind.PrismaticShards))
                    return;

                double extra;
                string label;
                if (__0 == "765")        // Iridium Node
                {
                    extra = (0.05 - 0.035) / (1 - 0.035);
                    label = "iridium_node";
                }
                else if (__0 == "46")    // Mystic Stone
                {
                    extra = (0.35 - 0.25) / (1 - 0.25);
                    label = "mystic_stone";
                }
                else
                {
                    return;
                }

                Stats.Add($"shards.{label}_broken_while_active");
                if (Game1.random.NextDouble() >= extra)
                    return;

                Game1.createObjectDebris("(O)74", __1, __2, __3.UniqueMultiplayerID, __instance);
                Stats.Add($"shards.{label}_extra_shard");
            }
            catch (Exception ex)
            {
                Monitor.Log($"Prismatic Shard boost failed: {ex}", LogLevel.Error);
            }
        }

        // ---------- Ore (Clint's gathering) ----------

        // Chances from the Decisions sheet (every ore chance goes up by half).
        private const double NodeChanceBoosted = 0.044;        // Mines ore node 2.9% -> 4.4%
        private const double RockOreChanceBoosted = 0.075;     // plain rock gives ore 5% -> 7.5%
        private const double RockCoalChanceBoosted = 0.375;    // ore from a plain rock also gives coal 25% -> 37.5%
        private const double CopperSlimeChanceBoosted = 0.43;  // Quarry Mine copper slime, another ore 33% -> 43%
        private const double MineCoalChanceBoosted = 0.135;    // Quarry Mine coal node 9% -> 13.5%

        // Quarry nightly spawn, how much of the plain-rock share becomes a node so the total chance
        // goes up by half (copper 7.99% -> 12%, iron 3.9% -> 5.9%, gold 1.3% -> 2%, coal 7.5% -> 11.3%).
        private const double QuarryCopperExtra = 0.0593;
        private const double QuarryIronExtra = 0.0296;
        private const double QuarryGoldExtra = 0.0103;
        private const double QuarryCoalExtra = 0.0562;

        /// <summary>The Mines floor that is being filled with stones right now.</summary>
        private static MineShaft? CurrentMine;

        public static void LitterPrefix(MineShaft __instance)
        {
            CurrentMine = __instance;
        }

        public static void LitterPostfix()
        {
            CurrentMine = null;
        }

        public static IEnumerable<CodeInstruction> LitterTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = instructions.ToList();
            list = WrapDouble(list, 0.029, nameof(MineNodeChance), "mine ore nodes", expected: -1).ToList();
            list = WrapDouble(list, 0.09, nameof(MineCoalChance), "quarry mine coal", new[] { "BasicCoalNode0", "BasicCoalNode1" }).ToList();
            return list;
        }

        /// <summary>Chance that a stone tile on a normal Mines floor is the ore node of that area.</summary>
        public static double MineNodeChance(double chance)
        {
            try
            {
                MineShaft? mine = CurrentMine;
                if (mine == null || !Tracker.IsActive(BoostKind.Ore))
                    return chance;

                string? ore = mine.getMineArea() switch
                {
                    0 or 10 => "(O)378", // copper, floors 1-39
                    40 => "(O)380",      // iron, floors 41-79
                    80 => "(O)384",      // gold, floors 81-119
                    _ => null
                };

                if (ore == null || !Tracker.WantsOre(ore))
                    return chance;

                Stats.Add("ore.node_rolls_boosted");
                return Math.Max(chance, NodeChanceBoosted);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ore boost failed: {ex}", LogLevel.Error);
                return chance;
            }
        }

        public static double MineCoalChance(double chance)
        {
            if (!Tracker.WantsOre("(O)382"))
                return chance;

            Stats.Add("ore.coal_node_rolls_boosted");
            return Math.Max(chance, MineCoalChanceBoosted);
        }

        public static IEnumerable<CodeInstruction> RockTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = WrapDouble(instructions, 0.05, nameof(RockOreChance), "ore from plain rocks").ToList();
            list = WrapDouble(list, 0.25, nameof(RockCoalChance), "coal from plain rocks").ToList();
            return list;
        }

        public static double RockOreChance(double chance)
        {
            if (!Tracker.IsActive(BoostKind.Ore))
                return chance;

            Stats.Add("ore.rock_rolls_boosted");
            return Math.Max(chance, RockOreChanceBoosted);
        }

        public static double RockCoalChance(double chance)
        {
            if (!Tracker.WantsOre("(O)382"))
                return chance;

            return Math.Max(chance, RockCoalChanceBoosted);
        }

        public static IEnumerable<CodeInstruction> CopperSlimeTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return WrapDouble(instructions, 0.33, nameof(CopperSlimeChance), "copper slimes", new[] { "378" });
        }

        public static double CopperSlimeChance(double chance)
        {
            if (!Tracker.WantsOre("(O)378"))
                return chance;

            Stats.Add("ore.copper_slime_rolls_boosted");
            return Math.Max(chance, CopperSlimeChanceBoosted);
        }

        // Volcano: copper 1.8%, iron 1.5%, gold 1%, coal 1.2% per tile become one and a half times as much.
        public static IEnumerable<CodeInstruction> VolcanoTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = WrapDouble(instructions, 0.018, nameof(VolcanoCopperChance), "volcano copper").ToList();
            list = WrapDouble(list, 0.015, nameof(VolcanoIronChance), "volcano iron").ToList();
            list = WrapDouble(list, 0.01, nameof(VolcanoGoldChance), "volcano gold").ToList();
            list = WrapDouble(list, 0.012, nameof(VolcanoCoalChance), "volcano coal").ToList();
            return list;
        }

        private static double VolcanoChance(string ore, double chance)
        {
            if (!Tracker.WantsOre(ore))
                return chance;

            Stats.Add("ore.volcano_rolls_boosted");
            return chance * 1.5;
        }

        public static double VolcanoCopperChance(double chance) => VolcanoChance("(O)378", chance);
        public static double VolcanoIronChance(double chance) => VolcanoChance("(O)380", chance);
        public static double VolcanoGoldChance(double chance) => VolcanoChance("(O)384", chance);
        public static double VolcanoCoalChance(double chance) => VolcanoChance("(O)382", chance);

        // Quarry: after the nightly spawn, some of the new plain rocks become the ore nodes the quest asks for.
        private static readonly HashSet<string> QuarryPlainStones = new() { "32", "38", "40", "42", "668", "670" };

        public static void QuarryPrefix(Mountain __instance, out HashSet<Vector2> __state)
        {
            __state = new HashSet<Vector2>();
            foreach (var pair in __instance.objects.Pairs)
                __state.Add(pair.Key);
        }

        public static void QuarryPostfix(Mountain __instance, HashSet<Vector2> __state)
        {
            try
            {
                if (!Tracker.IsActive(BoostKind.Ore))
                    return;

                bool copper = Tracker.WantsOre("(O)378");
                bool iron = Tracker.WantsOre("(O)380");
                bool gold = Tracker.WantsOre("(O)384");
                bool coal = Tracker.WantsOre("(O)382");
                if (!copper && !iron && !gold && !coal)
                    return;

                var changes = new List<(Vector2 Tile, StardewValley.Object Node)>();
                foreach (var pair in __instance.objects.Pairs)
                {
                    if (__state.Contains(pair.Key) || !QuarryPlainStones.Contains(pair.Value.ItemId))
                        continue;

                    double roll = Game1.random.NextDouble();
                    StardewValley.Object? node = null;
                    double edge = 0;

                    if (copper && roll < (edge += QuarryCopperExtra))
                        node = new StardewValley.Object("751", 1) { MinutesUntilReady = 3 };
                    else if (iron && roll < (edge += QuarryIronExtra))
                        node = new StardewValley.Object("290", 1) { MinutesUntilReady = 5 };
                    else if (gold && roll < (edge += QuarryGoldExtra))
                        node = new StardewValley.Object("764", 1) { MinutesUntilReady = 8 };
                    else if (coal && roll < (edge += QuarryCoalExtra))
                        node = new StardewValley.Object(Game1.random.Choose("BasicCoalNode0", "BasicCoalNode1"), 1) { MinutesUntilReady = 5 };

                    if (node != null)
                        changes.Add((pair.Key, node));
                }

                foreach (var change in changes)
                {
                    __instance.objects.Remove(change.Tile);
                    __instance.objects.Add(change.Tile, change.Node);
                    Stats.Add("ore.quarry_nodes_added");
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Quarry ore boost failed: {ex}", LogLevel.Error);
            }
        }

        // ---------- Hardwood (Robin's Project) ----------

        /// <summary>Brown-green slimes drop 1 hardwood 10% of the time. This adds a little extra so it is 15%.</summary>
        public static void SlimeHardwoodPostfix(GreenSlime __instance, ref List<Item> __result)
        {
            try
            {
                if (!Tracker.IsActive(BoostKind.Hardwood) || __instance.Name == "Tiger Slime" || __result == null)
                    return;

                Color c = __instance.color.Value;
                bool brownGreen = c.R >= 50 && c.R <= 100 && c.G >= 25 && c.G <= 50 && c.B <= 25;
                if (!brownGreen || __result.Any(i => i.QualifiedItemId == "(O)709"))
                    return;

                Stats.Add("hardwood.slimes_rolled");
                if (Game1.random.NextDouble() >= (0.15 - 0.10) / (1 - 0.10))
                    return;

                __result.Add(ItemRegistry.Create("(O)709"));
                Stats.Add("hardwood.slime_extra");
            }
            catch (Exception ex)
            {
                Monitor.Log($"Hardwood boost failed: {ex}", LogLevel.Error);
            }
        }

        /// <summary>Mines barrels and crates give hardwood about 3% of the time. This adds a little extra so it is about 4.5%.</summary>
        public static void BarrelHardwoodPostfix(BreakableContainer __instance)
        {
            try
            {
                if (!Tracker.IsActive(BoostKind.Hardwood) || __instance.Location is not MineShaft)
                    return;

                Stats.Add("hardwood.barrels_rolled");
                if (Game1.random.NextDouble() >= (0.045 - 0.03) / (1 - 0.03))
                    return;

                Game1.createMultipleObjectDebris("(O)709", (int)__instance.TileLocation.X, (int)__instance.TileLocation.Y, 1, __instance.Location);
                Stats.Add("hardwood.barrel_extra");
            }
            catch (Exception ex)
            {
                Monitor.Log($"Hardwood boost failed: {ex}", LogLevel.Error);
            }
        }

        // ---------- Pierre's Prime Produce ----------

        public static IEnumerable<CodeInstruction> GoldQualityTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return WrapDouble(instructions, 0.01, nameof(GoldQualityBase), "gold quality");
        }

        /// <summary>The base gold quality chance of a harvest (1%). +5 points while Pierre's Prime Produce is active.</summary>
        public static double GoldQualityBase(double chance)
        {
            if (!Tracker.IsActive(BoostKind.CropQuality))
                return chance;

            Stats.Add("quality.harvests_boosted");
            return chance + 0.05;
        }

        // ---------- Qi's Crop: Qi Bean drops ----------

        // The words next to every Qi Bean roll in the game's code.
        private static readonly string[] QiNear = { "DROP_QI_BEANS", "(O)890", "890", "Dust Spirit" };

        public static double QiChance(double chance)
        {
            if (chance >= 1.0 || !Tracker.IsActive(BoostKind.QiBeans))
                return chance;

            Stats.Add("qi.bean_rolls_boosted");
            return Math.Min(0.75, chance * 1.5);
        }

        public static IEnumerable<CodeInstruction> QiShakeTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.5, nameof(QiChance), "Qi Beans from shaking trees", QiNear);

        public static IEnumerable<CodeInstruction> QiFallTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.25, nameof(QiChance), "Qi Beans from felling trees", QiNear);

        public static IEnumerable<CodeInstruction> QiClumpTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.25, nameof(QiChance), "Qi Beans from stumps, logs and boulders", QiNear);

        public static IEnumerable<CodeInstruction> QiStoneTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.02, nameof(QiChance), "Qi Beans from stones", QiNear);

        public static IEnumerable<CodeInstruction> QiMonsterTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = WrapDouble(instructions, 0.05, nameof(QiChance), "Qi Beans from monsters", QiNear).ToList();
            return WrapDouble(list, 0.02, nameof(QiChance), "Qi Beans from Dust Spirits", QiNear);
        }

        public static IEnumerable<CodeInstruction> QiContainerTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.05, nameof(QiChance), "Qi Beans from barrels and crates", QiNear);

        public static IEnumerable<CodeInstruction> QiTreasureTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.33, nameof(QiChance), "Qi Beans from fishing treasure", QiNear);

        public static IEnumerable<CodeInstruction> QiVolcanoChestTranspiler(IEnumerable<CodeInstruction> instructions)
            => WrapDouble(instructions, 0.5, nameof(QiChance), "Qi Beans from Volcano chests", QiNear);

        // ---------- Wood ----------

        public static void WoodDebrisPrefix(int debrisType, ref int numberOfChunks)
        {
            try
            {
                if (debrisType != 12 || numberOfChunks <= 0 || !Tracker.IsActive(BoostKind.Wood))
                    return;

                // The game multiplies wood by 1 (or 1.25 with the Forester). This adds 0.20 to that multiplier.
                double multiplier = Game1.player != null && Game1.player.professions.Contains(12) ? 1.25 : 1.0;
                int added = (int)Math.Round(numberOfChunks * 0.20 / multiplier);
                numberOfChunks += added;
                Stats.Add("wood.debris_boosted");
                Stats.Add("wood.chunks_added", added);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Wood boost failed: {ex}", LogLevel.Error);
            }
        }

        // ---------- Chances that replace a number inside the game's own code ----------

        public static double EctoplasmChance()
        {
            if (!Tracker.IsActive(BoostKind.Ghosts))
                return 0.095;

            Stats.Add("ghost.ectoplasm_rolls_boosted");
            return 0.13;
        }

        public static double PrismaticSlimeChance()
        {
            if (!Tracker.IsActive(BoostKind.Slimes))
                return 0.012;

            Stats.Add("slime.prismatic_rolls_boosted");
            return 0.018;
        }

        public static double BoulderChance()
        {
            if (!Tracker.IsActive(BoostKind.Stone))
                return 0.005;

            Stats.Add("stone.boulder_rolls_boosted");
            return 0.0075;
        }

        public static IEnumerable<CodeInstruction> GhostTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDouble(instructions, 0.095, nameof(EctoplasmChance), "ghost drop");
        }

        public static IEnumerable<CodeInstruction> PopulateLevelTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDouble(instructions, 0.012, nameof(PrismaticSlimeChance), "prismatic slime");
        }

        public static IEnumerable<CodeInstruction> BoulderTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDouble(instructions, 0.005, nameof(BoulderChance), "mine boulder");
        }

        /// <summary>
        /// Replace one number in a game method by a call that returns the same number, or the boosted one.
        /// If the number is not found exactly once, nothing is changed.
        /// </summary>
        private static IEnumerable<CodeInstruction> ReplaceDouble(IEnumerable<CodeInstruction> instructions, double value, string replacementName, string label)
        {
            List<CodeInstruction> list = instructions.ToList();
            List<CodeInstruction> matches = list
                .Where(i => i.opcode == OpCodes.Ldc_R8 && i.operand is double d && Math.Abs(d - value) < 1e-9)
                .ToList();

            if (matches.Count != 1)
            {
                Monitor.Log($"The {label} boost is off: found the number {value} {matches.Count} times (expected once).", LogLevel.Warn);
                return list;
            }

            matches[0].opcode = OpCodes.Call;
            matches[0].operand = AccessTools.Method(typeof(Patches), replacementName);
            return list;
        }

        /// <summary>
        /// Put a call to a wrapper method right after a number in a game method, so the number can be changed while a quest is active.
        /// With nearStrings, only numbers that sit next to one of those words in the game's code count.
        /// expected is how many numbers must match (-1 means one or more). If that is not what the game has, nothing is changed.
        /// </summary>
        private static IEnumerable<CodeInstruction> WrapDouble(IEnumerable<CodeInstruction> instructions, double value, string wrapperName, string label, string[]? nearStrings = null, int expected = 1, int window = 14)
        {
            List<CodeInstruction> list = instructions.ToList();
            var hits = new List<int>();

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].opcode != OpCodes.Ldc_R8 || list[i].operand is not double d || Math.Abs(d - value) > 1e-9)
                    continue;

                if (nearStrings != null)
                {
                    string? nearest = null;
                    int best = int.MaxValue;
                    for (int j = Math.Max(0, i - window); j <= Math.Min(list.Count - 1, i + window); j++)
                    {
                        if (list[j].opcode == OpCodes.Ldstr && list[j].operand is string text && Math.Abs(j - i) < best)
                        {
                            best = Math.Abs(j - i);
                            nearest = text;
                        }
                    }

                    if (nearest == null || !nearStrings.Contains(nearest))
                        continue;
                }

                hits.Add(i);
            }

            bool wrong = expected > 0 ? hits.Count != expected : hits.Count == 0;
            if (wrong)
            {
                Monitor.Log($"The {label} boost is off: found the number {value} {hits.Count} times in the game's code (expected {(expected > 0 ? expected.ToString() : "at least one")}).", LogLevel.Warn);
                return list;
            }

            MethodInfo wrapper = AccessTools.Method(typeof(Patches), wrapperName);
            for (int k = hits.Count - 1; k >= 0; k--)
                list.Insert(hits[k] + 1, new CodeInstruction(OpCodes.Call, wrapper));

            return list;
        }
    }
}
