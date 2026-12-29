[AI 작업 가이드](AI_WORK_GUIDE.md) | [공통 개발 지침](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)

# Lilly Mod Options Organizer

RimWorld 1.7 mod that adds a separate organizer entry below the vanilla Mod Options button. The vanilla settings list and each mod's settings UI remain unchanged.

## Features
- Organizer window targets 2.5x the vanilla Mod Options dialog dimensions, limited by available screen size.
- Narrow nested-category sidebar and responsive multi-column cards; normal density targets four columns on a 2.5x window.
- User categories with nested subcategories and many-to-many mod membership.
- Favorite, recent-use, hidden entries, and custom display labels.
- Grouping by author, source, or user tags; separate sorting and card density controls.
- Tag filtering supports matching any selected tag (OR) or all selected tags (AND).
- Search covers displayed name, original settings label, mod name, author, PackageId, source, and tag name.
- Left-click opens the selected mod's existing settings UI; right-click opens Organizer actions.
- Ctrl/Shift selection, drag selected cards to a category to add membership, and Shift-drag to move membership.
- Off-screen card rows are virtualized to reduce GUI work for large mod collections.

## Build
Install .NET SDK 10 or newer. Build Lilly-Framework first, then run Build.bat from this mod root. The sibling Lilly-Framework/Assemblies/Lilly.Framework.dll is required. CI builds against the RimWorldModBase dll/ references and commits the generated Organizer DLL to Assemblies/ only after a successful Release build.
