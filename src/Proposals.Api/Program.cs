using MassTransit;

using Microsoft.EntityFrameworkCore;

using Proposals.Api.Domain;
using Proposals.Api.Features.GenerateProposal;
using Proposals.Api.Features.GetProposalByCustomer;

using Proposals.Api.Infrastructure;
using Proposals.Api.Infrastructure.Bureau;

using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, config) => config
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console(new RenderedCompactJsonFormatter()));

builder.Services.AddDbContext<ProposalsDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Proposals")));

var rabbitHost = builder.Configuration["RabbitMq:Host"]
    ?? throw new InvalidOperationException("RabbitMq:Host is not configured");
var rabbitUser = builder.Configuration["RabbitMq:Username"]
    ?? throw new InvalidOperationException("RabbitMq:Username is not configured");
var rabbitPassword = builder.Configuration["RabbitMq:Password"]
    ?? throw new InvalidOperationException("RabbitMq:Password is not configured");

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<ClienteCadastradoConsumer, ClienteCadastradoConsumerDefinition>();
    x.AddDelayedMessageScheduler();
    x.AddEntityFrameworkOutbox<ProposalsDbContext>(o =>
    {
        o.UseSqlServer();
    });
    x.UsingRabbitMq((ctx, cfg) =>
    {
        cfg.Host(rabbitHost, "/", h =>
        {
            h.Username(rabbitUser);
            h.Password(rabbitPassword);
        });
        cfg.UseDelayedMessageScheduler();
        cfg.ConfigureEndpoints(ctx);
    });
});

builder.Services.Configure<ConsumerResilienceOptions>(builder.Configuration.GetSection(ConsumerResilienceOptions.Section));
builder.Services.AddScoped<IProposalRepository, ProposalRepository>();
builder.Services.AddScoped<GetProposalByCustomerHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddDbContextCheck<ProposalsDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddBureau(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

app.MapHealthChecks("/health");
app.MapGetProposalByCustomer();

app.Run();
