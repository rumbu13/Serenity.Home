# Serenity

A strongly typed, queryable model of the house (Home Assistant, Proxmox, UniFi, MQTT, services, online data) with automations written in C#.

```csharp
house.Hallway.Motion.WhenOn(house.Hallway.Light.TurnOn());
services.Emby.WhenMoviePlayed(house.LivingRoom.Light.Dim(10.Percent));
```

The architecture doc lives in the "Serenity Model" Claude project.

## Clone

```sh
git clone --recursive https://github.com/rumbu13/Serenity.Home.git
# existing clone: git submodule update --init
# pull client changes: git submodule update --remote
```

`external/HomeAssistant.Client` is a git submodule of `rumbu13/HomeAssistant.Client`.

## Projects

| Project | Purpose |
|---|---|
| `Serenity.Core` | Thing, Capabilities, units, state, event stream, automation engine |
| `Serenity.Providers.*` | One project per data source |
| `Serenity.Discover` | CLI: discovery, merging, code generation. Does not reference Model/Automations |
| `Serenity.Model` | Generated code (`Generated/*.g.cs`) and `model.snapshot.json`. Don't edit by hand |
| `Serenity.Automations` | Your automations and virtual Things |
| `Serenity.Host` | The worker that runs everything |

## Run locally

```sh
dotnet user-secrets --project src/Serenity.Host set "Serenity:Providers:HomeAssistant:Token" "<long-lived token>"
dotnet run --project src/Serenity.Host
```

Stop the LXC instance first (`systemctl stop serenity`), or both will run automations.

## Regenerate the model

```sh
dotnet run --project src/Serenity.Discover
```

## Deploy to the LXC

One-time setup on the LXC (Debian):

```sh
mkdir -p /etc/serenity
echo 'Serenity__Providers__HomeAssistant__Token=<token>' > /etc/serenity/serenity.env
chmod 600 /etc/serenity/serenity.env
# copy deploy/serenity.service to /etc/systemd/system/, then:
systemctl daemon-reload && systemctl enable serenity
```

Then, from the laptop:

```powershell
./deploy/deploy.ps1 -Target root@serenity.lan
```

The build is self-contained with invariant globalization, so the LXC needs no .NET runtime and no ICU.
