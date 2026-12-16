using Serenity.Runtime;

namespace Serenity.Things;

/// <summary>A property that raises its typed change event.</summary>
internal interface IChangeTarget
{
    void Notify(PropertyChanged change);
}
