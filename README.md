[한국어 안내](README.ko.md) | [AI 작업 가이드](AI_WORK_GUIDE.md) | [공통 개발 지침](https://github.com/RimWorldLilly/RimWorldModBase/blob/master/README.MD)

# Lilly Mod Options Organizer

RimWorld 1.7 mod that opens the Organizer from three places: immediately after Mods on the title screen, immediately after Options in the in-game menu, and below the vanilla Mod Options entry in the game settings dialog. The vanilla settings list and each mod's settings UI remain unchanged.

## Features
- Organizer window targets 2.5x the vanilla Mod Options dialog dimensions, limited by available screen size.
- The title-screen entry is inserted directly after the vanilla Mods button; the in-game entry is inserted directly after Options. Both open the same Organizer window through Lilly Framework's shared menu registration APIs. Button label and tooltip translation keys are passed directly to the Framework, which resolves them when drawing the buttons.
- Narrow nested-category sidebar and responsive multi-column cards; normal density targets four columns on a 2.5x window.
- User categories with nested subcategories and many-to-many mod membership. The create-category and add-subcategory dialogs let users choose a name and optional background color. The E button beside a category reopens the shared Framework editor to change both.
- Drag the ≡ handle beside a category to reorder sibling categories under the same parent without changing the hierarchy.
- Each mod card places the E (edit label), F (open folder), Workshop ↗, optional GitHub G, and favorite actions from left to right at the right edge of the author row. G appears only when the mod's About.xml `url` metadata is an HTTP(S) URL on github.com or one of its subdomains, and opens that page. The title row keeps the wider space for long mod names. The E button opens the shared Framework label editor for the card's custom display name and optional background color. The selected color is rendered behind the title with automatically contrasting text. The Workshop action is enabled only when a valid item ID is available.
- Favorite, recent-use, hidden entries, and custom display labels.
- Organizer favorites are integrated with Lilly Framework's favorites panel to the left of the in-game menu. Existing Organizer stars seed the initial defaults, and changes made in the menu's manage mode are reflected by the Organizer star and Favorites view. Each shortcut opens that mod's original settings window.
- Grouping by author, source, or user tags; separate sorting and card density controls.
- Optionally combine groups containing a single entry into one "Other" group to reduce isolated headers and vertical gaps. In tag grouping, a mod shared by multiple single-entry groups appears once in the combined group.
- Each mod card has a **+** button at the right end of its tag row to open the same tag assignment window as the context menu. When the card is part of a multi-selection, the button applies to the selected cards. The tag assignment window includes inline creation below the list. Its name field is focused when opened, and Enter performs the same action as Add. A case-insensitive duplicate name assigns the existing tag to all selected mods; otherwise a new tag is appended at the bottom and assigned. The E button beside each tag opens the shared Framework editor for name and background-color changes. Assignment, creation, and edits are saved immediately, without a separate tag manager or Apply/Cancel buttons. Tag filtering supports matching any selected tag (OR) or all selected tags (AND).
- Search covers displayed name, original settings label, mod name, author, PackageId, source, and tag name.
- Left-click opens the selected mod's existing settings UI; right-click opens Organizer actions.
- Each mod card displays its RimWorld mod icon, loaded from About/ModIcon.png or modIconPath, next to the title and author. Mods without a custom icon use RimWorld's generic mod icon.
- Cards can be dragged from anywhere on the card; no separate grip icon is displayed. Dragging shows the source mod name and highlights the drop target; selected cards move together.
- Drag selected cards to a category to add membership, and Shift-drag to move membership.
- Category and mod-name text dialogs accept Enter (or keypad Enter) to confirm; Enter used to finish Korean IME composition is not submitted prematurely.
- Off-screen card rows are virtualized to reduce GUI work for large mod collections.

## Build
Install .NET SDK 10 or newer. Build Lilly-Framework first, then run Build.bat from this mod root. The sibling Lilly-Framework/Assemblies/Lilly.Framework.dll is required. CI builds against the RimWorldModBase dll/ references and commits the generated Organizer DLL to Assemblies/ only after a successful Release build.
