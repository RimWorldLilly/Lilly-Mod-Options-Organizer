using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Lilly.Framework.Tags;
using Lilly.Framework.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace Lilly.ModOptionsOrganizer
{
    public sealed class OptionsOrganizerWindow : Window
    {
        private const string AllView = "__ALL__";
        private const string FavoritesView = "__FAVORITES__";
        private const string RecentView = "__RECENT__";
        private const string UncategorizedView = "__UNCATEGORIZED__";
        private const string HiddenView = "__HIDDEN__";
        private const float SidebarWidth = 307.5f;
        private const float ToolbarHeight = 64f;
        private const float CardGap = 7f;
        private const float GroupHeaderHeight = 27f;

        private static readonly FieldInfo SelectedModField =
            typeof(Dialog_ModSettings).GetField("selMod", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly OptionsOrganizerMod owner;
        private readonly OrganizerSettings settings;
        private readonly List<InstalledOption> installed = new List<InstalledOption>();
        private readonly List<InstalledOption> visibleUnique = new List<InstalledOption>();
        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private Vector2 listScroll;
        private Vector2 categoryScroll;
        private string selectedView = AllView;
        private string searchText = string.Empty;
        private string selectionAnchor;
        private bool dragCandidate;
        private bool dragging;
        private Vector2 dragStart;
        private List<string> dragPackageIds;
        private string pendingClick;
        private string dropCategoryId;
        private string dropPackageId;
        private bool categoryDragCandidate;
        private bool categoryDragging;
        private Vector2 categoryDragStart;
        private string dragCategoryId;
        private string dropCategoryOrderTargetId;
        private bool dropCategoryOrderAfter;

        public override Vector2 InitialSize
        {
            get
            {
                float width = Mathf.Max(360f, Mathf.Min(2250f, global::Verse.UI.screenWidth - 48f));
                float height = Mathf.Max(300f, Mathf.Min(1750f, global::Verse.UI.screenHeight - 48f));
                return new Vector2(width, height);
            }
        }

        public OptionsOrganizerWindow(OptionsOrganizerMod owner, OrganizerSettings settings)
        {
            this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            settings.EnsureDefaults();

            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnCancel = true;
            closeOnAccept = false;
            closeOnClickedOutside = false;
            doCloseX = true;
            draggable = true;
            resizeable = true;
            preventCameraMotion = true;

            RefreshInstalled();
        }

        public override void DoWindowContents(Rect inRect)
        {
            UpdateDrag(Event.current);

            Rect root = inRect.ContractedBy(6f);
            DrawToolbar(new Rect(root.x, root.y, root.width, ToolbarHeight));

            float bodyY = root.y + ToolbarHeight + 6f;
            float bodyHeight = Mathf.Max(80f, root.yMax - bodyY);
            Rect left = new Rect(root.x, bodyY, SidebarWidth, bodyHeight);
            Rect right = new Rect(left.xMax + 7f, bodyY,
                Mathf.Max(80f, root.xMax - left.xMax - 7f), bodyHeight);

            dropCategoryId = null;
            dropPackageId = null;
            dropCategoryOrderTargetId = null;
            DrawSidebar(left);
            DrawCards(right);
            FinishDrag(Event.current);
            DrawDragPreview(inRect);
        }

        private void DrawToolbar(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(4f);
            const float choiceWidth = 108f;
            const float refreshWidth = 32f;
            const float gap = 5f;
            float searchWidth = Mathf.Min(390f, Mathf.Max(150f,
                inner.width - 49f - choiceWidth * 4f - refreshWidth - gap * 5f));

            Widgets.Label(new Rect(inner.x, inner.y + 3f, 48f, 25f),
                "LillyModOptionsOrganizer_SearchLabel".Translate());
            searchText = Widgets.TextField(
                new Rect(inner.x + 49f, inner.y + 1f, searchWidth, 28f), searchText);

            float x = inner.x + 49f + searchWidth + gap;
            ToolbarButton(new Rect(x, inner.y + 1f, choiceWidth, 28f),
                "LillyModOptionsOrganizer_GroupBy".Translate() + ": " + GroupLabel(settings.GroupMode),
                OpenGroupMenu);
            x += choiceWidth + gap;
            ToolbarButton(new Rect(x, inner.y + 1f, choiceWidth, 28f),
                "LillyModOptionsOrganizer_TagFilter".Translate() + ": " + TagFilterSummary(),
                OpenTagFilterMenu);
            x += choiceWidth + gap;
            ToolbarButton(new Rect(x, inner.y + 1f, choiceWidth, 28f),
                "LillyModOptionsOrganizer_SortBy".Translate() + ": " + SortLabel(settings.SortMode),
                OpenSortMenu);
            x += choiceWidth + gap;
            ToolbarButton(new Rect(x, inner.y + 1f, choiceWidth, 28f),
                "LillyModOptionsOrganizer_Density".Translate() + ": " + DensityLabel(settings.CardDensity),
                OpenDensityMenu);
            x += choiceWidth + gap;

            if (Widgets.ButtonText(new Rect(x, inner.y + 1f, refreshWidth, 28f), "↻"))
                RefreshInstalled();

            Rect mergeSingleGroupsRect = new Rect(inner.x, inner.y + 30f,
                Mathf.Min(520f, inner.width - 8f), 24f);
            bool mergeSingleItemGroups = settings.MergeSingleItemGroups;
            bool wasGuiEnabled = GUI.enabled;
            GUI.enabled = wasGuiEnabled && settings.GroupMode != OrganizerGroupMode.None;
            Widgets.CheckboxLabeled(mergeSingleGroupsRect,
                "LillyModOptionsOrganizer_MergeSingleItemGroups".Translate(),
                ref mergeSingleItemGroups);
            GUI.enabled = wasGuiEnabled;
            TooltipHandler.TipRegion(mergeSingleGroupsRect,
                "LillyModOptionsOrganizer_MergeSingleItemGroupsTooltip".Translate());
            if (settings.GroupMode != OrganizerGroupMode.None
                && mergeSingleItemGroups != settings.MergeSingleItemGroups)
            {
                settings.MergeSingleItemGroups = mergeSingleItemGroups;
                listScroll = Vector2.zero;
                Save();
            }

            Rect status = new Rect(inner.xMax - 150f, inner.y + 2f, 144f, 24f);
            Text.Anchor = TextAnchor.MiddleRight;
            Widgets.Label(status, "LillyModOptionsOrganizer_SelectedCount".Translate(selected.Count));
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static void ToolbarButton(Rect rect, string label, Action action)
        {
            if (Widgets.ButtonText(rect, label))
                action?.Invoke();
        }

        private void DrawSidebar(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 22f),
                "LillyModOptionsOrganizer_Categories".Translate());
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(inner.x, inner.y + 21f, inner.width, 29f),
                "LillyModOptionsOrganizer_DragHelp".Translate());
            Text.Font = GameFont.Small;

            const float addHeight = 29f;
            float listY = inner.y + 51f;
            Rect listRect = new Rect(inner.x, listY, inner.width,
                Mathf.Max(70f, inner.height - 51f - addHeight - 5f));
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, listRect.width - 16f),
                Mathf.Max(listRect.height, (5 + settings.Categories.Count) * 29f + 24f));

            Widgets.BeginScrollView(listRect, ref categoryScroll, viewRect);
            float y = 4f;
            DrawSpecialRow(viewRect, ref y, AllView,
                "LillyModOptionsOrganizer_AllMods".Translate(), CountSpecial(AllView));
            DrawSpecialRow(viewRect, ref y, FavoritesView,
                "LillyModOptionsOrganizer_Favorites".Translate(), CountSpecial(FavoritesView));
            DrawSpecialRow(viewRect, ref y, RecentView,
                "LillyModOptionsOrganizer_Recent".Translate(), CountSpecial(RecentView));
            DrawSpecialRow(viewRect, ref y, UncategorizedView,
                "LillyModOptionsOrganizer_Uncategorized".Translate(), CountSpecial(UncategorizedView));
            DrawSpecialRow(viewRect, ref y, HiddenView,
                "LillyModOptionsOrganizer_Hidden".Translate(), CountSpecial(HiddenView));

            if (settings.Categories.Count > 0)
            {
                Widgets.DrawBoxSolid(new Rect(4f, y + 3f, viewRect.width - 8f, 1f),
                    new Color(0.55f, 0.55f, 0.55f, 0.6f));
                y += 9f;
            }

            DrawCategoryTree(viewRect, ref y, string.Empty, 0,
                new HashSet<string>(StringComparer.Ordinal));
            Widgets.EndScrollView();

            Rect add = new Rect(inner.x, inner.yMax - addHeight, inner.width, addHeight);
            if (Widgets.ButtonText(add, "LillyModOptionsOrganizer_AddCategory".Translate()))
                OpenCategoryNameDialog(string.Empty, null);
        }

        private void DrawSpecialRow(Rect viewRect, ref float y, string id, string label, int count)
        {
            Rect row = new Rect(3f, y, viewRect.width - 6f, 27f);
            DrawRowHighlight(row, selectedView == id);
            Widgets.Label(new Rect(row.x + 5f, row.y + 2f, row.width - 10f, 23f),
                Text.ClampTextWithEllipsis(row, label + " (" + count + ")"));
            if (Widgets.ButtonInvisible(row))
            {
                selectedView = id;
                listScroll = Vector2.zero;
                selected.Clear();
            }
            y += 29f;
        }

        private void DrawCategoryTree(Rect viewRect, ref float y, string parentId,
            int depth, HashSet<string> visited)
        {
            List<OrganizerCategory> children = settings.Categories
                .Where(category => string.Equals(category.ParentId ?? string.Empty, parentId,
                    StringComparison.Ordinal))
                .OrderBy(category => category.Order)
                .ThenBy(category => category.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (OrganizerCategory category in children)
            {
                if (category == null || !visited.Add(category.Id))
                    continue;

                Rect row = new Rect(3f, y, viewRect.width - 6f, 27f);
                DrawRowHighlight(row, selectedView == category.Id);
                bool isDropTarget = dragging && Mouse.IsOver(row);
                if (isDropTarget)
                {
                    dropCategoryId = category.Id;
                    DrawDropTargetHighlight(row);
                }

                bool isCategoryOrderTarget = categoryDragging
                    && !string.Equals(dragCategoryId, category.Id, StringComparison.Ordinal)
                    && settings.Categories.Any(item => item.Id == dragCategoryId
                        && string.Equals(item.ParentId ?? string.Empty, category.ParentId ?? string.Empty))
                    && Mouse.IsOver(row);
                if (isCategoryOrderTarget)
                {
                    dropCategoryOrderTargetId = category.Id;
                    dropCategoryOrderAfter = Event.current.mousePosition.y >= row.center.y;
                    Rect marker = new Rect(row.x + 22f,
                        dropCategoryOrderAfter ? row.yMax - 2f : row.y,
                        Mathf.Max(0f, row.width - 48f), 2f);
                    Widgets.DrawBoxSolid(marker, new Color(0.35f, 0.82f, 1f, 1f));
                }

                float indent = Mathf.Min(depth * 11f, row.width * 0.3f);
                float x = row.x + 4f + indent;
                bool hasChildren = settings.Categories.Any(item => item.ParentId == category.Id);
                if (hasChildren)
                {
                    Rect arrow = new Rect(x, row.y + 4f, 16f, 16f);
                    if (Widgets.ButtonImage(arrow,
                        category.Collapsed ? TexButton.Reveal : TexButton.Collapse, true, null))
                    {
                        category.Collapsed = !category.Collapsed;
                        Save();
                    }
                    x = arrow.xMax + 2f;
                }
                else
                {
                    x += 18f;
                }

                Rect dragGrip = new Rect(x, row.y + 2f, 18f, 23f);
                Widgets.DrawMenuSection(dragGrip);
                Text.Anchor = TextAnchor.MiddleCenter;
                Widgets.Label(dragGrip, "≡");
                Text.Anchor = TextAnchor.UpperLeft;
                TooltipHandler.TipRegion(dragGrip, "LillyModOptionsOrganizer_DragCategoryTooltip".Translate());

                Event e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && dragGrip.Contains(e.mousePosition))
                {
                    categoryDragCandidate = true;
                    categoryDragging = false;
                    categoryDragStart = e.mousePosition;
                    dragCategoryId = category.Id;
                    e.Use();
                }
                x = dragGrip.xMax + 3f;

                Rect editRect = new Rect(row.xMax - 25f, row.y + 1f, 22f, 25f);
                if (Widgets.ButtonText(editRect, "E"))
                    OpenCategoryEditor(category);
                TooltipHandler.TipRegion(editRect, "LillyModOptionsOrganizer_EditCategoryTooltip".Translate());

                string label = category.Name + " (" + CountInCategory(category.Id) + ")";
                float trailingWidth = 30f + (isDropTarget ? 55f : 0f);
                Rect labelRect = new Rect(x, row.y + 2f,
                    Mathf.Max(0f, row.xMax - x - trailingWidth), 23f);
                FrameworkLabelWidgets.DrawLabel(labelRect,
                    Text.ClampTextWithEllipsis(labelRect, label), category.LabelColorHex);

                if (isDropTarget)
                {
                    Rect dropLabel = new Rect(row.xMax - 54f, row.y + 2f, 50f, 23f);
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(dropLabel, "LillyModOptionsOrganizer_DropHere".Translate());
                    Text.Font = GameFont.Small;
                }
                TooltipHandler.TipRegion(row, category.Name);

                if (e.type == EventType.MouseDown && e.button == 1 && row.Contains(e.mousePosition))
                {
                    OpenCategoryContextMenu(category);
                    e.Use();
                }
                else if (!dragging && !categoryDragging && Widgets.ButtonInvisible(labelRect))
                {
                    SelectCategoryView(category.Id);
                }

                y += 29f;
                if (!category.Collapsed)
                    DrawCategoryTree(viewRect, ref y, category.Id, depth + 1, visited);
            }
        }

        private void SelectCategoryView(string categoryId)
        {
            selectedView = categoryId;
            listScroll = Vector2.zero;
            selected.Clear();
        }

        private static void DrawRowHighlight(Rect rect, bool selected)
        {
            if (selected) Widgets.DrawHighlightSelected(rect);
            else if (Mouse.IsOver(rect)) Widgets.DrawHighlight(rect);
        }

        private void DrawCards(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(5f);
            List<ModGroup> groups = BuildGroups();

            visibleUnique.Clear();
            var uniquePackageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ModGroup group in groups)
            foreach (InstalledOption item in group.Items)
                if (uniquePackageIds.Add(item.PackageId))
                    visibleUnique.Add(item);

            int columns = GetColumnCount(inner.width);
            float cardWidth = (inner.width - 18f - CardGap * (columns - 1)) / columns;
            float cardHeight = GetCardHeight();
            float totalHeight = 6f;
            foreach (ModGroup group in groups)
            {
                if (settings.GroupMode != OrganizerGroupMode.None)
                    totalHeight += GroupHeaderHeight;
                if (!settings.CollapsedGroupKeys.Contains(group.Key))
                {
                    int rows = Mathf.CeilToInt(group.Items.Count / (float)columns);
                    totalHeight += rows * cardHeight + Mathf.Max(0, rows - 1) * CardGap + 7f;
                }
            }

            Rect viewRect = new Rect(0f, 0f, Mathf.Max(0f, inner.width - 18f),
                Mathf.Max(inner.height, groups.Count == 0 ? 60f : totalHeight));
            Widgets.BeginScrollView(inner, ref listScroll, viewRect);

            // Draw only visible group headers and card rows. Large mod collections do
            // not rebuild every off-screen card on every GUI event.
            float visibleTop = Mathf.Max(0f, listScroll.y - GroupHeaderHeight - cardHeight - CardGap);
            float visibleBottom = listScroll.y + inner.height + GroupHeaderHeight + cardHeight + CardGap;
            float y = 4f;
            foreach (ModGroup group in groups)
            {
                if (settings.GroupMode != OrganizerGroupMode.None)
                {
                    Rect header = new Rect(2f, y, viewRect.width - 4f, GroupHeaderHeight - 2f);
                    bool collapsed = settings.CollapsedGroupKeys.Contains(group.Key);
                    if (header.yMax >= visibleTop && header.y <= visibleBottom)
                    {
                        DrawRowHighlight(header, false);
                        Widgets.Label(new Rect(header.x + 7f, header.y + 3f,
                            header.width - 14f, 20f),
                            (collapsed ? "▸ " : "▾ ") + group.Label + " (" + group.Items.Count + ")");
                        if (Widgets.ButtonInvisible(header))
                            ToggleGroup(group.Key);
                    }
                    y += GroupHeaderHeight;
                }

                if (settings.CollapsedGroupKeys.Contains(group.Key))
                    continue;

                int groupRows = Mathf.CeilToInt(group.Items.Count / (float)columns);
                float rowStride = cardHeight + CardGap;
                if (groupRows > 0 && y <= visibleBottom
                    && y + groupRows * rowStride >= visibleTop)
                {
                    int firstRow = Mathf.Clamp(
                        Mathf.FloorToInt((visibleTop - y) / rowStride) - 1,
                        0, groupRows - 1);
                    int lastRow = Mathf.Clamp(
                        Mathf.CeilToInt((visibleBottom - y) / rowStride) + 1,
                        firstRow, groupRows - 1);

                    for (int row = firstRow; row <= lastRow; row++)
                    {
                        int firstIndex = row * columns;
                        int endIndex = Math.Min(group.Items.Count, firstIndex + columns);
                        for (int i = firstIndex; i < endIndex; i++)
                        {
                            int col = i - firstIndex;
                            Rect card = new Rect(2f + col * (cardWidth + CardGap),
                                y + row * rowStride, cardWidth, cardHeight);
                            DrawCard(card, group.Items[i]);
                        }
                    }
                }

                y += groupRows * cardHeight + Mathf.Max(0, groupRows - 1) * CardGap + 7f;
            }

            if (groups.Count == 0)
                Widgets.Label(new Rect(12f, 12f, viewRect.width - 24f, 28f),
                    "LillyModOptionsOrganizer_NoResults".Translate());

            Widgets.EndScrollView();
            Widgets.Label(new Rect(inner.x + 4f, inner.yMax - 19f, inner.width - 8f, 17f),
                "LillyModOptionsOrganizer_VisibleCount".Translate(visibleUnique.Count, installed.Count));
        }

        private void DrawCard(Rect rect, InstalledOption item)
        {
            OrganizerModEntry entry = settings.GetOrCreateEntry(item.PackageId);
            bool isSelected = selected.Contains(item.PackageId);
            bool isDragSource = dragging && dragPackageIds != null
                && dragPackageIds.Contains(item.PackageId);
            bool isDropTarget = dragging && !isDragSource && Mouse.IsOver(rect);
            Widgets.DrawMenuSection(rect);
            DrawRowHighlight(rect, isSelected);
            if (isDragSource)
                DrawDragSourceHighlight(rect);
            if (isDropTarget)
            {
                dropPackageId = item.PackageId;
                DrawDropTargetHighlight(rect);
            }

            const float actionWidth = 22f;
            const float actionGap = 3f;
            float actionY = rect.y + 29f;
            float actionRight = rect.xMax - 7f;
            Rect star = new Rect(actionRight - actionWidth, actionY, actionWidth, 18f);
            string gitHubUrl = GetGitHubUrl(item);
            bool hasGitHubUrl = !gitHubUrl.NullOrEmpty();
            Rect gitHub = new Rect(star.x - actionGap - actionWidth, actionY, actionWidth, 18f);
            Rect workshop = new Rect((hasGitHubUrl ? gitHub.x : star.x)
                - actionGap - actionWidth, actionY, actionWidth, 18f);
            Rect folder = new Rect(workshop.x - actionGap - actionWidth, actionY, actionWidth, 18f);
            Rect editLabel = new Rect(folder.x - actionGap - actionWidth, actionY, actionWidth, 18f);

            string folderPath = GetModFolderPath(item);
            if (!folderPath.NullOrEmpty())
            {
                if (Widgets.ButtonText(folder, "F"))
                    OpenModFolder(folderPath);
            }
            else
            {
                Color previous = GUI.color;
                GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.55f);
                Widgets.Label(folder, "F");
                GUI.color = previous;
            }
            TooltipHandler.TipRegion(folder, folderPath.NullOrEmpty()
                ? "LillyModOptionsOrganizer_ModFolderUnavailable".Translate()
                : "LillyModOptionsOrganizer_OpenModFolder".Translate());

            if (Widgets.ButtonText(editLabel, "E"))
                RenameMod(item);
            TooltipHandler.TipRegion(editLabel,
                "LillyModOptionsOrganizer_EditModLabelTooltip".Translate());

            string workshopUrl = GetWorkshopUrl(item);
            if (!workshopUrl.NullOrEmpty())
            {
                if (Widgets.ButtonText(workshop, "↗"))
                    OpenWorkshopPage(workshopUrl);
            }
            else
            {
                Color previous = GUI.color;
                GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.55f);
                Widgets.Label(workshop, "↗");
                GUI.color = previous;
            }
            TooltipHandler.TipRegion(workshop, workshopUrl.NullOrEmpty()
                ? "LillyModOptionsOrganizer_WorkshopUnavailable".Translate()
                : "LillyModOptionsOrganizer_OpenWorkshop".Translate());

            if (hasGitHubUrl)
            {
                if (Widgets.ButtonText(gitHub, "G"))
                    OpenGitHubPage(gitHubUrl);
                TooltipHandler.TipRegion(gitHub,
                    "LillyModOptionsOrganizer_OpenGitHub".Translate());
            }

            bool isFavorite = owner.IsFavorite(item.PackageId);
            if (Widgets.ButtonText(star, isFavorite ? "★" : "☆"))
            {
                owner.SetFavorite(item.PackageId, !isFavorite);
                Save();
            }

            Rect iconRect = new Rect(rect.x + 7f, rect.y + 5f, 34f, 34f);
            Texture2D modIcon = GetModIcon(item);
            if (modIcon != null)
                Widgets.DrawTextureFitted(iconRect, modIcon, 1f);

            Rect name = new Rect(rect.x + 45f, rect.y + 5f,
                Mathf.Max(35f, rect.width - 52f), 24f);
            FrameworkLabelWidgets.DrawLabel(name,
                Text.ClampTextWithEllipsis(name, DisplayName(item)), entry.LabelColorHex);

            Rect author = new Rect(rect.x + 45f, rect.y + 29f,
                Mathf.Max(0f, editLabel.x - rect.x - 49f), 18f);
            Text.Font = GameFont.Tiny;
            string subtitle = item.Author.NullOrEmpty() ? item.MetadataName : item.Author;
            Widgets.Label(author, Text.ClampTextWithEllipsis(author, subtitle));

            Rect tagAdd = new Rect(rect.xMax - 27f, rect.yMax - 23f, 20f, 19f);
            Rect tags = new Rect(rect.x + 7f, rect.yMax - 23f,
                Mathf.Max(0f, tagAdd.x - rect.x - 10f), 19f);
            FrameworkTagWidgets.DrawChips(tags, settings.Tags,
                settings.TagAssignments.GetTagIds(item.PackageId), maxVisible: 4);
            if (Widgets.ButtonText(tagAdd, "+"))
                OpenTagSelectionForCard(item);
            Text.Font = GameFont.Small;
            TooltipHandler.TipRegion(rect, item.SettingsLabel + "\n" + item.PackageId + "\n" + item.Author);
            TooltipHandler.TipRegion(tagAdd, "LillyModOptionsOrganizer_ManageTags".Translate());

            HandleCardInput(rect, item);
        }

        private static string GetModFolderPath(InstalledOption item)
        {
            if (item == null)
                return string.Empty;
            if (item.ModFolderPathResolved)
                return item.ModFolderPath ?? string.Empty;

            item.ModFolderPath = ResolveModFolderPath(item);
            item.ModFolderPathResolved = true;
            return item.ModFolderPath;
        }

        private static string ResolveModFolderPath(InstalledOption item)
        {
            string[] candidates =
            {
                item?.Handle?.Content?.RootDir,
                ReadMetadataRoot(item?.Metadata ?? item?.Handle?.Content?.ModMetaData)
            };

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                try
                {
                    string fullPath = Path.GetFullPath(candidate);
                    if (Directory.Exists(fullPath))
                        return fullPath;
                }
                catch (Exception exception)
                {
                    Log.Warning("[Lilly Mod Options Organizer] Could not resolve the mod folder for "
                        + item?.PackageId + ": " + exception.Message);
                }
            }

            return string.Empty;
        }

        private static void OpenModFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                Messages.Message("LillyModOptionsOrganizer_ModFolderUnavailable".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                Log.Warning("[Lilly Mod Options Organizer] Could not open mod folder '"
                    + path + "': " + exception);
                Messages.Message("LillyModOptionsOrganizer_ModFolderOpenFailed".Translate(),
                    MessageTypeDefOf.RejectInput, false);
            }
        }

        private static string GetWorkshopUrl(InstalledOption item)
        {
            if (item == null)
                return string.Empty;
            if (item.WorkshopUrlResolved)
                return item.WorkshopUrl ?? string.Empty;

            item.WorkshopUrl = ResolveWorkshopUrl(item);
            item.WorkshopUrlResolved = true;
            return item.WorkshopUrl;
        }

        private static string GetGitHubUrl(InstalledOption item)
        {
            if (item == null)
                return string.Empty;
            if (item.GitHubUrlResolved)
                return item.GitHubUrl ?? string.Empty;

            item.GitHubUrl = ResolveGitHubUrl(item);
            item.GitHubUrlResolved = true;
            return item.GitHubUrl;
        }

        private static string ResolveGitHubUrl(InstalledOption item)
        {
            ModMetaData metadata = item?.Metadata ?? item?.Handle?.Content?.ModMetaData;
            string rawUrl = ReadMetadataString(metadata, "Url");
            if (string.IsNullOrWhiteSpace(rawUrl)
                || !Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                return string.Empty;

            string host = uri.Host;
            bool isGitHub = string.Equals(host, "github.com", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase);
            return isGitHub ? uri.AbsoluteUri : string.Empty;
        }

        private static string ResolveWorkshopUrl(InstalledOption item)
        {
            ModMetaData metadata = item?.Metadata ?? item?.Handle?.Content?.ModMetaData;
            if (metadata == null)
                return string.Empty;

            ulong workshopId;
            if (metadata.OnSteamWorkshop
                && TryParseWorkshopId(metadata.FolderName, out workshopId))
                return BuildWorkshopUrl(workshopId);

            string root = ReadMetadataRoot(metadata);
            if (metadata.OnSteamWorkshop && !root.NullOrEmpty())
            {
                try
                {
                    DirectoryInfo directory = new DirectoryInfo(root);
                    while (directory != null)
                    {
                        if (TryParseWorkshopId(directory.Name, out workshopId))
                            return BuildWorkshopUrl(workshopId);
                        directory = directory.Parent;
                    }
                }
                catch (Exception)
                {
                    // An inaccessible install path only disables this card action.
                }
            }

            if (!root.NullOrEmpty())
            {
                string[] publishedIdFiles =
                {
                    Path.Combine(root, "About", "PublishedFileId.txt"),
                    Path.Combine(root, "PublishedFileId.txt")
                };
                foreach (string path in publishedIdFiles)
                {
                    try
                    {
                        if (!File.Exists(path))
                            continue;
                        foreach (string line in File.ReadAllLines(path))
                            if (TryParseWorkshopId(line, out workshopId))
                                return BuildWorkshopUrl(workshopId);
                    }
                    catch (Exception exception)
                    {
                        Log.Warning("[Lilly Mod Options Organizer] Could not read Workshop ID for "
                            + item.PackageId + ": " + exception.Message);
                    }
                }
            }

            return string.Empty;
        }

        private static bool TryParseWorkshopId(string value, out ulong workshopId)
        {
            workshopId = 0UL;
            if (string.IsNullOrWhiteSpace(value))
                return false;
            string candidate = value.Trim();
            return candidate.Length >= 6
                && ulong.TryParse(candidate, NumberStyles.None, CultureInfo.InvariantCulture, out workshopId)
                && workshopId > 0UL;
        }

        private static string BuildWorkshopUrl(ulong workshopId)
        {
            return "https://steamcommunity.com/sharedfiles/filedetails/?id="
                + workshopId.ToString(CultureInfo.InvariantCulture);
        }

        private static void OpenWorkshopPage(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                Log.Warning("[Lilly Mod Options Organizer] Could not open Steam Workshop page: " + exception);
                Messages.Message("LillyModOptionsOrganizer_WorkshopOpenFailed".Translate(),
                    MessageTypeDefOf.RejectInput, false);
            }
        }

        private static void OpenGitHubPage(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception exception)
            {
                Log.Warning("[Lilly Mod Options Organizer] Could not open GitHub page: " + exception);
                Messages.Message("LillyModOptionsOrganizer_GitHubOpenFailed".Translate(),
                    MessageTypeDefOf.RejectInput, false);
            }
        }

        private static Texture2D GetModIcon(InstalledOption item)
        {
            if (item == null)
                return null;
            if (item.IconResolved)
                return item.Icon;

            item.IconResolved = true;
            try
            {
                // ModMetaData.Icon resolves modIconPath first, then About/ModIcon.png,
                // and finally RimWorld's standard generic mod icon.
                ModMetaData metadata = item.Metadata ?? item.Handle?.Content?.ModMetaData;
                item.Icon = metadata?.Icon ?? Widgets.PlaceholderIconTex;
            }
            catch (Exception exception)
            {
                item.Icon = Widgets.PlaceholderIconTex;
                Log.Warning("[Lilly Mod Options Organizer] Could not load the mod icon for "
                    + item.PackageId + ": " + exception);
            }
            return item.Icon;
        }

        private static void DrawDragSourceHighlight(Rect rect)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.30f, 0.72f, 1f, 0.95f);
            Widgets.DrawBox(rect, 3);
            GUI.color = previous;
        }

        private static void DrawDropTargetHighlight(Rect rect)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.24f, 0.68f, 1f, 0.18f);
            Widgets.DrawBoxSolid(rect, GUI.color);
            GUI.color = new Color(0.40f, 0.82f, 1f, 1f);
            Widgets.DrawBox(rect, 3);
            GUI.color = previous;
        }

        private void DrawDragPreview(Rect bounds)
        {
            if (categoryDragging)
            {
                OrganizerCategory movingCategory = settings.Categories.FirstOrDefault(
                    item => item.Id == dragCategoryId);
                if (movingCategory == null)
                    return;

                string categorySummary = "LillyModOptionsOrganizer_DragCategoryPreview".Translate(
                    movingCategory.Name);
                if (!string.IsNullOrEmpty(dropCategoryOrderTargetId))
                {
                    OrganizerCategory targetCategory = settings.Categories.FirstOrDefault(
                        item => item.Id == dropCategoryOrderTargetId);
                    if (targetCategory != null)
                        categorySummary += (dropCategoryOrderAfter ? " ↓ " : " ↑ ") + targetCategory.Name;
                }
                DrawDragPreviewLabel(bounds, categorySummary);
                return;
            }

            if (!dragging || dragPackageIds == null || dragPackageIds.Count == 0)
                return;

            InstalledOption first = installed.FirstOrDefault(item =>
                string.Equals(item.PackageId, dragPackageIds[0], StringComparison.OrdinalIgnoreCase));
            string name = first == null
                ? dragPackageIds[0]
                : settings.GetDisplayName(first.PackageId, first.SettingsLabel);
            string summary = dragPackageIds.Count == 1
                ? name
                : name + " 외 " + (dragPackageIds.Count - 1) + "개";

            if (!string.IsNullOrEmpty(dropCategoryId))
            {
                OrganizerCategory category = settings.Categories.FirstOrDefault(
                    item => item.Id == dropCategoryId);
                if (category != null)
                    summary += " → " + category.Name;
            }
            else if (!string.IsNullOrEmpty(dropPackageId))
            {
                InstalledOption target = installed.FirstOrDefault(item =>
                    string.Equals(item.PackageId, dropPackageId, StringComparison.OrdinalIgnoreCase));
                if (target != null)
                    summary += " → " + settings.GetDisplayName(target.PackageId, target.SettingsLabel);
            }

            string label = "LillyModOptionsOrganizer_DragPreview".Translate(summary);
            DrawDragPreviewLabel(bounds, label);
        }

        private static void DrawDragPreviewLabel(Rect bounds, string label)
        {
            float width = Mathf.Min(370f, Mathf.Max(180f, bounds.width - 12f));
            const float height = 34f;
            Vector2 mouse = Event.current.mousePosition;
            float x = Mathf.Clamp(mouse.x + 16f, bounds.xMin + 4f, bounds.xMax - width - 4f);
            float y = Mathf.Clamp(mouse.y + 18f, bounds.yMin + 4f, bounds.yMax - height - 4f);
            Rect preview = new Rect(x, y, width, height);
            Widgets.DrawMenuSection(preview);
            Rect labelRect = preview.ContractedBy(6f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, Text.ClampTextWithEllipsis(labelRect, label));
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void HandleCardInput(Rect rect, InstalledOption item)
        {
            Event e = Event.current;
            if (e.type != EventType.MouseDown || !rect.Contains(e.mousePosition))
                return;

            if (e.button == 1)
            {
                OpenModContextMenu(item);
                e.Use();
                return;
            }
            if (e.button != 0)
                return;

            if (e.control)
            {
                if (!selected.Add(item.PackageId))
                    selected.Remove(item.PackageId);
                selectionAnchor = item.PackageId;
                e.Use();
                return;
            }
            if (e.shift)
            {
                SelectRange(item.PackageId);
                e.Use();
                return;
            }

            if (!selected.Contains(item.PackageId))
            {
                selected.Clear();
                selected.Add(item.PackageId);
            }
            selectionAnchor = item.PackageId;
            pendingClick = item.PackageId;
            dragPackageIds = selected.ToList();
            dragStart = e.mousePosition;
            dragCandidate = true;
            dragging = false;
            e.Use();
        }

        private void UpdateDrag(Event e)
        {
            if (e == null)
                return;

            if (categoryDragCandidate)
            {
                if (e.type == EventType.MouseDrag)
                {
                    if (!categoryDragging
                        && (e.mousePosition - categoryDragStart).sqrMagnitude > 64f)
                        categoryDragging = true;
                    if (categoryDragging)
                        e.Use();
                }
                return;
            }

            if (!dragCandidate || e.type != EventType.MouseDrag)
                return;
            if (!dragging && (e.mousePosition - dragStart).sqrMagnitude > 64f)
                dragging = true;
            if (dragging) e.Use();
        }

        private void FinishDrag(Event e)
        {
            if (e == null || e.type != EventType.MouseUp || e.button != 0)
                return;

            if (categoryDragCandidate)
            {
                if (categoryDragging)
                {
                    if (!string.IsNullOrEmpty(dropCategoryOrderTargetId)
                        && settings.MoveCategory(dragCategoryId, dropCategoryOrderTargetId,
                            dropCategoryOrderAfter))
                        Save();
                }
                else if (!string.IsNullOrEmpty(dragCategoryId))
                {
                    SelectCategoryView(dragCategoryId);
                }

                categoryDragCandidate = false;
                categoryDragging = false;
                dragCategoryId = null;
                dropCategoryOrderTargetId = null;
                e.Use();
                return;
            }

            if (!dragCandidate)
                return;

            if (dragging)
            {
                if (!string.IsNullOrEmpty(dropCategoryId))
                {
                    bool move = e.shift;
                    foreach (string id in dragPackageIds ?? new List<string>())
                        settings.SetCategoryMembership(id, dropCategoryId, true, move);
                    Save();
                }
                else if (!string.IsNullOrEmpty(dropPackageId))
                {
                    ReorderManualEntries(dragPackageIds, dropPackageId);
                }
            }
            else if (!string.IsNullOrEmpty(pendingClick))
            {
                InstalledOption target = installed.FirstOrDefault(item => item.PackageId == pendingClick);
                if (target != null) OpenModSettings(target);
            }

            dragCandidate = false;
            dragging = false;
            pendingClick = null;
            dragPackageIds = null;
            dropCategoryId = null;
            dropPackageId = null;
            e.Use();
        }

        private void ReorderManualEntries(List<string> packageIds, string targetPackageId)
        {
            if (packageIds == null || packageIds.Count == 0 || packageIds.Contains(targetPackageId))
                return;

            List<OrganizerModEntry> ordered = settings.ModEntries
                .OrderBy(entry => entry.ManualOrder)
                .ThenBy(entry => entry.PackageId, StringComparer.OrdinalIgnoreCase)
                .ToList();
            List<OrganizerModEntry> moving = ordered.Where(entry =>
                packageIds.Contains(entry.PackageId, StringComparer.OrdinalIgnoreCase)).ToList();
            if (moving.Count == 0) return;

            ordered.RemoveAll(entry => packageIds.Contains(entry.PackageId, StringComparer.OrdinalIgnoreCase));
            int targetIndex = ordered.FindIndex(entry =>
                string.Equals(entry.PackageId, targetPackageId, StringComparison.OrdinalIgnoreCase));
            if (targetIndex < 0) targetIndex = ordered.Count;
            ordered.InsertRange(targetIndex, moving);
            for (int i = 0; i < ordered.Count; i++)
                ordered[i].ManualOrder = i;

            settings.SortMode = OrganizerSortMode.Manual;
            Save();
            owner.RefreshFavoriteShortcuts();
        }

        private void SelectRange(string packageId)
        {
            if (string.IsNullOrEmpty(selectionAnchor))
            {
                selected.Add(packageId);
                selectionAnchor = packageId;
                return;
            }

            int first = visibleUnique.FindIndex(item => item.PackageId == selectionAnchor);
            int last = visibleUnique.FindIndex(item => item.PackageId == packageId);
            if (first < 0 || last < 0)
            {
                selected.Add(packageId);
                return;
            }

            selected.Clear();
            for (int i = Math.Min(first, last); i <= Math.Max(first, last); i++)
                selected.Add(visibleUnique[i].PackageId);
        }

        private void OpenModSettings(InstalledOption item)
        {
            if (item?.Handle == null) return;
            owner.OpenModSettings(item.Handle, item.PackageId);
        }

        private void OpenTagSelectionForCard(InstalledOption item)
        {
            List<string> targets = selected.Contains(item.PackageId) && selected.Count > 0
                ? selected.ToList() : new List<string> { item.PackageId };
            OpenTagSelection(targets);
        }

        private void OpenTagSelection(List<string> targets)
        {
            Find.WindowStack.Add(new FrameworkTagSelectionWindow(
                settings.Tags, settings.TagAssignments, targets, Save,
                "LillyModOptionsOrganizer_ManageTags".Translate()));
        }

        private void OpenModContextMenu(InstalledOption item)
        {
            List<string> targets = selected.Contains(item.PackageId) && selected.Count > 0
                ? selected.ToList() : new List<string> { item.PackageId };
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("LillyModOptionsOrganizer_OpenSettings".Translate(), () => OpenModSettings(item)),
                new FloatMenuOption("LillyModOptionsOrganizer_ToggleFavorite".Translate(), () =>
                {
                    bool next = !owner.IsFavorite(item.PackageId);
                    foreach (string id in targets) owner.SetFavorite(id, next);
                    Save();
                }),
                new FloatMenuOption("LillyModOptionsOrganizer_Rename".Translate(), () => RenameMod(item)),
                new FloatMenuOption("LillyModOptionsOrganizer_AddToCategory".Translate(), () => CategoryAssignmentMenu(targets, false)),
                new FloatMenuOption("LillyModOptionsOrganizer_MoveToCategory".Translate(), () => CategoryAssignmentMenu(targets, true)),
                new FloatMenuOption("LillyModOptionsOrganizer_ManageTags".Translate(), () =>
                    OpenTagSelection(targets)),
                new FloatMenuOption("LillyModOptionsOrganizer_ToggleHidden".Translate(), () =>
                {
                    bool next = !settings.GetOrCreateEntry(item.PackageId).Hidden;
                    foreach (string id in targets) settings.GetOrCreateEntry(id).Hidden = next;
                    Save();
                })
            };

            if (!IsSpecialView(selectedView) && selectedView != AllView)
                options.Add(new FloatMenuOption("LillyModOptionsOrganizer_RemoveFromCategory".Translate(), () =>
                {
                    foreach (string id in targets)
                        settings.SetCategoryMembership(id, selectedView, false, false);
                    Save();
                }));

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void RenameMod(InstalledOption item)
        {
            if (item == null)
                return;

            OrganizerModEntry entry = settings.GetOrCreateEntry(item.PackageId);
            Find.WindowStack.Add(new FrameworkLabelEditorWindow(
                "LillyModOptionsOrganizer_EditModLabelTitle".Translate().ToString(),
                DisplayName(item),
                entry.LabelColorHex,
                (name, colorHex) =>
                {
                    entry.CustomDisplayName = string.Equals(
                        name, item.SettingsLabel, StringComparison.Ordinal)
                        ? string.Empty
                        : name;
                    entry.LabelColorHex = colorHex ?? string.Empty;
                    Save();
                    owner.RefreshFavoriteShortcuts();
                    return true;
                }));
        }

        private void CategoryAssignmentMenu(List<string> packageIds, bool move)
        {
            List<FloatMenuOption> options = settings.Categories.OrderBy(category => category.Order)
                .Select(category => new FloatMenuOption(category.Name, () =>
                {
                    foreach (string id in packageIds)
                        settings.SetCategoryMembership(id, category.Id, true, move);
                    Save();
                })).ToList();

            if (options.Count == 0)
            {
                Messages.Message("LillyModOptionsOrganizer_NoCategories".Translate(),
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenCategoryContextMenu(OrganizerCategory category)
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("LillyModOptionsOrganizer_AddChildCategory".Translate(),
                    () => OpenCategoryNameDialog(category.Id, null)),
                new FloatMenuOption("LillyModOptionsOrganizer_RenameCategory".Translate(),
                    () => OpenCategoryNameDialog(null, category)),
                new FloatMenuOption("LillyModOptionsOrganizer_DeleteCategory".Translate(),
                    () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "LillyModOptionsOrganizer_DeleteCategoryConfirm".Translate(category.Name),
                        () =>
                        {
                            settings.RemoveCategory(category.Id);
                            if (selectedView == category.Id) selectedView = AllView;
                            Save();
                        })))
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenCategoryEditor(OrganizerCategory category)
        {
            if (category == null)
                return;

            string categoryId = category.Id;
            Find.WindowStack.Add(new FrameworkLabelEditorWindow(
                "LillyModOptionsOrganizer_EditCategoryTitle".Translate(),
                category.Name,
                category.LabelColorHex,
                (name, colorHex) =>
                {
                    if (!settings.TryRenameCategory(categoryId, name))
                        return false;

                    OrganizerCategory updated = settings.Categories.FirstOrDefault(
                        item => item.Id == categoryId);
                    if (updated == null)
                        return false;

                    updated.LabelColorHex = colorHex ?? string.Empty;
                    Save();
                    return true;
                }));
        }

        private void OpenCategoryNameDialog(string parentId, OrganizerCategory rename)
        {
            if (rename == null)
            {
                Find.WindowStack.Add(new FrameworkLabelEditorWindow(
                    "LillyModOptionsOrganizer_AddCategoryTitle".Translate(),
                    string.Empty,
                    string.Empty,
                    (name, colorHex) =>
                    {
                        if (!settings.TryCreateCategory(name, parentId, out OrganizerCategory created))
                            return false;

                        created.LabelColorHex = colorHex ?? string.Empty;
                        Save();
                        return true;
                    }));
                return;
            }

            Find.WindowStack.Add(new OrganizerTextInputWindow(
                "LillyModOptionsOrganizer_RenameCategoryTitle".Translate(),
                rename.Name,
                name =>
                {
                    if (!settings.TryRenameCategory(rename.Id, name))
                    {
                        Messages.Message("LillyModOptionsOrganizer_DuplicateCategory".Translate(),
                            MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    Save();
                }));
        }

        private void OpenGroupMenu()
        {
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                GroupOption(OrganizerGroupMode.None),
                GroupOption(OrganizerGroupMode.Author),
                GroupOption(OrganizerGroupMode.Source),
                GroupOption(OrganizerGroupMode.Tag)
            }));
        }

        private FloatMenuOption GroupOption(OrganizerGroupMode mode)
        {
            return new FloatMenuOption(GroupLabel(mode), () =>
            {
                settings.GroupMode = mode;
                listScroll = Vector2.zero;
                Save();
            });
        }

        private string TagFilterSummary()
        {
            if (settings.SelectedTagFilterIds.Count == 0)
                return "LillyModOptionsOrganizer_TagFilterAll".Translate();
            return settings.SelectedTagFilterIds.Count + " / "
                + (settings.TagFilterMode == FrameworkTagFilterMode.All
                    ? "LillyModOptionsOrganizer_TagFilterAllSelected".Translate()
                    : "LillyModOptionsOrganizer_TagFilterAnySelected".Translate());
        }

        private void OpenTagFilterMenu()
        {
            var options = new List<FloatMenuOption>
            {
                new FloatMenuOption("LillyModOptionsOrganizer_TagFilterClear".Translate(), () =>
                {
                    settings.SelectedTagFilterIds.Clear();
                    Save();
                }),
                new FloatMenuOption("LillyModOptionsOrganizer_TagFilterAny".Translate(), () =>
                {
                    settings.TagFilterMode = FrameworkTagFilterMode.Any;
                    Save();
                }),
                new FloatMenuOption("LillyModOptionsOrganizer_TagFilterAllMode".Translate(), () =>
                {
                    settings.TagFilterMode = FrameworkTagFilterMode.All;
                    Save();
                })
            };

            foreach (FrameworkTagDefinition tag in settings.Tags.GetOrderedTags())
            {
                FrameworkTagDefinition captured = tag;
                bool isSelected = settings.SelectedTagFilterIds.Contains(captured.Id, StringComparer.Ordinal);
                string label = (isSelected ? "✓ " : string.Empty) + captured.Name;
                options.Add(new FloatMenuOption(label, () =>
                {
                    if (!settings.SelectedTagFilterIds.Remove(captured.Id))
                        settings.SelectedTagFilterIds.Add(captured.Id);
                    Save();
                }));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void OpenSortMenu()
        {
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                SortOption(OrganizerSortMode.Manual),
                SortOption(OrganizerSortMode.Name),
                SortOption(OrganizerSortMode.Author),
                SortOption(OrganizerSortMode.Recent)
            }));
        }

        private FloatMenuOption SortOption(OrganizerSortMode mode)
        {
            return new FloatMenuOption(SortLabel(mode), () =>
            {
                settings.SortMode = mode;
                listScroll = Vector2.zero;
                Save();
            });
        }

        private void OpenDensityMenu()
        {
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                DensityOption(OrganizerCardDensity.Spacious),
                DensityOption(OrganizerCardDensity.Normal),
                DensityOption(OrganizerCardDensity.Compact)
            }));
        }

        private FloatMenuOption DensityOption(OrganizerCardDensity mode)
        {
            return new FloatMenuOption(DensityLabel(mode), () =>
            {
                settings.CardDensity = mode;
                listScroll = Vector2.zero;
                Save();
            });
        }

        private List<ModGroup> BuildGroups()
        {
            List<InstalledOption> filtered = installed.Where(MatchesView)
                .Where(MatchesSearch).Where(MatchesTagFilter).ToList();

            switch (settings.SortMode)
            {
                case OrganizerSortMode.Manual:
                    filtered = filtered.OrderBy(item => settings.GetOrCreateEntry(item.PackageId).ManualOrder)
                        .ThenBy(DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
                    break;
                case OrganizerSortMode.Author:
                    filtered = filtered.OrderBy(item => item.Author, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
                    break;
                case OrganizerSortMode.Recent:
                    filtered = filtered.OrderByDescending(item =>
                            settings.GetOrCreateEntry(item.PackageId).LastOpenedUtc, StringComparer.Ordinal)
                        .ThenBy(DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
                    break;
                default:
                    filtered = filtered.OrderBy(DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
                    break;
            }

            var groups = new List<ModGroup>();
            if (settings.GroupMode == OrganizerGroupMode.None)
            {
                if (filtered.Count > 0) groups.Add(new ModGroup("__ALL_GROUP__", string.Empty, filtered));
                return groups;
            }

            if (settings.GroupMode == OrganizerGroupMode.Tag)
            {
                var tagged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (FrameworkTagDefinition tag in settings.Tags.GetOrderedTags())
                {
                    List<InstalledOption> members = filtered.Where(item =>
                        settings.TagAssignments.IsAssigned(item.PackageId, tag.Id)).ToList();
                    if (members.Count == 0) continue;
                    foreach (InstalledOption member in members) tagged.Add(member.PackageId);
                    groups.Add(new ModGroup("tag:" + tag.Id, tag.Name, members));
                }

                List<InstalledOption> untagged = filtered.Where(item => !tagged.Contains(item.PackageId)).ToList();
                if (untagged.Count > 0)
                    groups.Add(new ModGroup("__NO_TAG__", "LillyModOptionsOrganizer_NoTag".Translate(), untagged));
                groups = groups.OrderBy(group => group.Label, StringComparer.OrdinalIgnoreCase).ToList();
                return MergeSingleItemGroups(groups, filtered);
            }

            IEnumerable<IGrouping<string, InstalledOption>> grouped =
                settings.GroupMode == OrganizerGroupMode.Author
                    ? filtered.GroupBy(item => item.Author.NullOrEmpty() ? "Unknown" : item.Author, StringComparer.OrdinalIgnoreCase)
                    : filtered.GroupBy(item => item.Source.NullOrEmpty() ? "Unknown" : item.Source, StringComparer.OrdinalIgnoreCase);

            foreach (IGrouping<string, InstalledOption> group in grouped)
                groups.Add(new ModGroup(settings.GroupMode + ":" + group.Key, group.Key, group.ToList()));
            groups = groups.OrderBy(group => group.Label, StringComparer.OrdinalIgnoreCase).ToList();
            return MergeSingleItemGroups(groups, filtered);
        }

        private List<ModGroup> MergeSingleItemGroups(
            List<ModGroup> groups, List<InstalledOption> sortedFiltered)
        {
            if (!settings.MergeSingleItemGroups || settings.GroupMode == OrganizerGroupMode.None)
                return groups;

            List<ModGroup> singleItemGroups = groups
                .Where(group => group.Items.Count == 1)
                .ToList();
            if (singleItemGroups.Count < 2)
                return groups;

            var singlePackageIds = new HashSet<string>(
                singleItemGroups.Select(group => group.Items[0].PackageId),
                StringComparer.OrdinalIgnoreCase);
            List<InstalledOption> mergedItems = sortedFiltered
                .Where(item => singlePackageIds.Contains(item.PackageId))
                .ToList();
            if (mergedItems.Count == 0)
                return groups;

            var result = groups.Where(group => group.Items.Count != 1).ToList();
            result.Add(new ModGroup(
                settings.GroupMode + ":__SINGLE_ITEM_GROUPS__",
                "LillyModOptionsOrganizer_SingleItemGroupBucket".Translate(),
                mergedItems));
            return result;
        }

        private bool MatchesView(InstalledOption item)
        {
            OrganizerModEntry entry = settings.FindEntry(item.PackageId);
            if (selectedView == HiddenView) return entry != null && entry.Hidden;
            if (entry != null && entry.Hidden) return false;
            if (selectedView == AllView) return true;
            if (selectedView == FavoritesView) return owner.IsFavorite(item.PackageId);
            if (selectedView == RecentView) return entry != null && !entry.LastOpenedUtc.NullOrEmpty();
            if (selectedView == UncategorizedView) return entry == null || entry.CategoryIds.Count == 0;
            return entry != null && entry.CategoryIds.Contains(selectedView, StringComparer.Ordinal);
        }

        private bool MatchesTagFilter(InstalledOption item)
        {
            return FrameworkTagFilter.Matches(
                settings.TagAssignments.GetTagIds(item.PackageId),
                settings.SelectedTagFilterIds,
                settings.TagFilterMode);
        }

        private bool MatchesSearch(InstalledOption item)
        {
            if (searchText.NullOrEmpty()) return true;
            string query = searchText.Trim();
            if (query.Length == 0) return true;

            if (Contains(DisplayName(item), query) || Contains(item.SettingsLabel, query)
                || Contains(item.MetadataName, query) || Contains(item.Author, query)
                || Contains(item.PackageId, query) || Contains(item.Source, query))
                return true;

            foreach (string tagId in settings.TagAssignments.GetTagIds(item.PackageId))
            {
                FrameworkTagDefinition tag = settings.Tags.Find(tagId);
                if (tag != null && Contains(tag.Name, query)) return true;
            }
            return false;
        }

        private string DisplayName(InstalledOption item)
        {
            return settings.GetDisplayName(item.PackageId, item.SettingsLabel);
        }

        private static bool Contains(string source, string query)
        {
            return !string.IsNullOrEmpty(source)
                && source.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private int GetColumnCount(float width)
        {
            float minWidth = settings.CardDensity == OrganizerCardDensity.Spacious ? 500f
                : settings.CardDensity == OrganizerCardDensity.Compact ? 290f : 400f;
            return Mathf.Clamp(Mathf.FloorToInt((width - 18f + CardGap) / (minWidth + CardGap)), 2, 6);
        }

        private float GetCardHeight()
        {
            return settings.CardDensity == OrganizerCardDensity.Spacious ? 100f
                : settings.CardDensity == OrganizerCardDensity.Compact ? 78f : 88f;
        }

        private int CountInCategory(string id)
        {
            return installed.Count(item => settings.IsInCategory(item.PackageId, id));
        }

        private int CountSpecial(string id)
        {
            if (id == FavoritesView)
                return installed.Count(item => owner.IsFavorite(item.PackageId)
                    && settings.FindEntry(item.PackageId)?.Hidden != true);
            if (id == RecentView)
                return installed.Count(item =>
                {
                    OrganizerModEntry entry = settings.FindEntry(item.PackageId);
                    return entry != null && !entry.LastOpenedUtc.NullOrEmpty() && !entry.Hidden;
                });
            if (id == UncategorizedView)
                return installed.Count(item =>
                {
                    OrganizerModEntry entry = settings.FindEntry(item.PackageId);
                    return (entry == null || entry.CategoryIds.Count == 0) && (entry == null || !entry.Hidden);
                });
            if (id == HiddenView)
                return installed.Count(item => settings.FindEntry(item.PackageId)?.Hidden == true);
            return installed.Count(item => settings.FindEntry(item.PackageId)?.Hidden != true);
        }

        private void ToggleGroup(string key)
        {
            if (!settings.CollapsedGroupKeys.Remove(key))
                settings.CollapsedGroupKeys.Add(key);
            Save();
        }

        private void RefreshInstalled()
        {
            installed.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Mod handle in LoadedModManager.ModHandles)
            {
                if (handle == null || handle.Content == null) continue;

                string settingsLabel;
                try { settingsLabel = handle.SettingsCategory(); }
                catch (Exception exception)
                {
                    Log.Warning("[Lilly Mod Options Organizer] A mod settings category could not be read: " + exception);
                    continue;
                }
                if (settingsLabel.NullOrEmpty()) continue;

                ModMetaData meta = FindMetadataForHandle(handle);
                string packageId = meta?.PackageId;
                if (packageId.NullOrEmpty())
                    packageId = GetFallbackPackageId(handle.Content.RootDir);
                if (packageId.NullOrEmpty() || !seen.Add(packageId)) continue;

                installed.Add(new InstalledOption
                {
                    Handle = handle,
                    Metadata = meta,
                    PackageId = packageId,
                    SettingsLabel = settingsLabel,
                    MetadataName = meta?.Name ?? handle.Content.Name,
                    Author = ReadMetadataString(meta, "Author"),
                    Source = ReadMetadataString(meta, "Source")
                });
                settings.GetOrCreateEntry(packageId);
            }
            owner.RefreshFavoriteShortcuts();
            Save();
        }

        internal static Dialog_ModSettings CreateSelectedModSettingsDialog(Mod mod)
        {
            if (mod == null)
                return null;

            try
            {
                // RimWorld builds expose different Dialog_ModSettings constructors.
                // Prefer the selected-Mod constructor when present; keep a parameterless
                // fallback for builds that still expose it.
                ConstructorInfo selectedConstructor = typeof(Dialog_ModSettings).GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(Mod) }, null);

                Dialog_ModSettings dialog = selectedConstructor != null
                    ? selectedConstructor.Invoke(new object[] { mod }) as Dialog_ModSettings
                    : Activator.CreateInstance(typeof(Dialog_ModSettings), true) as Dialog_ModSettings;
                if (dialog == null)
                    return null;

                if (SelectedModField != null)
                    SelectedModField.SetValue(dialog, mod);
                else if (selectedConstructor == null)
                    Log.Warning("[Lilly Mod Options Organizer] Dialog_ModSettings has no selected-Mod constructor or selMod field.");

                return dialog;
            }
            catch (Exception exception)
            {
                Log.Error("[Lilly Mod Options Organizer] Could not open the selected mod settings window: " + exception);
                return null;
            }
        }

        internal static ModMetaData FindMetadataForHandle(Mod handle)
        {
            if (handle?.Content == null)
                return null;

            string contentRoot = NormalizePath(handle.Content.RootDir);
            if (contentRoot.Length > 0)
            {
                foreach (ModMetaData metadata in ModLister.AllInstalledMods)
                {
                    string metadataRoot = ReadMetadataRoot(metadata);
                    if (metadataRoot.Length > 0
                        && string.Equals(contentRoot, NormalizePath(metadataRoot),
                            StringComparison.OrdinalIgnoreCase))
                        return metadata;
                }
            }

            // Some installations expose different physical paths for the same mod.
            // Name is only a fallback for metadata lookup; it is never stored as identity.
            return ModLister.AllInstalledMods.FirstOrDefault(metadata =>
                metadata != null
                && string.Equals(metadata.Name, handle.Content.Name,
                    StringComparison.OrdinalIgnoreCase));
        }

        private static string ReadMetadataRoot(ModMetaData metadata)
        {
            if (metadata == null)
                return string.Empty;

            try
            {
                PropertyInfo property = metadata.GetType().GetProperty(
                    "RootDir", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object value = property?.GetValue(metadata, null);
                if (value is DirectoryInfo directory)
                    return directory.FullName;
                if (value is string path)
                    return path;

                FieldInfo field = metadata.GetType().GetField(
                    "rootDirInt", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                value = field?.GetValue(metadata);
                if (value is DirectoryInfo fieldDirectory)
                    return fieldDirectory.FullName;
                if (value is string fieldPath)
                    return fieldPath;
            }
            catch (Exception exception)
            {
                Log.Warning("[Lilly Mod Options Organizer] Could not inspect mod metadata path: " + exception);
            }

            return string.Empty;
        }

        private static string ReadMetadataString(object instance, string memberName)
        {
            if (instance == null || string.IsNullOrWhiteSpace(memberName))
                return string.Empty;

            try
            {
                Type type = instance.GetType();
                PropertyInfo property = type.GetProperty(memberName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.IgnoreCase);
                object value = property?.GetValue(instance, null);
                if (value != null)
                    return value.ToString();

                FieldInfo field = type.GetField(memberName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                    | BindingFlags.IgnoreCase);
                value = field?.GetValue(instance);
                if (value != null)
                    return value.ToString();

                // ModMetaData implementations commonly keep About.xml values in a
                // private nested metadata record. Resolve author through that record.
                FieldInfo metadataField = type.GetField("meta",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object metadata = metadataField?.GetValue(instance);
                if (metadata != null)
                {
                    Type metadataType = metadata.GetType();
                    PropertyInfo nestedProperty = metadataType.GetProperty(memberName,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.IgnoreCase);
                    value = nestedProperty?.GetValue(metadata, null);
                    if (value != null)
                        return value.ToString();

                    FieldInfo nestedField = metadataType.GetField(memberName,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                        | BindingFlags.IgnoreCase);
                    value = nestedField?.GetValue(metadata);
                    if (value != null)
                        return value.ToString();
                }
            }
            catch (Exception exception)
            {
                Log.Warning("[Lilly Mod Options Organizer] Could not read mod metadata member '" +
                    memberName + "': " + exception);
            }

            return string.Empty;
        }

        internal static string GetFallbackPackageId(string modRoot)
        {
            if (string.IsNullOrWhiteSpace(modRoot))
                return string.Empty;

            try
            {
                string normalized = modRoot.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
                return "folder:" + Path.GetFileName(normalized);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            try
            {
                return Path.GetFullPath(path)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return string.Empty;
            }
        }

        private void Save()
        {
            settings.EnsureDefaults();
            owner.WriteSettings();
        }

        private static bool IsSpecialView(string id)
        {
            return id == AllView || id == FavoritesView || id == RecentView
                || id == UncategorizedView || id == HiddenView;
        }

        private static string GroupLabel(OrganizerGroupMode mode)
        {
            switch (mode)
            {
                case OrganizerGroupMode.Author: return "LillyModOptionsOrganizer_GroupAuthor".Translate();
                case OrganizerGroupMode.Source: return "LillyModOptionsOrganizer_GroupSource".Translate();
                case OrganizerGroupMode.Tag: return "LillyModOptionsOrganizer_GroupTag".Translate();
                default: return "LillyModOptionsOrganizer_GroupNone".Translate();
            }
        }

        private static string SortLabel(OrganizerSortMode mode)
        {
            switch (mode)
            {
                case OrganizerSortMode.Manual: return "LillyModOptionsOrganizer_SortManual".Translate();
                case OrganizerSortMode.Author: return "LillyModOptionsOrganizer_SortAuthor".Translate();
                case OrganizerSortMode.Recent: return "LillyModOptionsOrganizer_SortRecent".Translate();
                default: return "LillyModOptionsOrganizer_SortName".Translate();
            }
        }

        private static string DensityLabel(OrganizerCardDensity mode)
        {
            switch (mode)
            {
                case OrganizerCardDensity.Spacious: return "LillyModOptionsOrganizer_DensitySpacious".Translate();
                case OrganizerCardDensity.Compact: return "LillyModOptionsOrganizer_DensityCompact".Translate();
                default: return "LillyModOptionsOrganizer_DensityNormal".Translate();
            }
        }

        private sealed class InstalledOption
        {
            public Mod Handle;
            public ModMetaData Metadata;
            public Texture2D Icon;
            public bool IconResolved;
            public string WorkshopUrl;
            public bool WorkshopUrlResolved;
            public string GitHubUrl;
            public bool GitHubUrlResolved;
            public string ModFolderPath;
            public bool ModFolderPathResolved;
            public string PackageId;
            public string SettingsLabel;
            public string MetadataName;
            public string Author;
            public string Source;
        }

        private sealed class ModGroup
        {
            public string Key;
            public string Label;
            public List<InstalledOption> Items;
            public ModGroup(string key, string label, List<InstalledOption> items)
            {
                Key = key;
                Label = label;
                Items = items ?? new List<InstalledOption>();
            }
        }
    }
}