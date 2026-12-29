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
            ModOptionsMenuEntryRegistry.Register(
                id: "Lilly.ModOptionsOrganizer.Open",
                label: "LillyModOptionsOrganizer_Open".Translate(),
                action: () => Find.WindowStack.Add(new OptionsOrganizerWindow(this, Settings)),
                tooltip: "LillyModOptionsOrganizer_OpenTooltip".Translate(),
                order: 100);
        }

        public override string SettingsCategory()
        {
            return string.Empty;
        }
    }
}