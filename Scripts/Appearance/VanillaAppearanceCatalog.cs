using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using ConsoleLib.Console;
using Kobold;
using XRL;

namespace QudAutopilot
{
    internal sealed class VanillaAppearanceEntry
    {
        public VanillaAppearanceEntry(
            string id,
            string group,
            string name,
            string tile,
            string foreground,
            string detail,
            string background,
            bool hasForeground,
            bool hasDetail,
            bool hasBackground,
            string source)
        {
            Id = id;
            Group = group;
            Name = name;
            Tile = tile;
            Foreground = foreground;
            Detail = detail;
            Background = background;
            HasForeground = hasForeground;
            HasDetail = hasDetail;
            HasBackground = hasBackground;
            Source = source;
        }

        public string Id { get; private set; }

        public string Group { get; private set; }

        public string Name { get; private set; }

        public string Tile { get; private set; }

        public string Foreground { get; private set; }

        public string Detail { get; private set; }

        public string Background { get; private set; }

        public bool HasForeground { get; private set; }

        public bool HasDetail { get; private set; }

        public bool HasBackground { get; private set; }

        public string Source { get; private set; }
    }

    internal sealed class VanillaAppearanceCatalogSnapshot
    {
        public VanillaAppearanceCatalogSnapshot(
            IList<VanillaAppearanceEntry> subtypes,
            IList<VanillaAppearanceEntry> pregens,
            IList<VanillaAppearanceEntry> humanoids,
            IEnumerable<string> baseTiles,
            string provenance,
            string humanoidError)
        {
            Subtypes = CopyEntries(subtypes);
            Pregens = CopyEntries(pregens);
            Humanoids = CopyEntries(humanoids);
            BaseTiles = new HashSet<string>(baseTiles ?? new string[0], StringComparer.Ordinal);
            Provenance = provenance ?? string.Empty;
            HumanoidError = humanoidError;
        }

        public VanillaAppearanceEntry[] Subtypes { get; private set; }

        public VanillaAppearanceEntry[] Pregens { get; private set; }

        public VanillaAppearanceEntry[] Humanoids { get; private set; }

        public HashSet<string> BaseTiles { get; private set; }

        public string Provenance { get; private set; }

        public string HumanoidError { get; private set; }

        private static VanillaAppearanceEntry[] CopyEntries(IList<VanillaAppearanceEntry> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return new VanillaAppearanceEntry[0];
            }

            VanillaAppearanceEntry[] copy = new VanillaAppearanceEntry[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                copy[i] = entries[i];
            }
            return copy;
        }
    }

    /// <summary>
    /// A base-game-only appearance catalog. It deliberately does not use any of the
    /// merged subtype, embark, or blueprint factories because those also contain mod data.
    /// </summary>
    internal static class VanillaAppearanceCatalog
    {
        private const int ExpectedCasteCount = 12;
        private const int ExpectedCallingCount = 12;
        private const int ExpectedPregenCount = 9;
        private const int MaximumFieldLength = 4096;
        private const string TextureKeyPrefix = "assets/content/textures/";

        private static readonly object Sync = new object();
        private static volatile VanillaAppearanceCatalogSnapshot _snapshot;

        public static VanillaAppearanceCatalogSnapshot Load()
        {
            VanillaAppearanceCatalogSnapshot current = _snapshot;
            if (current != null)
            {
                return current;
            }

            lock (Sync)
            {
                if (_snapshot == null)
                {
                    _snapshot = BuildSnapshot();
                }
                return _snapshot;
            }
        }

        public static VanillaAppearanceEntry FindSubtype(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            VanillaAppearanceEntry[] entries = Load().Subtypes;
            for (int i = 0; i < entries.Length; i++)
            {
                if (string.Equals(entries[i].Name, name, StringComparison.Ordinal))
                {
                    return entries[i];
                }
            }
            for (int i = 0; i < entries.Length; i++)
            {
                if (string.Equals(entries[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return entries[i];
                }
            }
            return null;
        }

        public static bool IsBaseTile(string tile)
        {
            string key;
            if (!TryNormalizeTileKey(tile, out key))
            {
                return false;
            }
            return Load().BaseTiles.Contains(key);
        }

        private static VanillaAppearanceCatalogSnapshot BuildSnapshot()
        {
            List<VanillaAppearanceEntry> subtypes = new List<VanillaAppearanceEntry>();
            List<VanillaAppearanceEntry> pregens = new List<VanillaAppearanceEntry>();
            List<VanillaAppearanceEntry> humanoids = new List<VanillaAppearanceEntry>();
            HashSet<string> baseTiles = new HashSet<string>(StringComparer.Ordinal);

            string subtypePath = DataManager.FilePath("Subtypes.xml");
            string embarkPath = DataManager.FilePath("EmbarkModules.xml");
            string blueprintDirectory = DataManager.FilePath("ObjectBlueprints");

            try
            {
                subtypes = LoadSubtypes(RequireBaseFile(subtypePath));
                AddEntryTiles(subtypes, baseTiles);
            }
            catch (Exception exception)
            {
                subtypes.Clear();
                AutopilotLog.WarnOnce(
                    "appearance-catalog-subtypes",
                    "The base subtype appearance catalog failed strict validation and was disabled.",
                    exception);
            }

            try
            {
                pregens = LoadPregens(RequireBaseFile(embarkPath));
                AddEntryTiles(pregens, baseTiles);
            }
            catch (Exception exception)
            {
                pregens.Clear();
                AutopilotLog.WarnOnce(
                    "appearance-catalog-pregens",
                    "The base pregen appearance catalog failed strict validation and was disabled.",
                    exception);
            }

            string humanoidError = null;
            try
            {
                humanoids = LoadHumanoids(RequireBaseDirectory(blueprintDirectory));
                AddEntryTiles(humanoids, baseTiles);
            }
            catch (Exception exception)
            {
                // Tier B is intentionally all-or-nothing. Tier A remains usable.
                humanoids.Clear();
                humanoidError = exception.Message;
                AutopilotLog.WarnOnce(
                    "appearance-catalog-humanoids",
                    "The base humanoid appearance catalog could not be proven safe and was disabled as a group.",
                    exception);
            }

            string provenance = "base-only:" + Path.GetFullPath(DataManager.FilePath())
                + " [Subtypes.xml; EmbarkModules.xml; ObjectBlueprints/*.xml]";
            return new VanillaAppearanceCatalogSnapshot(
                subtypes,
                pregens,
                humanoids,
                baseTiles,
                provenance,
                humanoidError);
        }

        private static List<VanillaAppearanceEntry> LoadSubtypes(string path)
        {
            List<VanillaAppearanceEntry> entries = new List<VanillaAppearanceEntry>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            int casteCount = 0;
            int callingCount = 0;
            int casteClassCount = 0;
            int callingClassCount = 0;
            int classDepth = -1;
            string currentClass = null;
            bool sawRoot = false;

            using (XmlReader reader = CreateStrictReader(path))
            {
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        if (reader.Depth == 0)
                        {
                            if (reader.Name != "subtypes" || sawRoot)
                            {
                                throw new InvalidDataException("Subtypes.xml has an unexpected root element.");
                            }
                            sawRoot = true;
                            continue;
                        }

                        if (reader.Name == "class")
                        {
                            string classId = RequireAttribute(reader, "ID", "subtype class");
                            if (classId == "Castes")
                            {
                                casteClassCount++;
                                currentClass = classId;
                                classDepth = reader.Depth;
                            }
                            else if (classId == "Callings")
                            {
                                callingClassCount++;
                                currentClass = classId;
                                classDepth = reader.Depth;
                            }
                            else
                            {
                                currentClass = null;
                                classDepth = reader.Depth;
                            }
                            if (reader.IsEmptyElement)
                            {
                                currentClass = null;
                                classDepth = -1;
                            }
                            continue;
                        }

                        if (reader.Name == "subtype" && currentClass != null && reader.Depth > classDepth)
                        {
                            string name = RequireAttribute(reader, "Name", currentClass + " subtype");
                            string tile = RequireAttribute(reader, "Tile", currentClass + " subtype " + name);
                            string detail = ValidateRequiredColor(
                                RequireAttribute(reader, "DetailColor", currentClass + " subtype " + name),
                                currentClass + " subtype " + name + " DetailColor");
                            ValidateTile(tile, currentClass + " subtype " + name);

                            string id = "subtype:" + currentClass + ":" + name;
                            if (!ids.Add(id) || !names.Add(name))
                            {
                                throw new InvalidDataException("Subtypes.xml contains a duplicate subtype identity: " + name);
                            }

                            entries.Add(new VanillaAppearanceEntry(
                                id,
                                currentClass,
                                name,
                                tile,
                                null,
                                detail,
                                null,
                                false,
                                true,
                                false,
                                "Base/Subtypes.xml#" + currentClass + "/" + name));

                            if (currentClass == "Castes")
                            {
                                casteCount++;
                            }
                            else
                            {
                                callingCount++;
                            }
                        }
                    }
                    else if (reader.NodeType == XmlNodeType.EndElement
                        && reader.Name == "class"
                        && reader.Depth == classDepth)
                    {
                        currentClass = null;
                        classDepth = -1;
                    }
                }
            }

            if (!sawRoot
                || casteClassCount != 1
                || callingClassCount != 1
                || casteCount != ExpectedCasteCount
                || callingCount != ExpectedCallingCount
                || entries.Count != ExpectedCasteCount + ExpectedCallingCount)
            {
                throw new InvalidDataException(
                    "Subtypes.xml did not contain exactly 12 Castes and 12 Callings.");
            }
            return entries;
        }

        private static List<VanillaAppearanceEntry> LoadPregens(string path)
        {
            List<VanillaAppearanceEntry> entries = new List<VanillaAppearanceEntry>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            int moduleDepth = -1;
            int moduleCount = 0;
            bool inPregenModule = false;
            bool sawRoot = false;

            using (XmlReader reader = CreateStrictReader(path))
            {
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        if (reader.Depth == 0)
                        {
                            if (reader.Name != "embarkmodules" || sawRoot)
                            {
                                throw new InvalidDataException("EmbarkModules.xml has an unexpected root element.");
                            }
                            sawRoot = true;
                            continue;
                        }

                        if (reader.Name == "module")
                        {
                            string moduleClass = reader.GetAttribute("Class");
                            inPregenModule = string.Equals(
                                moduleClass,
                                "XRL.CharacterBuilds.Qud.QudPregenModule",
                                StringComparison.Ordinal);
                            moduleDepth = reader.Depth;
                            if (inPregenModule)
                            {
                                moduleCount++;
                            }
                            if (reader.IsEmptyElement)
                            {
                                inPregenModule = false;
                                moduleDepth = -1;
                            }
                            continue;
                        }

                        if (reader.Name == "pregen" && inPregenModule && reader.Depth > moduleDepth)
                        {
                            string name = RequireAttribute(reader, "Name", "pregen");
                            string genotype = RequireAttribute(reader, "Genotype", "pregen " + name);
                            string tile = RequireAttribute(reader, "Tile", "pregen " + name);
                            string foreground = ValidateRequiredColor(
                                RequireAttribute(reader, "Foreground", "pregen " + name),
                                "pregen " + name + " Foreground");
                            string detail = ValidateRequiredColor(
                                RequireAttribute(reader, "Detail", "pregen " + name),
                                "pregen " + name + " Detail");
                            string background = ValidateRequiredColor(
                                RequireAttribute(reader, "Background", "pregen " + name),
                                "pregen " + name + " Background");
                            ValidateTile(tile, "pregen " + name);

                            string id = "pregen:" + name;
                            if (!ids.Add(id) || !names.Add(name))
                            {
                                throw new InvalidDataException(
                                    "EmbarkModules.xml contains a duplicate pregen identity: " + name);
                            }

                            entries.Add(new VanillaAppearanceEntry(
                                id,
                                "Pregens",
                                name,
                                tile,
                                foreground,
                                detail,
                                background,
                                true,
                                true,
                                true,
                                "Base/EmbarkModules.xml#" + genotype + "/" + name));
                        }
                    }
                    else if (reader.NodeType == XmlNodeType.EndElement
                        && reader.Name == "module"
                        && reader.Depth == moduleDepth)
                    {
                        inPregenModule = false;
                        moduleDepth = -1;
                    }
                }
            }

            if (!sawRoot || moduleCount != 1 || entries.Count != ExpectedPregenCount)
            {
                throw new InvalidDataException(
                    "EmbarkModules.xml did not contain exactly one QudPregenModule with 9 pregens.");
            }
            return entries;
        }

        private static List<VanillaAppearanceEntry> LoadHumanoids(string directory)
        {
            string[] files = Directory.GetFiles(directory, "*.xml", SearchOption.TopDirectoryOnly);
            if (files.Length == 0)
            {
                throw new InvalidDataException("Base/ObjectBlueprints contains no XML files.");
            }
            Array.Sort(files, StringComparer.Ordinal);

            Dictionary<string, BlueprintNode> nodes =
                new Dictionary<string, BlueprintNode>(StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                RequireFileInsideDirectory(files[i], directory);
                LoadBlueprintFile(files[i], nodes);
            }

            if (!nodes.ContainsKey("Humanoid"))
            {
                throw new InvalidDataException("The base blueprint graph has no Humanoid node.");
            }

            Dictionary<string, bool> humanoidMemo = new Dictionary<string, bool>(StringComparer.Ordinal);
            HashSet<string> inheritanceStack = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in nodes.Keys)
            {
                DescendsFromHumanoid(name, nodes, humanoidMemo, inheritanceStack);
            }

            Dictionary<string, ResolvedParts> resolved =
                new Dictionary<string, ResolvedParts>(StringComparer.Ordinal);
            HashSet<string> resolveStack = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, HumanoidCandidate> byTile =
                new Dictionary<string, HumanoidCandidate>(StringComparer.Ordinal);

            List<string> names = new List<string>(nodes.Keys);
            names.Sort(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i];
                if (name == "Humanoid" || !humanoidMemo[name])
                {
                    continue;
                }

                BlueprintNode node = nodes[name];
                if (node.IsBaseObject)
                {
                    continue;
                }

                ResolvedParts parts = ResolveParts(name, nodes, resolved, resolveStack);
                SourcedValue anatomy = parts.Body.Get("Anatomy");
                if (anatomy == null || !string.Equals(anatomy.Value, "Humanoid", StringComparison.Ordinal))
                {
                    continue;
                }

                SourcedValue visible = parts.Render.Get("Visible");
                if (visible != null && !string.IsNullOrEmpty(visible.Value))
                {
                    bool isVisible;
                    if (!bool.TryParse(visible.Value, out isVisible))
                    {
                        throw new InvalidDataException(
                            "Blueprint " + name + " has an unrecognized Render.Visible value.");
                    }
                    if (!isVisible)
                    {
                        continue;
                    }
                }

                SourcedValue tileValue = parts.Render.Get("Tile");
                if (tileValue == null
                    || string.IsNullOrWhiteSpace(tileValue.Value)
                    || string.Equals(tileValue.Blueprint, "Creature", StringComparison.Ordinal))
                {
                    // The Creature tile is a generic farmer placeholder, not proof that this
                    // otherwise tile-less blueprint intentionally uses that appearance.
                    continue;
                }

                string tileKey;
                if (!TryValidateTile(tileValue.Value, out tileKey))
                {
                    continue;
                }

                string foreground;
                string background;
                string detail;
                bool hasForeground;
                bool hasBackground;
                bool hasDetail;
                ExtractRenderColors(
                    parts.Render,
                    out foreground,
                    out hasForeground,
                    out detail,
                    out hasDetail,
                    out background,
                    out hasBackground);

                string displayName = SelectHumanoidDisplayName(name, parts.Render.GetValue("DisplayName"));
                string source = node.Source + "#" + name;
                if (!string.Equals(tileValue.Blueprint, name, StringComparison.Ordinal))
                {
                    source += " (tile inherited from " + tileValue.Blueprint + ")";
                }

                VanillaAppearanceEntry entry = new VanillaAppearanceEntry(
                    "humanoid:" + name,
                    "Humanoids",
                    displayName,
                    tileValue.Value,
                    foreground,
                    detail,
                    background,
                    hasForeground,
                    hasDetail,
                    hasBackground,
                    source);
                HumanoidCandidate candidate = new HumanoidCandidate(
                    entry,
                    string.Equals(tileValue.Blueprint, name, StringComparison.Ordinal),
                    name);

                HumanoidCandidate existing;
                if (!byTile.TryGetValue(tileKey, out existing) || candidate.IsBetterThan(existing))
                {
                    byTile[tileKey] = candidate;
                }
            }

            List<VanillaAppearanceEntry> result = new List<VanillaAppearanceEntry>(byTile.Count);
            foreach (HumanoidCandidate candidate in byTile.Values)
            {
                result.Add(candidate.Entry);
            }
            if (result.Count == 0)
            {
                throw new InvalidDataException(
                    "No base Humanoid descendant had a provable, fixed packed texture.");
            }
            result.Sort(CompareEntries);
            return result;
        }

        private static void LoadBlueprintFile(
            string path,
            Dictionary<string, BlueprintNode> nodes)
        {
            bool sawRoot = false;
            string source = "Base/ObjectBlueprints/" + Path.GetFileName(path);
            using (XmlReader reader = CreateStrictReader(path, allowLegacyControlCharacters: true))
            {
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }
                    if (reader.Depth == 0)
                    {
                        if (reader.Name != "objects" || sawRoot)
                        {
                            throw new InvalidDataException(source + " has an unexpected root element.");
                        }
                        sawRoot = true;
                    }
                    else if (reader.Depth == 1 && reader.Name == "object")
                    {
                        BlueprintNode node = ReadBlueprint(reader, source);
                        if (!string.IsNullOrEmpty(node.Load))
                        {
                            throw new InvalidDataException(
                                source + " contains unsupported object Load semantics on " + node.Name + ".");
                        }

                        // This matches the base loader's deterministic replacement behavior.
                        nodes[node.Name] = node;
                    }
                }
            }
            if (!sawRoot)
            {
                throw new InvalidDataException(source + " has no objects root.");
            }
        }

        private static BlueprintNode ReadBlueprint(XmlReader reader, string source)
        {
            string name = RequireAttribute(reader, "Name", source + " object");
            BlueprintNode node = new BlueprintNode
            {
                Name = name,
                Inherits = NullIfEmpty(reader.GetAttribute("Inherits")),
                Load = NullIfEmpty(reader.GetAttribute("Load")),
                Source = source
            };

            int objectDepth = reader.Depth;
            if (reader.IsEmptyElement)
            {
                return node;
            }

            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement
                    && reader.Depth == objectDepth
                    && reader.Name == "object")
                {
                    break;
                }
                if (reader.NodeType != XmlNodeType.Element || reader.Depth != objectDepth + 1)
                {
                    continue;
                }

                if (reader.Name == "part")
                {
                    string partName = reader.GetAttribute("Name");
                    if (partName == "Render")
                    {
                        MergeAttributes(node.Render, ReadAttributes(reader), name);
                    }
                    else if (partName == "Body")
                    {
                        MergeAttributes(node.Body, ReadAttributes(reader), name);
                    }
                }
                else if (reader.Name == "mixin")
                {
                    string mixinName = RequireAttribute(reader, "Name", source + " object " + name + " mixin");
                    string load = NullIfEmpty(reader.GetAttribute("Load"));
                    string priority = NullIfEmpty(reader.GetAttribute("Priority"));
                    if (load != null && load != "Fill")
                    {
                        throw new InvalidDataException(
                            source + " object " + name + " has an unsupported mixin Load value.");
                    }
                    if (priority != null)
                    {
                        throw new InvalidDataException(
                            source + " object " + name
                            + " uses mixin Priority; Tier B will not approximate its ordering.");
                    }
                    node.Mixins.Add(new MixinSpec
                    {
                        Name = mixinName,
                        Include = NullIfEmpty(reader.GetAttribute("Include")),
                        Exclude = NullIfEmpty(reader.GetAttribute("Exclude")),
                        Fill = load == "Fill"
                    });
                }
                else if (reader.Name == "removepart")
                {
                    string removedName = reader.GetAttribute("Name");
                    if (removedName == "Render")
                    {
                        node.RemovesRender = true;
                    }
                    else if (removedName == "Body")
                    {
                        node.RemovesBody = true;
                    }
                }
                else if (reader.Name == "tag"
                    && string.Equals(reader.GetAttribute("Name"), "BaseObject", StringComparison.Ordinal))
                {
                    node.IsBaseObject = true;
                }
            }
            return node;
        }

        private static bool DescendsFromHumanoid(
            string name,
            IDictionary<string, BlueprintNode> nodes,
            IDictionary<string, bool> memo,
            ISet<string> stack)
        {
            bool cached;
            if (memo.TryGetValue(name, out cached))
            {
                return cached;
            }
            if (!stack.Add(name))
            {
                throw new InvalidDataException("The base blueprint inheritance graph contains a cycle at " + name + ".");
            }

            BlueprintNode node;
            if (!nodes.TryGetValue(name, out node))
            {
                throw new InvalidDataException("The base blueprint graph is missing " + name + ".");
            }

            bool result;
            if (name == "Humanoid")
            {
                result = true;
            }
            else if (string.IsNullOrEmpty(node.Inherits))
            {
                result = false;
            }
            else
            {
                if (!nodes.ContainsKey(node.Inherits))
                {
                    throw new InvalidDataException(
                        "Blueprint " + name + " inherits missing base blueprint " + node.Inherits + ".");
                }
                result = DescendsFromHumanoid(node.Inherits, nodes, memo, stack);
            }

            stack.Remove(name);
            memo[name] = result;
            return result;
        }

        private static ResolvedParts ResolveParts(
            string name,
            IDictionary<string, BlueprintNode> nodes,
            IDictionary<string, ResolvedParts> cache,
            ISet<string> stack)
        {
            ResolvedParts cached;
            if (cache.TryGetValue(name, out cached))
            {
                return cached;
            }
            if (!stack.Add(name))
            {
                throw new InvalidDataException("The base blueprint mixin graph contains a cycle at " + name + ".");
            }

            BlueprintNode node;
            if (!nodes.TryGetValue(name, out node))
            {
                throw new InvalidDataException("The base blueprint graph is missing " + name + ".");
            }

            ResolvedParts result = new ResolvedParts();
            for (int i = 0; i < node.Mixins.Count; i++)
            {
                if (node.Mixins[i].Fill)
                {
                    MergeMixinParts(result, node.Mixins[i], nodes, cache, stack, node.Name);
                }
            }

            if (!string.IsNullOrEmpty(node.Inherits))
            {
                if (!nodes.ContainsKey(node.Inherits))
                {
                    throw new InvalidDataException(
                        "Blueprint " + name + " inherits missing base blueprint " + node.Inherits + ".");
                }
                result.MergeFrom(ResolveParts(node.Inherits, nodes, cache, stack));
            }

            for (int i = 0; i < node.Mixins.Count; i++)
            {
                if (!node.Mixins[i].Fill)
                {
                    MergeMixinParts(result, node.Mixins[i], nodes, cache, stack, node.Name);
                }
            }

            result.Render.MergeFrom(node.Render);
            result.Body.MergeFrom(node.Body);
            if (node.RemovesRender || node.RemovesBody)
            {
                // Removal Depth propagates through inheritance. Rather than approximate it,
                // fail the whole optional Tier B whenever a relevant chain uses it.
                throw new InvalidDataException(
                    "Blueprint " + name + " removes Render or Body; Tier B will not approximate removal depth.");
            }

            stack.Remove(name);
            cache[name] = result;
            return result;
        }

        private static void MergeMixinParts(
            ResolvedParts destination,
            MixinSpec mixin,
            IDictionary<string, BlueprintNode> nodes,
            IDictionary<string, ResolvedParts> cache,
            ISet<string> stack,
            string owner)
        {
            if (!IncludesPart(mixin))
            {
                return;
            }
            if (!nodes.ContainsKey(mixin.Name))
            {
                throw new InvalidDataException(
                    "Blueprint " + owner + " references missing base mixin " + mixin.Name + ".");
            }
            destination.MergeFrom(ResolveParts(mixin.Name, nodes, cache, stack));
        }

        private static bool IncludesPart(MixinSpec mixin)
        {
            if (!string.IsNullOrEmpty(mixin.Include) && !DelimitedContains(mixin.Include, "part"))
            {
                return false;
            }
            return string.IsNullOrEmpty(mixin.Exclude) || !DelimitedContains(mixin.Exclude, "part");
        }

        private static bool DelimitedContains(string value, string item)
        {
            string[] pieces = value.Split(',');
            for (int i = 0; i < pieces.Length; i++)
            {
                if (string.Equals(pieces[i].Trim(), item, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static void ExtractRenderColors(
            ResolvedPart render,
            out string foreground,
            out bool hasForeground,
            out string detail,
            out bool hasDetail,
            out string background,
            out bool hasBackground)
        {
            foreground = null;
            detail = null;
            background = null;
            hasForeground = false;
            hasDetail = false;
            hasBackground = false;

            string tileColor = render.GetValue("TileColor");
            string colorString = render.GetValue("ColorString");
            char? foregroundCode = ExtractForeground(tileColor);
            char? backgroundCode = ExtractBackground(tileColor);
            if (!foregroundCode.HasValue)
            {
                foregroundCode = ExtractForeground(colorString);
            }
            if (!backgroundCode.HasValue)
            {
                backgroundCode = ExtractBackground(colorString);
            }

            if (foregroundCode.HasValue && IsValidColor(foregroundCode.Value))
            {
                foreground = foregroundCode.Value.ToString();
                hasForeground = true;
            }
            if (backgroundCode.HasValue && IsValidColor(backgroundCode.Value))
            {
                background = backgroundCode.Value.ToString();
                hasBackground = true;
            }

            string rawDetail = render.GetValue("DetailColor");
            if (!string.IsNullOrEmpty(rawDetail)
                && rawDetail.Length == 1
                && IsValidColor(rawDetail[0]))
            {
                detail = rawDetail;
                hasDetail = true;
            }
        }

        private static char? ExtractForeground(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            if (value.Length == 1)
            {
                return IsValidColor(value[0]) ? (char?)value[0] : null;
            }
            char? code = ColorUtility.FindLastForeground(value);
            return code.HasValue && IsValidColor(code.Value) ? code : null;
        }

        private static char? ExtractBackground(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            char? code = ColorUtility.FindLastBackground(value);
            return code.HasValue && IsValidColor(code.Value) ? code : null;
        }

        private static string SelectHumanoidDisplayName(string blueprintName, string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)
                || displayName.Length > 160
                || displayName.IndexOfAny(new[] { '[', ']', '{', '}', '<', '>', '&', '^', '=' }) >= 0)
            {
                return blueprintName;
            }
            for (int i = 0; i < displayName.Length; i++)
            {
                if (char.IsControl(displayName[i]))
                {
                    return blueprintName;
                }
            }
            return displayName.Trim();
        }

        private static int CompareEntries(VanillaAppearanceEntry left, VanillaAppearanceEntry right)
        {
            int result = string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            if (result != 0)
            {
                return result;
            }
            return string.Compare(left.Id, right.Id, StringComparison.Ordinal);
        }

        private static void AddEntryTiles(
            IEnumerable<VanillaAppearanceEntry> entries,
            ISet<string> destination)
        {
            List<string> validated = new List<string>();
            foreach (VanillaAppearanceEntry entry in entries)
            {
                string key;
                if (!TryNormalizeTileKey(entry.Tile, out key))
                {
                    throw new InvalidDataException("A validated appearance entry has an invalid tile key.");
                }
                validated.Add(key);
            }
            for (int i = 0; i < validated.Count; i++)
            {
                destination.Add(validated[i]);
            }
        }

        private static string ValidateRequiredColor(string value, string context)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 1 || !IsValidColor(value[0]))
            {
                throw new InvalidDataException(context + " is not a single known color code.");
            }
            return value;
        }

        private static bool IsValidColor(char value)
        {
            return ColorUtility.ColorMap.ContainsKey(value);
        }

        private static void ValidateTile(string tile, string context)
        {
            string ignored;
            if (!TryValidateTile(tile, out ignored))
            {
                throw new InvalidDataException(context + " does not reference a known packed base texture.");
            }
        }

        private static bool TryValidateTile(string tile, out string key)
        {
            if (!TryNormalizeTileKey(tile, out key))
            {
                return false;
            }
            return SpriteManager.HasTextureInfo(tile);
        }

        // Mirrors SpriteManager.GetKey without retaining its thread-local span.
        private static bool TryNormalizeTileKey(string tile, out string key)
        {
            key = null;
            if (string.IsNullOrWhiteSpace(tile) || tile.Length > MaximumFieldLength)
            {
                return false;
            }
            if (!string.Equals(tile, tile.Trim(), StringComparison.Ordinal))
            {
                return false;
            }

            int extensionIndex = tile.IndexOf('.');
            if (extensionIndex <= 0
                || extensionIndex != tile.LastIndexOf('.')
                || extensionIndex == tile.Length - 1
                || tile.Length - extensionIndex - 1 > 8)
            {
                return false;
            }
            for (int i = extensionIndex + 1; i < tile.Length; i++)
            {
                char extensionCharacter = tile[i];
                if (!((extensionCharacter >= 'a' && extensionCharacter <= 'z')
                    || (extensionCharacter >= 'A' && extensionCharacter <= 'Z')
                    || (extensionCharacter >= '0' && extensionCharacter <= '9')))
                {
                    return false;
                }
            }

            StringBuilder builder = new StringBuilder(tile.Length);
            for (int i = 0; i < tile.Length; i++)
            {
                char current = tile[i];
                if (current == '.')
                {
                    break;
                }
                if (char.IsControl(current))
                {
                    return false;
                }
                if (current == '\\' || current == '_')
                {
                    builder.Append('/');
                }
                else
                {
                    builder.Append(char.ToLowerInvariant(current));
                }
            }

            string normalized = builder.ToString();
            if (normalized.StartsWith(TextureKeyPrefix, StringComparison.Ordinal))
            {
                normalized = normalized.Substring(TextureKeyPrefix.Length);
            }
            if (normalized.Length == 0
                || normalized[0] == '/'
                || normalized.IndexOf(':') >= 0
                || HasUnsafePathSegment(normalized))
            {
                return false;
            }

            key = normalized;
            return true;
        }

        private static bool HasUnsafePathSegment(string path)
        {
            string[] segments = path.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i] == "." || segments[i] == ".." || segments[i].Length == 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static string RequireBaseFile(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string baseDirectory = Path.GetFullPath(DataManager.FilePath());
            RequirePathInside(fullPath, baseDirectory);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Required base data file was not found.", fullPath);
            }
            return fullPath;
        }

        private static string RequireBaseDirectory(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string baseDirectory = Path.GetFullPath(DataManager.FilePath());
            RequirePathInside(fullPath, baseDirectory);
            if (!Directory.Exists(fullPath))
            {
                throw new DirectoryNotFoundException("Required base data directory was not found: " + fullPath);
            }
            return fullPath;
        }

        private static void RequireFileInsideDirectory(string path, string directory)
        {
            string fullPath = Path.GetFullPath(path);
            RequirePathInside(fullPath, Path.GetFullPath(directory));
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Base blueprint file disappeared while loading.", fullPath);
            }
        }

        private static void RequirePathInside(string path, string directory)
        {
            string prefix = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new InvalidDataException("A catalog data path escaped the base data directory.");
            }
        }

        private static XmlReader CreateStrictReader(
            string path,
            bool allowLegacyControlCharacters = false)
        {
            XmlReaderSettings settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                CheckCharacters = !allowLegacyControlCharacters,
                IgnoreComments = true,
                IgnoreWhitespace = true,
                CloseInput = true
            };
            return XmlReader.Create(path, settings);
        }

        private static string RequireAttribute(XmlReader reader, string name, string context)
        {
            string value = reader.GetAttribute(name);
            if (string.IsNullOrWhiteSpace(value) || value.Length > MaximumFieldLength)
            {
                throw new InvalidDataException(context + " has no valid " + name + " attribute.");
            }
            return value;
        }

        private static string NullIfEmpty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static Dictionary<string, SourcedValue> ReadAttributes(XmlReader reader)
        {
            Dictionary<string, SourcedValue> attributes =
                new Dictionary<string, SourcedValue>(StringComparer.Ordinal);
            if (!reader.HasAttributes)
            {
                return attributes;
            }

            string blueprint = null;
            reader.MoveToFirstAttribute();
            do
            {
                if (reader.Value != null && reader.Value.Length > MaximumFieldLength)
                {
                    throw new InvalidDataException("A base blueprint attribute is unexpectedly long.");
                }
                attributes[reader.Name] = new SourcedValue(reader.Value, blueprint);
            }
            while (reader.MoveToNextAttribute());
            reader.MoveToElement();
            return attributes;
        }

        private static void MergeAttributes(
            ResolvedPart destination,
            IDictionary<string, SourcedValue> attributes,
            string blueprint)
        {
            foreach (KeyValuePair<string, SourcedValue> pair in attributes)
            {
                destination.Set(pair.Key, pair.Value.Value, blueprint);
            }
        }

        private sealed class BlueprintNode
        {
            public BlueprintNode()
            {
                Render = new ResolvedPart();
                Body = new ResolvedPart();
                Mixins = new List<MixinSpec>();
            }

            public string Name;
            public string Inherits;
            public string Load;
            public string Source;
            public bool IsBaseObject;
            public bool RemovesRender;
            public bool RemovesBody;
            public ResolvedPart Render;
            public ResolvedPart Body;
            public List<MixinSpec> Mixins;
        }

        private sealed class MixinSpec
        {
            public string Name;
            public string Include;
            public string Exclude;
            public bool Fill;
        }

        private sealed class ResolvedParts
        {
            public ResolvedParts()
            {
                Render = new ResolvedPart();
                Body = new ResolvedPart();
            }

            public ResolvedPart Render;
            public ResolvedPart Body;

            public void MergeFrom(ResolvedParts other)
            {
                Render.MergeFrom(other.Render);
                Body.MergeFrom(other.Body);
            }
        }

        private sealed class ResolvedPart
        {
            private readonly Dictionary<string, SourcedValue> _attributes =
                new Dictionary<string, SourcedValue>(StringComparer.Ordinal);

            public void Set(string name, string value, string blueprint)
            {
                _attributes[name] = new SourcedValue(value, blueprint);
            }

            public SourcedValue Get(string name)
            {
                SourcedValue value;
                return _attributes.TryGetValue(name, out value) ? value : null;
            }

            public string GetValue(string name)
            {
                SourcedValue value = Get(name);
                return value == null ? null : value.Value;
            }

            public void MergeFrom(ResolvedPart other)
            {
                foreach (KeyValuePair<string, SourcedValue> pair in other._attributes)
                {
                    _attributes[pair.Key] = pair.Value;
                }
            }
        }

        private sealed class SourcedValue
        {
            public SourcedValue(string value, string blueprint)
            {
                Value = value;
                Blueprint = blueprint;
            }

            public string Value;
            public string Blueprint;
        }

        private sealed class HumanoidCandidate
        {
            public HumanoidCandidate(VanillaAppearanceEntry entry, bool hasDirectTile, string blueprintName)
            {
                Entry = entry;
                HasDirectTile = hasDirectTile;
                BlueprintName = blueprintName;
            }

            public VanillaAppearanceEntry Entry;
            public bool HasDirectTile;
            public string BlueprintName;

            public bool IsBetterThan(HumanoidCandidate other)
            {
                if (HasDirectTile != other.HasDirectTile)
                {
                    return HasDirectTile;
                }
                return string.Compare(BlueprintName, other.BlueprintName, StringComparison.Ordinal) < 0;
            }
        }
    }
}
