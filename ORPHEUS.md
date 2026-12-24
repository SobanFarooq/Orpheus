# ORPHEUS
## Windows media player • Product brief and implementation instructions for Codex

Read this entire file before editing. Then build the application. The product decisions below are settled. Start with a short implementation plan and proceed to working code in the same session. Do not stop at a proposal, screenshot, scaffold or mock-data demo. Work in small runnable increments. Leave a tested, recoverable build at each milestone.

The application is called **Orpheus**. Use ORPHEUS for the wordmark, Orpheus for the Windows app name, executable, namespaces, settings and data directory. The earlier name AURA is retired. This is a personal Windows product, independent of any university or operating systems coursework.

### Working agreement

- Inspect the selected repository, applicable instructions, installed SDKs, target architecture and existing changes. Preserve unrelated work. If the parent folder contains xv6, kernel coursework or other projects, create a separate Orpheus subdirectory. Never edit the coursework to accommodate this app. If already in a dedicated Orpheus repository, use that root.
- Keep this brief intact. Maintain a short STATUS.md listing what actually works, how to run it, checks performed, unresolved risks and the next concrete task. On a later session, read it and verify the current code before continuing.
- Prefer a functioning end-to-end flow over disconnected feature shells. Do not ship fake controls, fabricated library items, fake internet results or simulated playback. Hide unfinished commands. Keep test data isolated from the real profile.
- Resolve routine implementation decisions independently. Explain deviations and evidence. If a required external dependency is missing, finish all independent work, state the exact blocker and give reproducible setup steps. Never claim tests passed without executing them.
- Do not publish, upload user media, change system file associations, install system-wide services or modify user files as part of development. No telemetry, mandatory account, subscription or cloud library.
- The first evening is a prioritization constraint. Aim for an enjoyable working slice. Full VLC feature parity and advanced effects are a longer roadmap.

## 1. The experience to build first

A user opens Orpheus, chooses a local folder containing Suits, and gets a working series library. They search for “Suits”, select the 2011 series, preview several available wallpapers behind the actual Home controls and save one. The artwork remains available on the next offline launch when cached. Selecting an episode fades the menu away and starts the local file. Back restores the same selection and updates progress. Resume survives a full restart.

The same app turns an arbitrary directory into an ordered playlist without identifying anything online. It plays music in a separate, album-focused workspace. The user can open a single file in seconds without importing a library.

**Success test:** Can someone complete those journeys without understanding codecs, media servers, folder conventions or API terminology? The online provider may require a one-time credential setup. Local playback must never depend on that setup.

### Priorities

| Order | Deliverable | Proof |
|---|---|---|
| 0 | Windows playback and overlay feasibility | A real local video plays, controls receive input, fullscreen and Back work |
| 1 | Persistent offline library | Import a folder, select an episode, resume after restart, play the next item in order |
| 2 | Cinematic Home and identity | Select a title, apply local art, identify online, preview and retain a backdrop |
| 3 | Independent Music workspace and ambience | Real queue, transport, artwork, navigation and non-overlapping audio |
| 4 | Release quality | Accessibility, track handling, failure recovery, build packaging, performance checks |
| Later | Advanced playback and personalization | Add one tested capability at a time from section 14 |

Implement each milestone through UI, domain logic, storage where needed and validation. Use a coherent visual system from the first screen. Spend time on shaders only after proving video and overlay composition.

## 2. Functional architecture

### Navigation and ownership

| Destination | Owns | Primary action |
|---|---|---|
| Home | Last selection, continue watching, recent additions, favourites, collections | Resume or Play |
| Movies | Film library, detail pages, alternate versions | Play selected version |
| Series | Shows, seasons, episodes, watched state | Continue next available episode |
| Music | Albums, artists, tracks, playlists, Now Playing | Start or modify queue |
| Library | Sources, local videos, playlists, collections, unmatched items, rescans | Add folder |
| Favourites | Pinned titles, playlists and songs with type filters | Open saved item |
| Settings | Playback, appearance, ambience, providers, storage, privacy, shortcuts, About | Preview or change a preference |

Cinema is the shared video experience across Home, Movies and Series. Avoid a redundant Cinema destination. Personal videos and lectures are accessible from Library and can be pinned to Home. The Player is a full-window mode reachable from any appropriate view. Search, Add Folder, Identify, Artwork Studio and track pickers are temporary surfaces. Keep one window and a back stack.

Back dismisses the topmost popup first. Then it leaves fullscreen if necessary, then returns from playback to the launching view. Provide an explicit Back to library control that can return directly. Restore the originating route, filters, scroll offsets, focused item, season, selected episode and wallpaper. If the item disappeared, focus the nearest valid item. Music may continue during navigation with a compact transport. Video stops on leaving playback unless a deliberate mini-player mode is active.

### Technology baseline

Use C#, .NET 10 LTS, WPF, XAML, MVVM and x64 Windows. Target Windows 11 and test compatible Windows 10 systems where available. Check tooling and package compatibility before locking versions. Prefer stable, compatible dependencies. Do not switch to a browser wrapper for convenience.

| Concern | Starting choice |
|---|---|
| View models and commands | CommunityToolkit.Mvvm or simple equivalent |
| Playback | LibVLCSharp.WPF with compatible native VideoLAN.LibVLC.Windows runtime |
| Storage | Microsoft.Data.Sqlite, versioned SQL migrations and parameterized queries |
| Metadata | Typed HttpClient, System.Text.Json, TMDB adapter |
| File discovery | System.IO, FileSystemWatcher, bounded Channels and cancellable workers |
| Probing | Native engine metadata first, optional FFprobe for richer technical inspection |
| Artwork | WPF decoding and cached brushes first, SkiaSharp if justified |
| Menu audio | Dedicated controllable audio channel, NAudio if needed |
| Tests | xUnit or existing project convention, deterministic fakes for network and clock |

At initial handoff, dotnet was unavailable on PATH in the planning workspace. Recheck on the actual machine. Check normal install locations, architecture and available SDKs. Document exactly what is needed for build and publish. Never silently downgrade the target framework or add an unverified binary.

### Suggested solution layout

~~~text
Orpheus/
  Orpheus.sln or Orpheus.slnx
  src/
    Orpheus.App/             WPF shell, routes, views, controls, themes, composition root
    Orpheus.Core/            entities, use cases, contracts, policies, state machines
    Orpheus.Infrastructure/  SQLite, migrations, providers, files, artwork cache
    Orpheus.Playback/        native player, transport, audio coordination, lifecycle
  tests/
    Orpheus.Core.Tests/
    Orpheus.Integration.Tests/
  assets/                    original or licensed fallback visuals and icon sources
  docs/                      design tokens, playback spike results, manual test checklist
  README.md
  STATUS.md
  THIRD-PARTY-NOTICES.md
~~~

Core must compile without WPF or native video dependencies. Keep view code-behind for view concerns such as focus, window handles, composition and gestures. Put ownership of long-running processes in services with clear cancellation and disposal. Avoid a giant MainWindow, duplicated player instances, static global mutable state or a separate abstraction for each trivial method.

### Core contracts and invariants

- IPlaybackEngine opens a local media source, reports actual state and capabilities, exposes duration, position, seekability, tracks, volume, speed, end and failure. Include a session identifier in notifications. Stop and disposal are idempotent. Marshal native events safely before updating UI. Do not block native callbacks.
- PlaybackCoordinator owns exactly one foreground session, queue and resume policy. Route Play, Resume, Next, Stop and Back through it. A stale end event must never advance a new queue.
- AudioCoordinator owns foreground versus menu audio, fades and user volume preferences. Commands to the native player must have one owner.
- LibraryIndexer enumerates, probes and reconciles sources. LibraryRepository owns durable reads and transactions. Use short batched writes. Publish incremental results without reloading every row.
- MetadataProvider exposes movie and series search, details, season details and artwork discovery. Normalize responses to provider-neutral domain objects. Keep online fields separate from local technical facts.
- ArtworkService resolves the selected image, downloads previews, validates bytes, manages disk and memory caches, extracts a palette and stores framing. UI should never depend on an internet image URL directly.
- NavigationStore retains route state. Presentation settings and animations belong to the UI layer. An animation completion callback must never be the sole trigger for a database write or playback command.
- For every replaceable asynchronous operation use cancellation plus an operation ID. Verify the current ID before applying a result. Rapidly switching A → B → C must leave C selected even if A downloads last.

## 3. Data and storage

Use a per-user writable directory under %LOCALAPPDATA%/Orpheus for the database, settings, cache and rotating diagnostic logs. Keep runtime state out of the installation folder. Separate disposable cache entries from durable preferences, progress and user-imported custom artwork. Expose storage use and Clear cache with a precise explanation.

Suggested relational model. Choose concrete SQL names and types consistently. Use local stable IDs, foreign keys, uniqueness constraints and explicit migration tests.

| Entity | Essential data and rules |
|---|---|
| Source | ID, canonical root, kind, recursive flag, watch flag, lookup policy, last successful scan, status |
| MediaFile | ID, normalized unique path, original display path, size, modified UTC, optional identity hint, duration, codecs, resolution, availability |
| SourceFile | Source-to-file association for overlapping roots, last scan generation |
| Title | ID, type, display title, original title, year, synopsis, match state, optional provider and provider ID |
| Season / Episode | Series ID, season and episode numbers, title, optional air date, still, optional alternate ordering |
| PlayableVersion | Logical movie or episode to file mapping, edition, optional segment boundaries, default choice |
| Artist / Album / Track | Local IDs, tags, album artist, disc, track number, file ID, optional cover |
| Playlist / PlaylistEntry | Manual or folder-backed type, stable entry IDs, file or playable reference, sortable position, source link |
| Collection / CollectionItem | Curated logical items, custom order and cover, independent of disk location |
| Artwork / ArtworkChoice | Owner, kind, source, provider path or local copy, dimensions, language, focal point, text side, palette, locked choice |
| Progress / History | File or version ID, optional episode context, last position in ms, duration, watched state, last played UTC, session ID |
| Favourites / Overrides | Owner key, pin date, explicit per-field edits and artwork locks |
| Settings / SchemaVersion | Validated preferences, migration state, no raw API tokens |

Use milliseconds for internal playback positions and UTC for saved times. Validate unknown or changing durations. Index title search, episode ordering, canonical paths and recent progress. Use transactional updates for match changes and playlist reorders. Never merge two physical copies just because their titles match. Never transfer watch history to an unrelated file solely because a filename was reused.

User edits outrank a manual match, which outranks confident automatic suggestions, then filename inference. Refreshing provider details cannot override locked art, user labels, file paths, local durations or progress. Removing a source detaches library references after confirmation and preserves shared files. It never deletes media from disk.

## 4. Import, folders and playlists

### Entry points

- First launch offers Open file, Add folder and a small Settings entry. Accept drag-and-drop of files and directories. A single playable file opens immediately. Multiple files form a temporary queue in a predictable order. Dropping a subtitle on active video attaches it.
- Add folder uses a native directory picker. Show a live preview with cover, editable name, detected type, item count, estimated runtime when known, Include subfolders, Watch for changes and online lookup policy. Unknown values say “Scanning…” or stay hidden.
- Offer Movies, TV series, Music, Anime, Personal videos, Lectures, Mixed and Folder playlist. Default to local-only for personal, lecture, mixed and unidentified material. No network requests on initial scan unless explicitly enabled for that source.
- Distinguish a live folder playlist from a manual snapshot. A live list tracks matching files. A snapshot keeps the user's order and can combine folders. Offer Save as manual playlist. If manually ordered live lists are supported, append new files consistently and preserve relative order.
- Use a short, informative progress indicator with Cancel. Let completed items play while the rest scan. A cancelled or failed scan is never evidence that a file was deleted.

### Recognition examples

| Input | Expected result |
|---|---|
| Suits/Season 03/Suits.S03E05.1080p.mkv | Suits, season 3 episode 5, technical tag removed from search |
| Suits/Season 1/02 - Errors and Omissions.mp4 | Infer episode 2 from folder context, preserve original name |
| Show.2x09.mkv | Season 2 episode 9 |
| Show.S01E01E02.mkv | One file associated with two episodes, no invented split time |
| Show.S00E01.mkv | Special, excluded from main autoplay unless explicitly queued |
| Film Title (2019) [2160p].mkv | Movie title and year, retain version metadata |
| Lecture 2.mp4, Lecture 10.mp4 | Natural numeric order, no TV lookup |
| Track 01.flac and adjacent cover.jpg | Read embedded tags and artwork, then folder fallback |

Preserve meaningful titles containing numbers. Infer show names from parents before generic season labels. Leave ambiguous anime numbering, extras and incomplete names editable. Recognize same-basename subtitle sidecars with optional language, forced and accessibility tags. Handle Unicode, spaces, long paths, locked files, unsupported formats and inaccessible subdirectories individually.

### Scan lifecycle

1. Validate and normalize the root. Avoid junction cycles and accidental traversal outside selected roots. Deduplicate equivalent paths using appropriate Windows semantics.
2. Enumerate on background workers. Start with two concurrent probes and a bounded pending queue. Prioritize visible items. Defer expensive analysis during playback if it causes stutter.
3. Upsert in batches, skipping unchanged files. Pass paths as discrete process arguments if invoking FFprobe. Apply timeouts, drain output and dispose only owned workers.
4. Debounce watcher bursts. Wait for partially copied files to stabilize. Reconcile on overflow, app restart, reconnect and manual rescan. Reconcile missing items only after a successful scan of the relevant scope.
5. Mark disconnected sources offline. Preserve covers and progress, display Reconnect or Locate, and validate relinking before changing paths. Never show an empty drive as a freshly emptied library.

## 5. Online identification and Artwork Studio

### Exact Suits workflow

1. Right-click a show, open its ellipsis menu or press the keyboard context-menu key. Offer Play or Resume, Episodes, Favourite, Add to collection, Identify media or Fix match, Customize artwork, Edit information, Open file location and Remove from library.
2. Identify opens a focused sheet with the cleaned title prefilled, TV or Movie tabs, optional year and language. Enter “Suits”. Keep local global search separate from explicit online lookup.
3. Show matching results with small posters, original and localized titles, first year and a short synopsis. Distinguish versions, remakes and similarly named shows. Show the provider. Never silently choose the first search result.
4. Select Suits (2011). Preview what will change. Apply the series identity once to the show, then map known episode numbers. Fetch season information lazily. Missing provider episodes remain playable with local labels. Do not create pretend playable episodes.
5. Offer “Choose background”. Also allow an artwork-only search for a custom folder or playlist without changing its title, description, ordering or identity.
6. Browse Backdrops, Posters, Logos and Custom. Prefer landscape text-free art for the hero, portrait art for posters and transparent title graphics where available. Show dimensions, language and source. Allow a local file at any time.
7. Selecting a thumbnail previews the actual Home composition, including title, rail, text gradient, progress and accent. Let the user drag the focal point and choose text left, right or automatic. Provide Reset, Cancel and Apply. Escape restores the last committed choice and palette.
8. Apply downloads or copies the chosen asset, verifies it can decode, saves framing and palette, then atomically changes the active reference. Keep the prior art on failure. Persist the choice through restart, metadata refresh and rescan. Support reverting to automatic.
9. Fix match replaces provider information after confirmation. Keep file mappings, watched state and manual overrides. Allow unmatch. If different series use different episode orders, show unresolved mappings rather than silently relabeling them.

### Provider implementation

Start with TMDB v3. Verify current provider documentation, usage terms, image handling, attribution, limits and credentials before release. Use the provider's supported interfaces. Avoid general website scraping. Provide a Settings → Metadata panel with connection status, language, credentials setup, test connection and disable lookup.

| Operation | Endpoint relative to the v3 base |
|---|---|
| Search show | GET /search/tv with query, optional first_air_date_year and language |
| Search film | GET /search/movie with query, optional primary_release_year and language |
| Show or movie details | GET /tv/{id} or /movie/{id} |
| Season mapping | GET /tv/{id}/season/{number} |
| Artwork candidates | GET /tv/{id}/images or /movie/{id}/images |
| Image sizing and base URL | GET /configuration |

Use encoded parameters and HTTPS. Request appropriate image languages including neutral artwork where supported. Use small thumbnails in the chooser and a suitable full-size asset for the committed background. Do not fetch all originals. Load cast, descriptions and credits on demand. Keep provider image availability and local technical resolution distinct.

Development credentials may come from ORPHEUS_TMDB_TOKEN. For user-entered credentials use a Windows-protected per-user secret store. Never embed a shared secret in the binary, commit tokens or log authorization headers. For public distribution review provider licensing and credential architecture separately. Include required attribution and approved branding in About or Credits, following current terms.

Search on explicit submit or after about 350 ms of inactivity in the online sheet. Cancel earlier requests and ignore stale responses. Handle missing credentials, offline, no results, 401/403, 404, 429, corrupt images, timeouts and service failure distinctly. Respect Retry-After and keep retries bounded. Local playback and local artwork must remain available throughout. Use fake HTTP responses for automated tests. Clearly distinguish live integration verification from fixture tests.

### Artistic composition and fallback

- Resolve locked choice first, then selected provider image, appropriate local artwork, representative local frame, finally an original theme background. Avoid extracting a black opening frame. In spoiler-safe mode use series art instead of future episode stills.
- Cache scaled variants by provider path, dimensions and version. Bound decoded memory. Keep visible and adjacent items hot. Use atomic file replacement, reasonable download and pixel limits, and a configurable disk budget. Protect user-imported originals from cache eviction. Follow provider caching terms.
- Store focal coordinates normalized to 0–1. Scale to cover with scale = max(view width / image width, view height / image height). Place the focal point near the desired screen anchor, clamp translation so no blank edge appears and recompute after resize. Keep text away from the subject. Provide a manual override before attempting smart detection.
- Palette extraction uses a downsampled image, rejects near-black noise and blown highlights, chooses a stable dominant hue and supporting accent, then checks text contrast over the actual backdrop. Clamp saturation. Retain neutral white text. If extraction fails, use Midnight. Avoid per-frame analysis during normal playback.

## 6. Playback, queue and progress

### Prove the rendering path early

WPF and native video surfaces can occupy different composition layers. Ordinary WPF opacity and z-order may not affect the video. Before investing in a custom shell, create a small real playback view with supported LibVLCSharp overlay placement. Test click-through, keyboard focus, resize, multi-monitor DPI changes, fullscreen, minimize/restore, return to Home and shutdown. Record actual results in docs.

Try an opaque artwork cover in the supported overlay, then fade the cover away over the prepared video. Validate on hardware. A Playing event alone does not guarantee a visible decoded frame. Use reliable available output/readiness signals and a tested fallback. Do not rely on a fixed sleep or continuously copy full-resolution frames through the CPU. If a seamless overlap is unreliable, use a short intentional fade through a neutral dark surface. Report the compromise. Consider an alternative renderer behind the existing interface only when the spike demonstrates a specific limitation.

### State model

| State | Required behaviour |
|---|---|
| Browsing | Foreground silent, menu ambience eligible |
| Preparing | Snapshot return route, allocate session, prepare file, retain artwork and cancel affordance |
| Opening | Validate tracks and seekability, seek once when ready, keep foreground quiet until handoff |
| Playing | Foreground owns sound, progress saved periodically, controls auto-hide |
| Paused | Preserve frame, show controls, keep menu audio silent |
| Buffering | Preserve last image where possible, delay spinner to avoid flicker |
| Ending | Distinguish natural completion, user Stop, Back, error and replacement |
| Returning | Persist position, stop and release foreground resources, restore selection and focus |
| Failed | Explain failure, provide Retry, Locate or Back, restore appropriate audio state |

Handle Back during opening, repeated Play clicks, second selection during buffering, end events after disposal and window closure during a save. A cancelled launch cannot start audio later. Serialize transitions that touch native player lifetime. Never hold a UI lock while awaiting a native callback.

### Resume defaults

- Save progress approximately every five seconds during playback and on pause, seek completion, stop, replacement and orderly close. Throttle writes during scrubbing. Persist the last valid position before disposal resets it.
- For normal long-form video, offer Resume after 15 seconds and before 95% complete. For short clips use proportional thresholds. Store accurate progress even if the UI offers Play from start. Handle unknown duration and unseekable streams gracefully.
- Treat natural end as completed. A seek near the end alone does not mark watched. Offer manual watched/unwatched controls. Keep completed history separate from the next recommended action.
- Continue watching chooses an unfinished episode first, otherwise the next available unwatched episode in order. Do not silently jump a missing episode. Explain gaps and offer an explicit skip. Avoid specials in normal season order. Multiple versions must not play twice.
- Offer optional next episode countdown, default 8 seconds at natural end. Play now, Cancel and Back remain accessible. Never infer credits from an arbitrary timestamp. Skip intro or credits only with trustworthy or manual markers.
- Private session keeps playback position and queue changes in memory without updating persistent history, recently opened paths or resume points. Explain limits of app-level privacy.

### Player controls

Minimal top row with Back, title and episode. Bottom floating transport with elapsed/remaining time, seek bar, play/pause, previous/next, configurable seek, volume/mute, subtitles, audio, playback speed, fullscreen and overflow. Group advanced controls. A narrow window must retain Play, timeline, volume and fullscreen.

Hide controls and cursor after about 2.5 seconds of inactivity only while playing. Keep them visible during keyboard focus, open menus, dragging and pause. A tiny accidental mouse movement should not repeatedly wake the UI. Seeking shows timestamp immediately, optional cached preview later. Commit accurately on release. Handle nonseekable media without presenting a broken slider.

Support common containers through the engine. Validate representative MP4, MKV, WebM, MP3, FLAC and WAV files where available. Expose supported embedded audio and subtitle tracks, external SRT/ASS, subtitle off, language preference, speed, volume and fullscreen first. Hide unsupported actions. Report actual decoder capabilities. Do not advertise universal format, HDR or 8K support without hardware testing.

## 7. Music and ambience

Music is an independent listening space with shared navigation and a single coordinated foreground playback owner. Do not simply insert song titles into the movie hero.

- Music landing includes Albums, Artists, Songs, Playlists, Favourites, Recently played and Folder view. Preserve disc and track ordering, album artist and compilations. Fallback to file stem and Unknown artist when tags are absent.
- Now Playing places a large square cover on the left over a heavily diffused colour field. Put track title, artist and a favourite control below. Right side is one restrained frosted Up next panel with thumbnails, titles, artists, durations, reorder and remove. Transport floats below both. On small windows the queue becomes a drawer.
- Play now replaces the active queue intentionally. Play next inserts after current. Add to queue appends. Track identity survives reordering and duplicate songs. Shuffle maintains an actual play history. Previous restarts a track after a few seconds or moves to the prior entry. Repeat off, all and one are distinct.
- When browsing other views during music, show a compact player with cover, title, play/pause and return to Now Playing. Starting video pauses the song and remembers the queue. Returning from video does not suddenly restart a song without clear user intent.
- Optional immersive mode removes the queue and nonessential controls on inactivity. Escape restores them. Use artwork-derived gradients with very slow motion, disabled for reduced motion.

### Ambient audio policy

The signature mood is **After Hours**. Imagine a quiet evening overlooking Manhattan, with warm sustained textures, soft distant keys and generous silence. Other presets can include Midnight, Sanctuary, Celestial, Metropolis, Rainfall and Silence. Offer only available assets.

Use original, authorized assets or user-selected local audio. If original music or UI sounds are requested during implementation, use the Sound plugin when available. If unavailable, leave those bundled sounds absent, support importing local files, and identify the missing asset. Never synthesize music in code or fetch commercial soundtracks. Keep audio assets replaceable through a small manifest with name, file, gain, loop metadata and attribution.

| Situation | Policy |
|---|---|
| First launch | Let user opt into quiet menu ambience, remember choice |
| Browsing with no foreground transport | Fade toward separate menu volume, suggested 12% |
| Foreground media preparing | Fade menu down promptly and ensure silence before media audio |
| Playing, buffering or paused | Menu silent |
| Stopped and returned to menu | Fade up over roughly 1.2 seconds if eligible |
| App minimized or unfocused | Fade menu out by default, keep deliberate music playback independent |
| Rapid navigation or repeated launches | Cancel prior ramp, continue from current gain, never stack loops |
| Missing asset or audio device change | Remain usable, preserve mute and volume, show actionable settings state |

Never change Windows master volume. Navigation sounds are optional, quiet, separately muted and rate-limited. Do not play a sound for every mouse hover. Avoid restarting an ambience loop on every tile change.

## 8. Visual direction

**Primary reference:** the supplied John Wick interface. Recreate the composition principles with original Orpheus controls. An edge-to-edge cinematic portrait dominates the right side. A dark, spacious area on the left carries the title and primary action. A slender vertical rail floats just inside the left edge. Search sits high on the right. A low horizontal strip selects the active title. The content is the wallpaper. No permanent decorative outer frame.

Borrow the deep shadows and restraint of the Daredevil reference, the floating controls and saturated image strip of the Spider-Verse reference, the relaxing pace of a console home menu and the tint, refraction and responsive motion of iOS 27-inspired glass. Preserve Windows resizing, keyboard and window conventions. Reference images describe visual intent. Do not embed an entire mockup as the UI, bundle studio artwork without authorization or hard-code any named show into a production library.

### Design rules

1. One dominant subject, one dominant action, one clear current selection. Artwork should occupy most of the first viewport. Keep ordinary typography directly on a local contrast gradient.
2. Reserve glass for controls and transient layers. Avoid large panels behind every label, repetitive cards, oversized dashboards, gratuitous neon outlines, permanent tooltips, decorative badges and fake statistics.
3. Use an original slender lyre or abstract O mark, a restrained ORPHEUS wordmark and consistent vector icons. Use Segoe UI Variable where available with Segoe UI fallback. Avoid emoji icons and mixed icon weights.
4. Make the selected title feel physically connected to its wallpaper. Maintain legibility on extremely bright, dark, busy or low-resolution art. Keep faces and title graphics out of each other's way.
5. Default to a cinematic carousel focused on last watched. Additional content rows are available by scrolling down. Auto-hide navigation is optional. Do not auto-rotate the current selection while the user is reading or interacting.

### Starting layout tokens

Use WPF device-independent units, responsive constraints and layout testing. These dimensions are design targets for a 1440 × 900 logical viewport, scalable to other sizes.

| Element | Starting value |
|---|---|
| Base canvas | #080B12 with near-black navy fallback |
| Text | #F5F7FA primary, #C0C8D5 secondary over sufficiently dark surfaces |
| Fallback accent | #A9C6FF, replaced by muted artwork-derived colour |
| Spacing | 4, 8, 12, 16, 24, 32, 48, 64 |
| Navigation rail | 60–68 wide, left inset 22–28, vertically centered, 44–48 hit targets |
| Hero block | Left edge near 11% of viewport, optically centered around 43% of height, max width about 42% |
| Title | 60–88 at reference size, semibold, up to two lines, responsive downscaling |
| Supporting text | 15–18, generous line height, two or three lines maximum on Home |
| Primary action | Light pill, dark icon and text, 46–52 high |
| Search | 280–360 wide at rest, expands inward without covering window buttons |
| Thumbnail rail | 5–7 landscape tiles at reference width, about 16:9, 12–16 gaps, 12–18 corner radius |
| Window controls | Conventional top-right minimize, maximize/restore, close with accessible hit areas |
| Overlay margins | 24–40 from window edges, respect fullscreen and work area |

Design for 1280 × 720, 1366 × 768, 1920 × 1080 and larger displays. Also test a compact 960 × 600 logical window. At low heights reduce whitespace and synopsis before shrinking controls. Let details scroll. At narrow widths collapse search to an icon and move secondary actions into overflow. Test 100%, 125%, 150% and 200% DPI, text scaling, long localized titles and moving across monitors. Preserve snap, Alt+F4, dragging, double-click maximize and keyboard window controls.

### Glass materials

| Material | Use | Appearance |
|---|---|---|
| Clear | Rail, search, floating transport, icon buttons | Low tint, narrow highlight, subtle depth |
| Frosted | Episode drawer, track picker, context menu, queue | Higher diffusion and tint, quiet separators |
| Deep | Artwork Studio, Settings, confirmation dialogs | Stronger dark backing for sustained reading |

Implement shared resources for tint, blur, stroke, shadow, radius, highlight and motion. Start with a cached blurred rendition of the current wallpaper sampled in alignment behind controls. Use layered translucent fills, a soft upper edge and restrained directional highlight. This remains an approximation of refraction until measured GPU effects work. Avoid applying BlurEffect to a parent containing foreground text. Avoid costly live full-window blur over video. Use a darker translucent fallback during playback and on weak GPUs.

Pointer motion may shift a subtle edge highlight inside the hovered glass control. The active rail pill glides between icons, slightly elongating during travel and settling cleanly. Search expands from its current shape. A toolbar can visually separate into a contextual sheet while keeping its origin clear. No rubbery bounce on every click. No continuous shimmer when idle.

Offer a clear-to-tinted glass slider with live preview, adaptive colour intensity, motion amount, reduced transparency, reduced motion and high contrast. Advanced defaults for tuning are glass 65%, blur 45%, colour adaptation 70%, edge highlight 30%, refraction 15%, background motion 20%. Only expose settings that actually affect rendering. Respect Windows accessibility preferences and offer a solid fallback.

## 9. Screen-by-screen art direction

### Home, series selected

Use Suits as the design review example. A navy Manhattan evening and a suited figure occupy the right half, with a champagne-gold accent in the focus line. On the left show an optional transparent title logo or “Suits”, then compact metadata, “Continue watching”, season and episode, a thin progress track and the primary Resume action. Secondary controls are Episodes, Favourite and More. Actual values come from local state. The series page can explain plot and cast. Home should remain uncluttered.

At the bottom, show a strip of real landscape thumbnails. Active item is slightly larger, sharply lit with a fine bright border. Neighbours remain identifiable. Pointer hover provides immediate feedback. Only deliberate focus or stable hover changes the large artwork. Keyboard focus cannot be stolen by a stationary mouse. Scrolling down reveals Continue watching, Recently added, Collections and Favourites when populated.

### Home, movie selected

Use the John Wick reference as a composition test. Right-weighted dramatic portrait, indigo and violet light, generous charcoal shadow on the left. Large title, year, genres and runtime. Play or Resume first. Include Details, Favourite and More. Avoid a trailer or download button unless implemented and actually available. Allow official title logo, clean type or automatic choice per title. Preserve a readable accessible name even when a logo is displayed.

### Series details

Keep the selected world visible. The title recedes slightly as a glass episode drawer rises. Season selection and the focused episode remain evident. Each row has a still, episode number, title, runtime, thin progress indicator and watched state. Enter plays. Provide Start over, watched toggle and track preferences in More. Spoiler protection conceals future plot text and uses neutral series artwork. Reveal on deliberate action. Do not let online-only episodes appear as playable files.

### Library and Add folder

Offer a clean poster or list view, title search, sort, filters, source status and one obvious Add folder control. Use list mode for lectures and filenames. Folder dialog uses preview art on the left and a simple form on the right. Show where the media stays. Distinguish Removing from library from deleting a physical file. No disk-delete action is needed.

### Identify and Artwork Studio

Use a deep glass sheet over the current selection. Search results show enough metadata to distinguish editions. Artwork Studio uses a live preview plus a thumbnail chooser, with Apply always visible. Make a saved lock obvious. Failed downloads should leave the previous backdrop intact and offer retry without dismissing the sheet.

### Player, Music and Settings

Respect the layout and interaction contracts in sections 6–8. Settings groups are Playback, Appearance, Atmosphere, Metadata, Library and cache, Privacy, Keyboard shortcuts and About. A small live preview demonstrates glass tint and reduced motion before applying. Never require an app restart for a palette change. Provide reset per group.

## 10. Motion choreography

Durations are starting targets in milliseconds. Use an ease-out for entry, restrained ease-in for exit, smooth interpolation for colour and critically damped settling for selection. Keep effects interruptible. Animate transform and opacity before reflow. All input remains responsive throughout.

| Interaction | Target | Result |
|---|---:|---|
| Hover / press / release | 120 / 90 / 180 | Edge brightens, button compresses to about 0.98, settles to 1 |
| Tile selection | 220 | Focus rises slightly, scale up to 1.035 with no clipping |
| Rail selection | 280 | Shared indicator moves to new target |
| Context menu | 180 | Expands subtly from invocation point |
| Search | 300 | Capsule opens inward, focus enters immediately |
| Episode drawer | 320 | Moves about 20 units while fading in |
| Wallpaper | 650 | Blend old art into decoded new art without empty frame |
| Palette | 800 | Glass, focus ring and progress accents interpolate together |
| Episode entry | 500–800 nominal | Browsing UI dissolves as the real player becomes ready |
| Return | 450 | Artwork and previous focus return |
| Ambience | 800–1500 typical | Smooth gain ramp, shortened as needed for immediate playback |

### Selecting a different title

Set focus immediately. For pointer hover use a short dwell around 150–220 ms before a heavyweight preview. Cancel outstanding decode when direction changes. Keep prior art until new art is ready. Reuse two bounded image layers. On rapid movement retarget from the current appearance and discard late events. Commit only the user's intended selection. Saving history or starting media requires an explicit command. No accidental auto-play on hover.

### Episode launch from Home

1. **0–100 ms.** Compress Resume. Capture origin and create a unique playback session. Validate the file and begin opening immediately.
2. **100–300 ms.** Fade rail, search, content strip and metadata. Lower ambience. Keep the artwork as a continuous visual bridge.
3. **300–600 ms.** Gently enlarge the wallpaper to about 1.02 and deepen its gradient. Prepare the intended timestamp and tracks. Suppress any audio burst at time zero.
4. **On verified readiness.** Reveal the video through the tested overlay path. Foreground audio enters only once menu audio is silent. Never delay fast playback just to complete decorative motion. Never reveal an uninitialized surface to meet an animation deadline.
5. **First seconds.** A discreet title and episode label can appear briefly in a safe corner, then fade. Avoid subtitles and embedded credits. Hide controls when idle.
6. **If opening is slow.** Keep the artwork. After about 700 ms show a small status indicator and Back. Offer retry after a bounded timeout. Back cancels the opening session and returns instantly. On failure explain the specific issue without losing selection.
7. **Return.** Capture progress before Stop, fade audio, cover the video with the saved artwork, then release the surface. Restore Home, updated progress, scroll and focus. Reintroduce ambience only if eligible. Never flash the Windows desktop.

Reduced motion disables zoom, parallax, spring movement, moving highlights and long transitions. Use an instant change or brief dissolve. Never hide a required action behind animation. Background movement and particles are optional later enhancements. Pause decorative work when minimized, during video and on battery-saving settings.

## 11. Input and accessibility

| Action | Default |
|---|---|
| Open file / folder | Ctrl+O / Ctrl+Shift+O |
| Search local library | Ctrl+K |
| Navigate, select, dismiss | Arrows, Enter, Escape |
| Focus next / previous | Tab / Shift+Tab |
| Play or pause | Space or media key |
| Seek | Left / Right in player, default 10 seconds |
| Volume | Up / Down in player |
| Mute / fullscreen | M / F or double-click video |
| Subtitles / audio | C / A in player |
| Next / previous queue item | Dedicated media keys or explicit buttons |
| Context menu | Right-click or Shift+F10 |

Scope shortcuts to the active surface. Do not intercept text input, slider arrows or system shortcuts. Provide keyboard-only operation, visible focus, accessible names, selected states, meaningful automation IDs, tooltip labels and focus restoration. Trap focus inside modal sheets while open. Do not communicate state by colour alone. Target 4.5:1 contrast for normal text and 3:1 for large text and essential graphics.

Later add controller navigation for an EasySMX-style XInput controller. D-pad or left stick moves, A confirms, B backs out, X opens More, Y searches, bumpers switch categories and triggers seek. Handle dead zones and repeat delay. No pointer required for essential flows.

## 12. Performance, safety and observability

- Aim for responsive 60 Hz menu animation on the target Dell Precision 7560 with NVIDIA T1200, also testing integrated graphics when possible. A 60 Hz frame has about 16.7 ms. Measure UI stalls, memory, CPU and dropped frames. Avoid claiming benchmark results from unaudited estimates.
- Target first feedback under 100 ms, cached Home usable within about two seconds on the target machine and no UI freezes while scanning. Show cached results first. Decode near display size, virtualize long lists and preload only immediate neighbours.
- Profile a large synthetic library and rapid navigation. Bound queued work, cached thumbnails, network concurrency and event subscriptions. After repeated playback cycles, native players, overlay windows, file handles and memory must not grow without bound.
- Store only needed diagnostic data. Avoid full personal paths, private titles, network credentials and sensitive URLs in logs. No background upload. Never send raw media, directory listings or screenshots to a metadata provider.
- Protect database migrations with a recovery path. Never silently wipe a damaged database. Use a separate test profile and temporary sources. File-system tests must never rename, move or delete the user's real media.
- Preserve native Windows behaviour. Inhibit sleep only while appropriate active playback requires it, restore on pause, stop, failure and shutdown. Avoid changing system-wide settings.

## 13. Verification and acceptance

### Automated checks

1. Parser tests for all examples in section 4, ambiguous numbers, Unicode, missing seasons, specials, duplicates, multiple versions and natural ordering.
2. SQLite tests on temporary databases for migrations, second import idempotency, overlapping roots, refresh overrides, reconnect, reorder and progress across process restart.
3. Coordinator tests using a fake clock and playback adapter. Cover Back while opening, rapid replacement, stale end event, natural completion, failed seek, unavailable file, paused silence, private mode and saved position before Stop.
4. Provider tests with saved synthetic responses for no results, ambiguous titles, wrong type, missing photos, neutral language, invalid token, rate limit, offline, cancellation and corrupt image. Confirm a playlist artwork search cannot rewrite identity.
5. Artwork tests for focal-point clamping, bright background contrast, late palette result, cache miss and Cancel restoring the old preview.
6. Audio tests for non-overlap, muted startup, repeated fade cancellation, minimizing, paused media, missing ambience and no automatic song restart.

### Manual release checklist

| Scenario | Pass condition |
|---|---|
| Fresh offline run | Useful empty screen, local open and folder import, no required login |
| Local Suits folder | One show, correct season order, no duplicate entries after rescan |
| Identify → Suits (2011) | Correct candidate, real available wallpapers, preview, Apply, restart offline with retained art |
| Artwork-only lookup | Custom playlist name, membership and order remain unchanged |
| Cancel artwork edit | Previous background, framing and palette restored |
| Start episode and Back | Correct frame and audio handoff, no desktop flash, selection restored |
| Stop midway, reopen | Resume at saved position within reasonable keyframe tolerance |
| Remove or disconnect test source | Recoverable offline state, progress intact, original files untouched |
| Music then video | One foreground audio stream, queue preserved, no menu music leakage |
| Fast keyboard navigation | Final selection wins, no backlog or stale background |
| Window and accessibility | No clipping or trapped focus across tested DPI, reduced motion and high contrast |
| Invalid file or missing runtime | Actionable error and a usable shell |
| Repeated sessions | No orphan process, overlay, locked media file or audible audio after exit |

Use actual permitted test media for playback checks. If none is available, test logic with fixtures and label native playback unverified. Never invent passing results. For visual review capture Home, series details, player overlay, Music, Add Folder, Identify, Artwork Studio and Settings using nonprivate test content. Inspect them at actual size for contrast, clipping, alignment and correct focus. Separate design concepts from screenshots of running code.

### Build and handoff

Run restore, Release build, automated tests and a Windows x64 publish from the solution root. Adapt paths to the actual project. Example PowerShell commands follow.

~~~powershell
dotnet --info
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project .\src\Orpheus.App\Orpheus.App.csproj -c Release
dotnet publish .\src\Orpheus.App\Orpheus.App.csproj -c Release -r win-x64 --self-contained true -o .\artifacts\win-x64
~~~

Confirm the published folder contains the correct native architecture, VLC plugins, artwork resources and required notices. Launch the published executable from a directory other than the source tree. Prefer a tested folder publish before single-file packaging or trimming. Document prerequisites, reproducible commands, metadata setup, where data lives, how to reset a test profile, third-party dependencies, known limitations and tested Windows versions.

Finish each session with a concise summary of working features, executable location if built, exact launch command, tests actually run, visual evidence if available and the most important remaining issue. Do not present an untested prototype as release-ready.

## 14. Later roadmap

After the core journeys pass, add the following in manageable increments.

- Video tools: picture-in-picture, chapters, A–B loop, frame stepping, screenshots, video adjustments, aspect ratio, zoom, crop, rotation, subtitle styling and offsets, device selection, network streams and technical inspector.
- TV: configurable intro and outro markers, alternate episode ordering, per-show preferences, episode timeline previews and improved multi-episode handling.
- Music: tested gapless playback, optional crossfade, output device, equalizer, normalization, supported lyrics, visualizer, compact always-on-top mode and Windows media controls.
- Collections: smart playlists for unwatched, recently added, incomplete and resolution filters, custom art rotation, local profiles and optional per-collection ambience.
- Finish: advanced glass shader, subtle depth, adaptive edge lighting, controller operation, installer and measured performance improvements. Every effect has a reduced-cost fallback.

## 15. Primary references for implementation

Verify current behaviour against official documentation when implementing version-sensitive features.

- [VideoLAN LibVLCSharp setup and WPF airspace](https://docs.videolan.me/libvlcsharp/docs/getting_started.html)
- [TMDB television search](https://developer.themoviedb.org/reference/search-tv)
- [TMDB series artwork](https://developer.themoviedb.org/reference/tv-series-images)
- [TMDB image languages](https://developer.themoviedb.org/docs/image-languages)
- [TMDB attribution and usage FAQ](https://developer.themoviedb.org/docs/faq)
- [Plex match correction workflow](https://support.plex.tv/articles/201018497-fix-match-match/)
- [Apple Liquid Glass design principles](https://developer.apple.com/videos/play/wwdc2025/219/)
- [Apple WWDC26 keynote](https://developer.apple.com/videos/play/wwdc2026/101/)
- [Microsoft connected animation concepts](https://learn.microsoft.com/en-us/windows/apps/develop/motion/connected-animation)

Use the design references for motion and visual principles. Implement equivalent behaviour within the chosen Windows stack. Start now with the real playback and overlay test, then proceed through the prioritized journeys.
