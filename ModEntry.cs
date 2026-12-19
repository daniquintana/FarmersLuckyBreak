using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace FarmersLuckyBreak
{
    internal sealed class ModEntry : Mod
    {
        private ModConfig Config = null!;
        private QuestTracker Tracker = null!;
        private DataEdits DataEdits = null!;

        public override void Entry(IModHelper helper)
        {
            this.Config = helper.ReadConfig<ModConfig>();
            this.Config.FillMissing();
            this.Tracker = new QuestTracker(this.Config, this.Monitor);
            Stats.Init(helper, this.Config, this.ModManifest.Version.ToString());

            Patches.Init(this.Tracker, this.Monitor);
            Patches.Apply(new Harmony(this.ModManifest.UniqueID));
            this.DataEdits = new DataEdits(helper, this.Tracker);

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
            helper.Events.GameLoop.DayStarted += this.OnDayStarted;
            helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
            helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;
            helper.Events.GameLoop.DayEnding += this.OnDayEnding;
        }

        private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
        {
            this.Tracker.Refresh(announce: false);
        }

        private void OnDayStarted(object? sender, DayStartedEventArgs e)
        {
            // Read the quests quietly, then show one pop-up per boost that is active this morning.
            this.Tracker.Refresh(announce: false);
            this.Tracker.AnnounceActive();

            Stats.LogDay(
                BoostInfo.All.Where(this.Tracker.IsActive),
                this.Tracker.Sources.Where(s => s.Kinds.Any(this.Config.IsAllowed)).Select(s => s.Name).Distinct());
        }

        private void OnDayEnding(object? sender, DayEndingEventArgs e)
        {
            Stats.Save();
        }

        private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
        {
            // Twice a second is enough to notice a quest being accepted.
            if (Context.IsWorldReady && e.IsMultipleOf(30))
                this.Tracker.Refresh(announce: true);

            // Save the counts about once a minute, in case the game is closed without going to the title screen.
            if (e.IsMultipleOf(3600))
                Stats.Save();
        }

        private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
        {
            this.Tracker.Clear();
            Stats.Save();
        }

        // ---------- Generic Mod Config Menu (optional) ----------

        private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
        {
            var api = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (api == null)
                return;

            api.Register(
                this.ModManifest,
                reset: () => this.Config.Reset(),
                save: () =>
                {
                    this.Helper.WriteConfig(this.Config);
                    this.Tracker.CheckChanged();
                });

            api.AddBoolOption(
                this.ModManifest,
                () => this.Config.Enabled,
                value => this.Config.Enabled = value,
                () => "Mod on",
                () => "Master switch. Unchecked means no boosts and no pop-ups at all.");

            api.AddBoolOption(
                this.ModManifest,
                () => this.Config.ShowPopups,
                value => this.Config.ShowPopups = value,
                () => "Pop-ups",
                () => "Show a message in the corner when a boost starts.");

            api.AddSectionTitle(
                this.ModManifest,
                () => "Boosts",
                () => "A checked boost is only allowed. It runs only while its quest is active.");

            foreach (BoostKind kind in BoostInfo.All)
            {
                BoostKind current = kind;
                api.AddBoolOption(
                    this.ModManifest,
                    () => this.Config.GetBoost(current),
                    value => this.Config.SetBoost(current, value),
                    () => BoostInfo.Label(current),
                    () => BoostInfo.Quests(current));
            }
        }
    }
}
