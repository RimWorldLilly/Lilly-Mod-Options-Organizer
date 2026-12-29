# Lilly Mod Options Organizer

RimWorld 1.7 mod that adds a separate organizer entry below the vanilla Mod Options button. The vanilla settings list and each mod's settings UI remain unchanged.

## Planned and implemented foundation
- Enlarged, resizable organizer window (up to 2.5x the vanilla Mod Options dialog dimensions, limited by screen size).
- Narrow category sidebar and responsive multi-column mod cards.
- User categories with nested subcategories and many-to-many mod membership.
- Favorite, recent-use, hidden entries and custom display labels.
- Grouping by author, source or user tags; separate sorting and card density controls.
- Tag filters support matching any selected tag (OR) or all selected tags (AND).
- Framework-powered tag assignment and tag management.
- Left-click opens the selected mod's existing settings UI; right-click opens organizer actions.
- Drag selected cards to a category to add membership; hold Shift while dropping to move membership.

## Build
Install .NET SDK 10. Run `Build.bat` from the mod root. The sibling `Lilly-Framework` folder must contain `Assemblies/Lilly.Framework.dll`. Game references are resolved relative to the mod root, not a user-specific drive path.
