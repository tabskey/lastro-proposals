using MassTransit;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using Proposals.Api.Domain;
using Proposals.Api.Features.GenerateProposal;
using Proposals.Api.Features.GetProposalByCustomer;

using Proposals.Api.Infrastructure;
using Proposals.Api.Infrastructure.Bureau;
using Proposals.Api.Infrastructure.Security;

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

builder.Services.Configure<JwtValidationOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton(sp =>
{
    var path = sp.GetRequiredService<IOptions<JwtValidationOptions>>().Value.PublicKeyPath;
    // Relative paths resolve against the content root, not the working directory.
    var full = string.IsNullOrWhiteSpace(path) ? path : Path.GetFullPath(path, builder.Environment.ContentRootPath);
    return RsaKeyLoader.LoadPublic(full);
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<RsaSecurityKey, IOptions<JwtValidationOptions>>((o, key, jwt) =>
    {
        o.MapInboundClaims = false;
        o.IncludeErrorDetails = false; // don't tell callers which check failed
        o.TokenValidationParameters = JwtValidation.Parameters(jwt.Value, key);
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// Fail fast if the JWT public key is missing or invalid. After Build() so `dotnet ef` (which stops at Build) needs no key.
_ = app.Services.GetRequiredService<RsaSecurityKey>();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapGetProposalByCustomer();

app.Run();

