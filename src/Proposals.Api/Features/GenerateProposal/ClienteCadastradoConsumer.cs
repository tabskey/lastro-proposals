using Lastro.Contracts;

using MassTransit;

using Proposals.Api.Domain;

using ContractStatus = Lastro.Contracts.ProposalStatus;
using DomainStatus = Proposals.Api.Domain.ProposalStatus;

namespace Proposals.Api.Features.GenerateProposal;

public class ClienteCadastradoConsumer(
    IProposalRepository repository,
    IScoreProvider scoreProvider,
    TimeProvider timeProvider,
    ILogger<ClienteCadastradoConsumer> logger) : IConsumer<ClienteCadastrado>
{
    public async Task Consume(ConsumeContext<ClienteCadastrado> context)
    {
        var message = context.Message;
        var ct = context.CancellationToken;

        if (await repository.ExistsForCustomerAsync(message.CustomerId, ct))
        {
            logger.LogInformation("Proposal already exists for customer {CustomerId}; event ignored", message.CustomerId);
            return;
        }

        var score = await scoreProvider.GetScoreAsync(
            new ScoreRequest(message.Cpf, message.BirthDate, message.MonthlyIncome,
                DateOnly.FromDateTime(message.OccurredAt.UtcDateTime)), ct);
        var proposal = Proposal.Create(message.CustomerId, score, timeProvider);

        if (!await repository.AddAsync(proposal, ct))
        {
            logger.LogInformation("Proposal for customer {CustomerId} was created concurrently; event ignored",
                message.CustomerId);
            return;
        }

        // The EF outbox middleware commits after Consume returns, so the proposal and this publish are atomic.
        await context.Publish(new PropostaGerada(
            proposal.Id, proposal.CustomerId, message.Name, proposal.Score, ToContract(proposal.Status),
            proposal.MaxCards, proposal.LimitPerCard, proposal.CreatedAt), ct);

        logger.LogInformation("Proposal {ProposalId} for customer {CustomerId} generated: {Status}",
            proposal.Id, proposal.CustomerId, proposal.Status);
    }

    private static ContractStatus ToContract(DomainStatus status) => status switch
    {
        DomainStatus.Approved => ContractStatus.Approved,
        DomainStatus.Denied => ContractStatus.Denied,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}
