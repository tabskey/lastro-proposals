namespace Proposals.Api.Features.GenerateProposal;

public sealed record ConsumerResilienceOptions
{
    public const string Section = "Resilience";

    // Null means "use the default"; [] disables. Nullable so the config binder has nothing to append to.
    public TimeSpan[]? RetryIntervals { get; init; }
    public TimeSpan[]? RedeliveryIntervals { get; init; }
    public int KillSwitchActivationThreshold { get; init; } = 10;
    public double KillSwitchTripThreshold { get; init; } = 0.15;
    public TimeSpan KillSwitchRestartTimeout { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan[] EffectiveRetryIntervals =>
        RetryIntervals ?? [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];

    public TimeSpan[] EffectiveRedeliveryIntervals =>
        RedeliveryIntervals ?? [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
}
