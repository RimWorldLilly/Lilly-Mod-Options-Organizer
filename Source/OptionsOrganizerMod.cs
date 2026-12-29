using Lilly.Framework.UI;
using Verse;

namespace Lilly.ModOptionsOrganizer
{
    public sealed class OptionsOrganizerMod : Mod
    {
        public OrganizerSettings Settings { get; }

        public OptionsOrganizerMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<OrganizerSettings>();
            Settings.EnsureDefaults();

            MainMenuButtonRegistry.RegisterAfter(
                "Mods",
                id: "Lilly.ModOptionsOrganizer.OpenTitleMenu",
                label: "LillyModOptionsOrganizer_Open".Translate(),
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip".Translate(),
                order: 100);

            InGameMenuButtonRegistry.RegisterAfter(
                "Options".Translate().ToString(),
                id: "Lilly.ModOptionsOrganizer.OpenInGameMenu",
                label: "LillyModOptionsOrganizer_Open".Translate(),
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip".Translate(),
                order: 100);

            ModOptionsMenuEntryRegistry.Register(
                id: "Lilly.ModOptionsOrganizer.Open",
                label: "LillyModOptionsOrganizer_Open".Translate(),
                action: OpenOrganizer,
                tooltip: "LillyModOptionsOrganizer_OpenTooltip".Translate(),
                order: 100);
        }

        private void OpenOrganizer()
        {
            Find.WindowStack.Add(new OptionsOrganizerWindow(this, Settings));
        }

        public override string SettingsCategory()
        {
            return string.Empty;
        }
    }
}