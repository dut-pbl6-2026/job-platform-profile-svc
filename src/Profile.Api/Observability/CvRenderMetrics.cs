using System.Diagnostics.Metrics;

namespace Profile.Api.Observability;

public sealed class CvRenderMetrics
{
    public const string MeterName = "Profile.Cv";

    private readonly Histogram<double> _duration;

    public CvRenderMetrics(IMeterFactory meters) =>
        _duration = meters.Create(MeterName).CreateHistogram<double>(
            "cv.render.duration", "s", "Time to render a CV to PDF.",
            advice: new InstrumentAdvice<double>
            {
                HistogramBucketBoundaries = [0.1, 0.25, 0.5, 1, 2.5, 5, 7.5, 10, 15, 20],
            });

    public void Record(TimeSpan elapsed, string template, string locale, string outcome) =>
        _duration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object?>("template", template),
            new KeyValuePair<string, object?>("locale", locale),
            new KeyValuePair<string, object?>("outcome", outcome));
}
