using Serenity.Things;

namespace Serenity.Mqtt;

/// <summary>
/// Creates entities in Home Assistant over MQTT. Take it in an automation's constructor and create the entities in
/// <c>Start</c>; each is a Thing (<c>mqtt:switch.guest_mode</c>) with triggers and commands, grouped in HA under one
/// device (<see cref="MqttOptions.DeviceName"/>). Object ids are lowercase letters, digits and <c>_</c>; HA's entity id
/// is <c>domain.object_id</c>.
/// </summary>
public sealed class MqttEntities
{
    private readonly MqttConnector? _connector;

    /// <summary>Creates the factory.</summary>
    /// <param name="registry">The model's registry.</param>
    /// <param name="connector">The MQTT connector; null when <c>Serenity:Mqtt:Host</c> is not set.</param>
    public MqttEntities(ThingRegistry registry, MqttConnector? connector = null)
    {
        Registry = registry;
        _connector = connector;
    }

    internal ThingRegistry Registry { get; }

    internal MqttConnector Connector => _connector
        ?? throw new InvalidOperationException("MQTT is not configured: set Serenity:Mqtt:Host (and Username/Password in user-secrets).");

    /// <summary>A numeric sensor.</summary>
    /// <param name="objectId">e.g. <c>house_power</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="unit">e.g. <c>W</c>, <c>°C</c>.</param>
    /// <param name="deviceClass">HA sensor device class, e.g. <c>power</c>, <c>temperature</c>.</param>
    /// <param name="stateClass"><c>measurement</c> (default with a unit), <c>total</c>, <c>total_increasing</c>.</param>
    public MqttSensor Sensor(string objectId, string name, string? unit = null, string? deviceClass = null, string? stateClass = null) =>
        Add(new MqttSensor(this, objectId, name, unit, deviceClass, stateClass));

    /// <summary>A sensor with a text value.</summary>
    /// <param name="objectId">e.g. <c>house_status</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="icon">e.g. <c>mdi:home</c>.</param>
    public MqttTextSensor TextSensor(string objectId, string name, string? icon = null) => Add(new MqttTextSensor(this, objectId, name, icon));

    /// <summary>An on/off sensor.</summary>
    /// <param name="objectId">e.g. <c>anyone_home</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="deviceClass">HA binary sensor device class, e.g. <c>occupancy</c>, <c>problem</c>.</param>
    public MqttBinarySensor BinarySensor(string objectId, string name, string? deviceClass = null) => Add(new MqttBinarySensor(this, objectId, name, deviceClass));

    /// <summary>A switch, toggled in HA or in code.</summary>
    /// <param name="objectId">e.g. <c>guest_mode</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="icon">e.g. <c>mdi:account-multiple</c>.</param>
    public MqttSwitch Switch(string objectId, string name, string? icon = null) => Add(new MqttSwitch(this, objectId, name, icon));

    /// <summary>A button; pressing it raises <see cref="MqttButton.Pressed"/>.</summary>
    /// <param name="objectId">e.g. <c>movie_time</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="icon">e.g. <c>mdi:movie</c>.</param>
    public MqttButton Button(string objectId, string name, string? icon = null) => Add(new MqttButton(this, objectId, name, icon));

    /// <summary>A number set in HA.</summary>
    /// <param name="objectId">e.g. <c>night_brightness</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="min">The minimum.</param>
    /// <param name="max">The maximum.</param>
    /// <param name="step">The step.</param>
    /// <param name="unit">e.g. <c>%</c>, <c>min</c>.</param>
    /// <param name="box">A box instead of a slider.</param>
    public MqttNumber Number(string objectId, string name, double min = 0, double max = 100, double step = 1, string? unit = null, bool box = false) =>
        Add(new MqttNumber(this, objectId, name, min, max, step, unit, box));

    /// <summary>A choice made in HA.</summary>
    /// <param name="objectId">e.g. <c>house_mode</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="options">The options, e.g. <c>["Home", "Away", "Night"]</c>.</param>
    public MqttSelect Select(string objectId, string name, IReadOnlyList<string> options) => Add(new MqttSelect(this, objectId, name, options));

    /// <summary>A text edited in HA.</summary>
    /// <param name="objectId">e.g. <c>display_message</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="maxLength">The maximum length (HA allows up to 255).</param>
    public MqttText Text(string objectId, string name, int maxLength = 255) => Add(new MqttText(this, objectId, name, maxLength));

    /// <summary>An event entity Serenity fires.</summary>
    /// <param name="objectId">e.g. <c>washer</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="types">The event types, e.g. <c>["done", "error"]</c>.</param>
    public MqttEvent Event(string objectId, string name, IReadOnlyList<string> types) => Add(new MqttEvent(this, objectId, name, types));

    /// <summary>A dimmable light.</summary>
    /// <param name="objectId">e.g. <c>living_room_all</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttLight Light(string objectId, string name) => Add(new MqttLight(this, objectId, name));

    /// <summary>A fan with a speed.</summary>
    /// <param name="objectId">e.g. <c>ventilation</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttFan Fan(string objectId, string name) => Add(new MqttFan(this, objectId, name));

    /// <summary>A siren.</summary>
    /// <param name="objectId">e.g. <c>alarm</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttSiren Siren(string objectId, string name) => Add(new MqttSiren(this, objectId, name));

    /// <summary>A cover with a position.</summary>
    /// <param name="objectId">e.g. <c>office_blinds</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="deviceClass">e.g. <c>blind</c>, <c>shutter</c>, <c>gate</c>, <c>garage</c>.</param>
    public MqttCover Cover(string objectId, string name, string? deviceClass = null) => Add(new MqttCover(this, objectId, name, deviceClass));

    /// <summary>A valve with a position.</summary>
    /// <param name="objectId">e.g. <c>garden_water</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="deviceClass"><c>water</c> or <c>gas</c>.</param>
    public MqttValve Valve(string objectId, string name, string? deviceClass = null) => Add(new MqttValve(this, objectId, name, deviceClass));

    /// <summary>A lock.</summary>
    /// <param name="objectId">e.g. <c>gate_lock</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttLock Lock(string objectId, string name) => Add(new MqttLock(this, objectId, name));

    /// <summary>A device tracker (home, away, or a zone).</summary>
    /// <param name="objectId">e.g. <c>razvan_laptop</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttDeviceTracker DeviceTracker(string objectId, string name) => Add(new MqttDeviceTracker(this, objectId, name));

    /// <summary>A notify entity HA sends messages to.</summary>
    /// <param name="objectId">e.g. <c>serenity</c>.</param>
    /// <param name="name">The name HA shows.</param>
    public MqttNotify Notify(string objectId, string name) => Add(new MqttNotify(this, objectId, name));

    /// <summary>Any other HA MQTT domain, from its discovery config (<c>~</c> is the entity's base topic).</summary>
    /// <param name="domain">e.g. <c>climate</c>, <c>vacuum</c>, <c>alarm_control_panel</c>.</param>
    /// <param name="objectId">e.g. <c>virtual_thermostat</c>.</param>
    /// <param name="name">The name HA shows.</param>
    /// <param name="config">The domain's discovery keys, e.g. <c>["mode_command_topic"] = "~/mode/set"</c>.</param>
    public MqttGenericEntity Entity(string domain, string objectId, string name, IReadOnlyDictionary<string, object?> config) =>
        Add(new MqttGenericEntity(this, domain, objectId, name, config));

    private T Add<T>(T entity)
        where T : MqttEntity
    {
        _ = Connector.AddAsync(entity);
        return entity;
    }
}
