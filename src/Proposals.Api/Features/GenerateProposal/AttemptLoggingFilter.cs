using Lastro.Contracts;

using MassTransit;

namespace Proposals.Api.Features.GenerateProposal;

public sealed class AttemptLoggingFilter(ILogger logger, int maxAttempts, int maxRedeliveries) : IFilter<ConsumeContext>
{
    public async Task Send(ConsumeContext context, IPipe<ConsumeContext> next)
    {
        try
        {
            await next.Send(context);
        }
        catch (ArgumentException ex)
        {
            logger.LogError(ex, "ClienteCadastrado for customer {CustomerId} rejected permanently: {ErrorType}",
                CustomerId(context), ex.GetType().Name);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "ClienteCadastrado for customer {CustomerId} failed on attempt {Attempt}/{MaxAttempts}, redelivery {Redelivery}/{MaxRedeliveries}: {ErrorType}",
                CustomerId(context), context.GetRetryAttempt() + 1, maxAttempts,
                context.GetRedeliveryCount(), maxRedeliveries, ex.GetType().Name);
            throw;
        }
    }

    public void Probe(ProbeContext context) => context.CreateFilterScope("attemptLogging");

    private static Guid? CustomerId(ConsumeContext context) =>
        context.TryGetMessage<ClienteCadastrado>(out var message) ? message.Message.CustomerId : null;
}
