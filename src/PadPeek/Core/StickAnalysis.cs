using System;

namespace PadPeek.Core;

/// <summary>Centre offset/noise at rest and circularity while rotating, for one stick.</summary>
public sealed class StickStats
{
    public const int Bins = 36; // 10° sectors

    private readonly object _lock = new();
    private long _n;
    private double _sumX, _sumY;
    private int _minX = 255, _maxX, _minY = 255, _maxY;
    private readonly double[] _maxR = new double[Bins];

    public void ResetRest()
    {
        lock (_lock)
        {
            _n = 0;
            _sumX = _sumY = 0;
            _minX = _minY = 255;
            _maxX = _maxY = 0;
        }
    }

    public void ResetSweep()
    {
        lock (_lock) Array.Clear(_maxR);
    }

    public void AddRest(byte x, byte y)
    {
        lock (_lock)
        {
            _n++;
            _sumX += x;
            _sumY += y;
            _minX = Math.Min(_minX, x); _maxX = Math.Max(_maxX, x);
            _minY = Math.Min(_minY, y); _maxY = Math.Max(_maxY, y);
        }
    }

    public void AddSweep(byte x, byte y)
    {
        double nx = (x - 127.5) / 127.5, ny = (y - 127.5) / 127.5;
        double r = Math.Sqrt(nx * nx + ny * ny);
        if (r < 0.5) return; // only the outer travel says anything about the edge
        int bin = (int)((Math.Atan2(ny, nx) + Math.PI) / (2 * Math.PI) * Bins) % Bins;
        lock (_lock)
            if (r > _maxR[bin]) _maxR[bin] = r;
    }

    /// <summary>Mean distance of the resting stick from the centre, % of full travel.</summary>
    public double OffsetPercent
    {
        get
        {
            lock (_lock)
            {
                if (_n == 0) return double.NaN;
                double dx = _sumX / _n - 127.5, dy = _sumY / _n - 127.5;
                return Math.Sqrt(dx * dx + dy * dy) / 127.5 * 100;
            }
        }
    }

    /// <summary>Jitter at rest, % of full travel.</summary>
    public double NoisePercent
    {
        get { lock (_lock) return _n == 0 ? double.NaN : Math.Max(_maxX - _minX, _maxY - _minY) / 255.0 * 100; }
    }

    public int FilledBins
    {
        get { lock (_lock) { int f = 0; foreach (var r in _maxR) if (r > 0) f++; return f; } }
    }

    /// <summary>Mean |radius - 1| over the sectors reached, %: 0 is a perfect circle.</summary>
    public double CircularityErrorPercent
    {
        get
        {
            lock (_lock)
            {
                double sum = 0;
                int f = 0;
                foreach (var r in _maxR)
                {
                    if (r <= 0) continue;
                    sum += Math.Abs(r - 1);
                    f++;
                }
                return f == 0 ? double.NaN : sum / f * 100;
            }
        }
    }

    /// <summary>Copy of the per-sector maximum radius (0 = not reached yet), for drawing.</summary>
    public double[] Profile()
    {
        lock (_lock) return (double[])_maxR.Clone();
    }
}
