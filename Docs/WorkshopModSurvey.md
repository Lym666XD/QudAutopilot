# Subscribed Workshop Mod Survey

Updated: 2026-07-10

Generated from local Workshop content under:

`~/Library/Application Support/Steam/steamapps/workshop/content/333640`

All subscribed Workshop items scanned here are source/XML mods. No `.dll` files were present at scan time.

## High-Level Findings

- The strongest automation patterns are targeted Harmony patches, `CommandEvent`, `InventoryActionEvent`, `OwnerGetInventoryActionsEvent`, `AutoexploreObjectEvent`, and, only when persistence is acceptable, `PlayerMutator` + player `IPart`.
- Autoget behavior is commonly changed through `GameObject.ShouldAutoget`, `GameObject.CanAutoget`, or object parts that answer `AutoexploreObjectEvent`.
- Large QoL mods such as QudUX and Zone Loot List are useful references for custom popups, command layers, persistent settings, and save-safe uninstall paths.
- For our mod, the safest first modules should be non-destructive: command listeners, configurable autoget filters, zone loot selection, and status/reporting tools.

## Current Qud Autopilot Comparison

Qud Autopilot now covers much of the same territory as QudUX, Sundries, M32's QoL, Manage Liquids, Zone Loot List, Automatically Reload, Let Me Wiki That For You, Highlight Unread, You Spot a Legendary!, Automatic Player Location Note, and Autoexplore+. The implementation is deliberately different: one main menu, external JSON rules/state, runtime Harmony/event patches, and no default save-resident custom player/item/NPC parts or custom game systems.

Main remaining gaps after the 2026-07-10 Workshop comparison:

- Rule UX: pickup, disassembly, buy, and sell previews work, but the player-facing rule model still needs simplification.
- Trade validation: buy/sell selection and Zone Trade are implemented as safe selectors, not auto-confirmed trades, and still need more in-game validation.
- Tidy Pack cadence: automatic triggering should be long-interval, not after every pickup.
- Auto-digging: currently safe-paused; the next design is a direct carried-tool wall action without `PathAsBurrower`, temporary `Digging`, or weapon/player part mutation.
- Vanilla message-log noise: Qud Autopilot deduplicates its own logs, but has not yet fully filtered repeated vanilla messages such as movement-through-plants/blocked-path spam.

## Mod Inventory

| Workshop ID | Title | Function | Implementation Notes | Useful For Qud Autopilot |
|---|---|---|---|---|
| `1134036260` | Caves of Qud Expanded | Large content expansion: new genotype/subtypes, equipment tiers, weapons, armor, cybernetics, skills, balance changes, population/object XML. | Mostly XML data plus mutation/equipment scripts. It is content-heavy rather than automation-heavy. | Reference for large XML layout and broad compatibility concerns. |
| `1440350071` | Auto Disassemble Rifles | Marks desert rifles as scrap so they can be auto-disassembled instead of carried. | Small `ObjectBlueprints.xml` merge adding `intproperty Scrap=1` to `Desert Rifle`. | Good example of solving a QoL annoyance with pure XML. |
| `1804499742` | QudUX | Broad UX overhaul: revamped inventory/cooking/build-library menus, autoget exclusions, quick pickup menus, sprite editing, quest-giver help, merchant restock info, game stats. | Large source mod using command listeners, custom screens, Harmony UI patches, persistent `NameValueBag` settings, and player parts. | Best reference for polished UI, quick-pickup flow, persistent per-blueprint autoget preferences, and command architecture. |
| `1875037333` | Autoget Anything | Lets the player list discovered items in the current screen and mark selected items for autoget. | Adds player `IPart`; builds ghost inventory entries; selected real items get `Scrap`/autoget-like behavior. | Reference for batch selection and converting menu picks into auto-pickup behavior. |
| `1895937302` | Consolidate Liquids | Adds an inventory action to consolidate a selected pure liquid into higher-capacity containers. | `PlayerMutator` adds an `IPart`; listens to inventory actions; groups `LiquidVolume` parts and transfers volume. | Early/simple model for liquid management actions. |
| `1911715379` | Automated fight and movement | Adds commands for melee nearest enemy, fire nearest enemy, and walk to target, with HP threshold. | Player `IPart` registers custom commands; uses `FindPath`, `PickTarget`, `CommandFireMissileWeapon`, `CommandReload`, and direct `Move`. | Direct reference for one-step combat automation and safety thresholds. |
| `2418909348` | Copper Wire Auto-Pickup | Autopicks wire during the Argyve copper wire quest, configurable by minimum wire length and quest/always mode. | Harmony postfix on `GameObject.ShouldAutoget`; checks quest state and `Wire.Length`. | Reference for conditionally extending autoget without replacing vanilla rules. |
| `2462160816` | Hexagun | Adds missile weapon slots to match the player's non-extrinsic hands. | `PlayerMutator` and Harmony postfix on `Body.UpdateBodyParts`; manipulates anatomy/body part list. | Reference for structural player mutation, not a near-term automation target. |
| `2550606723` | AutoPickDaggers | Adds an option to include dagger-like short blades in autoget. | Harmony postfix on `ShouldAutoget`; checks melee skill `ShortBlades`, weight, takeability, dropped/temporary flags. | Useful filter pattern for item-class autoget rules. |
| `2558297122` | Toggle Autoget | Adds global autoget enable/disable option and optional keybind. | Harmony prefix on `ShouldAutoget`; player listener handles `CmdToggleAutoget` and flips an option. | Direct reference for a global automation kill switch. |
| `2721168249` | Auto Drop Bedding | Automatically lays out bedrolls when making camp and adds a campfire menu action. | Harmony postfix on `Survival_Camp.AttemptCamp`; player/menu part handles `GetCookingActionsEvent`. | Reference for contextual automation after successful ability use. |
| `2918530450` | Zero Carried Weight | Sets carried weight to zero. | Harmony postfix on `GetCarriedWeightEvent.GetFor`. | Cheat example; useful only as a simple event patch reference. |
| `3013535764` | Improved Combat Tooltips | Adds floating combat feedback: combined damage, special damage colors, penetration/miss/block rolls, XP tooltips. | Multiple Harmony patches around damage, XP, and floating text; options gate each display feature. | Reference for action-end aggregation and unobtrusive feedback. |
| `3072722000` | More Moddable Tinkering | Increases number of item mods allowed through an option. | Harmony postfix on `GameObject.GetModificationSlotsUsed`. | Simple option-driven balance patch reference. |
| `3092205971` | Shopping List | Character-specific shopping list; scans vendors in current zone; highlights merchants with desired items; supports import/export codes. | `IPlayerPart` with activated ability, `CommandEvent`, `ZoneActivatedEvent`, Harmony restock patch, persistent dictionaries. | Strong reference for zone scanning, persistent per-character data, and merchant/item matching. |
| `3106631574` | Automatically Reload | When firing an empty gun, reloads instead of showing the reload warning popup. | Harmony transpiler on `XRLCore.PlayerTurn` replacing reload-warning branch with reload action. | Reference for invasive but targeted command-flow patching. |
| `3300989737` | Highlight unread | Marks unread books and unlearned data disks in item display names. | Adds a display-name `IPart`; uses `GetDisplayNameEvent`; includes `revealfresh` wish to update existing zone items. | Reference for display-only QoL and wish-based migration. |
| `3302350080` | Zone Loot List | Lists known zone loot, sorts by weight/value, lets player mark items for pickup/travel, and includes inventory drop helper. | Player parts, custom popup layer, `AutoexploreObjectEvent` beacon part, item knowledge tracking, commands/options/skills XML. | Primary reference for our future safe zone-loot automation module. |
| `3316416182` | Manage Liquids | Inventory liquid manager: consolidate, reserve amount, refill liquid cells, handle acid/lava/container priorities. | `IScribedPart` on player; inventory action integration; sorts `LiquidVolume` objects by container priority and options. | Best reference for robust liquid/container automation. |
| `3342676536` | Let Me Wiki That For You | Adds a Wiki button to item descriptions. | Harmony transpiler on `Description.HandleEvent(InventoryActionEvent)`; opens wiki search URL by blueprint. | Reference for adding extra buttons to existing UI flows. |
| `3371639487` | Show Weapon, Item Stats | Adds rich item stats: estimated damage, PV/dice, range, ammo/charge, shield block, liquid container info, item condition, optional cooking-effect tweak. | Many Harmony patches on display-name and performance/stat methods; large Options.xml. | Reference for information-rich display augmentation. |
| `3381719962` | Autoexplore+ | Extra-sensory hostile detections do not interrupt autoexplore if the hostile is not targeting the player and is more than 2 tiles away. | Player part handles `ExtraHostilePerceptionEvent`; clears the event's hostile when safe to ignore. | Excellent reference for nuanced autoexplore interruption rules. |
| `3386397574` | Endless EXP Scaling | Ensures XP never falls to zero by scaling reward by target tier. | Replaces `AwardXPEvent` handling through a custom `Experience` part. | Balance/cheat reference; not central to automation. |
| `3403942187` | More Modding Goodies! | Modding library plus bug fixes and wishes; includes MoreCrafting, C# wish tools, ongoing-action helpers, logging, bug-fix patches. | Broad utility library with attributes, `MoreOngoingAction`, Harmony patches, custom wishes, and XML-driven crafting hooks. | Reference for reusable infrastructure, long-running actions, and debugging helpers. |
| `3413952216` | Pick That Up! - AutoLoot | Lets player toggle auto-loot for item names from inventory/item actions. | Player part stores game-state toggles by display name; Harmony postfix makes `ShouldAutoget` true for toggled items. | Direct reference for per-item autoloot toggles. |
| `3600093370` | Automatic Player Location Note | Automatically creates/updates journal note for current location and optional regional indicators on notes. | Harmony patch on `ZoneManager.SetActiveZone`; uses `JournalAPI`; options for note formatting. | Reference for zone-change hooks and journal automation. |
| `3602041641` | Auto Digging Tool | Makes inventory digging tools enable autoexplore digging by adding drill behavior to current weapon / player. | Player listener plus Harmony patches on inventory add/remove, equip, and `PathAsBurrower`; configurable drill bonuses. | Reference for enabling vanilla autoexplore capabilities based on carried tools. |
| `3602864119` | FastScroll | Holding Shift accelerates mouse-wheel scrolling on trade screen. | Harmony patch on trade UI scroll handler. | Small UI input patch reference. |
| `3609451514` | Autoget Blacklist | Adds item menu actions to blacklist identified artifacts, food, harvest outputs, and ammo from autoget; optional broader treat-as-scrap categories. | `IPlayerSystem` handles inventory action menus; Harmony prefixes on `ShouldAutoget`, `Examiner`, ammo, harvest, and disassemble scrap toggles. | Best reference for safe negative autoget rules and per-blueprint blacklist state. |

## Design Notes For Our Mod

### Safe First Modules

1. Global automation enable/disable command, modeled after Toggle Autoget.
2. Per-blueprint autoget allow/block lists, combining QudUX and Autoget Blacklist ideas.
3. Zone loot selector using `AutoexploreObjectEvent` beacon parts, modeled after Zone Loot List.
4. Inventory liquid cleanup, modeled after Manage Liquids.
5. Autoexplore interrupt tuning, modeled after Autoexplore+.

### Patterns To Prefer

- Prefer Harmony/event hooks, runtime caches, and external JSON for default Qud Autopilot modules.
- Use player `IPart`/`IPlayerPart` only when a feature explicitly accepts save-state footprint and provides a cleanup path.
- Avoid `HasCallAfterGameLoaded` + `PlayerMutator` for default modules.
- Use `OwnerGetInventoryActionsEvent` and `InventoryActionEvent` for item-menu commands.
- Use Harmony only when vanilla has no exposed event path.
- Store user choices by blueprint where possible; display names are less stable.

### Patterns To Avoid Initially

- Full `XRLCore.PlayerTurn` transpilers unless there is no safer hook.
- Direct body/anatomy mutation unless the feature explicitly requires it.
- Cheat-style global stat overrides in the core automation module; keep those optional and isolated.
