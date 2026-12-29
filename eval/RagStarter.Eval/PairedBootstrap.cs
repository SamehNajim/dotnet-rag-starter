namespace RagStarter.Eval;

public sealed record MeanDifference(double Mean, double Low, double High)
{
    public bool ExcludesZero => Low > 0 || High < 0;
}

/// <summary>
/// 95% percentile interval for the mean of a - b, resampling questions. Pairing by question removes the
/// variation that comes from some questions being harder than others.
/// </summary>
public static class PairedBootstrap
{
    private const int Resamples = 10_000;

    public static MeanDifference Compare(IReadOnlyList<double> a, IReadOnlyList<double> b, int seed = 1)
    {
        if (a.Count == 0 || a.Count != b.Count)
        {
            throw new ArgumentException("Both samples need the same, non-zero number of questions.", nameof(b));
        }

        var differences = a.Zip(b, (x, y) => x - y).ToArray();
        var random = new Random(seed);
        var means = new double[Resamples];
        for (var i = 0; i < Resamples; i++)
        {
            var sum = 0.0;
            for (var j = 0; j < differences.Length; j++)
            {
                sum += differences[random.Next(differences.Length)];
            }

            means[i] = sum / differences.Length;
        }

        Array.Sort(means);
        return new MeanDifference(
            differences.Average(), means[(int)(Resamples * 0.025)], means[(int)(Resamples * 0.975) - 1]);
    }
}
