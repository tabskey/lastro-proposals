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

Nenhuma além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`).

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
