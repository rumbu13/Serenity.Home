# Serenity

> **On hold since 2026-12-23.** Not maintained: there isn't time to keep a house engine running next to Home Assistant.
> The house runs on plain Home Assistant; small custom components fill gaps (e.g. BNR rates) when needed.
>
> Where it stopped:
> - **Working:** runtime, automations, HA, Proxmox, UniFi, Emby, BNR connectors, MQTT entities, web UI (`main`).
> - **Step 1a of the new model done:** description model, capability catalog, `model/<provider>.json`, validation and
>   the model browser (`dotnet run --project src/Serenity.Discover -- --browse`).
> - **Not started:** step 1b (generator and runtime on the new model), virtual Things, history.
> - The agreed design is in `docs/model-spec.md`. Open question when it was paused: history in SQLite (as HA does) with
>   VictoriaMetrics as an optional export. The real reason to resume would be composition: one Thing per physical
>   object across sources (a Frigate camera plus its UniFi client), which HA can't do.

A strongly typed, queryable model of the house (Home Assistant, Proxmox, UniFi, MQTT, services, online data) with automations written in C#.

```csharp
house.Hallway.Motion.WhenOn(house.Hallway.Light.TurnOn());
services.Emby.WhenMoviePlayed(house.LivingRoom.Light.Dim(10.Percent));
```

The architecture doc lives in the "Serenity Model" Claude project.

## Clone

```sh
git clone https://github.com/rumbu13/Serenity.Home.git
```

## Projects

| Project | Purpose |
|---|---|
| `HomeAssistant.Client` | Home Assistant WebSocket/REST/Supervisor client (moved in from its own repository for now) |
| `Serenity.Core` | Thing, Capabilities, units, state, event stream, automation engine |
| `Serenity.Providers.*` | One project per data source |
| `Serenity.Discover` | CLI: discovery, merging, code generation. Does not reference Model/Automations |
| `Serenity.Model` | Generated code (`Generated/*.g.cs`) and `model.snapshot.json`. Don't edit by hand |
| `Serenity.Automations` | Your automations and virtual Things |
| `Serenity.Host` | The worker that runs everything |

## Configure providers

Secrets go in user-secrets (laptop) or the env file (LXC), never in `appsettings.json`.
A provider runs only when its secret is set, so configure just the ones you have.

```sh
# Home Assistant: Profile > Security > Long-lived access tokens
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:HomeAssistant:AccessToken" "<token>"

# Proxmox: Datacenter > Permissions > API Tokens (PVEAuditor is enough for discovery;
# commands need VM.PowerMgmt and VM.Snapshot). One entry per server.
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Proxmox:Servers:0:BaseUri" "https://pve1.lan:8006"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Proxmox:Servers:0:TokenId" "root@pam!serenity"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Proxmox:Servers:0:TokenSecret" "<secret>"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Proxmox:Servers:0:IgnoreCertificateErrors" "true"
# ...same for Servers:1

# BNR exchange rates: no secret; on by default in src/Serenity.Host/appsettings.json
# (Serenity:Providers:Bnr:Enabled, Currencies = EUR, USD, GBP, CHF; empty list = all ~35 currencies)

# MQTT (only to create Serenity's own entities in HA; the Mosquitto add-on works as is)
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Host" "homeassistant.lan"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Username" "serenity"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Mqtt:Password" "<password>"

# Emby: dashboard > Advanced > API Keys
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Emby:BaseUri" "http://<emby-host>:8096"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Emby:ApiKey" "<key>"

# UniFi: Network > Settings > Control Plane > Integrations > API key
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Unifi:BaseUri" "https://192.168.1.1"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Unifi:ApiKey" "<key>"
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:Unifi:IgnoreCertificateErrors" "true"
```

Two servers in one Proxmox cluster give one `Cluster` Thing; standalone servers give one root per node.
Listing both servers of a cluster is fine (duplicates are dropped) and keeps discovery working when one is down.

## Run locally

```sh
dotnet run --project src/Serenity.Discover   # after HA changes; commit model/*.json and src/Serenity.Model/Generated
dotnet run --project src/Serenity.Discover -- --browse   # only rebuild the model browser from model/*.json, no sources needed
dotnet run --project src/Serenity.Host
```

Every Discover run also writes `artifacts/discover/model.html`: a page to browse the model (Things, the tree,
capabilities, types and problems) with filters by provider, kind, capability, purpose or quantity, role and text.

## Interface

The Host serves a web interface at `http://<host>:5080` (change with `Serenity:Ui:Urls`):

- **Things**: the house tree and every source, live values, search and filters; each Thing's properties (lists as
  tables), recent activity, and its commands with their parameters (Run, then Confirm).
- **Automations**: each automation and its triggers, run counts, failures with their message, recent runs.
- **Log**: the last 1000 entries, live, with level and text filters.

It is open to the LAN unless you set a password (recommended, since it can run commands):

```sh
dotnet user-secrets --project src/Serenity.Host set "Serenity:Ui:Password" "<password>"
```

## Write an automation

Add a class to `src/Serenity.Automations`; every `IAutomation` there starts with the Host.
Full reference with examples: [docs/automations.md](docs/automations.md).

```csharp
using Serenity.Automation;
using Serenity.Model;

namespace Serenity.Automations;

public sealed class HallwayLight(SerenityModel model) : IAutomation
{
    public void Start()
    {
        var hallway = model.House.GroundFloor.Hallway;
        hallway.Motion.State.WhenOn(hallway.Light.TurnOn(brightnessPct: 80));
        hallway.Motion.State.WhenOff(hallway.Light.TurnOff(), @for: TimeSpan.FromMinutes(2));
    }
}
```

Time triggers come from `Schedule` (`Daily`, `Every`, `AtSunrise`, `AtSunset`); sunrise/sunset need
`Serenity:Location:Latitude`/`Longitude` in user-secrets. Triggers: `WhenOn`, `WhenOff`, `WhenOver`, `WhenUnder`,
`When(condition, ...)`, `WhenChanged`, and `When` on events
(`emby.PlaybackStarted.When(...)`). Each takes a command or an async action, an optional `@for`, and a run mode
(`Restart` by default, `Ignore`, `Parallel`). The first values after startup never trigger, and neither does a value
coming back unchanged after a dropped connection. Inside actions use the `…Async` form of a command
(`await light.TurnOffAsync(cancellationToken: ct)`, or `_ = light.TurnOffAsync()` to fire and forget); failed commands
are retried twice, then logged. Shortcuts: every Thing is also in a flat index by kind (`model.Lights.OfficeSwitch`,
`model.Areas.Office`).

Stop the LXC instance first (`systemctl stop serenity`), or both will run automations.

## Regenerate the model

```sh
dotnet run --project src/Serenity.Discover
```

## Deploy to the LXC

One-time setup on the LXC (Debian):

```sh
mkdir -p /etc/serenity
echo 'Serenity__Providers__HomeAssistant__AccessToken=<token>' > /etc/serenity/serenity.env
chmod 600 /etc/serenity/serenity.env
# copy deploy/serenity.service to /etc/systemd/system/, then:
systemctl daemon-reload && systemctl enable serenity
```

Then, from the laptop:

```powershell
./deploy/deploy.ps1 -Target root@serenity.lan
```

The build is self-contained with invariant globalization, so the LXC needs no .NET runtime and no ICU.
