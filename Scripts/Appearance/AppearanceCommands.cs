using System;
using System.Collections.Generic;
using ConsoleLib.Console;
using Kobold;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AppearanceCommands
    {
        // The fixed solid-color codes from the base Colors.xml. Results from the
        // native picker are still checked against ColorMap before use.
        private const string SolidColorCodes = "kbgcrmwyoKBGCRMWYO";
        public static void OpenAppearanceEditor()
        {
            try
            {
                GameObject player;
                string gameId;
                string error;
                if (!TryGetSafeContext(null, null, out player, out gameId, out error))
                {
                    Popup.ShowFail(error);
                    return;
                }

                VanillaAppearanceCatalogSnapshot catalog = VanillaAppearanceCatalog.Load();
                if (catalog.Subtypes.Length == 0
                    && catalog.Pregens.Length == 0
                    && catalog.Humanoids.Length == 0)
                {
                    Popup.ShowFail(
                        "The base-only appearance catalog could not be validated. "
                        + "No appearance was changed; see the Qud Autopilot log.");
                    return;
                }

                AppearanceDraft draft = AppearanceDraft.From(player.Render);
                ShowMainMenu(player, gameId, catalog, draft);
            }
            catch (Exception exception)
            {
                AutopilotLog.WarnOnce(
                    "appearance-editor",
                    "The appearance editor stopped after an unexpected error; inspect the current appearance before saving.",
                    exception);
                Popup.ShowFail(
                    "Qud Autopilot's appearance editor stopped after an error. Inspect the current appearance before saving: "
                    + exception.Message);
            }
        }

        public static string PrepareForUninstall(GameObject expectedPlayer)
        {
            try
            {
                return PrepareForUninstallCore(expectedPlayer);
            }
            catch (Exception exception)
            {
                AutopilotLog.WarnOnce(
                    "appearance-uninstall",
                    "Appearance uninstall preparation failed closed; no Render field was intentionally changed.",
                    exception);
                return "Appearance preparation failed closed; no Render field was intentionally changed. "
                    + "Inspect the log before uninstalling: " + exception.Message;
            }
        }

        private static string PrepareForUninstallCore(GameObject expectedPlayer)
        {
            GameObject player;
            string gameId;
            string error;
            if (!TryGetSafeContext(expectedPlayer, null, out player, out gameId, out error))
            {
                return "Appearance baseline was not inspected: " + error;
            }

            AppearanceBaselineRecord baseline;
            try
            {
                if (!AppearanceStateStore.TryGetBaseline(gameId, out baseline))
                {
                    return "No Qud Autopilot appearance baseline exists for this save.";
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.WarnOnce(
                    "appearance-uninstall-read",
                    "The appearance baseline could not be inspected during uninstall preparation.",
                    exception);
                return "The appearance baseline is unreadable; it was not changed: " + exception.Message;
            }

            if (!AppearanceStateStore.MatchesPlayerIdentity(baseline, player))
            {
                return "An appearance baseline exists but does not match this original player's Blueprint/Subtype; nothing was restored.";
            }
            if (!IsSafeRestorePayload(baseline))
            {
                return "An appearance baseline exists but no longer resolves to a safe base-game Render; nothing was restored.";
            }

            DialogResult choice = Popup.ShowYesNo(
                "Qud Autopilot recorded the first appearance used before this mod changed the current save.\n\n"
                + "Restore that appearance before uninstalling?\n\n"
                + "Choose No to keep the current appearance. The current vanilla Render fields remain readable without the mod.");
            if (choice != DialogResult.Yes)
            {
                return "The current appearance was kept. Its vanilla Render fields remain in the save; the external baseline was retained.";
            }

            return RestoreFirstBaseline(player, gameId, false)
                ? "The first recorded appearance was restored. The external baseline was retained."
                : "Appearance restoration was requested but did not complete. Inspect the character and log before uninstalling.";
        }

        private static void ShowMainMenu(
            GameObject player,
            string gameId,
            VanillaAppearanceCatalogSnapshot catalog,
            AppearanceDraft draft)
        {
            while (true)
            {
                string tierBStatus = catalog.Humanoids.Length > 0
                    ? catalog.Humanoids.Length + " proven base humanoid icons"
                    : "base humanoid catalog unavailable (fail-closed)";
                string intro = "Pending preview: " + draft.Label
                    + "\nForeground " + ColorLabel(draft.Foreground)
                    + ", detail " + ColorLabel(draft.Detail)
                    + (draft.ApplyBackground
                        ? ", preset background " + ColorLabel(draft.Background)
                        : ", current background preserved")
                    + "\n" + tierBStatus
                    + "\nNothing is written until Apply is confirmed.";

                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Character Appearance"),
                    Intro: intro,
                    IntroIcon: BuildIcon(draft.Tile, draft.Foreground, draft.Detail),
                    Options: new string[]
                    {
                        "Choose Caste / Calling icon (" + catalog.Subtypes.Length + ")",
                        "Choose original pregen appearance (" + catalog.Pregens.Length + ")",
                        "Choose proven base humanoid icon (" + catalog.Humanoids.Length + ")",
                        "Search the validated catalog",
                        "Set foreground color: " + ColorLabel(draft.Foreground),
                        "Set detail color: " + ColorLabel(draft.Detail),
                        "Apply pending appearance",
                        "Restore first recorded appearance",
                        "Reset to current Caste / Calling icon",
                        "Close without applying"
                    },
                    MaxWidth: 78,
                    AllowEscape: true);

                if (choice < 0 || choice == 9)
                {
                    return;
                }

                switch (choice)
                {
                    case 0:
                        PickEntry("Caste / Calling Icons", catalog.Subtypes, draft);
                        break;
                    case 1:
                        PickEntry("Original Pregen Appearances", catalog.Pregens, draft);
                        break;
                    case 2:
                        if (catalog.Humanoids.Length == 0)
                        {
                            Popup.ShowFail(
                                "The optional humanoid catalog could not be proven safe for this base build. "
                                + "Caste, Calling, and pregen entries remain available.");
                        }
                        else
                        {
                            PickEntry("Proven Base Humanoid Icons", catalog.Humanoids, draft);
                        }
                        break;
                    case 3:
                        SearchCatalog(catalog, draft);
                        break;
                    case 4:
                        PickColor("Choose foreground color", draft.Foreground, out draft.Foreground);
                        break;
                    case 5:
                        PickColor("Choose detail color", draft.Detail, out draft.Detail);
                        break;
                    case 6:
                        if (Popup.ShowYesNo(
                            "Apply " + draft.Label + " to the original player body?\n\n"
                            + "The first safe baseline for this save will be recorded before the Render changes.")
                            == DialogResult.Yes)
                        {
                            string applyMessage;
                            if (TryApplyDraft(player, gameId, catalog, draft, out applyMessage))
                            {
                                Popup.Show(applyMessage);
                                draft = AppearanceDraft.From(player.Render);
                            }
                            else
                            {
                                Popup.ShowFail(applyMessage);
                            }
                        }
                        break;
                    case 7:
                        RestoreFirstBaseline(player, gameId, true);
                        draft = AppearanceDraft.From(player.Render);
                        break;
                    case 8:
                        ResetToSubtype(player, gameId, catalog);
                        draft = AppearanceDraft.From(player.Render);
                        break;
                }
            }
        }

        private static void PickEntry(
            string title,
            IReadOnlyList<VanillaAppearanceEntry> entries,
            AppearanceDraft draft)
        {
            if (entries == null || entries.Count == 0)
            {
                Popup.ShowFail("This base-only appearance group is unavailable.");
                return;
            }

            string[] options = new string[entries.Count];
            IRenderable[] icons = new IRenderable[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                VanillaAppearanceEntry entry = entries[i];
                options[i] = entry.Name + " {{y|— " + entry.Group + "}}";
                char foreground = EntryColor(entry.Foreground, entry.HasForeground, draft.Foreground);
                char detail = EntryColor(entry.Detail, entry.HasDetail, draft.Detail);
                icons[i] = BuildIcon(entry.Tile, foreground, detail);
            }

            int selected = Popup.PickOption(
                Title: AutopilotUiText.Title(title),
                Intro: "Choose a validated base-game appearance. Escape returns without changing the pending preview.",
                Options: options,
                Icons: icons,
                MaxWidth: 78,
                AllowEscape: true);
            if (selected >= 0 && selected < entries.Count)
            {
                ApplyEntryToDraft(entries[selected], draft);
            }
        }

        private static void SearchCatalog(
            VanillaAppearanceCatalogSnapshot catalog,
            AppearanceDraft draft)
        {
            string query = Popup.AskString(
                "Search validated names, groups, IDs, or base source. Leave blank to show every validated entry.",
                Default: string.Empty,
                MaxLength: 80,
                ReturnNullForEscape: true);
            if (query == null)
            {
                return;
            }

            query = query.Trim();
            List<VanillaAppearanceEntry> matches = new List<VanillaAppearanceEntry>();
            AddSearchMatches(matches, catalog.Subtypes, query);
            AddSearchMatches(matches, catalog.Pregens, query);
            AddSearchMatches(matches, catalog.Humanoids, query);
            if (matches.Count == 0)
            {
                Popup.Show("No validated base-game appearances matched that search.");
                return;
            }
            PickEntry("Appearance Search Results", matches, draft);
        }

        private static void AddSearchMatches(
            ICollection<VanillaAppearanceEntry> destination,
            IEnumerable<VanillaAppearanceEntry> entries,
            string query)
        {
            foreach (VanillaAppearanceEntry entry in entries)
            {
                if (query.Length == 0
                    || ContainsIgnoreCase(entry.Name, query)
                    || ContainsIgnoreCase(entry.Group, query)
                    || ContainsIgnoreCase(entry.Id, query)
                    || ContainsIgnoreCase(entry.Source, query))
                {
                    destination.Add(entry);
                }
            }
        }

        private static bool ContainsIgnoreCase(string value, string query)
        {
            return value != null
                && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ApplyEntryToDraft(
            VanillaAppearanceEntry entry,
            AppearanceDraft draft)
        {
            draft.Tile = entry.Tile;
            draft.Label = entry.Name + " [" + entry.Group + "]";
            if (entry.HasForeground)
            {
                draft.Foreground = RequireSolidColor(entry.Foreground, "catalog foreground");
            }
            if (entry.HasDetail)
            {
                draft.Detail = RequireSolidColor(entry.Detail, "catalog detail");
            }

            // Pregen background is part of that canonical preset. Subtype and
            // humanoid choices deliberately preserve the live Render background.
            draft.ApplyBackground = string.Equals(entry.Group, "Pregens", StringComparison.Ordinal)
                && entry.HasBackground;
            if (draft.ApplyBackground)
            {
                draft.Background = RequireSolidColor(entry.Background, "catalog background");
            }
        }

        private static void PickColor(string title, char current, out char selected)
        {
            selected = current;
            string result = Popup.ShowColorPicker(
                Title: AutopilotUiText.Title(title),
                Intro: "Only fixed base-game solid colors are accepted.",
                AllowEscape: true,
                DefaultSelected: current.ToString(),
                includeNone: false,
                includePatterns: false,
                allowBackground: false,
                previewContent: "@");
            if (result == null)
            {
                return;
            }
            if (result.Length != 1 || !IsSolidColor(result[0]))
            {
                Popup.ShowFail("The color picker returned a value outside the base solid-color whitelist.");
                return;
            }
            selected = result[0];
        }

        private static bool TryApplyDraft(
            GameObject expectedPlayer,
            string expectedGameId,
            VanillaAppearanceCatalogSnapshot catalog,
            AppearanceDraft draft,
            out string message)
        {
            if (!AutopilotOption.IsEnabled)
            {
                message = "Enable the Qud Autopilot master switch before applying an appearance. "
                    + "Browsing and first-baseline restoration remain available while disabled.";
                return false;
            }

            GameObject player;
            string gameId;
            string error;
            if (!TryGetSafeContext(
                expectedPlayer,
                expectedGameId,
                out player,
                out gameId,
                out error))
            {
                message = error;
                return false;
            }
            if (!ValidateDraft(draft, out error))
            {
                message = error;
                return false;
            }

            AppearanceBaselineRecord baseline;
            bool hasBaseline;
            try
            {
                hasBaseline = AppearanceStateStore.TryGetBaseline(gameId, out baseline);
            }
            catch (Exception exception)
            {
                AutopilotLog.WarnOnce(
                    "appearance-baseline-read",
                    "The appearance baseline could not be read; Apply was refused.",
                    exception);
                message = "The external appearance baseline is unreadable or incompatible. "
                    + "No appearance was changed: " + exception.Message;
                return false;
            }

            if (hasBaseline)
            {
                if (!AppearanceStateStore.MatchesPlayerIdentity(baseline, player))
                {
                    message = "The stored baseline belongs to a different player Blueprint/Subtype. "
                        + "No appearance was changed.";
                    return false;
                }
                if (!IsSafeRestorePayload(baseline))
                {
                    message = "The stored baseline no longer resolves to a safe base-game appearance. "
                        + "No appearance was changed.";
                    return false;
                }
            }
            else
            {
                if (!IsSafeInitialBaseline(player.Render))
                {
                    message = "The current first-time appearance cannot be proven base-only. "
                        + "Qud Autopilot will not replace it or record an unsafe restore point.";
                    return false;
                }

                AppearanceBaselineRecord captured = AppearanceStateStore.CaptureBaseline(
                    player,
                    XRLGame.CoreVersion.ToString(),
                    catalog.Provenance);
                if (!IsSafeRestorePayload(captured))
                {
                    message = "The current first-time Render contains fields that are not safe for an exact "
                        + "base-only restore point. No baseline or appearance was written.";
                    return false;
                }
                try
                {
                    AppearanceBaselineRecord stored;
                    AppearanceStateStore.TryCreateBaseline(gameId, captured, out stored);
                    baseline = stored;
                }
                catch (Exception exception)
                {
                    AutopilotLog.WarnOnce(
                        "appearance-baseline-write",
                        "The first appearance baseline could not be written; Apply was refused.",
                        exception);
                    message = "The first external appearance baseline could not be saved. "
                        + "No appearance was changed: " + exception.Message;
                    return false;
                }

                if (!AppearanceStateStore.MatchesPlayerIdentity(baseline, player)
                    || !IsSafeRestorePayload(baseline))
                {
                    message = "A concurrently stored baseline did not match this original player body. "
                        + "No appearance was changed.";
                    return false;
                }
            }

            GameObject commitPlayer;
            string commitGameId;
            if (!TryGetSafeContext(
                expectedPlayer,
                expectedGameId,
                out commitPlayer,
                out commitGameId,
                out error))
            {
                message = error;
                return false;
            }
            if (!ReferenceEquals(player, commitPlayer)
                || !string.Equals(gameId, commitGameId, StringComparison.Ordinal)
                || !AppearanceStateStore.MatchesPlayerIdentity(baseline, commitPlayer))
            {
                message = "The active original player body changed while the menu was open. "
                    + "No appearance was changed.";
                return false;
            }

            Render render = commitPlayer.Render;
            RenderSnapshot before = RenderSnapshot.Capture(render);
            try
            {
                render.Tile = draft.Tile;
                if (draft.ApplyForeground)
                {
                    render.SetForegroundColor(draft.Foreground);
                }
                render.DetailColor = draft.Detail.ToString();
                if (draft.ApplyBackground)
                {
                    render.SetBackgroundColor(draft.Background);
                }
            }
            catch (Exception exception)
            {
                Exception rollbackException = TryRollback(before, render);
                if (rollbackException != null)
                {
                    AutopilotLog.WarnOnce(
                        "appearance-apply-rollback",
                        "Applying an appearance failed, and restoring the prior Render fields also failed.",
                        new AggregateException(exception, rollbackException));
                    message = "Applying the appearance failed, and automatic Render rollback also failed. "
                        + "Inspect the character before saving. Apply error: " + exception.Message
                        + "; rollback error: " + rollbackException.Message;
                    return false;
                }
                AutopilotLog.WarnOnce(
                    "appearance-apply",
                    "Applying a validated appearance failed and its Render fields were rolled back.",
                    exception);
                message = "Applying the appearance failed; the previous Render fields were restored: "
                    + exception.Message;
                return false;
            }

            message = "Applied " + draft.Label
                + ". Save normally when ready; the selected base-game Render remains readable without Qud Autopilot.";
            return true;
        }

        private static bool RestoreFirstBaseline(
            GameObject expectedPlayer,
            string expectedGameId,
            bool askForConfirmation)
        {
            if (askForConfirmation && Popup.ShowYesNo(
                "Restore the exact Render fields recorded before Qud Autopilot's first appearance change for this save?")
                != DialogResult.Yes)
            {
                return false;
            }

            GameObject player;
            string gameId;
            string error;
            if (!TryGetSafeContext(
                expectedPlayer,
                expectedGameId,
                out player,
                out gameId,
                out error))
            {
                Popup.ShowFail(error);
                return false;
            }

            AppearanceBaselineRecord baseline;
            try
            {
                if (!AppearanceStateStore.TryGetBaseline(gameId, out baseline))
                {
                    Popup.ShowFail("No first appearance baseline is recorded for this save.");
                    return false;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.WarnOnce(
                    "appearance-restore-read",
                    "The appearance baseline could not be read; Restore was refused.",
                    exception);
                Popup.ShowFail("The external appearance baseline is unreadable: " + exception.Message);
                return false;
            }

            if (!AppearanceStateStore.MatchesPlayerIdentity(baseline, player))
            {
                Popup.ShowFail(
                    "The stored baseline does not match this original player's Blueprint/Subtype.");
                return false;
            }
            if (!IsSafeRestorePayload(baseline))
            {
                Popup.ShowFail(
                    "The stored baseline no longer resolves to a safe base-game Render. Nothing was restored.");
                return false;
            }

            GameObject commitPlayer;
            string commitGameId;
            if (!TryGetSafeContext(
                expectedPlayer,
                expectedGameId,
                out commitPlayer,
                out commitGameId,
                out error)
                || !ReferenceEquals(player, commitPlayer)
                || !string.Equals(gameId, commitGameId, StringComparison.Ordinal)
                || !AppearanceStateStore.MatchesPlayerIdentity(baseline, commitPlayer))
            {
                Popup.ShowFail(error ?? "The original player body changed before Restore could commit.");
                return false;
            }

            Render render = commitPlayer.Render;
            RenderSnapshot before = RenderSnapshot.Capture(render);
            try
            {
                render.Tile = baseline.Tile;
                render.ColorString = baseline.ColorString;
                render.TileColor = baseline.TileColor;
                render.DetailColor = baseline.DetailColor;
                render.RenderString = baseline.RenderString;
            }
            catch (Exception exception)
            {
                Exception rollbackException = TryRollback(before, render);
                if (rollbackException != null)
                {
                    AutopilotLog.WarnOnce(
                        "appearance-restore-rollback",
                        "Restoring the first baseline failed, and restoring the pre-operation Render fields also failed.",
                        new AggregateException(exception, rollbackException));
                    Popup.ShowFail(
                        "Restore failed, and automatic Render rollback also failed. Inspect the character before saving. "
                        + "Restore error: " + exception.Message
                        + "; rollback error: " + rollbackException.Message);
                    return false;
                }
                AutopilotLog.WarnOnce(
                    "appearance-restore",
                    "Restoring the first appearance baseline failed and was rolled back.",
                    exception);
                Popup.ShowFail(
                    "Restore failed; the previous Render fields were put back: " + exception.Message);
                return false;
            }

            Popup.Show(
                "Restored the first recorded appearance. The baseline was retained so Restore remains repeatable.");
            return true;
        }

        private static void ResetToSubtype(
            GameObject expectedPlayer,
            string expectedGameId,
            VanillaAppearanceCatalogSnapshot catalog)
        {
            GameObject player;
            string gameId;
            string error;
            if (!TryGetSafeContext(
                expectedPlayer,
                expectedGameId,
                out player,
                out gameId,
                out error))
            {
                Popup.ShowFail(error);
                return;
            }

            string currentSubtype = player.GetSubtype();
            VanillaAppearanceEntry subtype = VanillaAppearanceCatalog.FindSubtype(currentSubtype);
            if (subtype == null
                || !string.Equals(subtype.Name, currentSubtype, StringComparison.Ordinal))
            {
                Popup.ShowFail(
                    "The current Subtype is not one of the 24 strictly validated base Caste/Calling entries.");
                return;
            }
            if (Popup.ShowYesNo(
                "Reset only the icon and detail color to " + subtype.Name
                + "? Foreground/background and the actual Subtype remain unchanged.")
                != DialogResult.Yes)
            {
                return;
            }
            if (!string.Equals(player.GetSubtype(), currentSubtype, StringComparison.Ordinal))
            {
                Popup.ShowFail("The player's Subtype changed before reset could commit.");
                return;
            }

            AppearanceDraft draft = AppearanceDraft.From(player.Render);
            draft.Tile = subtype.Tile;
            draft.Detail = RequireSolidColor(subtype.Detail, "subtype detail");
            draft.ApplyForeground = false;
            draft.ApplyBackground = false;
            draft.Label = subtype.Name + " [Subtype reset]";

            string message;
            if (TryApplyDraft(player, gameId, catalog, draft, out message))
            {
                Popup.Show(message);
            }
            else
            {
                Popup.ShowFail(message);
            }
        }

        private static bool TryGetSafeContext(
            GameObject expectedPlayer,
            string expectedGameId,
            out GameObject player,
            out string gameId,
            out string error)
        {
            player = null;
            gameId = null;
            error = null;
            try
            {
                player = The.Player;
                gameId = The.Game?.GameID;
            }
            catch (Exception exception)
            {
                error = "The current player/save identity could not be read: " + exception.Message;
                return false;
            }

            if (player == null)
            {
                error = "No active player body is available.";
                return false;
            }
            if (expectedPlayer != null && !ReferenceEquals(expectedPlayer, player))
            {
                error = "The active player body changed while the appearance menu was open.";
                return false;
            }
            if (!player.IsOriginalPlayerBody())
            {
                error = "Return to the original player body before editing appearance.";
                return false;
            }
            if (player.Render == null)
            {
                error = "The original player body has no Render part.";
                return false;
            }
            if (player.HasEffect<Phased>())
            {
                error = "Wait until Phased has ended before editing or restoring the base appearance.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(gameId))
            {
                error = "This save has no stable GameID yet. Save once, then reopen the appearance editor.";
                return false;
            }
            if (expectedGameId != null
                && !string.Equals(expectedGameId, gameId, StringComparison.Ordinal))
            {
                error = "The active save changed while the appearance menu was open.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(player.GetSubtype()))
            {
                error = "The original player body has no stable Subtype identity for a safe baseline.";
                return false;
            }
            return true;
        }

        private static bool ValidateDraft(AppearanceDraft draft, out string error)
        {
            if (draft == null)
            {
                error = "No pending appearance is selected.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(draft.Tile)
                || !VanillaAppearanceCatalog.IsBaseTile(draft.Tile)
                || !SpriteManager.HasTextureInfo(draft.Tile))
            {
                error = "The pending tile is not in the validated base-only catalog.";
                return false;
            }
            if ((draft.ApplyForeground && !IsSolidColor(draft.Foreground))
                || !IsSolidColor(draft.Detail))
            {
                error = "The pending foreground/detail is not a fixed base-game solid color.";
                return false;
            }
            if (draft.ApplyBackground && !IsSolidColor(draft.Background))
            {
                error = "The pending preset background is not a fixed base-game solid color.";
                return false;
            }
            error = null;
            return true;
        }

        private static bool IsSafeInitialBaseline(Render render)
        {
            if (render == null)
            {
                return false;
            }
            if (!string.IsNullOrWhiteSpace(render.Tile))
            {
                return VanillaAppearanceCatalog.IsBaseTile(render.Tile)
                    && SpriteManager.HasTextureInfo(render.Tile);
            }
            return IsSafeTextGlyph(render.RenderString);
        }

        private static bool IsSafeRestorePayload(AppearanceBaselineRecord baseline)
        {
            if (baseline == null)
            {
                return false;
            }
            if (baseline.Tile != null
                && baseline.Tile.Length > 0
                && string.IsNullOrWhiteSpace(baseline.Tile))
            {
                return false;
            }
            if (!string.IsNullOrWhiteSpace(baseline.Tile))
            {
                if (!VanillaAppearanceCatalog.IsBaseTile(baseline.Tile)
                    || !SpriteManager.HasTextureInfo(baseline.Tile))
                {
                    return false;
                }
            }
            else if (!IsSafeTextGlyph(baseline.RenderString))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(baseline.RenderString)
                && !IsSafeTextGlyph(baseline.RenderString))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(baseline.DetailColor)
                && (baseline.DetailColor.Length != 1
                    || !IsSolidColor(baseline.DetailColor[0])))
            {
                return false;
            }
            return IsSafeRenderColorString(baseline.ColorString)
                && IsSafeRenderColorString(baseline.TileColor)
                && !ContainsControlCharacter(baseline.RenderString);
        }

        private static bool IsSafeRenderColorString(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return true;
            }
            if (value.Length == 1)
            {
                return IsSolidColor(value[0]);
            }
            for (int i = 0; i < value.Length; i += 2)
            {
                if ((value[i] != '&' && value[i] != '^')
                    || i + 1 >= value.Length
                    || !IsSolidColor(value[i + 1]))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsSafeTextGlyph(string value)
        {
            return value == "&&"
                || value == "^^"
                || (!string.IsNullOrWhiteSpace(value)
                    && value.Length == 1
                    && !char.IsControl(value[0]));
        }

        private static bool ContainsControlCharacter(string value)
        {
            if (value == null)
            {
                return false;
            }
            for (int i = 0; i < value.Length; i++)
            {
                if (char.IsControl(value[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static char EntryColor(string value, bool hasValue, char fallback)
        {
            return hasValue && value != null && value.Length == 1 && IsSolidColor(value[0])
                ? value[0]
                : fallback;
        }

        private static char RequireSolidColor(string value, string context)
        {
            if (value == null || value.Length != 1 || !IsSolidColor(value[0]))
            {
                throw new InvalidOperationException(context + " is outside the base solid-color whitelist.");
            }
            return value[0];
        }

        private static bool IsSolidColor(char color)
        {
            return SolidColorCodes.IndexOf(color) >= 0
                && ColorUtility.ColorMap.ContainsKey(color);
        }

        private static string ColorLabel(char color)
        {
            return "{{" + color + "|" + color + "}}";
        }

        private static IRenderable BuildIcon(string tile, char foreground, char detail)
        {
            if (string.IsNullOrWhiteSpace(tile)
                || !IsSolidColor(foreground)
                || !IsSolidColor(detail)
                || !SpriteManager.HasTextureInfo(tile))
            {
                return null;
            }
            return Renderable.UITile(tile, foreground, detail);
        }

        private static Exception TryRollback(RenderSnapshot snapshot, Render render)
        {
            try
            {
                snapshot.Restore(render);
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private sealed class AppearanceDraft
        {
            public string Tile;
            public char Foreground;
            public char Detail;
            public char Background;
            public bool ApplyForeground;
            public bool ApplyBackground;
            public string Label;

            public static AppearanceDraft From(Render render)
            {
                if (render == null)
                {
                    throw new ArgumentNullException(nameof(render));
                }

                char foreground = render.GetTileForegroundColorChar();
                if (!IsSolidColor(foreground))
                {
                    foreground = render.GetForegroundColorChar();
                }
                if (!IsSolidColor(foreground))
                {
                    foreground = 'y';
                }

                char detail = 'Y';
                if (!string.IsNullOrEmpty(render.DetailColor)
                    && render.DetailColor.Length == 1
                    && IsSolidColor(render.DetailColor[0]))
                {
                    detail = render.DetailColor[0];
                }

                return new AppearanceDraft
                {
                    Tile = render.Tile,
                    Foreground = foreground,
                    Detail = detail,
                    Background = 'K',
                    ApplyForeground = true,
                    ApplyBackground = false,
                    Label = "current Render"
                };
            }
        }

        private sealed class RenderSnapshot
        {
            public string Tile;
            public string ColorString;
            public string TileColor;
            public string DetailColor;
            public string RenderString;

            public static RenderSnapshot Capture(Render render)
            {
                return new RenderSnapshot
                {
                    Tile = render.Tile,
                    ColorString = render.ColorString,
                    TileColor = render.TileColor,
                    DetailColor = render.DetailColor,
                    RenderString = render.RenderString
                };
            }

            public void Restore(Render render)
            {
                render.Tile = Tile;
                render.ColorString = ColorString;
                render.TileColor = TileColor;
                render.DetailColor = DetailColor;
                render.RenderString = RenderString;
            }
        }
    }
}
