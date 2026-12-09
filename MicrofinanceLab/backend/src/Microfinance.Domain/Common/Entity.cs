namespace Microfinance.Domain.Common;

/// <summary>
/// Base class for ENTITIES: objects with an identity that stays the same while their data changes.
/// Example: a loan is the same loan after a repayment, even though its balance changed.
/// </summary>
/// <remarks>
/// Two entities are equal when they have the same type and the same Id, not when their data matches.
/// (Compare with value objects such as <see cref="Money"/>, which are equal when their values match.)
/// </remarks>
public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : struct
{
    protected Entity(TId id) => Id = id;

    public TId Id { get; }

    public bool Equals(Entity<TId>? other) =>
        other is not null && other.GetType() == GetType() && other.Id.Equals(Id);

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
