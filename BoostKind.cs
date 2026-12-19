using System;

namespace FarmersLuckyBreak
{
    /// <summary>One kind of boost. Each kind has its own checkbox and its own pop-up message.</summary>
    public enum BoostKind
    {
        Fishing,
        Ore,
        Wood,
        Stone,
        Hardwood,
        Monsters,
        Bugs,
        Ghosts,
        Slimes,
        Crops,
        CropQuality,
        Trash,
        Foraging,
        Gems,
        PrismaticShards,
        QiBeans,
        Bones
    }

    public static class BoostInfo
    {
        public static readonly BoostKind[] All = (BoostKind[])Enum.GetValues(typeof(BoostKind));

        /// <summary>Name shown next to the checkbox.</summary>
        public static string Label(BoostKind kind) => kind switch
        {
            BoostKind.Fishing => "Fishing",
            BoostKind.Ore => "Ore",
            BoostKind.Wood => "Wood",
            BoostKind.Stone => "Stone",
            BoostKind.Hardwood => "Hardwood",
            BoostKind.Monsters => "Monsters",
            BoostKind.Bugs => "Bugs",
            BoostKind.Ghosts => "Ghosts",
            BoostKind.Slimes => "Slimes",
            BoostKind.Crops => "Crops",
            BoostKind.CropQuality => "Crop quality",
            BoostKind.Trash => "Trash",
            BoostKind.Foraging => "Foraging",
            BoostKind.Gems => "Gems",
            BoostKind.PrismaticShards => "Prismatic Shards",
            BoostKind.QiBeans => "Qi Beans",
            BoostKind.Bones => "Bones",
            _ => kind.ToString()
        };

        /// <summary>Quests that use this boost, shown as the checkbox tooltip.</summary>
        public static string Quests(BoostKind kind) => kind switch
        {
            BoostKind.Fishing => "Help Wanted fishing, Item Delivery (fish), Aquatic Overpopulation, Biome Balance, Tropical Fish, Extended Family",
            BoostKind.Ore => "Help Wanted ore gathering (Clint)",
            BoostKind.Wood => "Help Wanted wood (Robin), Robin's Resource Rush",
            BoostKind.Stone => "Help Wanted stone (Robin), Robin's Resource Rush",
            BoostKind.Hardwood => "Robin's Project",
            BoostKind.Monsters => "Help Wanted Slay Monsters, Cave Patrol",
            BoostKind.Bugs => "Juicy Bugs Wanted!",
            BoostKind.Ghosts => "A Curious Substance",
            BoostKind.Slimes => "Prismatic Jelly",
            BoostKind.Crops => "Island Ingredients, Crop Order, The Strong Stuff, Item Delivery (crops)",
            BoostKind.CropQuality => "Pierre's Prime Produce",
            BoostKind.Trash => "Community Clean-up",
            BoostKind.Foraging => "Gifts for George, Item Delivery (forage)",
            BoostKind.Gems => "Rock Rejuvenation, Item Delivery (gems)",
            BoostKind.PrismaticShards => "Four Precious Stones",
            BoostKind.QiBeans => "Qi's Crop",
            BoostKind.Bones => "Fragments of the Past",
            _ => ""
        };

        /// <summary>Corner pop-up text.</summary>
        public static string Message(BoostKind kind) => kind switch
        {
            BoostKind.Fishing => "You feel your fishing luck increasing.",
            BoostKind.Ore => "You feel your mining luck increasing.",
            BoostKind.Wood => "You feel your woodcutting luck increasing.",
            BoostKind.Stone => "You feel your luck with rocks increasing.",
            BoostKind.Hardwood => "You feel your hardwood luck increasing.",
            BoostKind.Monsters => "You sense the monsters you are hunting nearby.",
            BoostKind.Bugs => "You sense bugs stirring nearby.",
            BoostKind.Ghosts => "You sense a ghostly presence nearby.",
            BoostKind.Slimes => "You sense slimes stirring nearby.",
            BoostKind.Crops => "You feel your crops growing luckier.",
            BoostKind.CropQuality => "You feel your crops growing finer.",
            BoostKind.Trash => "Pelican Town's cleanup hero! You feel like taking everybody's trash out today.",
            BoostKind.Foraging => "You feel your foraging luck increasing.",
            BoostKind.Gems => "You feel your luck with gems increasing.",
            BoostKind.PrismaticShards => "You feel your luck with rare stones increasing.",
            BoostKind.QiBeans => "You feel Mr. Qi's beans calling to you.",
            BoostKind.Bones => "You feel your luck with bones increasing.",
            _ => ""
        };
    }
}
