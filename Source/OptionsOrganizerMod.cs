using System;
using System.Collections.Generic;
using Lilly.Framework.UI;
using RimWorld;
using Verse;

namespace Lilly.ModOptionsOrganizer
{
    public sealed class OptionsOrganizerMod : Mod
    {
        private const string FavoriteShortcutPrefix = "Lilly.ModOptionsOrganizer.Settings.";
        private readonly HashSet<string> registeredFavoriteShortcutIds =
            new HashSet<string>(StringComparer.Ordinal);

        public OrganizerSettings Settings { get; }

        public OptionsOrganizerMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<OrganizerSettings>();
            Settings.EnsureDefaults();

            // Run after all active Mod instances have been initialized so the
            // favorites panel can expose every loaded mod that has settings.
            LongEventHandler.ExecuteWhenFinished(RefreshFavoriteShortcuts);

            MainMenuButtonRegistry.RegisterAfter(
                "Mods",
                id: "Lilly.ModOptionsOrganizer.OpenTitleMenu",
                label: "LillyModOptionsOrganizer_Open",
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip",
                order: 100);

            InGameMenuButtonRegistry.RegisterAfter(
                "Options",
                id: "Lilly.ModOptionsOrganizer.OpenInGameMenu",
                label: "LillyModOptionsOrganizer_Open",
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip",
                order: 100);

            ModOptionsMenuEntryRegistry.Register(
                id: "Lilly.ModOptionsOrganizer.Open",
                label: "LillyModOptionsOrganizer_Open",
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip",
                order: 100);
        }

        internal void RefreshFavoriteShortcuts()
        {
            Settings.EnsureDefaults();

            var loadedMods = LoadedModManager.ModHandles;
            if (loadedMods == null)
                return;

            var activeIds = new HashSet<string>(StringComparer.Ordinal);
            var seenPackageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int registrationOrder = 0;

            foreach (Mod handle in loadedMods)
            {
                if (handle?.Content == null)
                    continue;

                string settingsLabel;
                try
                {
                    settingsLabel = handle.SettingsCategory();
                }
                catch (Exception exception)
                {
                    Log.Warning("[Lilly Mod Options Organizer] Could not read a mod settings category while registering favorite shortcuts: "
                        + exception);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(settingsLabel))
                    continue;

                ModMetaData metadata = OptionsOrganizerWindow.FindMetadataForHandle(handle);
                string packageId = metadata?.PackageId;
                if (string.IsNullOrWhiteSpace(packageId))
                    packageId = OptionsOrganizerWindow.GetFallbackPackageId(handle.Content.RootDir);

                if (string.IsNullOrWhiteSpace(packageId) || !seenPackageIds.Add(packageId))
                    continue;

                OrganizerModEntry savedEntry = Settings.FindEntry(packageId);
                string shortcutId = FavoriteShortcutPrefix + packageId;
                string label = Settings.GetDisplayName(packageId, settingsLabel);
                if (string.IsNullOrWhiteSpace(label))
                    label = metadata?.Name ?? handle.Content.Name ?? packageId;

                // Legacy Organizer favorites seed the Framework default; an explicit Framework choice remains authoritative.
                FavoriteShortcutRegistry.Register(
                    id: shortcutId,
                    label: label,
                    action: () => OpenModSettings(handle, packageId),
                    tooltip: "LillyModOptionsOrganizer_FavoriteShortcutTooltip",
                    order: savedEntry?.ManualOrder ?? registrationOrder,
                    isFavoriteByDefault: savedEntry?.Favorite == true);

                activeIds.Add(shortcutId);
                registrationOrder++;
            }

            foreach (string previousId in registeredFavoriteShortcutIds)
            {
                if (!activeIds.Contains(previousId))
                    FavoriteShortcutRegistry.Unregister(previousId);
            }

            registeredFavoriteShortcutIds.Clear();
            foreach (string activeId in activeIds)
                registeredFavoriteShortcutIds.Add(activeId);
        }

        internal bool IsFavorite(string packageId)
        {
            return !string.IsNullOrWhiteSpace(packageId)
                && FavoriteShortcutRegistry.IsFavorite(FavoriteShortcutPrefix + packageId);
        }

        internal void SetFavorite(string packageId, bool isFavorite)
        {
            if (string.IsNullOrWhiteSpace(packageId))
                return;

            OrganizerModEntry entry = Settings.GetOrCreateEntry(packageId);
            if (entry != null)
                entry.Favorite = isFavorite;

            FavoriteShortcutRegistry.SetFavorite(FavoriteShortcutPrefix + packageId, isFavorite);
        }

        internal void OpenModSettings(Mod mod, string packageId)
        {
            if (mod == null)
                return;

            Settings.MarkOpened(packageId);
            WriteSettings();

            Dialog_ModSettings dialog = OptionsOrganizerWindow.CreateSelectedModSettingsDialog(mod);
            if (dialog == null)
            {
                Messages.Message("LillyModOptionsOrganizer_OpenSettingsFailed".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            Find.WindowStack.Add(dialog);
        }

        private void OpenOrganizer()
        {
            RefreshFavoriteShortcuts();
            Find.WindowStack.Add(new OptionsOrganizerWindow(this, Settings));
        }

        public override string SettingsCategory()
        {
            return string.Empty;
        }
    }
}