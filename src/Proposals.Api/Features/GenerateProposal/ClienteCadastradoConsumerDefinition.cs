using MassTransit;

using Microsoft.Extensions.Options;

using Proposals.Api.Infrastructure;

namespace Proposals.Api.Features.GenerateProposal;

public sealed class ClienteCadastradoConsumerDefinition(IOptions<ConsumerResilienceOptions> options)
    : ConsumerDefinition<ClienteCadastradoConsumer>
{
    private readonly ConsumerResilienceOptions _options = options.Value;

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<ClienteCadastradoConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        ConsumerResilience.Apply(endpointConfigurator, _options, context.GetRequiredService<ILoggerFactory>());

        // Outbox goes after (inside) the retry, so every attempt gets a fresh transaction. Owned here, not globally.
        endpointConfigurator.UseEntityFrameworkOutbox<ProposalsDbContext>(context);
    }
}
