using System;
using System.Collections.Generic;
using System.Linq;
using PadPeek.Core;

namespace PadPeek.Services;

/// <summary>
/// The pads report battery in 10 % steps, so estimates come from how long the
/// current charge/discharge run took to move across those steps, blended with
/// what was learned in earlier sessions.
/// </summary>
public static class BatteryEstimator
{
    private static double DefaultDrain(ControllerKind k) => k switch // %/h
    {
        ControllerKind.DualShock4 => 14,
        ControllerKind.XiaomiGamepad => 4, // two AA cells last for days of play
        ControllerKind.Xbox => 3,          // AA cells or the Play & Charge kit: 30+ hours
        _ => 15,
    };
    private const double DefaultCharge = 40; // %/h

    /// <summary>Updates the learned rates in <paramref name="p"/> from the latest run.</summary>
    public static void Learn(ControllerProfile p)
    {
        var run = CurrentRun(p.BatteryHistory);
        if (run.Count < 2) return;
        var first = run[0];
        var last = run[^1];
        double hours = (last.Time - first.Time).TotalHours;
        int delta = Math.Abs(last.Percent - first.Percent);
        if (hours < 0.25 || delta < 10) return;
        // A level that went up while discharging means fresh batteries, not a rate.
        if (!last.Charging && last.Percent > first.Percent) return;

        double rate = delta / hours;
        if (last.Charging)
            p.ChargePerHour = p.ChargePerHour <= 0 ? rate : p.ChargePerHour * 0.7 + rate * 0.3;
        else
            p.DrainPerHour = p.DrainPerHour <= 0 ? rate : p.DrainPerHour * 0.7 + rate * 0.3;
    }

    /// <summary>Time to empty (discharging) or to full (charging); null when not meaningful.</summary>
    public static TimeSpan? Estimate(ControllerProfile p, ControllerState s)
    {
        if (s.BatteryPercent is not int pct) return null;
        switch (s.BatteryStatus)
        {
            case BatteryStatus.Discharging:
            {
                double rate = p.DrainPerHour > 0 ? p.DrainPerHour : DefaultDrain(p.Kind);
                return TimeSpan.FromHours(Math.Max(pct - 2, 0) / rate);
            }
            case BatteryStatus.Charging:
            {
                double rate = p.ChargePerHour > 0 ? p.ChargePerHour : DefaultCharge;
                return TimeSpan.FromHours(Math.Max(100 - pct, 0) / rate);
            }
            default:
                return null;
        }
    }

    /// <summary>Samples since the last change of charging state (and within the last 12 h).</summary>
    private static List<BatterySample> CurrentRun(List<BatterySample> h)
    {
        if (h.Count == 0) return new();
        bool charging = h[^1].Charging;
        int i = h.Count - 1;
        var limit = DateTime.Now - TimeSpan.FromHours(12);
        while (i > 0 && h[i - 1].Charging == charging && h[i - 1].Time > limit) i--;
        return h.Skip(i).ToList();
    }
}
