using System;
using System.Collections.Generic;
using System.Linq;
using PadPeek.Core;

namespace PadPeek.Services;

public sealed class BatterySample
{
    public DateTime Time { get; set; }
    public int Percent { get; set; }
    public bool Charging { get; set; }
}

/// <summary>Everything remembered about one physical pad (keyed by MAC).</summary>
public sealed class ControllerProfile
{
    public string Id { get; set; } = "";
    public ControllerKind Kind { get; set; }
    public string? Nickname { get; set; }
    public string? LightbarColor { get; set; }
    public bool ApplyLightbarOnConnect { get; set; }
    public int PlayerLeds { get; set; } = -1;

    /// <summary>Mirror this pad onto a virtual Xbox 360 controller (Xiaomi gamepad only).</summary>
    public bool XboxMode { get; set; }

    /// <summary>PnP instance id this pad was hidden under with HidHide, null when it isn't hidden.</summary>
    public string? HiddenInstanceId { get; set; }

    public DateTime FirstSeen { get; set; } = DateTime.Now;
    public DateTime LastSeen { get; set; } = DateTime.Now;
    public int Sessions { get; set; }
    public double TotalSeconds { get; set; }
    public double LongestSessionSeconds { get; set; }

    /// <summary>Learned battery drain (percent per hour), 0 = unknown.</summary>
    public double DrainPerHour { get; set; }

    /// <summary>Learned charge speed (percent per hour), 0 = unknown.</summary>
    public double ChargePerHour { get; set; }

    public Dictionary<string, long> ButtonPresses { get; set; } = new();
    public List<BatterySample> BatteryHistory { get; set; } = new();

    /// <summary>Records a sample (at most every 10 min while unchanged). Returns true when the level or charging state changed.</summary>
    public bool AddBatterySample(int percent, bool charging)
    {
        var last = BatteryHistory.LastOrDefault();
        var now = DateTime.Now;
        bool changed = last is null || last.Percent != percent || last.Charging != charging;
        if (!changed && now - last!.Time < TimeSpan.FromMinutes(10))
            return false;
        BatteryHistory.Add(new BatterySample { Time = now, Percent = percent, Charging = charging });
        var cutoff = now - TimeSpan.FromDays(7);
        BatteryHistory.RemoveAll(s => s.Time < cutoff);
        return changed;
    }

    public long TotalPresses => ButtonPresses.Values.Sum();
}

public sealed class ProfileStore
{
    public Dictionary<string, ControllerProfile> Profiles { get; set; } = new();

    public ControllerProfile Get(Controller c)
    {
        if (!Profiles.TryGetValue(c.Id, out var p))
        {
            p = new ControllerProfile { Id = c.Id, Kind = c.Kind };
            Profiles[c.Id] = p;
        }
        p.Kind = c.Kind;
        return p;
    }
}
