# Writing automations

An automation is a class in `src/Serenity.Automations` that implements `IAutomation`. The Host starts every one it
finds: there is nothing to register. `Start()` runs once and sets up triggers; the triggers then run for as long as
the Host does.

`Start()` runs **after the initial load**: every source has been read once, so values are there
(`model.Rates.BNR.EUR.Value` is today's rate). If a source can't be reached, automations start anyway after 30 s,
with a warning naming it; its values stay `Unknown` until it comes up, and `WhenChanged` sees them arrive.

> All five sources are live: Home Assistant follows changes as they happen; Proxmox and UniFi are read every 30 s,
> Emby every 5 s (playback events arrive within that delay), BNR every hour. Change the delays with
> `Serenity:Providers:<Name>:PollInterval`.

## Skeleton

```csharp
using Microsoft.Extensions.Logging;
using Serenity.Automation;
using Serenity.Model;
using Serenity.Model.Types.HomeAssistant;

namespace Serenity.Automations;

public sealed class HallwayLight(SerenityModel model, ILogger<HallwayLight> logger) : IAutomation
{
    public void Start()
    {
        var hallway = model.House.GroundFloor.Hallway;     // IntelliSense: model.House. → floor → area → device
        hallway.Motion.State.WhenOn(hallway.Light.TurnOn(brightnessPct: 80));
    }
}
```

Anything registered in the Host can go in the constructor (`ILogger<T>`, `TimeProvider`, ...). One class can hold
several related triggers.

## Finding Things

Besides the tree (`model.House.UpperFloor.Office.Switch`), every Thing is in a flat index for its kind, by name:

```csharp
model.Areas.Office                       // every area, without the floor
model.Lights.OfficeSwitch                // every light, wherever it sits
model.Sensors.OfficeThermostatTemperature
model.BinarySensors.HallwayMotion
model.Lxcs.Pve1Immich                    // a name used twice gets its parents in front
model.Players.LivingRoomTV
```

The index is the kind before its first dot (`sensor.temperature` → `Sensors`), and names are the source names. Both
paths lead to the same object.

## Reading values

```csharp
var temperature = model.House.GroundFloor.LivingRoom.Temperature;

double celsius   = temperature.State.Value;        // the value (default when not available)
ValueStatus s    = temperature.State.Status;       // Available, Unknown or Unavailable
DateTimeOffset? t = temperature.State.LastChanged; // when the value or status last changed

if (temperature.State.Status == ValueStatus.Available && temperature.State.Value > 25) { /* ... */ }
```

`Value` is only meaningful when `Status` is `Available`; check it when the difference matters (an unplugged sensor
reads `0` otherwise).

## Triggers

| Trigger | Fires when |
|---|---|
| `p.WhenOn(action)` / `p.WhenOff(action)` | a `bool` property turns true / false |
| `p.WhenOver(25, action)` / `p.WhenUnder(10, action)` | a number crosses the threshold |
| `p.When(v => v == "home", action)` | any condition on the value becomes true |
| `p.WhenChanged((change, ct) => ...)` | every change of value or status, including a late first value (`OldStatus` is `Unknown`) |
| `e.When((payload, ct) => ...)` | an event happens (`emby.PlaybackStarted`, an HA event entity's `Fired`) |

`action` is either a command (`light.TurnOff()`) or an async lambda `ct => ...`.

**Hold for a while** with `@for`: the action runs only if the condition stays true that long. Any change that breaks it
cancels the wait.

```csharp
motion.State.WhenOff(light.TurnOff(), @for: TimeSpan.FromMinutes(2));
window.State.WhenOn(ct => NotifyAsync("Window open for 10 minutes", ct), @for: TimeSpan.FromMinutes(10));
```

**Conditions fire on transitions only:** they start from the value when `Start()` subscribes, so a sensor that is
simply on doesn't trigger `WhenOn`. Neither does a first value from a source that loaded late, or a value coming back
unchanged after a gap (HA restart, dropped connection, a device briefly unavailable). Use `WhenChanged` to see those.

## Time

Take `Schedule` in the constructor:

```csharp
public sealed class Mornings(SerenityModel model, Schedule schedule) : IAutomation
{
    public void Start()
    {
        schedule.Daily(new(6, 30), model.Climates.LivingRoomThermostat.SetTemperature(21));
        schedule.Daily(new(9, 0), WeekendBreakfastAsync, days: [DayOfWeek.Saturday, DayOfWeek.Sunday]);
        schedule.AtSunset(model.Lights.Porch.TurnOn(), offset: TimeSpan.FromMinutes(-15));
        schedule.AtSunrise(model.Lights.Porch.TurnOff());
        schedule.Every(TimeSpan.FromMinutes(5), CheckBatteriesAsync);
    }
}
```

| Trigger | Runs |
|---|---|
| `Daily(time, action, days?)` | every day at a local time, or only on the given days |
| `Every(interval, action)` | every interval, first one interval from start (default mode `Ignore`: no overlap) |
| `AtSunrise(action, offset?)` / `AtSunset(action, offset?)` | at sunrise/sunset, `offset` before (negative) or after |

Also `schedule.Now` (house time), `schedule.Sunrise()`, `schedule.Sunset()` and `schedule.IsDark()` for conditions:

```csharp
motion.State.WhenOn(async ct =>
{
    if (!schedule.IsDark()) return;
    await light.TurnOnAsync(brightnessPct: 30, cancellationToken: ct);
});
```

Times are in `Serenity:Location:TimeZone` (`Europe/Bucharest` in the Host's appsettings), so an LXC running in UTC
still runs 07:00 at 07:00. Daylight saving: a time skipped in spring runs right after the gap, a time repeated in
autumn runs once. Sunrise and sunset are computed from `Serenity:Location:Latitude` and `Longitude` (no HA needed,
about a minute of accuracy); set them once:

```sh
dotnet user-secrets --project src/Serenity.Host set "Serenity:Location:Latitude" "44.43"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Location:Longitude" "26.10"
```

Without them, `AtSunrise`/`AtSunset` fail when the automation starts, with a message saying so.

## Actions

Every command comes in two forms:

| Form | What it is | Use it |
|---|---|---|
| `light.TurnOn(brightnessPct: 30)` | the action, not run yet | to pass to a trigger |
| `light.TurnOnAsync(brightnessPct: 30, cancellationToken: ct)` | runs it now | inside an action: `await` it, or `_ =` it to fire and forget |

```csharp
motion.State.WhenOn(light.TurnOn(brightnessPct: 30, transition: 2));   // run on every trigger
await light.TurnOffAsync(cancellationToken: ct);                        // inside an action
_ = fan.TurnOffAsync();                                                 // fire and forget
```

`light.TurnOff();` on its own does nothing; the build fails with IDE0058 (unused value) to catch that.

Several steps, delays or logic go in an async lambda. Pass `ct` along: it is cancelled when the run is restarted or the
Host stops.

```csharp
motion.State.WhenOn(async ct =>
{
    await light.TurnOnAsync(brightnessPct: 100, cancellationToken: ct);
    await Task.Delay(TimeSpan.FromSeconds(30), ct);
    await light.TurnOnAsync(brightnessPct: 20, cancellationToken: ct);
});
```

Commands run in the order awaited; to run them together:

```csharp
await Task.WhenAll(lamp1.TurnOffAsync(cancellationToken: ct), lamp2.TurnOffAsync(cancellationToken: ct));
```

The token comes last, after the optional parameters, so name it (`cancellationToken: ct`); for a command without
parameters it can be positional (`player.PauseAsync(ct)`).

A failed command is retried twice (after 1 s and 5 s), then logged and thrown; the automation's run stops there, the
others keep going.

## Conditions ("only if")

Check them inside the action:

```csharp
motion.State.WhenOn(async ct =>
{
    if (model.House.Persons.Rares.State.Value != "home") return;
    if (light.State.Value) return;                       // already on
    await light.TurnOnAsync(brightnessPct: 40, cancellationToken: ct);
});
```

## Run modes

The last argument of every trigger: what happens when it fires again while the previous run is still going.

| Mode | Behaviour |
|---|---|
| `RunMode.Restart` (default) | cancel the running action, start again |
| `RunMode.Ignore` | ignore the new trigger while running |
| `RunMode.Parallel` | run both |

```csharp
doorbell.Fired.When((type, ct) => RingAsync(ct), RunMode.Ignore);
```

## Other sources

```csharp
// Proxmox
model.Lxcs.Immich.Status.When(s => s == GuestStatus.Stopped, NotifyAsync);
await model.Lxcs.Immich.SnapshotAsync("before-upgrade", cancellationToken: ct);
await model.Lxcs.Immich.ShutdownAsync(TimeSpan.FromMinutes(2), ct);

// UniFi
model.Clients.RazvanLaptop.Connected.WhenOn(DeskLampOnAsync);
await model.Devices.USWPro24PoE.PowerCyclePortAsync(5, ct);       // reboot the PoE camera on port 5

// Emby
model.Players.LivingRoomTV.PlaybackStarted.When((item, ct) =>
    item.Type == "Movie" ? model.Lights.LivingRoom.TurnOnAsync(brightnessPct: 10, cancellationToken: ct) : Task.CompletedTask);
model.Players.LivingRoomTV.Paused.When(model.Lights.LivingRoom.TurnOn(brightnessPct: 40));

// BNR
schedule.Daily(new(13, 30), async ct =>
{
    if (model.Rates.BNR.EUR.Value > 5.10m) await NotifyAsync(ct);
}, days: [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]);
```

A guest on an offline Proxmox node, or a source that can't be read, is `Unavailable`; it comes back by itself.

## Entities in Home Assistant (MQTT)

Serenity can create its own entities in HA: computed sensors, switches for modes, settings you edit in HA. Take
`MqttEntities` in the constructor and create them in `Start()`; each is a Thing with triggers and commands, and they
appear in HA under one device, **Serenity**.

```csharp
public sealed class HouseModes(SerenityModel model, MqttEntities mqtt, Schedule schedule) : IAutomation
{
    public void Start()
    {
        var guest = mqtt.Switch("guest_mode", "Guest mode", icon: "mdi:account-multiple");
        var mode = mqtt.Select("house_mode", "House mode", ["Home", "Away", "Night"]);
        var nightLevel = mqtt.Number("night_brightness", "Night brightness", min: 1, max: 100, unit: "%");
        var power = mqtt.Sensor("house_power", "House power", unit: "W", deviceClass: "power");
        var movie = mqtt.Button("movie_time", "Movie time", icon: "mdi:movie");

        guest.State.WhenOn(model.Lights.GuestRoom.TurnOn(brightnessPct: 50));       // toggled in HA
        mode.State.When(m => m == "Night", ct => model.Lights.Hallway.TurnOnAsync(brightnessPct: (int)nightLevel.State.Value, cancellationToken: ct));
        movie.Pressed.When(model.Lights.LivingRoom.TurnOn(brightnessPct: 10));
        schedule.Every(TimeSpan.FromSeconds(30), ct => power.SetAsync(model.Sensors.GridPower.State.Value, ct));
    }
}
```

| Create | In HA | In code |
|---|---|---|
| `Sensor`, `TextSensor`, `BinarySensor` | read-only value | `SetAsync(value)` |
| `Switch`, `Siren` | toggle | `State`, `TurnOn/TurnOff/Toggle` |
| `Light`, `Fan` | on/off + brightness / speed % | `State`, `Brightness`/`Percentage`, `TurnOn(level)` |
| `Number`, `Select`, `Text` | a setting you edit | `State`, `SetAsync` / `SelectAsync` |
| `Button` | press | `Pressed` event |
| `Cover`, `Valve` | open/close/stop + position | `State`, `Position`, `OpenAsync`..., `ReportAsync` |
| `Lock` | lock/unlock/open | `State`, `LockAsync`..., `ReportAsync(LockState.Jammed)` |
| `Event` | event entity for HA automations | `FireAsync("done")` |
| `DeviceTracker` | home / away / zone | `SetHomeAsync(true)` |
| `Notify` | HA's `notify.send_message` target | `Received` event |
| `Entity(domain, ...)` | any other domain (climate, vacuum, alarm panel...) from its discovery config, `~` = its topic | `PublishAsync(topic, payload)`, `Received` |

- **Commands from HA are accepted at once:** the state changes, is published back, and your triggers fire on it. Your
  code drives the real thing (relays, other lights) from those triggers; `ReportAsync` corrects the state when needed.
- **Settings survive restarts:** values are retained on the broker; on start each entity gets its last value back.
  A brand-new entity starts from a default (off, the minimum, the first option, closed, locked); sensors stay
  `Unknown` until your code sets them.
- **Availability:** when Serenity stops or loses the broker, HA shows the entities unavailable.
- Object ids are lowercase letters, digits and `_`; HA's entity id is `domain.object_id` (`switch.guest_mode`).

Configure the broker once (the Mosquitto add-on in HA works as is):

```sh
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Host" "homeassistant.lan"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Username" "serenity"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Password" "<password>"
```

## Notifications

HA notify services are commands on the HA instance Thing:

```csharp
var ha = model.Services.HomeAssistant;
await ha.NotifyMobileAppRazvanPhoneAsync("Washing machine finished", title: "House", cancellationToken: ct);
await ha.NotifyPersistentNotificationAsync("Shown in the HA sidebar", cancellationToken: ct);
```

## Many Things at once

```csharp
// every light in the house, wherever it sits
foreach (Light light in model.Registry.OfType<Light>().Where(l => l.State.Value))
{
    await light.TurnOffAsync(cancellationToken: ct);
}

// everything labelled CR1632 in HA (labels become Labels.* constants)
var coinCells = model.Registry.WithLabel(Labels.CR1632).ToList();

// every battery sensor under 15 %
var low = model.Registry.OfType<SensorBattery>()
    .Where(b => b.State.Status == ValueStatus.Available && b.State.Value < 15)
    .Select(b => b.Name);
```

Triggers can be set in a loop too:

```csharp
foreach (SensorBattery battery in model.Registry.OfType<SensorBattery>())
{
    battery.State.WhenUnder(15, ct => model.Services.HomeAssistant
        .NotifyMobileAppRazvanPhoneAsync($"{battery.Name} battery low", cancellationToken: ct));
}
```

## Logging

```csharp
logger.LogInformation("Hallway: motion {State}, light {Light}", motion.State.Value, light.State);
```

`ToString()` of a property prints `State = True` or `State (Unavailable)`.

## Seeing it run

Open `http://<host>:5080`. **Automations** lists each automation with its triggers, how many times each fired, and
recent runs with their outcome (a failure shows its message). **Log** shows the same `logger` lines live, and on a
Thing's page you can check values and run its commands by hand.

## Not there yet

- Emby's `ItemAdded` is raised on the server only (`model.Embies.Emby.ItemAdded`), not per library.
- ntfy notifications on command failures (they are logged).
