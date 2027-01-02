# Lilly Mod Options Organizer — AI 작업 안내서

- Repository: https://github.com/RimWorldLilly/Lilly-Mod-Options-Organizer
- PackageId: Lilly.ModOptionsOrganizer
- Target: RimWorld 1.7 only
- Project: `Source/Lilly.ModOptionsOrganizer.csproj`
- Output: `Assemblies/Lilly.ModOptionsOrganizer.dll`
- .NET SDK: 10 or newer
- Build dependency: Lilly-Framework (the Framework main branch is built before Organizer)

## Responsibility
- Do not replace or rewrite the vanilla Mod Options dialog or individual mod settings windows.
- Register the Organizer in all three intended locations through Lilly Framework: `MainMenuButtonRegistry.RegisterAfter("Mods", ...)` for the title screen, `InGameMenuButtonRegistry.RegisterAfter("Options", ...)` for the in-game menu, and `ModOptionsMenuEntryRegistry.Register(...)` below the vanilla Mod Options entry in the game settings dialog. Pass label and tooltip translation keys without calling `.Translate()` at registration; Framework resolves them at draw time.
- Open the target mod's existing `Dialog_ModSettings` UI; reflection for the selected mod field must have a safe vanilla-selector fallback.
- Use PackageId as the persistent mod identity. Never store by display name or SettingsCategory text.
- Register every loaded mod with a non-empty SettingsCategory through Lilly Framework's FavoriteShortcutRegistry. Use a stable ID prefixed with `Lilly.ModOptionsOrganizer.Settings.` and the PackageId; the shortcut opens that mod's existing Dialog_ModSettings window. Use the existing OrganizerModEntry.Favorite value only as the registration default for migration. Read and write current favorite state through FavoriteShortcutRegistry.IsFavorite/SetFavorite so the in-game menu manage checkboxes, card stars, and the Organizer Favorites view share one source of truth. Do not prune missing-mod favorite IDs or hide registered entries just because the Organizer card is hidden.
- Category membership is many-to-many. One mod may belong to several categories.
- Organizer-owned category names and optional background colors are saved in `OrganizerCategory.LabelColorHex` within Organizer ModSettings. Both category creation (including subcategories) and the category E action use `FrameworkLabelEditorWindow` so the name and optional background color can be set together. Preserve sibling-name uniqueness validation and save the Organizer settings. Draw the label through `FrameworkLabelWidgets.DrawLabel`.
- Category order drag uses the ≡ handle and only reorders siblings that share the same ParentId. It must not reparent categories or alter child memberships.
- Each mod card places the E action (edit display label), F action (open installation folder), Workshop ↗ action, optional GitHub G action, and favorite star from left to right at the right side of the author-name row, leaving the title row wide. Show G only when the mod's About.xml <url> metadata resolves to an absolute HTTP(S) URL on github.com or one of its subdomains; never treat author/source text or a Steam URL as a GitHub link. Cache the resolved URL per installed option and report shell-open failures with a log and user message. Resolve the folder from the loaded ModContentPack.RootDir first, then fall back to ModMetaData.RootDir; normalize and confirm Directory.Exists. Cache the resolved path per installed option, disable F when no folder exists, and report shell-open failures with a log and user message.
- Store each card's custom display text in `OrganizerModEntry.CustomDisplayName` and its optional RGB background in `OrganizerModEntry.LabelColorHex`, both keyed by PackageId in Organizer ModSettings. Use `FrameworkLabelEditorWindow` and `FrameworkLabelWidgets.DrawLabel`; preserve the source settings label when the edited text matches it, and save both values together. Resolve only a valid Workshop item ID from the numeric Workshop install folder or local `About/PublishedFileId.txt` / root `PublishedFileId.txt`. Never treat a general mod author URL as a Workshop URL; disable the action when no ID exists.
- Grouping is a view operation and must remain independent from category membership.
- Framework owns tag definitions, assignment models, and the integrated FrameworkTagSelectionWindow UI. Organizer opens only this selector; do not add a separate tag-manager menu entry. Each mod card's tag row has a + button at its far right; it opens this same selector using the same current-card/multi-selection target rules as the context-menu action. The selector creates a new tag at the end and assigns it immediately, or assigns an existing case-insensitive name match. The create-name field is focused on open and Enter matches the Add button. Each tag's E button uses FrameworkLabelEditorWindow to edit its name and color. Organizer passes Save as the immediate-change callback and owns its ModSettings lifecycle and PackageId assignments.

## UI
- Window targets 2.5x the vanilla Mod Options dialog dimensions, capped to available screen size.
- Left category sidebar uses a fixed 307.5 px width (1.5x the original 205 px); the right list occupies the remaining space as a responsive multi-column card grid.
- Cards display the mod's RimWorld metadata icon from ModMetaData.Icon. Cache the resolved texture per visible mod entry and allow the vanilla generic icon as the fallback.
- Cards support left-click to open existing settings, right-click management, Ctrl/Shift selection, and drag/drop to category membership.
- Cards can be dragged from anywhere on the card; do not draw a separate ≡ grip indicator. Identify dragged source entries beside the cursor, and highlight both source cards and valid drop targets.
- Default drop adds membership; Shift-drop moves the mod to the target category.
- Text-input dialogs must accept Return and KeypadEnter, while not submitting when a Korean IME composition is still active. One mod can retain multiple category memberships.
- Group sections can collapse independently. Search, grouping, sort, and card density are separate controls.
- The toolbar option "Merge single-item groups" combines groups containing exactly one unique PackageId into one localized Other group. In tag mode, de-duplicate a PackageId inside the merged group without changing tag assignments. The option is disabled when grouping is None.
- Tag filtering is independent from grouping and supports FrameworkTagFilterMode.Any/All (OR/AND).

## Build
Run Build.bat on Windows with .NET SDK 10 or newer. The sibling Lilly-Framework mod must provide Assemblies/Lilly.Framework.dll. The script normalizes the game, Harmony, Framework, and output paths before passing them to MSBuild. GitHub Actions checks out RimWorldModBase dll/, builds the matching Framework source first, builds Organizer in Release, verifies Assemblies/Lilly.ModOptionsOrganizer.dll, then commits only that DLL plus the matching About version and CHANGELOG entry. Artifacts are supplemental, not a replacement for the committed DLL.
