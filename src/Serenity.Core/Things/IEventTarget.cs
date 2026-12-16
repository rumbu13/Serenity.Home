namespace Serenity.Things;

/// <summary>An event that raises its typed handlers.</summary>
internal interface IEventTarget
{
    void Notify(object? payload);
}
