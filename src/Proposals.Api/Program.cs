using Microsoft.EntityFrameworkCore;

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

builder.Services.AddHealthChecks().AddDbContextCheck<ProposalsDbContext>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddBureau(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
