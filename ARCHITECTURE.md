# EdoSharp (Unity Offline Dueling Sim) — Architecture & Folder Structure

This document describes the architecture and Unity folder layout for an **offline Yu-Gi-Oh! dueling simulator** in Unity 6 (`6000.6.12f1`), built in C# against **EDOPro's native core (`ocgcore` v11)**, **Project Ignis card databases & Lua scripts (`BabelCDB` / `CardScripts`)**, and **WindBot Ignite**.

---

## 1. High-Level Topology

Instead of a multi-room online server architecture (like `edopro-server` / Multirole with HTTP lobby listing, room multiplexing, and out-of-process Hornet workers), an offline sim uses a **single-process, single-duel topology**:

```text
                    ┌──────────────────────────────────────────┐
                    │           Single Process (Unity)         │
                    │                                          │
 [Player 0: UI] ◀──▶│  LocalDuelist ───────┐                   │
                    │                      ├──▶ DuelSession    │
 [Player 1: AI] ◀──▶│  WindBotDuelist ─────┘       │           │
  (localhost TCP    │                              ▼           │
   or in-process)   │                        MessageRouter     │
                    │                  (Parse / Query / Strip) │
                    │                              │           │
                    │                              ▼           │
                    │                  EdoSharp.Core (P/Invoke)│
                    │                              │           │
                    │                              ▼           │
                    │                   ocgcore.dll (1 Duel)   │
                    └──────────────────────────────────────────┘
```

### Core Principle

Keep the duel engine (`Assets/Scripts/EdoSharp/`) **pure C# with zero `UnityEngine` references**, enforced via Unity Assembly Definitions (`.asmdef`). Only `Assets/Scripts/Client/` touches Unity APIs (`MonoBehaviour`, UI, animations, textures).

---

## 2. Folder Structure

```text
edopro_v5/
├── ARCHITECTURE.md
├── Data/                                # Kept OUTSIDE Assets/ so Unity never imports 15k+ files
│   ├── CardScripts/                     #   Project Ignis Lua scripts (or package as scripts.zip)
│   ├── BabelCDB/                        #   cards.cdb, prerelease.cdb, etc.
│   ├── Banlists/                        #   lflist.conf files
│   ├── Decks/                           #   .ydk decks (player + AI)
│   ├── Pics/                            #   Card artwork loaded on demand at runtime
│   └── WindBot/                         #   (Recommended) Compiled net8 WindBot.exe + bot decks
│
└── Assets/
    ├── Plugins/
    │   ├── x86_64/
    │   │   ├── ocgcore.dll              # Native EDOPro v11 core (x64)
    │   │   └── sqlite3.dll              # Native SQLite binary (x64)
    │   └── Managed/
    │       └── Mono.Data.Sqlite.dll     # Managed SQLite driver (AnyCPU IL)
    │
    ├── StreamingAssets/                 # Packaged runtime data for standalone builds (e.g. scripts.zip)
    │
    ├── Scripts/
    │   ├── EdoSharp/                    # ── PURE C# (noEngineReferences: true) ──
    │   │   ├── Core/                    # Layer 1: Native ocgcore v11 P/Invoke
    │   │   │   ├── EdoSharp.Core.asmdef
    │   │   │   ├── OcgApi.cs            #   internal DllImport bindings (edopro-core/ocgapi.h)
    │   │   │   ├── OcgStructs.cs        #   OCG_CardData, OCG_DuelOptions, OCG_NewCardInfo, OCG_QueryInfo
    │   │   │   ├── OcgDuel.cs           #   Safe public IDisposable wrapper around OCG_Duel handle
    │   │   │   └── Enums/               #   Location, Position, CardType, QueryFlags, DuelFlags, GameMessage
    │   │   │
    │   │   ├── Data/                    # Local card DB, Lua script, banlist & deck loaders
    │   │   │   ├── EdoSharp.Data.asmdef
    │   │   │   ├── CardDatabase.cs      #   Loads one or more .cdb files into memory
    │   │   │   ├── ScriptProvider.cs    #   Reads .lua from disk or ZipArchive
    │   │   │   ├── Banlist.cs           #   Parses lflist.conf
    │   │   │   └── Deck.cs              #   Parses .ydk and validates against banlist/limits
    │   │   │
    │   │   ├── Protocol/                # Layer 2: EDOPro binary message & query codecs
    │   │   │   ├── EdoSharp.Protocol.asmdef
    │   │   │   ├── CoreMessageParser.cs #   Splits uint32 length-prefixed core message buffers
    │   │   │   ├── QuerySerializer.cs   #   Parses & strips tagged QUERY_* blocks
    │   │   │   ├── MessageStripper.cs   #   Strips hidden opponent info (hand, facedown, deck)
    │   │   │   ├── ResponseBuilder.cs   #   Encodes player choices into core response bytes
    │   │   │   └── Messages/            #   Typed C# structs/classes for MSG_* events
    │   │   │
    │   │   ├── Host/                    # Layer 3: Single-room offline duel host
    │   │   │   ├── EdoSharp.Host.asmdef
    │   │   │   ├── IDuelist.cs          #   In-memory duelist contract (SendCoreMessage / OnResponse)
    │   │   │   ├── DuelSession.cs       #   Match state machine (Setup -> RPS -> TurnOrder -> Duel -> Side -> End)
    │   │   │   ├── MessageRouter.cs     #   Runs pre/post queries, strips hidden info, routes to duelists
    │   │   │   └── ReplayRecorder.cs    #   Optional YRP2 replay recording
    │   │   │
    │   │   └── Duelists/                # Layer 4: Pluggable human / AI / loopback duelists
    │   │       ├── EdoSharp.Duelists.asmdef
    │   │       ├── LocalDuelist.cs          # Thread-safe queue bridging Host <-> Unity UI
    │   │       ├── LoopbackTcpDuelist.cs    # Minimal single-room EDOPro CTOS/STOC adapter on 127.0.0.1
    │   │       └── WindBotLauncher.cs       # Spawns Data/WindBot/WindBot.exe pointed at LoopbackTcpDuelist
    │   │
    │   ├── Client/                      # ── UNITY PRESENTATION LAYER ──
    │   │   ├── EdoSharp.Client.asmdef
    │   │   ├── Bootstrap/               #   GameBootstrap.cs (replaces root Program.cs)
    │   │   ├── Board/                   #   BoardController, ZoneView, CardView, FieldLayout
    │   │   ├── Flow/                    #   MessagePlaybackQueue (drains MSG_* with animations/delays)
    │   │   ├── UI/                      #   Prompt modals (SelectCard, Chain, YesNo, Position, DeckBuilder)
    │   │   └── Assets/                  #   Runtime card artwork loader & Texture2D cache
    │   │
    │   └── Tests/                       # Unity EditMode tests (requires com.unity.test-framework)
    │       └── EdoSharp.Tests.asmdef
    │
    ├── Prefabs/                         # Card, Zone, and UI modal prefabs
    ├── Scenes/                          # MainMenu.unity, Duel.unity, DeckBuilder.unity
    ├── Materials/
    └── Settings/                        # Existing URP renderer & project settings
```

> **Note on existing files in `edopro_v5`:** Rename/replace the empty lowercase `Assets/Scripts/edosharp/` folder consistently, and move or remove the placeholder `Assets/Scripts/Program.cs` once `EdoSharp.Client.asmdef` is in place so no scripts linger in Unity's default `Assembly-CSharp`.

---

## 3. Assembly Definitions (`.asmdef`) & Dependency Graph

Dependencies flow strictly in one direction:

```text
EdoSharp.Client (Unity)
        │
        ▼
EdoSharp.Duelists
        │
        ▼
  EdoSharp.Host
   ├──▶ EdoSharp.Protocol ──▶ EdoSharp.Core (unsafe, no UnityEngine)
   └──▶ EdoSharp.Data     ──▶ EdoSharp.Core
```

| Assembly            | References                                     | `allowUnsafeCode` | `noEngineReferences` | Extra Settings / Notes                                                                                                                                                                              |
| ------------------- | ---------------------------------------------- | :---------------: | :------------------: | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `EdoSharp.Core`     | _(none)_                                       |      `true`       |        `true`        | Keep `OcgApi` `internal`; expose only `OcgDuel`, structs, and enums                                                                                                                                 |
| `EdoSharp.Data`     | `Core`                                         |      `false`      |        `true`        | Uses `Mono.Data.Sqlite.dll` (auto-referenced unless `overrideReferences: true`)                                                                                                                     |
| `EdoSharp.Protocol` | `Core`                                         |      `false`      |        `true`        | Pure binary parsing, stripping, and response building                                                                                                                                               |
| `EdoSharp.Host`     | `Core`, `Data`, `Protocol`                     |      `false`      |        `true`        | Single-match state machine & message router                                                                                                                                                         |
| `EdoSharp.Duelists` | `Host`, `Protocol`, `Data`                     |      `false`      |        `true`        | Local UI queue + loopback TCP duelist / WindBot launcher                                                                                                                                            |
| `EdoSharp.Client`   | `Core`, `Data`, `Protocol`, `Host`, `Duelists` |      `false`      |       `false`        | Unity scene, board visuals, animations, UI prompts                                                                                                                                                  |
| `EdoSharp.Tests`    | `Core`, `Data`, `Protocol`, `Host`, `Duelists` |      `false`      |        `true`        | Requires `com.unity.test-framework`; set `includePlatforms: ["Editor"]`, `overrideReferences: true`, `precompiledReferences: ["nunit.framework.dll"]`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]` |

---

## 4. Layer Responsibilities & Runtime Flow

### Duelist Abstraction (`IDuelist`)

Decoupling the duel host from UI and AI via a minimal interface keeps `EdoSharp.Host` agnostic to who is playing:

```csharp
public interface IDuelist
{
    void SendCoreMessage(ReadOnlyMemory<byte> message); // Host -> Duelist
    event Action<byte[]> OnResponse;                    // Duelist -> Host
}
```

This supports any match setup without modifying `EdoSharp.Host`:

- **Human vs. AI:** `LocalDuelist` (slot 0) vs. `LoopbackTcpDuelist` + WindBot Ignite (slot 1)
- **Solo Playtesting / Hotseat:** `LocalDuelist` (slot 0) vs. `LocalDuelist` (slot 1)
- **Headless AI Testing:** Two WindBot duelists
- **Future LAN / Online:** Drop-in network socket `IDuelist`

### Integrating WindBot Ignite Correctly

In this workspace:

- `windbot/libWindbot.csproj` is a **Xamarin.Android / Embeddinator-4000** project (references `Mono.Android`) and cannot be dropped into Unity as a desktop DLL.
- `windbot/net8/WindBot.csproj` targets **`.NET 8.0` (`PublishAot: true`)** and builds a standalone `WindBot.exe`, whereas Unity 6 compiles scripts against `.NET Standard 2.1` / `.NET Framework` API profiles.

**Recommended approach:** Publish `windbot/net8/WindBot.csproj` as a standalone `WindBot.exe` (placed in `Data/WindBot/`), spawn it per match via `WindBotLauncher`, and connect it over `127.0.0.1` to `LoopbackTcpDuelist` (implementing only the small subset of EDOPro CTOS/STOC messages WindBot Ignite uses: `PLAYER_INFO`, `JOIN_GAME`, `UPDATE_DECK`, `READY`, `RPS`/`TURN`, `GAME_MSG`, `RESPONSE`).

_(If you later want zero-process in-memory WindBot, you would instead create a dedicated `.NET Standard 2.1` wrapper/asmdef around WindBot's `ExecutorBase` + `Game/` C# sources using `Mono.Data.Sqlite`, replacing `YGOClient` sockets with an in-memory queue.)_

### Action Cycle (Example: Player Clicks "Normal Summon")

1. **UI (`Client`)** builds response bytes via `ResponseBuilder` and submits them through `LocalDuelist.OnResponse`.
2. **`DuelSession` (`Host`)** calls `OcgDuel.SetResponse(...)` and steps `OcgDuel.Process()`.
3. **`ocgcore.dll`** executes Lua card scripts and returns a burst of length-prefixed binary messages (`MSG_SUMMONING`, `MSG_SUMMONED`, `MSG_SELECT_CHAIN`, etc.).
4. **`MessageRouter` (`Host`)** splits the buffer, executes required `OCG_DuelQuery*` updates, strips hidden info per team, and sends each tailored message to the appropriate `IDuelist`.
5. **`LocalDuelist`** enqueues messages into a thread-safe queue; **`MessagePlaybackQueue` (`Client/Flow`)** dequeues and plays them one-by-one with Unity animations before presenting the next interactive UI prompt.
6. **WindBot** receives its stripped messages over loopback, evaluates the board, and sends back its `RESPONSE` packet → cycle repeats until `OCG_DUEL_STATUS_END`.

---

## 5. Unity-Specific Gotchas & Checklist

1. **Never put `CardScripts` or `Pics` directly inside `Assets/`**
   - `CardScripts` (~15,000+ `.lua` files) and card artwork (~13,000+ images) will cause Unity to generate tens of thousands of `.meta` files and cripple import/domain-reload times.
   - Keep them in `Data/` outside `Assets/` during development. For release builds, package scripts into a single `StreamingAssets/scripts.zip` (`System.IO.Compression.ZipArchive`) or copy `Data/` beside the executable via `IPostprocessBuildWithReport`.

2. **Organize `Assets/Plugins/` by architecture and check DLL size**
   - Move the existing native x64 binaries (`ocgcore.dll`, `sqlite3.dll`) into `Assets/Plugins/x86_64/` and `Mono.Data.Sqlite.dll` into `Assets/Plugins/Managed/`.
   - The current `Assets/Plugins/ocgcore.dll` is confirmed **x64** and exports EDOPro's modern `OCG_CreateDuel` API, but is **~182 MB** (likely an unstripped/debug build) — swap to a stripped release build before shipping.
   - On Windows, the Unity Editor locks `ocgcore.dll` until the Editor closes, so close Unity before replacing it after a core rebuild.

3. **Match `edopro-core` v11.0 ABI exactly**
   - Bind directly against `edopro-core/ocgapi.h` and `edopro-core/ocgapi_types.h` (v11.0), not older v9 headers (for example, `OCG_StartDuel` returns `void` in v11, whereas v9 returned `int`, and `OCG_DuelCreationStatus` adds `INCOMPATIBLE_LUA_API` and `NULL_RNG_SEED`).
   - Call `OCG_GetVersion` on startup and fail fast if the DLL major/minor version does not match your C# bindings.

4. **Test Framework & `runInBackground`**
   - `com.unity.test-framework` is not currently listed in `Packages/manifest.json` — add it via Package Manager before creating `EdoSharp.Tests.asmdef`.
   - `ProjectSettings.asset` currently has `runInBackground: 0`. Enable **Run In Background** (`PlayerSettings.runInBackground = true`) if you use an external `WindBot.exe` over loopback TCP so Unity doesn't stall packet handling when unfocused.

5. **Do not drive `DuelSession` with a blocking loop**
   - Avoid `Thread.Sleep` polling loops. Drive `OcgDuel.Process()` reactively on duelist responses (or on a worker `Task`), and marshal UI updates onto Unity's main thread through `LocalDuelist`'s queue.
