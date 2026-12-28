# API REST

A API REST (JWT Bearer) fica em `src/Monburan.Web/Endpoints` e atende o aplicativo Android (`src/Monburan.Mobile`, `com.monburan.app`). O Swagger está disponível em `/swagger` no ambiente de desenvolvimento.

As páginas públicas (`/`, `/jobs`, `/jobs/{id}`) funcionam sem login. As áreas do anunciante e do candidato usam autenticação por cookie no site. A API para o aplicativo fica em `/api/auth/*` e `/api/v1/*`.

## Autenticação

| Método | Endpoint | Descrição |
|--------|----------|-----------|
| `POST` | `/api/auth/login` | `{email, password}` → `{accessToken, refreshToken}` |
| `POST` | `/api/auth/refresh` | `{refreshToken}` → novo par de tokens |
| `POST` | `/api/auth/register` | `{accountType: candidate\|advertiser, name, email, password, confirmPassword}` → tokens |
| `POST` | `/api/auth/forgot-password` | `{email}` → e-mail de reset |

Claims do *access token*: `sub`, `email`, `jti`, `iat`, `token_use=access`, os papéis (`role`), `candidate_id` ou `advertiser_id` e `user_type`. O *refresh token* leva `token_use=refresh` e o `security_stamp` (trocar a senha o revoga). Validade: 1 hora e 30 dias.

**2FA:** a API não suporta verificação em duas etapas. Se a conta tem 2FA, o login responde 401 pedindo que a pessoa entre pelo site.

Fora de `/api`, também anônimos: `GET /robots.txt`, `GET /sitemap.xml`, `GET /health` e `/health/live` (sem consultar o banco) e `GET /health/ready` (com o banco).

As rotas `/api/v1/**` exigem `Authorization: Bearer` (policy `ApiBearer`), exceto as rotas públicas e as de consulta por token pessoal indicadas abaixo. `/api/auth/*` é anônimo. As respostas são ProblemDetails; a API nunca redireciona para login em cookie.

### Integração HiMarshall

- `POST /api/v1/integrations/tokens` usa o JWT de candidato. A resposta de emissão mantém `id` e inclui o mesmo identificador em `value` para compatibilidade com o cliente anterior. O token em claro só aparece na emissão.
- `GET /api/v1/integrations/token-info` usa o token de integração `mbi_` e retorna apenas `scopes`. A validação confere a conta ativa, o perfil de candidato vinculado e a flag `integracao-himarshall`.
- `GET /api/v1/integrations/readiness-summary` exige o escopo `readiness:read`. O resumo usa o perfil e a assinatura ativa do titular e conta currículos. `hasInternationalJobs` indica o direito previsto no plano ativo. A leitura do resumo independe da liberação de vagas.
- As duas leituras usam `Cache-Control: no-store`. Credencial inválida, expirada ou revogada retorna `401` com `token_invalid`. A flag desativada ou a falta de escopo para o resumo retornam `403`.

`GET /api/v1/integrations/jobs` mantém o formato de sucesso da `dev` com a flag `integracao-himarshall-feed-internacional` desligada. Para os grupos habilitados, a resposta filtra vagas internacionais vigentes antes da paginação e também inclui o envelope `data` esperado pelo HiMarshall. Um token inválido, vencido ou revogado retorna `401 token_invalid`. Um token ativo sem `jobs:read` retorna `403 scope_missing`. No modo internacional, a falta de direito no plano retorna `403 jobs_plan_required`, e a flag `vagas-internacionais` desligada para o titular retorna `403 jobs_disabled`. Nenhuma das recusas de vagas impede a leitura da prontidão com o escopo correto. O contrato de consulta consentida com `X-Consent-Id`, introspecção e paginação por cursor continua em [HI-MO #129](https://github.com/RondineleG/Monburan/issues/129).

## Endpoints `/api/v1`

| Método | Endpoint | Auth | Descrição |
|--------|----------|------|-----------|
| `GET` | `/api/v1/jobs` | anon | Lista paginada (`page,size,searchTerm,city,state,isRemote,type,salaryMin/Max,category,contractType,salaryPeriod,publishedWithinDays,sortBy,sortDescending`) |
| `GET` | `/api/v1/jobs/{id}` | anon | Detalhes da vaga |
| `GET` | `/api/v1/jobs/recommended`, `/api/v1/jobs/saved` | candidate | Vagas recomendadas e salvas |
| `PUT`/`DELETE` | `/api/v1/jobs/{id}/save` | candidate | Salvar / remover vaga salva |
| `POST` | `/api/v1/jobs/{id}/views` | anon | Registra visualização da vaga |
| `POST` | `/api/v1/jobs` | advertiser | Criar vaga |
| `GET` | `/api/v1/jobs/mine` | advertiser | Vagas do anunciante |
| `PUT`/`DELETE` | `/api/v1/jobs/{id}` | advertiser | Editar / excluir vaga do anunciante |
| `POST` | `/api/v1/applications` | candidate | Candidatar-se (`candidateId` do body é ignorado — usa a claim) |
| `GET` | `/api/v1/applications/mine` | candidate | Minhas candidaturas |
| `GET` | `/api/v1/applications/{id}/history` | bearer | Histórico de status da candidatura |
| `GET` | `/api/v1/jobs/{jobId}/applications` | advertiser | Candidaturas recebidas para a vaga |
| `PUT` | `/api/v1/applications/{id}/status` | advertiser | Atualiza o status da candidatura |
| `GET`/`POST`/`PUT`/`DELETE` | `/api/v1/job-alerts/**` | candidate | Alertas de vagas |
| `GET`/`PUT` | `/api/v1/candidates/me` | candidate | Perfil do candidato |
| `GET` | `/api/v1/features` | anônimo ou bearer | Feature flags ligadas para quem chama (`{ "features": [...] }`); veja `docs/FEATURE-FLAGS.md` |
| `POST` | `/api/v1/account/delete` | bearer | Exclui a própria conta e anonimiza os dados (`{ "password": "..." }`; senha errada → `400` com erro em `password`; sucesso → `204`). Exigência das lojas de app. |
| `GET`/`PUT` | `/api/v1/candidates/me/career-profile` | candidate | Perfil profissional |
| `GET` | `/api/v1/candidates/me/progress` | candidate | Progresso do perfil |
| `GET`/`POST`/`PUT`/`DELETE` | `/api/v1/resumes/**` | candidate | Currículos (`/mine`, `/{id}`) |
| `GET` | `/api/v1/resumes/improvements/availability` | candidate | Se as sugestões de IA estão disponíveis ao candidato |
| `POST` | `/api/v1/resumes/{id}/improvements` | candidate | Sugestões de melhoria com IA (plano Premium) |
| `POST` | `/api/v1/files/upload?fileType=Pdf` | bearer | Multipart `file` → `fileUrl` (imagem ≤5MB, PDF ≤10MB) |
| `GET` | `/api/v1/notifications/mine` | candidate ou advertiser (403 sem perfil) | Notificações |
| `PUT` | `/api/v1/notifications/mine/read-all` | candidate ou advertiser | Marca todas como lidas |
| `PUT` | `/api/v1/notifications/{id}/read` | candidate ou advertiser | Marca uma como lida |
| `GET` | `/api/v1/notifications/mine/unread-count` | candidate ou advertiser | Contagem de não lidas (badge) |
| `GET`/`PUT` | `/api/v1/advertisers/me` | advertiser | Perfil da empresa |
| `POST` | `/api/v1/advertisers/logo` | advertiser | Upload de logo (multipart `file`) + atualiza perfil |
| `GET` | `/api/v1/dashboard` | advertiser | Métricas |
| `GET` | `/api/v1/plans` | anon | Planos (com assinatura atual se anunciante logado) |
| `POST` | `/api/v1/subscriptions/checkout` | advertiser | Checkout recorrente de plano pago; devolve `initPoint` para abrir no navegador |
| `POST` | `/api/v1/subscriptions/upgrade`, `/api/v1/subscriptions/cancel` | advertiser | Troca e cancelamento de plano |

O webhook do Mercado Pago é `POST /api/v1/webhooks/mercadopago` (sem bearer; valida `x-signature`). A ativação acontece
somente após o evento de pagamento autorizado ser consultado no provedor e conferido com o valor/ciclo do plano. A
autorização inicial da recorrência sozinha não libera acesso.

## Integração HiMarshall

A gestão em `POST/GET /api/v1/integrations/tokens` e
`DELETE /api/v1/integrations/tokens/{id}` usa o JWT da conta. O token pessoal
`mbi_` fica disponível em texto claro na resposta de criação.

As consultas abaixo usam `Authorization: Bearer <token pessoal>` e a flag
`integracao-himarshall` para o titular.

| Endpoint | Acesso |
|----------|--------|
| `GET /api/v1/integrations/token-info` | Retorna `{ "scopes": [...] }` para uma credencial ativa. |
| `GET /api/v1/integrations/readiness-summary` | Requer `readiness:read`. Aceita qualquer plano. |
| `GET /api/v1/integrations/jobs` | Requer `jobs:read`. Com `integracao-himarshall-feed-internacional`, também exige plano elegível e `vagas-internacionais` e retorna a página `data` além de `jobs`. |

O corpo ProblemDetails retorna `401 token_invalid` para credencial inválida,
expirada ou revogada. As restrições retornam `403` com um dos códigos
`scope_missing`, `integration_disabled`, `jobs_disabled` ou
`jobs_plan_required`.

## Configuração do JWT

```json
"Jwt": {
  "Issuer": "monburan.api",
  "Audience": "monburan.app",
  "AccessTokenExpiration": 3600,       // segundos
  "RefreshTokenExpiration": 2592000,   // segundos (30 dias)
  "SigningKey": ""                     // produção: JWT_SIGNING_KEY / Jwt__SigningKey
}
```

A aplicação falha no boot sem `Jwt__SigningKey` (`ValidateOnStart`). Gere a chave com `openssl rand -base64 48`. Detalhes de produção em [CONFIGURACAO.md](CONFIGURACAO.md).

## Modelos de dados

### Job (vaga)
```json
{
  "id": "guid",
  "title": "Desenvolvedor Full Stack",
  "description": "...",
  "requirements": ".NET, React, SQL",
  "city": "São Paulo",
  "state": "SP",
  "type": "Hybrid",
  "isRemote": false,
  "salaryMin": 8000,
  "salaryMax": 12000,
  "salaryDisplay": true,
  "status": "Active",
  "expirationDate": "2026-06-01T00:00:00Z"
}
```

### Candidate (candidato)
```json
{
  "id": "guid",
  "name": "João Silva",
  "email": "joao@email.com",
  "phone": "(11) 97777-7777",
  "linkedIn": "https://linkedin.com/in/joaosilva",
  "status": "Active"
}
```
