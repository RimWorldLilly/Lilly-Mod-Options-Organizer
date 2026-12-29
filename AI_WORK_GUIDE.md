# Lilly Mod Options Organizer — AI 작업 안내서

- Repository: https://github.com/RimWorldLilly/Lilly-Mod-Options-Organizer
- PackageId: Lilly.ModOptionsOrganizer
- Target: RimWorld 1.7 only
- Project: `Source/Lilly.ModOptionsOrganizer.csproj`
- Output: `Assemblies/Lilly.ModOptionsOrganizer.dll`
- .NET SDK: 10

## Responsibility
- Do not replace or rewrite the vanilla Mod Options dialog or individual mod settings windows.
- Register the new organizer entry below the vanilla Mod Options button with `Lilly.Framework.UI.ModOptionsMenuEntryRegistry`.
- Open the target mod's existing `Dialog_ModSettings` UI; reflection for the selected mod field must have a safe vanilla-selector fallback.
- Use PackageId as the persistent mod identity. Never store by display name or SettingsCategory text.
- Category membership is many-to-many. One mod may belong to several categories.
- Grouping is a view operation and must remain independent from category membership.
- Framework owns tag definitions/assignment models and tag manager/selector UI. Organizer owns its ModSettings lifecycle and which PackageIds are assigned.

## UI
- Window targets 2.5x the vanilla Mod Options dialog dimensions, capped to available screen size.
- Left category sidebar is narrow; the right list is a responsive multi-column card grid.
- Cards support left-click to open existing settings, right-click management, Ctrl/Shift selection, and drag/drop to category membership.
- Default drop adds membership; Shift-drop moves the mod to the target category. One mod can retain multiple category memberships.
- Group sections can collapse independently. Search, grouping, sort, and card density are separate controls.
- Tag filtering is independent from grouping and supports FrameworkTagFilterMode.Any/All (OR/AND).

## Build
Run `Build.bat` on Windows with .NET SDK 10. The sibling `Lilly-Framework` mod must provide `Assemblies/Lilly.Framework.dll`. The game path is resolved relative to the mod root; never hardcode a user drive.
