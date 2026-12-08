using MassTransit;

namespace Proposals.Api.Features.GenerateProposal;

public static class ConsumerResilience
{
    public static void Apply(IReceiveEndpointConfigurator cfg, ConsumerResilienceOptions o, ILoggerFactory loggerFactory)
    {
        // Invalid data never heals by retrying: it goes straight to the _error queue.
        if (o.EffectiveRedeliveryIntervals.Length > 0)
        {
            cfg.UseDelayedRedelivery(r =>
            {
                r.Intervals(o.EffectiveRedeliveryIntervals);
                r.Ignore<ArgumentException>();
            });
        }

        if (o.EffectiveRetryIntervals.Length > 0)
        {
            cfg.UseMessageRetry(r =>
            {
                r.Intervals(o.EffectiveRetryIntervals);
                r.Ignore<ArgumentException>();
            });
        }

        // Inside the retry (sees every attempt) and outside the EF outbox (sees inbox/outbox DB failures too).
        cfg.UseFilter(new AttemptLoggingFilter(
            loggerFactory.CreateLogger<ClienteCadastradoConsumer>(),
            o.EffectiveRetryIntervals.Length + 1,
            o.EffectiveRedeliveryIntervals.Length));

        cfg.UseKillSwitch(k => k
            .SetActivationThreshold(o.KillSwitchActivationThreshold)
            .SetTripThreshold(o.KillSwitchTripThreshold)
            .SetRestartTimeout(o.KillSwitchRestartTimeout));
    }
}
