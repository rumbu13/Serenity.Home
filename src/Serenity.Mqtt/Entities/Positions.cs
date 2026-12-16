using System.Runtime.Serialization;

namespace Serenity.Mqtt;

/// <summary>The state of a cover or valve.</summary>
public enum OpeningState
{
    /// <summary>Open.</summary>
    [EnumMember(Value = "open")]
    Open,

    /// <summary>Closed.</summary>
    [EnumMember(Value = "closed")]
    Closed,

    /// <summary>Opening.</summary>
    [EnumMember(Value = "opening")]
    Opening,

    /// <summary>Closing.</summary>
    [EnumMember(Value = "closing")]
    Closing,

    /// <summary>Stopped half-way.</summary>
    [EnumMember(Value = "stopped")]
    Stopped,
}

/// <summary>The state of a lock.</summary>
public enum LockState
{
    /// <summary>Locked.</summary>
    [EnumMember(Value = "LOCKED")]
    Locked,

    /// <summary>Unlocked.</summary>
    [EnumMember(Value = "UNLOCKED")]
    Unlocked,

    /// <summary>Open (unlatched).</summary>
    [EnumMember(Value = "OPEN")]
    Open,

    /// <summary>Jammed.</summary>
    [EnumMember(Value = "JAMMED")]
    Jammed,
}
