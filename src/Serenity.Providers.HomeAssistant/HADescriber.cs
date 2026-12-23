using System.Globalization;
using Serenity.Description;
using Serenity.Discovery;

namespace Serenity.Providers.HomeAssistant;

/// <summary>
/// Turns HA's raw discovery into the public model: capabilities for the domains that have one, the services they cover
/// removed (a write does that now), and the remaining settings marked writable.
/// </summary>
internal static class HADescriber
{
    // Measurement quantity per sensor device class.
    private static readonly Dictionary<string, string> s_quantities = new(StringComparer.Ordinal)
    {
        ["temperature"] = "temperature",
        ["humidity"] = "humidity",
        ["moisture"] = "percentage",
        ["power_factor"] = "percentage",
        ["power"] = "power",
        ["apparent_power"] = "apparentPower",
        ["reactive_power"] = "reactivePower",
        ["energy"] = "energy",
        ["energy_storage"] = "energy",
        ["voltage"] = "voltage",
        ["current"] = "current",
        ["frequency"] = "frequency",
        ["illuminance"] = "illuminance",
        ["irradiance"] = "irradiance",
        ["pressure"] = "pressure",
        ["atmospheric_pressure"] = "pressure",
        ["speed"] = "speed",
        ["wind_speed"] = "speed",
        ["distance"] = "distance",
        ["volume"] = "volume",
        ["volume_storage"] = "volume",
        ["water"] = "volume",
        ["gas"] = "volume",
        ["weight"] = "weight",
        ["precipitation"] = "precipitation",
        ["precipitation_intensity"] = "precipitationIntensity",
        ["duration"] = "duration",
        ["data_size"] = "data",
        ["data_rate"] = "dataRate",
        ["signal_strength"] = "signalStrength",
        ["sound_pressure"] = "soundPressure",
        ["pm1"] = "concentration",
        ["pm25"] = "concentration",
        ["pm10"] = "concentration",
        ["volatile_organic_compounds"] = "concentration",
        ["carbon_dioxide"] = "partsPerMillion",
        ["carbon_monoxide"] = "partsPerMillion",
        ["volatile_organic_compounds_parts"] = "partsPerMillion",
        ["aqi"] = "airQualityIndex",
        ["monetary"] = Quantities.Money,
    };

    private static readonly Dictionary<string, string> s_contactPurposes = new(StringComparer.Ordinal)
    {
        ["door"] = "door",
        ["garage_door"] = "garage",
        ["window"] = "window",
        ["opening"] = "other",
    };

    private static readonly Dictionary<string, string> s_detectionPurposes = new(StringComparer.Ordinal)
    {
        ["motion"] = "motion",
        ["occupancy"] = "occupancy",
        ["presence"] = "occupancy",
        ["smoke"] = "smoke",
        ["moisture"] = "leak",
        ["gas"] = "gas",
        ["carbon_monoxide"] = "gas",
        ["vibration"] = "vibration",
        ["sound"] = "sound",
        ["tamper"] = "tamper",
    };

    private static readonly Dictionary<string, string> s_coverPurposes = new(StringComparer.Ordinal)
    {
        ["blind"] = "blind",
        ["shade"] = "blind",
        ["shutter"] = "shutter",
        ["curtain"] = "curtain",
        ["awning"] = "awning",
        ["garage"] = "garage",
        ["gate"] = "gate",
        ["door"] = "door",
        ["window"] = "window",
    };

    private static readonly string[] s_onOffServices = ["TurnOn", "TurnOff", "Toggle"];

    public static ProviderModel Describe(string provider, IReadOnlyList<ThingInfo> things, DateTimeOffset discoveredAt)
    {
        TypeCollector types = new();
        Dictionary<string, string> deviceNames = things.Where(t => t.Kind == "device").ToDictionary(t => t.Id, t => t.Name, StringComparer.Ordinal);

        List<ThingDescription> described = [];
        foreach (ThingInfo raw in things)
        {
            ThingBuilder thing = new(raw, types);
            Relations(thing);

            switch (raw.Kind)
            {
                case "homeassistant":
                    thing.Name = "HomeAssistant";
                    break;
                case "floor" or "area" or "label":
                    break;
                case "device":
                    Device(thing);
                    break;
                default:
                    Entity(thing, deviceNames);
                    break;
            }

            described.Add(thing.Build());
        }

        return new ProviderModel(provider, discoveredAt)
        {
            Things = [.. described.OrderBy(t => t.Id, StringComparer.Ordinal)],
            Types = types.UsedBy(described),
        };
    }

    private static void Relations(ThingBuilder thing)
    {
        foreach (RelationInfo relation in thing.Raw.Relations)
        {
            thing.Relate(
                relation.Name switch
                {
                    "device" => RelationType.PartOf,
                    "label" => RelationType.Label,
                    _ => RelationType.LocatedIn, // area, floor
                },
                relation.Target);
        }
    }

    private static void Device(ThingBuilder thing)
    {
        foreach ((string hint, string name) in new[] { ("manufacturer", "Manufacturer"), ("model", "Model"), ("sw_version", "FirmwareVersion"), ("mac", "MacAddress") })
        {
            if (thing.Raw.Hints.ContainsKey(hint))
            {
                thing.Add(new PropertyDescription(name, new TypeRef.NullableOf(TypeRef.String)));
            }
        }
    }

    private static void Entity(ThingBuilder thing, Dictionary<string, string> deviceNames)
    {
        IReadOnlyDictionary<string, string> hints = thing.Raw.Hints;
        string domain = hints.GetValueOrDefault("domain") ?? thing.Raw.Kind.Split('.')[0];
        string? deviceClass = hints.GetValueOrDefault("device_class");

        // Named without the device's name in front; an entity named like its device is named by its domain.
        string? deviceId = thing.Raw.Relations.FirstOrDefault(r => r.Name == "device")?.Target;
        if (deviceId is not null && deviceNames.TryGetValue(deviceId, out string? deviceName))
        {
            thing.Name = Names.Same(thing.DisplayName, deviceName)
                ? Names.Pascal(domain)
                : Names.Pascal(Names.StripPrefix(thing.DisplayName, deviceName));
        }

        thing.Role = hints.GetValueOrDefault("entity_category") switch
        {
            "diagnostic" => ThingRole.Diagnostic,
            "config" => ThingRole.Config,
            _ => ThingRole.Normal,
        };
        thing.Hidden = hints.ContainsKey("hidden");

        long features = long.TryParse(hints.GetValueOrDefault("features"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long bits) ? bits : 0;
        HashSet<string> colorModes = [.. (hints.GetValueOrDefault("color_modes") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)];

        switch (domain)
        {
            case "light":
                thing.Capability("OnOff", replaces: ["State", .. s_onOffServices]);
                if (colorModes.Overlaps(["brightness", "color_temp", "hs", "xy", "rgb", "rgbw", "rgbww", "white"]))
                {
                    thing.Capability("Level", replaces: ["Brightness"]);
                }

                if (colorModes.Contains("color_temp"))
                {
                    thing.Capability("ColorTemperature", replaces: ["ColorTempKelvin"]);
                }

                if (colorModes.Overlaps(["hs", "xy", "rgb", "rgbw", "rgbww"]))
                {
                    thing.Capability("Color", replaces: ["HsColor", "RgbColor"]);
                }

                // Attributes HA lists for every light, meaningless for the ones that don't support them.
                thing.Remove("Brightness", "ColorTempKelvin", "HsColor", "RgbColor");

                thing.Writable("Effect");
                break;

            case "switch" or "input_boolean" or "siren" or "remote" or "automation":
                thing.Capability("OnOff", replaces: ["State", .. s_onOffServices]);
                break;

            case "fan":
                thing.Capability("OnOff", replaces: ["State", .. s_onOffServices]);
                if ((features & 1) != 0) // SET_SPEED
                {
                    thing.Capability("Level", replaces: ["Percentage", "SetPercentage"]);
                }

                WritableBy(thing, ("PresetMode", "SetPresetMode"), ("Oscillating", "Oscillate"), ("Direction", "SetDirection"));
                break;

            case "humidifier":
                thing.Capability("OnOff", replaces: ["State", .. s_onOffServices]);
                WritableBy(thing, ("TargetHumidity", "SetHumidity"), ("Mode", "SetMode"));
                break;

            case "cover" when (features & 4) != 0: // SET_POSITION
                thing.Capability(
                    "Cover",
                    purpose: s_coverPurposes.GetValueOrDefault(deviceClass ?? "", "other"),
                    replaces: ["State", "CurrentPosition", "OpenCover", "CloseCover", "SetCoverPosition", "StopCover", "Toggle"]);
                WritableBy(thing, ("CurrentTiltPosition", "SetCoverTiltPosition"));
                break;

            case "lock":
                thing.Capability("Lock", replaces: ["State", "Lock", "Unlock"]);
                break;

            case "climate":
                thing.Capability("Thermostat", replaces: ["State", "SetTemperature", "SetHvacMode", .. s_onOffServices]);
                WritableBy(thing, ("PresetMode", "SetPresetMode"), ("FanMode", "SetFanMode"), ("SwingMode", "SetSwingMode"), ("TargetHumidity", "SetHumidity"));
                thing.Writable("TargetTempHigh", "TargetTempLow");
                break;

            case "water_heater":
                WritableBy(thing, ("TargetTemperature", "SetTemperature"), ("OperationMode", "SetOperationMode"));
                break;

            case "media_player":
                thing.Capability(
                    "MediaPlayer",
                    replaces: ["State", "MediaTitle", "MediaArtist", "MediaSeriesTitle", "MediaDuration", "MediaContentType", "MediaPlay", "MediaPause", "MediaStop", "MediaPlayPause"]);
                if ((features & 4) != 0 && (features & 8) != 0) // VOLUME_SET, VOLUME_MUTE
                {
                    thing.Capability("Volume", replaces: ["VolumeLevel", "IsVolumeMuted", "VolumeSet", "VolumeMute"]);
                }

                WritableBy(thing, ("Source", "SelectSource"));
                break;

            case "update":
                thing.Capability("Update", replaces: ["State"]);
                break;

            case "binary_sensor":
                BinarySensor(thing, deviceClass);
                break;

            case "sensor":
                Sensor(thing, deviceClass, hints.GetValueOrDefault("unit"));
                break;

            case "person" or "device_tracker":
                thing.Capability("Presence", replaces: ["State"]);
                break;

            case "notify":
                thing.Capability("Notifier", replaces: ["SendMessage"]);
                break;

            case "number" or "input_number" or "text" or "input_text":
                WritableBy(thing, ("State", "SetValue"));
                break;

            case "select" or "input_select":
                WritableBy(thing, ("State", "SelectOption"));
                break;
        }
    }

    private static void BinarySensor(ThingBuilder thing, string? deviceClass)
    {
        if (deviceClass is null)
        {
            return;
        }

        if (s_contactPurposes.TryGetValue(deviceClass, out string? contact))
        {
            thing.Capability("Contact", purpose: contact, replaces: ["State"]);
        }
        else if (s_detectionPurposes.TryGetValue(deviceClass, out string? detection))
        {
            thing.Capability("Detection", purpose: detection, replaces: ["State"]);
        }
        else if (deviceClass == "connectivity")
        {
            thing.Capability("Connectivity", replaces: ["State"]);
        }
    }

    private static void Sensor(ThingBuilder thing, string? deviceClass, string? unit)
    {
        if (deviceClass == "battery")
        {
            thing.Capability("Battery", replaces: ["State"]);
            return;
        }

        if (deviceClass is null || !s_quantities.TryGetValue(deviceClass, out string? name) || Quantities.Find(name) is not { } quantity)
        {
            return;
        }

        if (quantity.Name == Quantities.Money)
        {
            if (unit is not null && Quantities.IsCurrency(unit))
            {
                thing.Capability("Measurement", quantity: quantity.Name, unit: unit, replaces: ["State"]);
            }
            else
            {
                thing.Kind = "sensor.numeric";
            }

            return;
        }

        // A unit Serenity can't convert keeps the source's own State, with the source's unit, as a plain numeric
        // sensor: a different shape, so a different kind.
        if (Quantities.CanConvert(quantity, unit))
        {
            thing.Capability("Measurement", quantity: quantity.Name, replaces: ["State"]);
        }
        else
        {
            thing.Kind = "sensor.numeric";
        }
    }

    // A setting HA changes with a service: the property becomes writable and the service goes.
    private static void WritableBy(ThingBuilder thing, params (string Property, string Service)[] pairs)
    {
        foreach ((string property, string service) in pairs)
        {
            if (thing.HasMember(property))
            {
                thing.Writable(property).Remove(service);
            }
        }
    }
}
