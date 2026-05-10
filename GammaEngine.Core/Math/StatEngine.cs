namespace GammaEngine.Core.Math;

/// <summary>
/// Real-time statistics engine using Welford's online algorithm.
/// Computes rolling mean and standard deviation in O(1) per tick —
/// essential for the Volume Velocity (3σ) trigger in GammaVelocityStrategy.
/// </summary>
public sealed class StatEngine
{
    private readonly int _windowSize;
    private readonly Queue<double> _window;

    // Welford accumulators
    private double _mean;
    private double _m2;   // Sum of squared deviations

    public int Count => _window.Count;
    public double Mean => _mean;
    public double Variance => Count < 2 ? 0 : _m2 / (Count - 1);
    public double StdDev  => System.Math.Sqrt(Variance);

    /// <param name="windowSize">Rolling window (e.g. 20 periods).</param>
    public StatEngine(int windowSize = 20)
    {
        _windowSize = windowSize;
        _window     = new Queue<double>(windowSize + 1);
    }

    /// <summary>Adds a new data point and updates the rolling statistics.</summary>
    public void Push(double value)
    {
        if (_window.Count == _windowSize)
        {
            // Remove the oldest value using reverse Welford
            double old = _window.Dequeue();
            if (_window.Count == 0)
            {
                _mean = 0; _m2 = 0;
            }
            else
            {
                double delta = old - _mean;
                _mean -= delta / _window.Count;
                double delta2 = old - _mean;
                _m2 -= delta * delta2;
                _m2 = System.Math.Max(0, _m2); // guard fp rounding
            }
        }

        _window.Enqueue(value);
        double d1 = value - _mean;
        _mean += d1 / _window.Count;
        double d2 = value - _mean;
        _m2 += d1 * d2;
    }

    /// <summary>Returns the z-score of a new value against the current distribution.</summary>
    public double ZScore(double value) =>
        StdDev < 1e-10 ? 0 : (value - Mean) / StdDev;

    /// <summary>True when the value exceeds the threshold z-score (e.g. 3σ).</summary>
    public bool IsAnomaly(double value, double sigmaThreshold = 3.0) =>
        System.Math.Abs(ZScore(value)) >= sigmaThreshold;

    public void Reset()
    {
        _window.Clear();
        _mean = 0; _m2 = 0;
    }
}
