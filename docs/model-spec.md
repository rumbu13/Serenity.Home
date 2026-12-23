# Serenity model specification

Status: agreed design, 2026-12-23. Step 1a (the description model, the catalog, the JSON files and their validation)
is implemented in `src/Serenity.Core/Description`. **The project is on hold since 2026-12-23** (see the README); the
generator and runtime on this model were not started.

## 1. Goals and principles

Serenity has two consumers: the **automation engine** and the **dashboard**. Everything below exists to serve them.

1. **Everything is a Thing.** Floors, areas, devices, sensors, containers, services, people, rates, tasks.
2. **The JSON is the contract.** A Thing's description holds everything needed to read it, write it, call it and
   subscribe to it. There are no hints and no source-specific metadata.
3. **Only connectors know the sources.** Each provider keeps its raw discovery (`ThingInfo`, with hints) private and
   turns it into the public model with `IProvider.Describe`. How to call HA, Proxmox or UniFi stays inside the connector. Consumers talk to
   Serenity only: `read(id, property)`, `write(id, {property: value}, options)`, `execute(id, command, args)`,
   `subscribe(id, event)`.
4. **One meaning, one name.** Shared concepts are described by **capabilities** from a fixed catalog, with the same
   names and units for every source.
5. **Simple first.** One developer, a hobby. Add structure only when a real Thing needs it.

## 2. Pipeline

```
Provider.Discover → model/<provider>.json  (committed)
                    model/overrides.json   (hand-written, never overwritten)
                         ↓
                    Generator (offline, reads only these files) → src/Serenity.Model/Generated/*.g.cs
```

- **Discover** contacts the sources and writes one JSON file per provider. If a source is down, its last file stays,
  so its Things don't disappear from the code.
- **Generate** reads only the files and needs no network.
- **Connectors** run their own discovery at runtime to map ids to source calls; the JSON is not read at runtime.

## 3. Thing

| Field | Type | Rule |
|---|---|---|
| `id` | string | unique, stable, prefixed by provider: `ha:light.office`, `pve:pve1/lxc/105`, `unifi:client/aa:bb:…` |
| `name` | identifier | code-safe PascalCase, fixed by the provider: `OfficeSwitch` |
| `displayName` | string | the source's own text: `Office Switch` |
| `kind` | string | what it is: `area`, `light`, `lxc`, `player`, `task`. Decides where it sits in the tree. **One kind = one shape** per provider |
| `role` | enum | `normal` (default), `diagnostic`, `config`. Diagnostic and config Things are never absorbed into their parent |
| `hidden` | bool | hidden in the source (default false). Loses ties; dashboard hides it by default |
| `capabilities` | list | see §9 |
| `relations` | list | see §5 |
| `properties`, `commands`, `events` | lists | see §7 |
| `description` | string? | optional human text |

Things with no capabilities (areas, floors) are fine: they are places in the tree.

## 4. Names

- `name` on Things, properties, commands, parameters and events is a code-safe identifier set by the provider:
  PascalCase for members (`TargetTemperature`), camelCase for parameters (`position`). Diacritics stripped
  (`Răzvan` → `Razvan`), apostrophes dropped.
- `displayName` keeps the source's words for the dashboard.
- **Capability members always use the catalog's names.** A light's HA `state` is `On`, never `State` too.
- Uniqueness: member names are unique within a Thing. Thing names may repeat in the house; the generator resolves
  clashes in the tree (parent prefix in flat indexes) and fails on a clash among siblings of the same kind.

## 5. Relations

A relation is `{ "type": <relation>, "target": <thing id> }`. The set is fixed:

| Relation | Meaning | Examples |
|---|---|---|
| `partOf` | is a component of | HA entity → device, node → cluster, task → the Thing it works on |
| `locatedIn` | is physically in | device → area, area → floor |
| `hostedBy` | runs on | LXC/VM → node, Emby → its LXC |
| `connectedTo` | network uplink | UniFi client → switch or AP, switch → gateway |
| `label` | tagged with | anything → label Thing |

- **Tree placement:** a Thing goes under its `partOf` target, else `locatedIn`, else `hostedBy`. At most one target per
  relation type, except `label`. Exception kept from today: a Thing's own `locatedIn` wins over its `partOf` when they
  differ (a light outside, its switch inside).
- At runtime every Thing exposes `Parent` and `Children` (tree), so queries by place work:
  `model.House.UpperFloor.All<IOnOff>()`.
- Labels become constants (`Labels.CR2032`) and `Thing.Labels`; they are not generated as Things.

## 6. Types

Every value (property, parameter, return, event payload) has exactly one type.

| Type | JSON | Notes |
|---|---|---|
| primitive | `{ "primitive": "int", "unit": "%", "min": 0, "max": 100, "step": 1 }` | `bool`, `int`, `long`, `double`, `decimal`, `string`, `guid`, `datetime` (with offset), `date`, `time`, `duration`, `uri`. `unit/min/max/step` only for numbers |
| enum | `{ "ref": "PlayState" }` | defined once: `{ "enum": "PlayState", "values": ["Idle", "Playing", "Paused"] }` |
| record | `{ "ref": "MediaItem" }` | defined once: `{ "record": "MediaItem", "members": [ { "name", "type" } ] }`; may not contain itself |
| list | `{ "list": <type> }` | |
| map | `{ "map": { "key": <string or enum>, "value": <type> } }` | |
| nullable | `{ "nullable": <type> }` | the value may legitimately be empty; on a parameter it also means **optional** (left out) |

- Named types (enum, record) belong to a provider (`types` section of its JSON) or to the **capability catalog**
  (`PlayState`, `MediaItem`, `ThermostatMode`), which is shared by all providers.
- Same name with a different structure → the generator fails.

### Units

Units come from a **fixed list per quantity**. Providers convert at the source, so every temperature in Serenity is
°C and every power is W.

| Quantity | Unit | Quantity | Unit |
|---|---|---|---|
| temperature | °C | illuminance | lx |
| humidity | % | pressure | hPa |
| power | W | speed | km/h |
| energy | kWh | distance | m |
| voltage | V | data | B |
| current | A | dataRate | bit/s |
| percentage | % | money | ISO currency code (`RON`) |
| frequency | Hz | duration (as a number) | s |
| apparentPower / reactivePower | VA / var | volume, weight | L, kg |
| precipitation / intensity | mm, mm/h | signalStrength, soundPressure | dBm, dB |
| concentration | µg/m³ | partsPerMillion | ppm |
| angle | ° | colorTemperature | K |
| irradiance | W/m² | airQualityIndex | (none) |

The full list, with the source units each one converts from, is `Quantities` in Core. A number without a quantity may
carry no unit, or one of these units; another unit is a warning. A source sensor whose unit can't be converted keeps
its own `State` and the kind `sensor.numeric`.

## 7. Members

### Property

```json
{ "name": "Level", "type": { "primitive": "int", "unit": "%", "min": 0, "max": 100 },
  "writable": true, "capability": "Level", "description": "Brightness" }
```

- `writable`: consumers can set it. The **connector** decides which source calls a write needs (HA `light.turn_on`,
  `number.set_value`, a Proxmox start).
- `capability`: set when the property belongs to a capability.

### Command

```json
{ "name": "Snapshot", "parameters": [ { "name": "name", "type": { "primitive": "string" } },
                                      { "name": "description", "type": { "nullable": { "primitive": "string" } } } ],
  "returns": { "ref": "Task" }, "description": "Take a snapshot" }
```

- Commands are **real actions** (Restart, Snapshot, Cancel, Seek). Changing a value is a property write, not a command.
- Nullable parameters are optional; an explicit null can't be sent.
- `returns` is optional. A command that starts long work returns the **task** (§10).

### Event

```json
{ "name": "PlaybackStarted", "payload": { "ref": "MediaItem" }, "capability": "MediaPlayer" }
```

Something that happened (pressed, started, added). Not stored as state, no status. Payload optional.

## 8. Runtime semantics

### Values

A property's value is a `Value<T>`: the value plus its status (`Available`, `Unknown`, `Unavailable`).

```csharp
if (temp.Value > 25) …                  // false when unknown or unavailable
if (light.On) …                         // operator true: on and available
if (!light.On) …                        // off and available; false when unknown
double t = temp.Value.Or(20);           // explicit fallback
if (temp.Value.TryGet(out double now)) …
switch (temp.Value.Status) { … }
```

- **Any comparison on a value that isn't available is false**, the same rule as C#'s lifted operators on `T?` (and
  NetDaemon, and HA's numeric-state condition). Watch the negation: `!(temp.Value > 25)` is true when the sensor is
  offline; write `temp.Value <= 25`.
- Arithmetic on numbers works through extension operators. There is **no implicit conversion to `T`**: `.Or(x)` and
  `TryGet` make the missing-value choice visible.
- `Unknown`: no value yet, or the source says unknown. `Unavailable`: the Thing or its source can't be reached.
- Every property starts `Unknown`. A provider losing its source makes all its Things `Unavailable`.
- Status is separate from `nullable`: `NowPlaying` is available with `null` (nothing playing) or `Unavailable`.
- Each property also has `LastChanged`. (A C# 15 union was considered and dropped: `Value<T>` reads better in
  automations and keeps the same information.)

### Changes

Every change carries `Old`, `New` (both `Value<T>`), `Timestamp` and **`Origin`**: `Serenity` or `Other`.

- HA: from the event context (the user behind Serenity's token = `Serenity`). Requires a dedicated HA user for Serenity.
- Other sources: `Serenity` when the change confirms a write or command Serenity sent to that Thing, else `Other`.

Values reported together are applied before any change fires. Changes are dispatched in order on one queue.

### Writes

```csharp
await light.SetAsync(l => { l.On = true; l.Level = 30; l.ColorTemperature = 2700; }, transition: 2.Seconds);
if (!await light.TrySetAsync(l => l.Level = 30)) { … }
```

- One write may set several writable properties of one Thing: one connector call, no flicker. Assignment exists only
  inside a write; reading a property never writes.
- **Options** (e.g. `transition`) are declared by the capabilities of the properties written.
- A write completes when the source **reports the new values back**. Writing the current value completes
  immediately. Not confirmed within 10 s → two retries (1 s, 5 s).
- Then `SetAsync` throws `WriteFailedException` (naming the properties not confirmed and why); `TrySetAsync` returns
  false and logs. A partial confirmation counts as failed. Cancellation throws `OperationCanceledException` in both.
- **Notifications go out for unhandled failures only**: an exception that ends an automation run. A caught failure or a
  `TrySetAsync` stays quiet.
- Convenience such as `TurnOn()`, `TurnOff()`, `Open()` are extension methods over writes.

### Commands

`await immich.RestartAsync()` throws on failure; `await immich.Restart().TryExecuteAsync()` returns false. Same retries
and notification rule as writes. A returned task is the task Thing itself.

## 9. Capabilities

A capability is a named, fixed contract of properties, commands and events, defined in a **single catalog in Core**.

- A Thing declares the capabilities it implements and conforms **fully** (all members, same names and types). A light
  that can't dim doesn't declare `Level`.
- **One instance per Thing.** A power strip with four outlets is four child Things.
- Member names are unique across the whole catalog, so any combination can coexist. A Thing's own member may reuse a
  catalog name when the Thing doesn't declare that capability (an Emby server's `Restart`).
- Some capabilities take a **static argument** in the declaration: `quantity` (Measurement) or `purpose`
  (Contact, Detection, Cover…), each from a fixed list. The dashboard uses them for icon and wording.
- Each capability names its **main property**. A Thing's main property is the main property of its first capability.
- In C#, each capability is an interface (`IOnOff`, `ILevel`). Queries and reusable code use the interfaces.

```json
"capabilities": [ { "name": "Contact", "purpose": "door" }, { "name": "Battery" } ]
```

### Catalog (v1)

W = writable. Main property in bold.

| Capability | Argument | Properties | Commands / events |
|---|---|---|---|
| `OnOff` | | **`On`** bool W | |
| `Level` | | **`Level`** int % W; write option `transition` | |
| `ColorTemperature` | | **`ColorTemperature`** int K W; write option `transition` | |
| `Color` | | **`Color`** Rgb W; write option `transition` | |
| `Measurement` | `quantity` | **`Value`** double (unit from the quantity; money: the currency) | |
| `Battery` | | **`BatteryLevel`** int % | |
| `Contact` | `purpose`: door, window, garage, gate, other | **`Open`** bool | |
| `Detection` | `purpose`: motion, occupancy, smoke, leak, gas, vibration, sound, tamper, other | **`Detected`** bool | |
| `Presence` | | **`Home`** bool, `Zone` string? | |
| `Thermostat` | | **`CurrentTemperature`** °C, `TargetTemperature` °C W, `HvacMode` ThermostatMode W, `HvacAction` HvacAction? | |
| `Cover` | `purpose`: blind, shutter, curtain, awning, garage, gate, door, window, other | **`Position`** int % W, `Moving` bool | `Stop` |
| `Lock` | | **`Locked`** bool W, `Jammed` bool | |
| `MediaPlayer` | | **`PlayState`** PlayState W, `NowPlaying` MediaItem?, `MediaPosition` duration? | events `PlaybackStarted`, `PlaybackStopped` (MediaItem) |
| `Volume` | | **`Volume`** int % W, `Muted` bool W | |
| `Connectivity` | | **`Connected`** bool, `LastSeen` datetime? | |
| `Lifecycle` | | **`Running`** bool W (true = start, false = graceful stop) | `Restart`, `ForceStop` |
| `Resources` | | **`Cpu`** %, `Memory` %, `Disk` %, `Uptime` duration | |
| `Button` | | | event **`Pressed`** (Press?: single, double, long) |
| `Update` | | **`UpdateAvailable`** bool, `InstalledVersion`, `LatestVersion` | `Install` → Task |
| `Notifier` | | | `Send(message, title?)` |
| `Progress` | | **`Status`** TaskStatus, `Percent` int %?, `Activity` string, `Started` datetime, `Remaining` duration? | event `Finished` (TaskStatus) |

Changes from the first draft, made while mapping the real sources: colour is split into `ColorTemperature` and `Color`
(most lights have only one); volume is its own capability (not every player has it); `Battery` has no `BatteryLow`;
`MediaPlayer` has no commands (next track, seek and play-item differ per source and stay the Thing's own); `Cancel` is
a task's own command where the source supports it.

Catalog types: `PlayState` (Off, Idle, Playing, Paused), `MediaItem` (Id?, Title, Type?, Artist?, SeriesTitle?,
Season?, Episode?, Year?, Duration?), `ThermostatMode`, `HvacAction`, `TaskStatus`, `Press`, `Rgb`.

Values that fit no capability stay as the Thing's own members with the source's meaning (HA `number`/`select`
entities, Proxmox snapshots, UniFi ports). The catalog grows only when a real Thing needs a new capability.

## 10. Tasks

Long-running work is a **task**: a runtime-only Thing.

- Kind `task`, relation `partOf` the Thing it works on, capability `Progress`
  (`Status`: Running, Succeeded, Failed, Cancelled), and its own `Cancel` command where the source can cancel.
- Every Thing has `Tasks` (running) and the event `TaskStarted(task)`. Commands that start work return the task.
- Finished tasks stay **24 h or the last 50 per Thing**, in memory.
- Sources: Proxmox tasks (backup, snapshot, migrate, start/stop), HA update installs, appliance cycles that report
  progress, Emby scheduled tasks.
- Not in the JSON or the generated code; `task` and `Progress` are in the catalog so the shape is known.

## 11. Runtime-only Things

Not discovered, created in code, otherwise ordinary Things (capabilities, triggers, history, dashboard):

| Kind | Created by | Persistence |
|---|---|---|
| Tasks | connectors | memory (§10) |
| **Virtual Things** | `VirtualThings` in automations (guest mode, house mode, override flags) | a local file next to the Host |

- Virtual Things are built from capabilities like any Thing, and are writable from automations and the dashboard.
- **Optionally mirrored to Home Assistant** (`exposeToHomeAssistant: true`): published through MQTT discovery under one
  HA device "Serenity", changes from HA accepted. MQTT is only a mirror: the local file is the source of truth, Serenity
  republishes its values after a restart, and the Thing keeps working while the broker is down.
- This replaces the separate `MqttEntities` API; the MQTT layer only translates capabilities to HA domain configs.
- Their values never depend on an external service.

## 12. History

History goes to the existing **VictoriaMetrics** LXC, with **Grafana** for charts. Serenity talks to it through one
small interface in Core, `IHistory` (write changes, query a range or an aggregate); nothing else knows the database.

- **What is recorded:** numbers as they are; booleans as 0/1; enums **and text** (a person's room or zone, a house mode)
  as one series per value, the value in a label, 1 while current and 0 once it changes. Grafana's state timeline shows
  these directly, and "where was Razvan at 14:00" is one query. A text property that keeps producing new values (a
  media title) stops being recorded after 200 distinct values a day, with a warning, so it can't flood the database.
  Records and lists are not recorded. Events are counted (`serenity_events_total`).
- **How:** InfluxDB line protocol over HTTP, one series per Thing property, labelled with thing id, property, provider,
  kind and unit. Written on every change, and **every value again each minute**, so a value that hasn't changed for
  hours still shows (queries only look back a few minutes for the latest sample). Unavailable values are not written:
  they show as gaps.
- **When VictoriaMetrics is down:** writes are buffered in memory (bounded, oldest dropped) and sent later; queries
  return "no data", never an exception into an automation.
- **Retention** is VictoriaMetrics' own setting (`-retentionPeriod`). No downsampling: the free version doesn't do it,
  and its compression makes raw data cheap for a house.
- **Queries from automations:** helpers for the common cases (average/min/max over a period, last time a condition was
  true, how long it was true today) plus a raw MetricsQL query for the rest.

## 13. Automation API principles

- **Small core:** `Value<T>`, `Changed`, `When(predicate, action, @for, mode)`, writes, commands, `Schedule`. The
  predicate gets a plain `T`; not available counts as false.
- **Everything readable is an extension member** (C# 14 extension blocks), grouped by capability:
  `light.IsOn`, `light.WhenOn(…)`, `sensor.WhenOver(25, …)`, `door.IsOpen`, `dishwasher.WhenFinished(…)`,
  `2.Minutes`, `20.Degrees`. Users add their own the same way in `Serenity.Automations`.
- Extensions attach to capability interfaces, so one `WhenOn` covers every source.
- No Rx in the core. `Changed.ToObservable()` may be added for the rare case that needs it.
- Run modes (Restart, Ignore, Parallel), retries and notifications stay as built.

## 14. JSON files

`model/<provider>.json`:

```json
{
  "provider": "HomeAssistant",
  "discoveredAt": "2026-12-23T16:00:00+02:00",
  "types": [ { "enum": "FanPreset", "values": ["Auto", "Sleep"] } ],
  "things": [
    { "id": "ha:area.office", "name": "Office", "displayName": "Office", "kind": "area",
      "relations": [ { "type": "locatedIn", "target": "ha:floor.upper_floor" } ] },
    { "id": "ha:light.office", "name": "OfficeSwitch", "displayName": "Office Switch", "kind": "light",
      "capabilities": [ { "name": "OnOff" }, { "name": "Level" } ],
      "relations": [ { "type": "partOf", "target": "ha:device.abc123" } ],
      "properties": [
        { "name": "On", "type": { "primitive": "bool" }, "writable": true, "capability": "OnOff" },
        { "name": "Level", "type": { "primitive": "int", "unit": "%", "min": 0, "max": 100 }, "writable": true, "capability": "Level" }
      ] }
  ]
}
```

`model/overrides.json`: hand corrections applied on top of discovery, matched by `id`. May set `name`,
`displayName`, `kind`, `role`, `hidden`, relations, capability arguments (`purpose`, `quantity`), or `exclude: true`.
An override for an id no longer discovered is reported as a warning.

## 15. Dashboard

- Blazor in the Host, in-process. An HTTP/WebSocket API comes only when a second consumer exists.
- Cards are chosen by capability; icon and wording by `purpose`/`quantity`; controls from writable properties and their
  min/max/step/enum; a "running now" view from tasks; availability from `Value<T>.Status`. Charts: Grafana panels
  over VictoriaMetrics, embedded or linked, rather than our own chart code.
- Virtual Things and MQTT entities appear like any other Thing.

## 16. Deferred

HTTP/WebSocket API; several instances of one capability on a Thing; cross-source merging of the same physical device;
Rx; explicit null parameters.
