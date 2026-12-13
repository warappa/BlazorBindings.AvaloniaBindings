namespace BlazorBindings.Benchmarks.Harness;

public static class Statistics
{
    public static double Median(IReadOnlyList<double> values) => Percentile(values, 0.5);

    public static double Percentile(IReadOnlyList<double> values, double p)
    {
        if (values.Count == 0)
            return double.NaN;

        var sorted = values.Order().ToArray();
        var position = p * (sorted.Length - 1);
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }

    /// <summary>Welch's t statistic of b against a (positive: b is larger). |t| above 2 is significant at about 95 %.</summary>
    public static double WelchT(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a.Count < 2 || b.Count < 2)
            return 0;

        var (meanA, varA) = MeanVariance(a);
        var (meanB, varB) = MeanVariance(b);
        var standardError = Math.Sqrt(varA / a.Count + varB / b.Count);
        return standardError == 0 ? (meanB == meanA ? 0 : Math.Sign(meanB - meanA) * double.PositiveInfinity) : (meanB - meanA) / standardError;
    }

    /// <summary>95 % bootstrap confidence interval of median(b) - median(a). Seeded: the same data gives the same interval.</summary>
    public static (double Low, double High) BootstrapMedianDifference(IReadOnlyList<double> a, IReadOnlyList<double> b, int resamples = 2000)
    {
        var random = new Random(1);
        var differences = new double[resamples];
        var bufferA = new double[a.Count];
        var bufferB = new double[b.Count];
        for (var i = 0; i < resamples; i++)
        {
            for (var j = 0; j < bufferA.Length; j++)
                bufferA[j] = a[random.Next(a.Count)];
            for (var j = 0; j < bufferB.Length; j++)
                bufferB[j] = b[random.Next(b.Count)];

            differences[i] = Median(bufferB) - Median(bufferA);
        }

        return (Percentile(differences, 0.025), Percentile(differences, 0.975));
    }

    /// <summary>Least-squares slope of y over x.</summary>
    public static double Slope(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        var meanX = x.Average();
        var meanY = y.Average();
        var numerator = 0.0;
        var denominator = 0.0;
        for (var i = 0; i < x.Count; i++)
        {
            numerator += (x[i] - meanX) * (y[i] - meanY);
            denominator += (x[i] - meanX) * (x[i] - meanX);
        }

        return denominator == 0 ? 0 : numerator / denominator;
    }

    private static (double Mean, double Variance) MeanVariance(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        return (mean, variance);
    }
}
