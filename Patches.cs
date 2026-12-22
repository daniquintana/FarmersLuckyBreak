using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Internal;
using StardewValley.Locations;
using StardewValley.Monsters;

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

            // Hardwood: about 20% more from stumps, logs and mahogany trees.
            TryPatch("hardwood", () =>
            {
                int patched = 0;
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Game1)))
                {
                    if (method.Name != "createMultipleObjectDebris" || method.GetParameters().Length < 4)
                        continue;

                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(Patches), nameof(HardwoodPrefix)));
                    patched++;
                }

                if (patched == 0)
                    throw new InvalidOperationException("createMultipleObjectDebris was not found");
            });

            // Ore: 50% chance of 1 extra ore (about 1.5 times the ore) from copper, iron and gold nodes.
            TryPatch("ore", () =>
            {
                MethodInfo method = AccessTools.Method(typeof(GameLocation), "breakStone");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(Patches), nameof(OrePostfix)));
            });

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

        // ---------- Ore ----------

        // Ore node stone id -> the ore it gives
        private static readonly Dictionary<string, string> OreNodeToItem = new()
        {
            { "751", "(O)378" },   // Copper Node -> Copper Ore
            { "290", "(O)380" },   // Iron Node -> Iron Ore
            { "764", "(O)384" }    // Gold Node -> Gold Ore
        };

        /// <summary>
        /// After an ore node breaks, a 50% chance of 1 extra ore of the same kind, only when
        /// the Help Wanted quest asks for that ore. That is about 1.5 times the ore.
        /// </summary>
        public static void OrePostfix(GameLocation __instance, string __0, int __1, int __2, Farmer __3)
        {
            try
            {
                if (!Tracker.IsActive(BoostKind.Ore) || !OreNodeToItem.TryGetValue(__0, out string? oreId))
                    return;

                if (!Tracker.WantsItem(BoostKind.Ore, ItemRegistry.Create(oreId)))
                    return;

                Stats.Add("ore.nodes_broken_while_active");
                if (Game1.random.NextDouble() >= 0.5)
                    return;

                Game1.createObjectDebris(oreId, __1, __2, __3.UniqueMultiplayerID, __instance);
                Stats.Add("ore.extra_ore");
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ore boost failed: {ex}", LogLevel.Error);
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

        // ---------- Hardwood ----------

        public static void HardwoodPrefix(string __0, ref int __3)
        {
            try
            {
                if (__0 != "(O)709" || __3 <= 0 || !Tracker.IsActive(BoostKind.Hardwood))
                    return;

                int added = (int)Math.Round(__3 * 0.20);
                if (added < 1 && Game1.random.NextDouble() < __3 * 0.20)
                    added = 1;

                __3 += added;
                Stats.Add("hardwood.drops_boosted");
                Stats.Add("hardwood.added", added);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Hardwood boost failed: {ex}", LogLevel.Error);
            }
        }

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
    }
}
