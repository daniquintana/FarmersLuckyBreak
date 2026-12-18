<h1 align="center">🍀 Farmer's Lucky Break</h1>

<p align="center">
  <em>A little luck, right when a quest needs it.</em>
</p>

<p align="center">
  <img alt="Stardew Valley 1.6" src="https://img.shields.io/badge/Stardew%20Valley-1.6-5a8f3d?style=flat-square">
  <img alt="SMAPI 4" src="https://img.shields.io/badge/SMAPI-4.0%2B-3b82c4?style=flat-square">
  <img alt="Status: beta" src="https://img.shields.io/badge/status-beta-e0a526?style=flat-square">
</p>

---

## ✨ What it does

Farmer's Lucky Break is a gameplay mod for [Stardew Valley](https://www.stardewvalley.net/). While you have a **timed quest** active, it gently raises the odds of getting what that quest asks for, and **only then**.

- 📋 **Help Wanted board** quests
- 🏘️ **Town board** special orders
- 🪙 **Mr. Qi's** special orders

No quest, no boost. Story quests are never touched. Nothing is ever guaranteed, so the boosts nudge your odds and never replace the grind. The goal is to make perfecting the game a little kinder.

When a boost turns on, you get a small pop-up in the corner of your screen so you know it's active.

## 🎣 What gets a boost

Depending on the quest, the boost can apply to things like:

- fishing
- gems from mine stones
- monsters you were asked to hunt
- wood
- foraging
- crops
- trash cans
- a few rare drops from ghosts, slimes, bugs and artifact spots

Only quests that ask you to collect, kill, harvest or fish something get a boost. If two active quests would change the same chance, the stronger one applies and the boosts never stack.

> Some boosts are still being added. This is an early version.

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
