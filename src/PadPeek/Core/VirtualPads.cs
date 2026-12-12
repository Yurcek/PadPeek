using System.Collections.Generic;
using System.Threading;

namespace PadPeek.Core;

/// <summary>
/// XInput slots taken by PadPeek's own virtual Xbox controllers (Xbox mode), which must never be
/// listed as real pads. While one is being plugged in and its slot isn't known yet, new XInput
/// pads aren't picked up.
/// </summary>
public static class VirtualPads
{
    private static readonly HashSet<int> Slots = new();
    private static int _pending;

    public static bool Contains(int slot)
    {
        lock (Slots) return Slots.Contains(slot);
    }

    public static bool Pending => Volatile.Read(ref _pending) > 0;

    public static void BeginPending() => Interlocked.Increment(ref _pending);

    public static void EndPending() => Interlocked.Decrement(ref _pending);

    public static void Add(int slot)
    {
        lock (Slots) Slots.Add(slot);
    }

    public static void Remove(int slot)
    {
        lock (Slots) Slots.Remove(slot);
    }
}
