using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lilly.Framework.Tags;
using Verse;

namespace Lilly.ModOptionsOrganizer
{
    public enum OrganizerGroupMode { None, Author, Source, Tag }
    public enum OrganizerSortMode { Manual, Name, Author, Recent }
    public enum OrganizerCardDensity { Spacious, Normal, Compact }

    public sealed class OrganizerCategory : IExposable
    {
        public string Id;
        public string Name;
        public string ParentId;
        public int Order;
        public bool Collapsed;
        public string LabelColorHex;

        public OrganizerCategory()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = string.Empty;
            ParentId = string.Empty;
        }

        public OrganizerCategory(string name, string parentId = null) : this()
        {
            Name = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
            ParentId = parentId ?? string.Empty;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref Id, "id");
            Scribe_Values.Look(ref Name, "name", string.Empty);
            Scribe_Values.Look(ref ParentId, "parentId", string.Empty);
            Scribe_Values.Look(ref Order, "order", 0);
            Scribe_Values.Look(ref Collapsed, "collapsed", false);
            Scribe_Values.Look(ref LabelColorHex, "labelColorHex", string.Empty);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (string.IsNullOrWhiteSpace(Id)) Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(Name)) Name = "Category";
                ParentId ??= string.Empty;
                LabelColorHex ??= string.Empty;
            }
        }
    }

    public sealed class OrganizerModEntry : IExposable
    {
        public string PackageId;
        public string CustomDisplayName;
        public string LabelColorHex;
        public List<string> CategoryIds = new List<string>();
        public bool Favorite;
        public bool Hidden;
        public int ManualOrder;
        public string LastOpenedUtc;

        public OrganizerModEntry() { }
        public OrganizerModEntry(string packageId, int order)
        {
            PackageId = packageId ?? string.Empty;
            ManualOrder = order;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref PackageId, "packageId", string.Empty);
            Scribe_Values.Look(ref CustomDisplayName, "customDisplayName", string.Empty);
            Scribe_Values.Look(ref LabelColorHex, "labelColorHex", string.Empty);
            Scribe_Collections.Look(ref CategoryIds, "categoryIds", LookMode.Value);
            Scribe_Values.Look(ref Favorite, "favorite", false);
            Scribe_Values.Look(ref Hidden, "hidden", false);
            Scribe_Values.Look(ref ManualOrder, "manualOrder", 0);
            Scribe_Values.Look(ref LastOpenedUtc, "lastOpenedUtc", string.Empty);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            PackageId ??= string.Empty;
            CustomDisplayName ??= string.Empty;
            LabelColorHex ??= string.Empty;
            CategoryIds ??= new List<string>();
            LastOpenedUtc ??= string.Empty;
            var unique = new HashSet<string>(StringComparer.Ordinal);
            CategoryIds.RemoveAll(id => string.IsNullOrWhiteSpace(id) || !unique.Add(id));
        }
    }

    /// <summary>Organizer-owned display metadata. Source mod settings and About.xml are never changed.</summary>
    public sealed class OrganizerSettings : ModSettings
    {
        public List<OrganizerCategory> Categories = new List<OrganizerCategory>();
        public List<OrganizerModEntry> ModEntries = new List<OrganizerModEntry>();
        public FrameworkTagLibrary Tags = new FrameworkTagLibrary();
        public FrameworkTagAssignments TagAssignments = new FrameworkTagAssignments();
        public List<string> SelectedTagFilterIds = new List<string>();
        public FrameworkTagFilterMode TagFilterMode = FrameworkTagFilterMode.Any;
        public OrganizerGroupMode GroupMode = OrganizerGroupMode.Author;
        public OrganizerSortMode SortMode = OrganizerSortMode.Name;
        public OrganizerCardDensity CardDensity = OrganizerCardDensity.Normal;
        public bool MergeSingleItemGroups = true;
        public List<string> CollapsedGroupKeys = new List<string>();

        [NonSerialized]
        private Dictionary<string, OrganizerModEntry> entriesByPackageId;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref Categories, "categories", LookMode.Deep);
            Scribe_Collections.Look(ref ModEntries, "modEntries", LookMode.Deep);
            Scribe_Deep.Look(ref Tags, "tags");
            Scribe_Deep.Look(ref TagAssignments, "tagAssignments");
            Scribe_Collections.Look(ref SelectedTagFilterIds, "selectedTagFilterIds", LookMode.Value);
            Scribe_Values.Look(ref TagFilterMode, "tagFilterMode", FrameworkTagFilterMode.Any);
            Scribe_Values.Look(ref GroupMode, "groupMode", OrganizerGroupMode.Author);
            Scribe_Values.Look(ref SortMode, "sortMode", OrganizerSortMode.Name);
            Scribe_Values.Look(ref CardDensity, "cardDensity", OrganizerCardDensity.Normal);
            Scribe_Values.Look(ref MergeSingleItemGroups, "mergeSingleItemGroups", true);
            Scribe_Collections.Look(ref CollapsedGroupKeys, "collapsedGroupKeys", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            Categories ??= new List<OrganizerCategory>();
            ModEntries ??= new List<OrganizerModEntry>();
            CollapsedGroupKeys ??= new List<string>();
            Tags ??= new FrameworkTagLibrary();
            TagAssignments ??= new FrameworkTagAssignments();
            SelectedTagFilterIds ??= new List<string>();

            Categories.RemoveAll(item => item == null);
            foreach (OrganizerCategory category in Categories)
            {
                if (string.IsNullOrWhiteSpace(category.Id)) category.Id = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(category.Name)) category.Name = "Category";
                category.ParentId ??= string.Empty;
            }
            var categoryIds = new HashSet<string>(StringComparer.Ordinal);
            Categories.RemoveAll(category => !categoryIds.Add(category.Id));
            NormalizeCategoryOrder();

            ModEntries.RemoveAll(item => item == null || string.IsNullOrWhiteSpace(item.PackageId));
            foreach (OrganizerModEntry entry in ModEntries) entry.EnsureDefaults();

            // Merge duplicate package records without dropping any category memberships.
            var merged = new List<OrganizerModEntry>();
            var byPackage = new Dictionary<string, OrganizerModEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (OrganizerModEntry entry in ModEntries)
            {
                if (!byPackage.TryGetValue(entry.PackageId, out OrganizerModEntry existing))
                {
                    byPackage.Add(entry.PackageId, entry);
                    merged.Add(entry);
                    continue;
                }
                foreach (string categoryId in entry.CategoryIds)
                    if (!existing.CategoryIds.Contains(categoryId, StringComparer.Ordinal))
                        existing.CategoryIds.Add(categoryId);
                existing.Favorite |= entry.Favorite;
                existing.Hidden |= entry.Hidden;
                if (existing.CustomDisplayName.NullOrEmpty()) existing.CustomDisplayName = entry.CustomDisplayName;
                if (string.CompareOrdinal(entry.LastOpenedUtc, existing.LastOpenedUtc) > 0)
                    existing.LastOpenedUtc = entry.LastOpenedUtc;
                existing.ManualOrder = Math.Min(existing.ManualOrder, entry.ManualOrder);
            }
            ModEntries = merged;
            RebuildEntryLookup();

            Tags.EnsureDefaults();
            TagAssignments.EnsureDefaults();
            var selectedFilterSeen = new HashSet<string>(StringComparer.Ordinal);
            SelectedTagFilterIds.RemoveAll(id => string.IsNullOrWhiteSpace(id)
                || !selectedFilterSeen.Add(id) || Tags.Find(id) == null);
            if (!Enum.IsDefined(typeof(FrameworkTagFilterMode), TagFilterMode))
                TagFilterMode = FrameworkTagFilterMode.Any;
            if (!Enum.IsDefined(typeof(OrganizerGroupMode), GroupMode)) GroupMode = OrganizerGroupMode.Author;
            if (!Enum.IsDefined(typeof(OrganizerSortMode), SortMode)) SortMode = OrganizerSortMode.Name;
            if (!Enum.IsDefined(typeof(OrganizerCardDensity), CardDensity)) CardDensity = OrganizerCardDensity.Normal;
            var collapsed = new HashSet<string>(StringComparer.Ordinal);
            CollapsedGroupKeys.RemoveAll(key => string.IsNullOrWhiteSpace(key) || !collapsed.Add(key));
        }

        public OrganizerModEntry FindEntry(string packageId)
        {
            if (string.IsNullOrWhiteSpace(packageId))
                return null;

            EnsureEntryLookup();
            return entriesByPackageId.TryGetValue(packageId, out OrganizerModEntry entry)
                ? entry
                : null;
        }

        public OrganizerModEntry GetOrCreateEntry(string packageId)
        {
            if (string.IsNullOrWhiteSpace(packageId))
                return null;

            EnsureEntryLookup();
            if (entriesByPackageId.TryGetValue(packageId, out OrganizerModEntry existing))
                return existing;

            ModEntries ??= new List<OrganizerModEntry>();
            int order = ModEntries.Count == 0 ? 0 : ModEntries.Max(entry => entry.ManualOrder) + 1;
            var created = new OrganizerModEntry(packageId, order);
            ModEntries.Add(created);
            entriesByPackageId[packageId] = created;
            return created;
        }

        private void EnsureEntryLookup()
        {
            if (entriesByPackageId != null)
                return;

            entriesByPackageId = new Dictionary<string, OrganizerModEntry>(
                StringComparer.OrdinalIgnoreCase);
            if (ModEntries == null)
                return;

            foreach (OrganizerModEntry entry in ModEntries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.PackageId)
                    && !entriesByPackageId.ContainsKey(entry.PackageId))
                    entriesByPackageId.Add(entry.PackageId, entry);
            }
        }

        private void RebuildEntryLookup()
        {
            entriesByPackageId = null;
            EnsureEntryLookup();
        }

        public string GetDisplayName(string packageId, string originalName)
        {
            OrganizerModEntry entry = FindEntry(packageId);
            return entry != null && !entry.CustomDisplayName.NullOrEmpty()
                ? entry.CustomDisplayName : (originalName ?? string.Empty);
        }

        public bool TryCreateCategory(string name, string parentId, out OrganizerCategory created)
        {
            created = null;
            EnsureDefaults();
            string trimmed = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
            string parent = parentId ?? string.Empty;
            if (trimmed.Length == 0 || Categories.Any(category =>
                category.ParentId == parent && string.Equals(category.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return false;
            if (parent.Length > 0 && !Categories.Any(category => category.Id == parent)) return false;
            created = new OrganizerCategory(trimmed, parent) { Order = Categories.Count };
            Categories.Add(created);
            NormalizeCategoryOrder();
            return true;
        }

        public bool TryRenameCategory(string id, string name)
        {
            OrganizerCategory category = Categories.FirstOrDefault(item => item.Id == id);
            string trimmed = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
            if (category == null || trimmed.Length == 0 || Categories.Any(item =>
                item.Id != id && item.ParentId == category.ParentId
                && string.Equals(item.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return false;
            category.Name = trimmed;
            return true;
        }

        public bool MoveCategory(string id, string targetId, bool afterTarget)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(targetId)
                || string.Equals(id, targetId, StringComparison.Ordinal))
                return false;

            OrganizerCategory source = Categories.FirstOrDefault(item => item.Id == id);
            OrganizerCategory target = Categories.FirstOrDefault(item => item.Id == targetId);
            if (source == null || target == null
                || !string.Equals(source.ParentId ?? string.Empty,
                    target.ParentId ?? string.Empty, StringComparison.Ordinal))
                return false;

            string parentId = source.ParentId ?? string.Empty;
            List<OrganizerCategory> siblings = Categories
                .Where(item => string.Equals(item.ParentId ?? string.Empty, parentId,
                    StringComparison.Ordinal))
                .OrderBy(item => item.Order)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int oldIndex = siblings.FindIndex(item => item.Id == id);
            if (oldIndex < 0)
                return false;

            siblings.RemoveAt(oldIndex);
            int targetIndex = siblings.FindIndex(item => item.Id == targetId);
            if (targetIndex < 0)
                return false;

            int insertIndex = targetIndex + (afterTarget ? 1 : 0);
            if (insertIndex < 0) insertIndex = 0;
            if (insertIndex > siblings.Count) insertIndex = siblings.Count;
            siblings.Insert(insertIndex, source);

            bool changed = false;
            for (int i = 0; i < siblings.Count; i++)
            {
                if (siblings[i].Order != i)
                    changed = true;
                siblings[i].Order = i;
            }
            return changed;
        }

        public void RemoveCategory(string id)
        {
            OrganizerCategory removed = Categories.FirstOrDefault(item => item.Id == id);
            if (removed == null) return;
            foreach (OrganizerCategory child in Categories.Where(item => item.ParentId == id))
                child.ParentId = removed.ParentId;
            Categories.Remove(removed);
            foreach (OrganizerModEntry entry in ModEntries)
                entry.CategoryIds.RemoveAll(item => item == id);
            NormalizeCategoryOrder();
        }

        public bool SetCategoryMembership(string packageId, string categoryId, bool add, bool move)
        {
            if (string.IsNullOrWhiteSpace(packageId) || string.IsNullOrWhiteSpace(categoryId)) return false;
            OrganizerModEntry entry = GetOrCreateEntry(packageId);
            bool changed = false;
            if (move)
            {
                changed = entry.CategoryIds.Count != 1 || !entry.CategoryIds.Contains(categoryId);
                entry.CategoryIds.Clear();
            }
            if (add)
            {
                if (!entry.CategoryIds.Contains(categoryId, StringComparer.Ordinal))
                {
                    entry.CategoryIds.Add(categoryId);
                    changed = true;
                }
            }
            else changed |= entry.CategoryIds.Remove(categoryId);
            return changed;
        }

        public bool IsInCategory(string packageId, string categoryId)
        {
            OrganizerModEntry entry = FindEntry(packageId);
            return entry != null && entry.CategoryIds.Contains(categoryId, StringComparer.Ordinal);
        }

        public void MarkOpened(string packageId)
        {
            OrganizerModEntry entry = GetOrCreateEntry(packageId);
            if (entry != null) entry.LastOpenedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        }

        private void NormalizeCategoryOrder()
        {
            foreach (IGrouping<string, OrganizerCategory> group in Categories.GroupBy(
                category => category.ParentId ?? string.Empty, StringComparer.Ordinal))
            {
                int index = 0;
                foreach (OrganizerCategory category in group.OrderBy(item => item.Order))
                    category.Order = index++;
            }
        }
    }
}