<h1 align="center">🍀 Farmer's Lucky Break</h1>

<p align="center">
  <em>A little luck, right when a quest needs it.</em>
</p>

<p align="center">
  <img alt="Version 0.1.0-beta.1" src="https://img.shields.io/badge/version-0.1.0--beta.1-e0a526?style=flat-square">
  <img alt="Stardew Valley 1.6" src="https://img.shields.io/badge/Stardew%20Valley-1.6-5a8f3d?style=flat-square">
  <img alt="SMAPI 4" src="https://img.shields.io/badge/SMAPI-4.0%2B-3b82c4?style=flat-square">
</p>

| | |
| --- | --- |
| **Current version** | 0.1.0-beta.1 |
| **Nexus Mods** | Coming soon |
| **Requires** | [SMAPI](https://smapi.io/) |
| **Optional** | [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) |

---

## ✨ What it does

Farmer's Lucky Break is a gameplay mod for [Stardew Valley](https://www.stardewvalley.net/). While you have a **timed quest** active, it gently raises the odds of getting what that quest asks for, and **only then**.

No quest, no boost. Story quests are never touched. Nothing is ever guaranteed, so the boosts nudge your odds and never replace the grind. The goal is to make perfecting the game a little kinder.

When a boost turns on, a small pop-up appears in the corner of your screen so you know it's active.

If two active quests would change the same chance, the stronger one applies and the boosts never stack.

## 📋 Quests that get a boost

### 🏘️ Town board special orders

| Quest | What gets a boost |
| --- | --- |
| Juicy Bugs Wanted! | Bug meat from bugs |
| A Curious Substance | Ectoplasm from ghosts |
| Prismatic Jelly | Prismatic slimes in the Mines |
| Community Cleanup | Finding items in trash cans |
| Gifts for George | Foraging |
| Rock Rejuvenation | Gems from mine stones |
| Fragments of the Past | Finds from artifact spots |
| Crop Order | Extra crops when harvesting |
| The Strong Stuff | Extra crops when harvesting |
| Island Ingredients | Extra crops when harvesting |
| Aquatic Overpopulation | Fishing |
| Biome Balance | Fishing |
| Tropical Fish | Fishing |
| Cave Patrol | The monsters you were asked to hunt |
| Robin's Resource Rush | Wood |

### 🪙 Mr. Qi's special orders

| Quest | What gets a boost |
| --- | --- |
| Qi's Crop | Extra Qi Fruit when harvesting |
| Extended Family | Fishing |

### 📌 Help Wanted board

| Quest type | What gets a boost |
| --- | --- |
| Gathering | Wood |
| Slay monsters | The monsters you were asked to hunt |
| Fishing | Fishing |
| Item delivery | The fish, gems, forage or crops you were asked for |

### 🔜 Coming soon

These quests are recognised, but their boosts are not in yet: Pierre's Prime Produce, Robin's Project, Four Precious Stones, stone for Robin's Resource Rush, ore gathering, and Qi bean drops.

## 📦 Install

1. Install [SMAPI](https://smapi.io/).
2. Download the latest release.
3. Unzip it into your `Stardew Valley/Mods` folder, so you end up with `Mods/FarmersLuckyBreak`.
4. Launch the game through SMAPI.

**Optional:** [Generic Mod Config Menu](https://www.nexusmods.com/stardewvalley/mods/5098) adds in-game checkboxes to turn pop-ups, or each kind of boost, on and off. Without it, you can edit `config.json` in the mod folder instead.

## ⚙️ Configuration

After the first launch, a `config.json` appears in the mod folder.

| Setting | What it does |
| --- | --- |
| `Enabled` | Turns the whole mod on or off |
| `ShowPopups` | Shows or hides the corner pop-ups |
| `Boosts` | Turns each kind of boost on or off |

## 🧪 Beta note

The beta builds write a small `stats.json` file into the mod folder. It only holds counts of what the boosts did and in-game dates, with nothing personal in it. It exists so the boosts can be tuned fairly, and it will be switched off for the final release.

## 🛠️ Building from source

You need the [.NET 6 SDK](https://dotnet.microsoft.com/download/dotnet/6.0) and a Stardew Valley install with SMAPI.

```
dotnet build
```

The build uses [Pathoschild.Stardew.ModBuildConfig](https://www.nuget.org/packages/Pathoschild.Stardew.ModBuildConfig), which copies the mod into your game's `Mods` folder and makes a release zip.

## 💛 Credits

Made by Dani Quintana. Thanks to ConcernedApe for the game, and to the SMAPI team for making modding possible.
