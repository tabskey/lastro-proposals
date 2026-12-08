# lastro-proposals

Serviço de propostas do Lastro: consome `ClienteCadastrado`, consulta o score no bureau (fake), aplica a política de crédito e publica `PropostaGerada`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: .NET 10 (Minimal API) com Serilog em JSON, `/health` e o consumidor de `ClienteCadastrado` (RabbitMQ + outbox/inbox no SQL Server).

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

- `RabbitMq__Host`, `RabbitMq__Username`, `RabbitMq__Password`: broker RabbitMQ (obrigatórias; a aplicação falha na inicialização se faltar alguma). Em desenvolvimento vêm de `appsettings.Development.json`.
- `ConnectionStrings__Proposals`: connection string do SQL Server (obrigatória em produção). Em desenvolvimento vem de `appsettings.Development.json` (`Server=localhost,1433;Database=proposals;...`).

### Banco de dados

A aplicação não aplica migrations na inicialização. Com o SQL Server de pé (`docker compose up -d sqlserver` no repo `lastro`):

```bash
dotnet tool restore
dotnet ef database update -p src/Proposals.Api
```

### O que acontece em falhas

- Evento `ClienteCadastrado` duplicado: é ignorado. Três barreiras: a checagem de proposta existente, o inbox do MassTransit e o índice único em `Proposals.CustomerId`.
- Falha antes do commit: nada é publicado. A proposta e o `PropostaGerada` são gravados na mesma transação (outbox), então o evento só sai se a proposta foi salva.

- Falha transitória (bureau fora do ar, timeout, banco indisponível): 3 retentativas em memória, com intervalos (1s, 5s, 15s). Se todas falharem, a mensagem é reentregue pelo broker (redelivery com atraso) após 1min, 5min e 15min, cada uma com mais 3 retentativas.
- Esgotadas as reentregas, a mensagem vai para a fila `ClienteCadastrado_error` de onde pode ser reprocessada manualmente: inspecione a mensagem na UI do RabbitMQ (Queues → `ClienteCadastrado_error` → Get messages) e republique o payload no exchange `Lastro.Contracts:ClienteCadastrado`. Mover mensagens pela UI exige os plugins shovel, que são um próximo passo no repo `lastro`.
- Erro permanente (dado inválido, `ArgumentException`): vai direto para `_error`, sem retentativa.
- Na demo, observe o log de cada falha: `ClienteCadastrado for customer <id> failed on attempt N/4, redelivery R/3: <ErrorType>` (N sobe de 1 a 4 em cada rodada e R sobe a cada redelivery). Erros permanentes logam uma única vez `rejected permanently`.
- A ordem retry fora do outbox na definição do consumidor é coberta pela verificação com serviços reais, não por testes unitários.
- Kill Switch: se 15% de pelo menos 10 mensagens falharem, o consumo é pausado e retomado após 1 min.
- Idempotência vale em toda retentativa: cada tentativa roda em sua própria transação (outbox, fora dela fica o retry) e o inbox cobre as reentregas.
- Ajustes por variáveis de ambiente (seção `Resilience`): `Resilience__RetryIntervals__0`, `__1`, ... e `Resilience__RedeliveryIntervals__0`, ... (TimeSpan, ex.: `00:00:05`; informe todos os índices desejados), `Resilience__KillSwitchActivationThreshold`, `Resilience__KillSwitchTripThreshold`, `Resilience__KillSwitchRestartTimeout`.

### CPFs de demonstração

São valores de teste com dígitos verificadores válidos; o score está embutido no número.

| CPF | Score | Resultado esperado |
| --- | --- | --- |
| 00000008095 | 80 | negado |
| 00000035068 | 350 | 1 cartão de R$ 1.000 |
| 00000082066 | 820 | 2 cartões de R$ 5.000 |

## Consultar proposta

`GET /api/v1/propostas/{clienteId}` (aberto, sem JWT nesta entrega).

200:

```json
{
  "proposalId": "019...",
  "customerId": "3f2b...",
  "status": "Approved",
  "maxCards": 2,
  "limitPerCard": 5000,
  "createdAt": "2026-06-15T12:00:00+00:00"
}
```

404 enquanto a proposta ainda não existe (o cadastro é processado de forma assíncrona; tente de novo em instantes) ou se o `clienteId` não for um Guid.

O score **não** é exposto de propósito: o endpoint é aberto e o score é dado de crédito (LGPD). A checagem de dono (JWT + `sub`) é o próximo passo.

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
