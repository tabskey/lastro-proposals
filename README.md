# lastro-proposals

Serviço de propostas do Lastro: consome `ClienteCadastrado`, consulta o score no bureau (fake), aplica a política de crédito e publica `PropostaGerada`. Faz parte do projeto [lastro](https://github.com/tabskey/lastro), onde estão a visão geral, a `ARCHITECTURE.md` e o `ROADMAP.md`.

Estado atual: .NET 10 (Minimal API) com Serilog em JSON, `/health`, o consumidor de `ClienteCadastrado` (RabbitMQ + outbox/inbox no SQL Server), a consulta de proposta por cliente e o Dockerfile com migrator.

## Como rodar

```bash
dotnet run --project src/Proposals.Api
curl http://localhost:5172/health
dotnet test
```

Requer o .NET 10 SDK.

A API precisa da chave pública de desenvolvimento em `lastro/secrets/jwt-public.pem`, gerada por `lastro/scripts/dev-keys.sh` (script na branch `feat/phase-2-auth` do `lastro`).

## Variáveis de ambiente

Além das padrão do ASP.NET Core (`ASPNETCORE_URLS`, `ASPNETCORE_ENVIRONMENT`):

- `Bureau__Provider`: provedor de score. Por enquanto só `Fake` (sem diferenciar maiúsculas); qualquer outro valor faz a aplicação falhar na inicialização.
- `Bureau__DemoScores__<cpf>`: score fixo para um CPF de demonstração (ex.: `Bureau__DemoScores__00000008095=80`). Os 3 CPFs da demo já vêm no `appsettings.json`.
- `RabbitMq__Host`, `RabbitMq__Username`, `RabbitMq__Password`: broker RabbitMQ (obrigatórias; a aplicação falha na inicialização se faltar alguma). Em desenvolvimento vêm de `appsettings.Development.json`.
- `ConnectionStrings__Proposals`: connection string do SQL Server (obrigatória em produção). Em desenvolvimento vem de `appsettings.Development.json` (`Server=localhost,1433;Database=proposals;...`).
- `Jwt__PublicKeyPath`: caminho do PEM da chave pública que valida os tokens (veja "Validação de JWT").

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
- Esgotadas as reentregas, a mensagem vai para a fila `ClienteCadastrado_error` de onde pode ser reprocessada pela UI do RabbitMQ: Queues → `ClienteCadastrado_error` → **Move messages** para a fila `ClienteCadastrado` (os plugins shovel vêm na imagem do RabbitMQ do repo `lastro`). Reprocessar é seguro: as mesmas barreiras de duplicidade valem.
- Erro permanente (dado inválido, `ArgumentException`): vai direto para `_error`, sem retentativa.
- Na demo, observe o log de cada falha: `ClienteCadastrado for customer <id> failed on attempt N/4, redelivery R/3: <ErrorType>` (N sobe de 1 a 4 em cada rodada e R sobe a cada redelivery). Erros permanentes logam uma única vez `rejected permanently`.
- A ordem retry fora do outbox na definição do consumidor é coberta pela verificação com serviços reais, não por testes unitários.
- Kill Switch: se 15% de pelo menos 10 mensagens falharem, o consumo é pausado e retomado após 1 min.
- Idempotência vale em toda retentativa: cada tentativa roda em sua própria transação (outbox, fora dela fica o retry) e o inbox cobre as reentregas.
- Ajustes por variáveis de ambiente (seção `Resilience`): `Resilience__RetryIntervals__0`, `__1`, ... e `Resilience__RedeliveryIntervals__0`, ... (TimeSpan, ex.: `00:00:05`; informe todos os índices desejados), `Resilience__KillSwitchActivationThreshold`, `Resilience__KillSwitchTripThreshold`, `Resilience__KillSwitchRestartTimeout`.

### CPFs de demonstração

São valores de teste com dígitos verificadores válidos. O score fixo de cada um vem de `Bureau:DemoScores` (`appsettings.json`); os outros CPFs usam a fórmula (veja "Score").

| CPF | Score | Resultado esperado |
| --- | --- | --- |
| 00000008095 | 80 | negado |
| 00000035068 | 350 | 1 cartão de R$ 1.000 |
| 00000082066 | 820 | 2 cartões de R$ 5.000 |

## Consultar proposta

`GET /api/v1/propostas/{clienteId}` exige `Authorization: Bearer <token do login do lastro-customers>`.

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

401 sem token, com token inválido ou expirado.

404 se o `sub` do token não for o `clienteId` (mesma resposta de "sem proposta", sem corpo, para não revelar quem existe), enquanto a proposta ainda não existe (o cadastro é processado de forma assíncrona; tente de novo em instantes) ou se o `clienteId` não for um Guid.

O score **não** é exposto de propósito: o score é dado de crédito (LGPD).

## Validação de JWT

A API valida o JWT RS256 emitido pelo `lastro-customers` (issuer `lastro-customers`, audience `lastro`) com a **chave pública**. Variável de ambiente `Jwt__PublicKeyPath`: caminho de um PEM só com a chave pública (nunca a privada; a API recusa um PEM privado). É obrigatória: sem ela a API não sobe. Em desenvolvimento, `lastro/scripts/dev-keys.sh` gera o par em `lastro/secrets/` (ignorado pelo git).

## Docker

`Dockerfile` multi-stage (`dotnet/sdk:10.0` para `dotnet/aspnet:10.0`), roda como usuário não-root e escuta em `8080`. A imagem não leva `appsettings.Development.json` nem segredos: toda a configuração entra por variáveis de ambiente.

```bash
docker build -t lastro-proposals .
```

O alvo `migrator` gera um bundle de migrations do EF Core (`docker build --target migrator -t lastro-proposals-migrator .`). Ele aplica só as migrations pendentes na connection string `ConnectionStrings__Proposals` e termina. O compose do repo `lastro` o roda como job de execução única antes da API.

## Decisões técnicas

- **Porta e adapter só no bureau:** `IScoreProvider` isola a única dependência externa real. Hoje o adapter é o `FakeBureauScoreProvider`; um bureau HTTP entraria como outro adapter, sem mexer na política.
- **Política de crédito como tabela pura** (`CreditPolicy`), testável sem infraestrutura.
- **Outbox + inbox (EF Core):** a proposta e o `PropostaGerada` saem juntos ou não saem, e uma reentrega não gera segunda proposta.
- **Retry fora do outbox:** cada tentativa roda numa transação nova, então nenhuma tentativa deixa estado pela metade.
- **Score não exposto** na API (dado de crédito, LGPD); os logs levam ids, nunca CPF.

## Próximos passos

- Modo caos do bureau (falha e latência aleatórias, configuráveis) para demonstrar a resiliência (T-304).
- Bureau real via HTTP, com timeout e circuit breaker (Polly) no `HttpClient`.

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

A divisão da renda é truncada (truncamento conservador): renda 4019 com 40 anos → 500 (1 cartão); 4020 → 501 (2 cartões). Idade menor que 18 é rejeitada. A idade é calculada na data UTC de `ClienteCadastrado.OccurredAt`, não na hora do consumo: reprocessar a mesma mensagem dias depois dá o mesmo score.
