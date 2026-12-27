using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.Quests;
using StardewValley.SpecialOrders;
using StardewValley.SpecialOrders.Objectives;

namespace FarmersLuckyBreak
{
    /// <summary>Where a quest comes from. A lower number wins when two quests change the same number.</summary>
    public enum QuestTier
    {
        TownBoard = 0,
        Qi = 1,
        HelpWanted = 2
    }

    /// <summary>One active quest that has at least one boost.</summary>
    public sealed class QuestSource
    {
        public QuestSource(string id, string name, QuestTier tier, int order)
        {
            this.Id = id;
            this.Name = name;
            this.Tier = tier;
            this.Order = order;
        }

        /// <summary>Unique id, used to notice a newly accepted quest.</summary>
        public string Id { get; }

        /// <summary>Name for the SMAPI log.</summary>
        public string Name { get; }

        public QuestTier Tier { get; }

        /// <summary>Position in the list the game keeps, so the quest accepted first has the lowest number.</summary>
        public int Order { get; }

        /// <summary>Boosts this quest asks for.</summary>
        public HashSet<BoostKind> Kinds { get; } = new();

        /// <summary>Monsters this quest wants (Slay quests only), as the game names them.</summary>
        public HashSet<string> MonsterTargets { get; } = new();

        /// <summary>Item the quest asks for (Help Wanted only), like "(O)128".</summary>
        public string? ItemId { get; set; }

        /// <summary>The special order itself (town board and Mr. Qi only).</summary>
        public SpecialOrder? OrderData { get; set; }

        /// <summary>Extra forage chance (in points, 0.10 = 10 points) per forage item id.</summary>
        public Dictionary<string, double> ForageBonus { get; } = new();

        /// <summary>Extra harvest chance (in points) per crop harvest item id.</summary>
        public Dictionary<string, double> ExtraHarvestBonus { get; } = new();

        private static Dictionary<string, string>? itemTagToId;

        /// <summary>True when this quest still asks for the given item.</summary>
        public bool Wants(Item? item)
        {
            if (item == null)
                return false;

            if (this.ItemId != null && item.QualifiedItemId == this.ItemId)
                return true;

            if (this.OrderData != null)
            {
                foreach (OrderObjective objective in this.OrderData.objectives)
                {
                    if (objective.IsComplete())
                        continue; // for example a gem that was already delivered

                    foreach (string set in TagSets(objective))
                    {
                        if (TagSetMatches(set, item))
                            return true;
                    }
                }
            }

            return false;
        }

        /// <summary>True when this quest wants the given monster.</summary>
        public bool WantsMonster(Monster monster)
        {
            // Quest targets can be part of a name ("Bat" also covers Frost Bat and Lava Bat).
            foreach (string target in this.MonsterTargets)
            {
                if (target != "" && monster.Name.Contains(target, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            if (this.Kinds.Contains(BoostKind.Bugs) && (monster is Bug || monster is Grub || monster is Fly))
                return true;
            if (this.Kinds.Contains(BoostKind.Ghosts) && monster is Ghost)
                return true;
            if (this.Kinds.Contains(BoostKind.Slimes) && monster is GreenSlime)
                return true;
            return false;
        }

        /// <summary>Item ids this quest still asks for, found from its item or its objectives.</summary>
        public HashSet<string> WantedItemIds()
        {
            var ids = new HashSet<string>();
            if (this.ItemId != null)
                ids.Add(this.ItemId);

            if (this.OrderData == null)
                return ids;

            if (itemTagToId == null)
            {
                itemTagToId = new Dictionary<string, string>();
                foreach (var pair in Game1.objectData)
                {
                    string tag = "item_" + ItemContextTagManager.SanitizeContextTag(pair.Value.Name ?? "");
                    if (!itemTagToId.ContainsKey(tag))
                        itemTagToId[tag] = "(O)" + pair.Key;
                }
            }

            foreach (OrderObjective objective in this.OrderData.objectives)
            {
                if (objective.IsComplete())
                    continue;

                foreach (string set in TagSets(objective))
                {
                    foreach (string part in set.Split(','))
                    {
                        foreach (string option in part.Split('/'))
                        {
                            string tag = option.Trim();
                            if (itemTagToId.TryGetValue(tag, out string? id))
                                ids.Add(id);
                            else if (tag.StartsWith("preserve_sheet_index_", StringComparison.Ordinal))
                                ids.Add("(O)" + tag.Substring("preserve_sheet_index_".Length));
                        }
                    }
                }
            }

            return ids;
        }

        private static IEnumerable<string> TagSets(OrderObjective objective)
        {
            if (objective is CollectObjective collect)
                return collect.acceptableContextTagSets;
            if (objective is DeliverObjective deliver)
                return deliver.acceptableContextTagSets;
            if (objective is FishObjective fish)
                return fish.acceptableContextTagSets;
            if (objective is DonateObjective donate)
                return donate.acceptableContextTagSets;
            if (objective is ShipObjective ship)
                return ship.acceptableContextTagSets;
            return Array.Empty<string>();
        }

        private static bool TagSetMatches(string set, Item item)
        {
            HashSet<string> tags = item.GetContextTags();
            foreach (string part in set.Split(','))
            {
                if (!ItemContextTagManager.DoAnyTagsMatch(part.Trim().Split('/'), tags))
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Finds the quests that are active right now, works out which boosts they ask for,
    /// and shows the corner pop-ups. A boost is active only while its quest is in progress
    /// and its checkbox is on.
    /// </summary>
    public sealed class QuestTracker
    {
        // Items that Item Delivery can ask for (from the Item Delivery tab).
        private static readonly HashSet<string> DeliveryFish = new()
        {
            "(O)129", "(O)132", "(O)142", "(O)143", "(O)148", "(O)267", "(O)153", "(O)147", "(O)136", "(O)269",
            "(O)149", "(O)141", "(O)144", "(O)128", "(O)138", "(O)146", "(O)150", "(O)139", "(O)164", "(O)131",
            "(O)165", "(O)154", "(O)152", "(O)137", "(O)151", "(O)145", "(O)155", "(O)130", "(O)140"
        };

        // Amethyst, Topaz, Aquamarine, Jade, Emerald, Ruby
        private static readonly HashSet<string> DeliveryGems = new()
        {
            "(O)66", "(O)68", "(O)62", "(O)70", "(O)60", "(O)64"
        };

        private static readonly HashSet<string> DeliveryForage = new()
        {
            "(O)410", "(O)90", "(O)88", "(O)404", "(O)418", "(O)414", "(O)18", "(O)22", "(O)398",
            "(O)408", "(O)20", "(O)422", "(O)420", "(O)396", "(O)402", "(O)16", "(O)406"
        };

        private readonly ModConfig config;
        private readonly IMonitor monitor;
        private List<QuestSource> sources = new();
        private HashSet<string> knownIds = new();
        private string lastSignature = "";

        /// <summary>Raised when the set of active boosts changes (a quest starts or ends, or a checkbox changes).</summary>
        public event Action? Changed;

        public QuestTracker(ModConfig config, IMonitor monitor)
        {
            this.config = config;
            this.monitor = monitor;
        }

        /// <summary>Every active quest that has a boost (checkboxes are not applied here).</summary>
        public IReadOnlyList<QuestSource> Sources => this.sources;

        /// <summary>True while a quest that asks for this boost is active and the boost is allowed.</summary>
        public bool IsActive(BoostKind kind)
        {
            return this.config.IsAllowed(kind) && this.sources.Any(s => s.Kinds.Contains(kind));
        }

        /// <summary>
        /// The quest whose number applies when several active quests change the same number:
        /// town board first, then Mr. Qi, then Help Wanted; the quest accepted first wins a tie.
        /// </summary>
        public QuestSource? Winner(BoostKind kind)
        {
            if (!this.IsActive(kind))
                return null;

            return this.sources
                .Where(s => s.Kinds.Contains(kind))
                .OrderBy(s => (int)s.Tier)
                .ThenBy(s => s.Order)
                .FirstOrDefault();
        }

        /// <summary>Forget everything (back to the title screen).</summary>
        public void Clear()
        {
            this.sources = new List<QuestSource>();
            this.knownIds = new HashSet<string>();
            this.CheckChanged();
        }

        /// <summary>
        /// Read the quests again. When announce is true, a pop-up shows for each boost
        /// that a newly accepted quest has just turned on.
        /// </summary>
        public void Refresh(bool announce)
        {
            if (!Context.IsWorldReady)
                return;

            HashSet<BoostKind> activeBefore = BoostInfo.All.Where(this.IsActive).ToHashSet();

            List<QuestSource> found = this.ReadQuests();

            HashSet<string> newIds = found.Select(s => s.Id).Where(id => !this.knownIds.Contains(id)).ToHashSet();
            this.sources = found;
            this.knownIds = found.Select(s => s.Id).ToHashSet();
            this.CheckChanged();

            if (newIds.Count == 0)
                return;

            foreach (QuestSource source in found.Where(s => newIds.Contains(s.Id)))
            {
                this.monitor.Log($"Quest active: {source.Name} -> {string.Join(", ", source.Kinds)}", LogLevel.Trace);
                if (announce)
                    Stats.Add("quest_accepted." + source.Name);
            }

            if (!announce)
                return;

            foreach (BoostKind kind in BoostInfo.All)
            {
                if (!activeBefore.Contains(kind) && this.IsActive(kind))
                    this.ShowPopup(kind);
            }
        }

        /// <summary>Morning pop-ups: one per boost that is active today.</summary>
        public void AnnounceActive()
        {
            foreach (BoostKind kind in BoostInfo.All)
            {
                if (this.IsActive(kind))
                    this.ShowPopup(kind);
            }
        }

        /// <summary>Raise Changed when the active boosts are different from last time.</summary>
        public void CheckChanged()
        {
            string signature = string.Join("|", this.sources.Where(s => s.Kinds.Any(this.config.IsAllowed)).Select(s => s.Id).OrderBy(id => id))
                + "#" + string.Join("", BoostInfo.All.Select(k => this.config.IsAllowed(k) ? '1' : '0'));

            if (signature == this.lastSignature)
                return;

            this.lastSignature = signature;
            this.Changed?.Invoke();
        }

        /// <summary>True while an active quest of this boost kind still asks for this item.</summary>
        public bool WantsItem(BoostKind kind, Item? item)
        {
            return this.IsActive(kind) && this.sources.Any(s => s.Kinds.Contains(kind) && s.Wants(item));
        }

        /// <summary>True while an active ore quest (Clint) asks for this ore, like "(O)378" for copper.</summary>
        public bool WantsOre(string qualifiedItemId)
        {
            return this.config.IsAllowed(BoostKind.Ore)
                && this.sources.Any(s => s.Kinds.Contains(BoostKind.Ore) && s.ItemId == qualifiedItemId);
        }

        /// <summary>Active quests that ask for a monster swap (allowed boosts only).</summary>
        public List<QuestSource> MonsterSources()
        {
            BoostKind[] kinds = { BoostKind.Monsters, BoostKind.Bugs, BoostKind.Ghosts, BoostKind.Slimes };
            return this.sources.Where(s => kinds.Any(k => s.Kinds.Contains(k) && this.config.IsAllowed(k))).ToList();
        }

        /// <summary>
        /// Combine the per-item bonuses of the active quests. When two quests give a bonus to the same item,
        /// only the one with the higher priority applies (the bonuses never add up).
        /// </summary>
        public Dictionary<string, double> ResolveBonus(BoostKind[] kinds, Func<QuestSource, Dictionary<string, double>> pick)
        {
            var best = new Dictionary<string, (QuestSource Source, double Value)>();

            foreach (QuestSource source in this.sources)
            {
                if (!kinds.Any(k => source.Kinds.Contains(k) && this.config.IsAllowed(k)))
                    continue;

                foreach (var pair in pick(source))
                {
                    if (!best.TryGetValue(pair.Key, out var current) || IsHigherPriority(source, current.Source))
                        best[pair.Key] = (source, pair.Value);
                }
            }

            return best.ToDictionary(p => p.Key, p => p.Value.Value);
        }

        private static bool IsHigherPriority(QuestSource a, QuestSource b)
        {
            return (int)a.Tier < (int)b.Tier || (a.Tier == b.Tier && a.Order < b.Order);
        }

        private void ShowPopup(BoostKind kind)
        {
            if (!this.config.Enabled || !this.config.ShowPopups)
                return;

            Game1.showGlobalMessage(BoostInfo.Message(kind));
        }

        private List<QuestSource> ReadQuests()
        {
            var result = new List<QuestSource>();
            this.ReadSpecialOrders(result);
            this.ReadHelpWanted(result);
            return result;
        }

        // ---------- town board and Mr. Qi ----------

        private void ReadSpecialOrders(List<QuestSource> result)
        {
            var orders = Game1.player?.team?.specialOrders;
            if (orders == null)
                return;

            int index = 0;
            foreach (SpecialOrder order in orders)
            {
                int order_index = index++;
                if (order == null || order.questState.Value != SpecialOrderStatus.InProgress)
                    continue;

                string key = order.questKey.Value ?? "";
                bool isQi = order.orderType.Value == "Qi" || key.StartsWith("QiChallenge", StringComparison.Ordinal);
                if (!isQi && order.orderType.Value != "")
                    continue; // Desert Festival and any other order type

                var source = new QuestSource($"SO:{key}", key, isQi ? QuestTier.Qi : QuestTier.TownBoard, order_index);
                source.OrderData = order;

                if (isQi)
                    this.MapQiOrder(key, source);
                else
                    this.MapTownBoardOrder(key, order, source);

                if (source.Kinds.Count > 0)
                    result.Add(source);
            }
        }

        private void MapTownBoardOrder(string key, SpecialOrder order, QuestSource source)
        {
            switch (key)
            {
                case "Willy": source.Kinds.Add(BoostKind.Bugs); break;                  // Juicy Bugs Wanted!
                case "Wizard": source.Kinds.Add(BoostKind.Ghosts); break;               // A Curious Substance
                case "Wizard2": source.Kinds.Add(BoostKind.Slimes); break;              // Prismatic Jelly
                case "Linus": source.Kinds.Add(BoostKind.Trash); break;                 // Community Clean-up
                case "Evelyn":
                    source.Kinds.Add(BoostKind.Foraging);
                    source.ForageBonus["(O)20"] = 0.15; // leek: +15 points
                    break;             // Gifts for George
                case "Emily": source.Kinds.Add(BoostKind.Gems); break;                  // Rock Rejuvenation
                case "Gunther": source.Kinds.Add(BoostKind.Bones); break;               // Fragments of the Past
                case "Pierre": source.Kinds.Add(BoostKind.CropQuality); break;          // Pierre's Prime Produce
                case "Robin": source.Kinds.Add(BoostKind.Hardwood); break;              // Robin's Project
                case "Lewis":                                                           // Crop Order
                case "Pam":                                                             // The Strong Stuff
                case "Caroline":
                    source.Kinds.Add(BoostKind.Crops);
                    foreach (string id in source.WantedItemIds())
                        source.ExtraHarvestBonus[id] = 0.10; // +10 points of extra harvest
                    break;              // Island Ingredients
                case "Demetrius":                                                       // Aquatic Overpopulation
                case "Demetrius2":                                                      // Biome Balance
                case "Willy2": source.Kinds.Add(BoostKind.Fishing); break;              // Tropical Fish

                case "Clint": // Cave Patrol
                    source.Kinds.Add(BoostKind.Monsters);
                    AddSlayTargets(order, source);
                    break;

                case "Robin2": // Robin's Resource Rush: wood or stone, whichever it asks for
                    AddResourceRushKinds(order, source);
                    break;

                // "Gus" (Gus' Famous Omelet) is left out on purpose.
            }
        }

        private void MapQiOrder(string key, QuestSource source)
        {
            switch (key)
            {
                case "QiChallenge2":
                    source.Kinds.Add(BoostKind.QiBeans);
                    source.ExtraHarvestBonus["(O)889"] = 0.10; // Qi Fruit: +10 points of extra harvest
                    break;          // Qi's Crop
                case "QiChallenge4": source.Kinds.Add(BoostKind.PrismaticShards); break;  // Four Precious Stones
                case "QiChallenge8": source.Kinds.Add(BoostKind.Fishing); break;          // Extended Family
            }
        }

        private static void AddSlayTargets(SpecialOrder order, QuestSource source)
        {
            foreach (OrderObjective objective in order.objectives)
            {
                if (objective is SlayObjective slay)
                {
                    foreach (string name in slay.targetNames)
                        source.MonsterTargets.Add(name);
                }
            }
        }

        private static void AddResourceRushKinds(SpecialOrder order, QuestSource source)
        {
            foreach (OrderObjective objective in order.objectives)
            {
                if (objective is not CollectObjective collect)
                    continue;

                foreach (string tags in collect.acceptableContextTagSets)
                {
                    if (tags.Contains("id_o_388", StringComparison.OrdinalIgnoreCase)) // Wood
                        source.Kinds.Add(BoostKind.Wood);
                    if (tags.Contains("id_o_390", StringComparison.OrdinalIgnoreCase)) // Stone
                        source.Kinds.Add(BoostKind.Stone);
                }
            }

            // If the order could not be read, boost both rather than none.
            if (source.Kinds.Count == 0)
            {
                source.Kinds.Add(BoostKind.Wood);
                source.Kinds.Add(BoostKind.Stone);
            }
        }

        // ---------- Help Wanted board ----------

        private void ReadHelpWanted(List<QuestSource> result)
        {
            var log = Game1.player?.questLog;
            if (log == null)
                return;

            int index = 0;
            foreach (Quest quest in log)
            {
                int quest_index = 1000 + index++;
                if (quest == null || !quest.dailyQuest.Value || quest.completed.Value)
                    continue;

                QuestSource? source = quest switch
                {
                    ResourceCollectionQuest q => this.MapGathering(q, quest_index),
                    SlayMonsterQuest q => this.MapSlay(q, quest_index),
                    FishingQuest q => this.MapFishing(q, quest_index),
                    ItemDeliveryQuest q => this.MapDelivery(q, quest_index),
                    _ => null
                };

                if (source != null && source.Kinds.Count > 0)
                    result.Add(source);
            }
        }

        private QuestSource MapGathering(ResourceCollectionQuest quest, int order)
        {
            string item = Qualify(quest.ItemId.Value);
            var source = new QuestSource($"HW:Gather:{quest.id.Value}:{quest.target.Value}:{item}", "Help Wanted gathering", QuestTier.HelpWanted, order)
            {
                ItemId = item
            };

            if (quest.target.Value == "Robin")
            {
                if (item == "(O)388")
                    source.Kinds.Add(BoostKind.Wood);
                else if (item == "(O)390")
                    source.Kinds.Add(BoostKind.Stone);
            }
            else
            {
                // Clint asks for copper, iron, coal or gold ore.
                source.Kinds.Add(BoostKind.Ore);
            }

            return source;
        }

        private QuestSource MapSlay(SlayMonsterQuest quest, int order)
        {
            string monster = quest.monsterName.Value ?? "";
            var source = new QuestSource($"HW:Slay:{quest.id.Value}:{monster}", "Help Wanted slay monsters", QuestTier.HelpWanted, order);
            source.Kinds.Add(BoostKind.Monsters);
            if (monster != "")
                source.MonsterTargets.Add(monster);
            return source;
        }

        private QuestSource MapFishing(FishingQuest quest, int order)
        {
            string item = Qualify(quest.ItemId.Value);
            var source = new QuestSource($"HW:Fish:{quest.id.Value}:{item}", "Help Wanted fishing", QuestTier.HelpWanted, order)
            {
                ItemId = item
            };
            source.Kinds.Add(BoostKind.Fishing);
            return source;
        }

        private QuestSource MapDelivery(ItemDeliveryQuest quest, int order)
        {
            string item = Qualify(quest.ItemId.Value);
            var source = new QuestSource($"HW:Deliver:{quest.id.Value}:{quest.target.Value}:{item}", "Help Wanted item delivery", QuestTier.HelpWanted, order)
            {
                ItemId = item
            };

            if (DeliveryFish.Contains(item))
                source.Kinds.Add(BoostKind.Fishing);
            if (DeliveryGems.Contains(item))
                source.Kinds.Add(BoostKind.Gems);
            if (DeliveryForage.Contains(item))
            {
                source.Kinds.Add(BoostKind.Foraging);
                source.ForageBonus[item] = 0.10; // +10 points
            }
            if (IsCropHarvest(item))
            {
                source.Kinds.Add(BoostKind.Crops);
                source.ExtraHarvestBonus[item] = 0.10; // +10 points of extra harvest
            }

            // Anything else (bars, quartz, Joja Cola and so on) is left out on purpose.
            return source;
        }

        private static bool IsCropHarvest(string qualifiedItemId)
        {
            foreach (var crop in Game1.cropData.Values)
            {
                if (!string.IsNullOrEmpty(crop.HarvestItemId) && Qualify(crop.HarvestItemId) == qualifiedItemId)
                    return true;
            }
            return false;
        }

        private static string Qualify(string? itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return "";
            return ItemRegistry.QualifyItemId(itemId) ?? itemId;
        }
    }
}
