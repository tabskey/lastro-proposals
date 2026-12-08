using Proposals.Api.Infrastructure.Security;

namespace Proposals.Api.Features.GetProposalByCustomer;

public static class GetProposalByCustomerEndpoint
{
    public static IEndpointRouteBuilder MapGetProposalByCustomer(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/propostas/{clienteId:guid}",
                (Guid clienteId, GetProposalByCustomerHandler handler, CancellationToken ct) =>
                    handler.HandleAsync(clienteId, ct))
            .WithName("GetProposalByCustomer")
            .Produces<ProposalResponse>(StatusCodes.Status200OK)
            .RequireOwner("clienteId")
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);
        return app;
    }
}
