# lastro-proposals

Serviço de propostas do Lastro: consome `ClienteCadastrado`, consulta o score no bureau (fake), aplica a política de crédito e publica `PropostaGerada`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: esqueleto .NET 10 (Minimal API) com Serilog em JSON e `/health`.

## Como rodar

```bash
dotnet run --project src/Proposals.Api
curl http://localhost:5172/health
dotnet test
```

Requer o .NET 10 SDK.

## Variáveis de ambiente

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`):

- `Bureau__Provider`: provedor de score. Por enquanto só `Fake` (sem diferenciar maiúsculas); qualquer outro valor faz a aplicação falhar na inicialização.
- `Bureau__DemoScores__<cpf>`: score fixo para um CPF de demonstração (ex.: `Bureau__DemoScores__00000008095=80`).

- `ConnectionStrings__Proposals`: connection string do SQL Server (obrigatória em produção). Em desenvolvimento vem de `appsettings.Development.json` (`Server=localhost,1433;Database=proposals;...`).

### Banco de dados

A aplicação não aplica migrations na inicialização. Com o SQL Server de pé (`docker compose up -d sqlserver` no repo `lastro`):

```bash
dotnet tool restore
dotnet ef database update -p src/Proposals.Api
```

### CPFs de demonstração

São valores de teste com dígitos verificadores válidos; o score está embutido no número.

| CPF | Score | Resultado esperado |
| --- | --- | --- |
| 00000008095 | 80 | negado |
| 00000035068 | 350 | 1 cartão de R$ 1.000 |
| 00000082066 | 820 | 2 cartões de R$ 5.000 |

## CI

O GitHub Actions (`.github/workflows/ci.yml`) roda em push na `main` e em PRs: `dotnet format --verify-no-changes`, `dotnet build -warnaserror` e `dotnet test` com coverlet. Falha se a cobertura de linhas ficar abaixo de 80% (todo o código conta, exceto Infrastructure e Program.cs).

Para reproduzir o gate localmente:

```bash
dotnet test /p:CollectCoverage=true
```

## Score (fórmula do bureau fake)

```
score = min(rendaScore + idadeScore, 1000)
rendaScore = floor(clamp(renda / 20, 0, 700))
idadeScore = 18–24 → 50 | 25–34 → 150 | 35–59 → 300 | 60+ → 200
```

A divisão da renda é truncada (truncamento conservador): renda 4019 com 40 anos → 500 (1 cartão); 4020 → 501 (2 cartões). Idade menor que 18 é rejeitada.
