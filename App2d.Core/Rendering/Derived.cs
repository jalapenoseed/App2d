namespace App2d.Core.Rendering;

/// <summary>
/// A value worked out once from its owner's other data and then kept. It takes no part in the owner's equality: a record
/// that has worked its value out still equals one that has not.
/// </summary>
internal struct Derived<T> : IEquatable<Derived<T>>
{
    private T _value;
    private bool _known;

    public readonly bool TryGet(out T value)
    {
        value = _value;
        return _known;
    }

    public T Set(T value)
    {
        _value = value;
        _known = true;
        return value;
    }

    public readonly bool Equals(Derived<T> other) => true;
    public override readonly bool Equals(object? obj) => obj is Derived<T>;
    public override readonly int GetHashCode() => 0;
}
