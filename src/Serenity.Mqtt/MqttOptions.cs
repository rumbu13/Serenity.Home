namespace Serenity.Mqtt;

/// <summary>Options for publishing entities to Home Assistant over MQTT (<c>Serenity:Mqtt</c>).</summary>
public sealed class MqttOptions
{
    /// <summary>The broker host, e.g. <c>homeassistant.lan</c> (the Mosquitto add-on). Empty: MQTT is off.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>The broker port.</summary>
    public int Port { get; set; } = 1883;

    /// <summary>The broker user (keep the password in user-secrets).</summary>
    public string? Username { get; set; }

    /// <summary>The broker password.</summary>
    public string? Password { get; set; }

    /// <summary>The client id; one per running Serenity.</summary>
    public string ClientId { get; set; } = "serenity";

    /// <summary>The topic Serenity's entities live under (<c>serenity/switch/guest_mode/state</c>).</summary>
    public string BaseTopic { get; set; } = "serenity";

    /// <summary>HA's MQTT discovery prefix.</summary>
    public string DiscoveryPrefix { get; set; } = "homeassistant";

    /// <summary>The name of the HA device the entities belong to.</summary>
    public string DeviceName { get; set; } = "Serenity";
}
