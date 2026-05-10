namespace GammaEngine.Core.Math;

/// <summary>
/// Local Black-Scholes calculator for sub-millisecond Greek updates.
/// Avoids network round-trips when broker API latency is unacceptable.
/// </summary>
public static class BlackScholes
{
    private const double Sqrt2Pi = 2.5066282746310002;

    // Standard normal PDF
    private static double Phi(double x) =>
        System.Math.Exp(-0.5 * x * x) / Sqrt2Pi;

    // Standard normal CDF via Hart approximation (fast, <1e-7 error)
    private static double CumulativeNormal(double x)
    {
        if (x < -8.0) return 0.0;
        if (x >  8.0) return 1.0;
        double sum = x, term = x;
        for (int i = 3; i < 200; i += 2)
        {
            term *= x * x / i;
            sum  += term;
            if (System.Math.Abs(term) < 1e-10) break;
        }
        return 0.5 + sum * System.Math.Exp(-0.5 * x * x) / Sqrt2Pi;
    }

    /// <param name="s">Spot price</param>
    /// <param name="k">Strike price</param>
    /// <param name="t">Time to expiry in years</param>
    /// <param name="r">Risk-free rate (e.g. 0.065 for 6.5%)</param>
    /// <param name="sigma">Implied volatility (e.g. 0.15 for 15%)</param>
    /// <param name="isCall">True for CE, false for PE</param>
    public static (double Delta, double Gamma, double Theta, double Vega) Compute(
        double s, double k, double t, double r, double sigma, bool isCall)
    {
        if (t <= 0 || sigma <= 0)
            return (isCall ? (s > k ? 1.0 : 0.0) : (s < k ? -1.0 : 0.0), 0, 0, 0);

        double sqrtT = System.Math.Sqrt(t);
        double d1 = (System.Math.Log(s / k) + (r + 0.5 * sigma * sigma) * t) / (sigma * sqrtT);
        double d2 = d1 - sigma * sqrtT;

        double nd1  = CumulativeNormal(d1);
        double nd2  = CumulativeNormal(d2);
        double phiD1 = Phi(d1);

        double delta = isCall ? nd1 : nd1 - 1.0;
        double gamma = phiD1 / (s * sigma * sqrtT);

        // Theta expressed as per-second decay
        double thetaPerYear = isCall
            ? -(s * phiD1 * sigma) / (2 * sqrtT) - r * k * System.Math.Exp(-r * t) * nd2
            : -(s * phiD1 * sigma) / (2 * sqrtT) + r * k * System.Math.Exp(-r * t) * (1 - nd2);
        double theta = thetaPerYear / (365 * 24 * 3600); // per second

        double vega = s * sqrtT * phiD1 / 100.0; // per 1% vol move

        return (delta, gamma, theta, vega);
    }

    /// <summary>
    /// Newton-Raphson implied volatility solver.
    /// Converges in ~5 iterations for liquid options.
    /// </summary>
    public static double SolveIv(double marketPrice, double s, double k, double t,
                                  double r, bool isCall, double ivGuess = 0.20)
    {
        double iv = ivGuess;
        for (int i = 0; i < 100; i++)
        {
            var (_, _, _, vega) = Compute(s, k, t, r, iv, isCall);
            double sqrtT = System.Math.Sqrt(t);
            double d1 = (System.Math.Log(s / k) + (r + 0.5 * iv * iv) * t) / (iv * sqrtT);
            double d2 = d1 - iv * sqrtT;
            double nd1 = CumulativeNormal(isCall ? d1 : -d1);
            double nd2 = CumulativeNormal(isCall ? d2 : -d2);
            double price = isCall
                ? s * nd1 - k * System.Math.Exp(-r * t) * nd2
                : k * System.Math.Exp(-r * t) * (1 - nd2) - s * (1 - nd1);

            double diff = price - marketPrice;
            if (System.Math.Abs(diff) < 1e-6) break;
            double vegaRaw = s * sqrtT * Phi(d1);
            if (vegaRaw < 1e-10) break;
            iv -= diff / vegaRaw;
            iv = System.Math.Max(0.001, System.Math.Min(iv, 10.0));
        }
        return iv;
    }
}
