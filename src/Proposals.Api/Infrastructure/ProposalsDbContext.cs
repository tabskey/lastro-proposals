using MassTransit;

using Microsoft.EntityFrameworkCore;

using Proposals.Api.Domain;

namespace Proposals.Api.Infrastructure;

public class ProposalsDbContext(DbContextOptions<ProposalsDbContext> options) : DbContext(options)
{
    public DbSet<Proposal> Proposals => Set<Proposal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ProposalConfiguration());
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}
