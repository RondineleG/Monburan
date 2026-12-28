# MO-129 · HI-MO · Consulta consentida de vagas

Contrato [M09 / H07](https://github.com/RondineleG/Gambs.Plan/blob/681ebbe5b3ff692e0eabbbacd06b80f04264d3f8/docs/programa-integrado/arquitetura/CONTRATOS.md) e [gate dos dois SHAs](https://github.com/RondineleG/Monburan/issues/129).

## Ativação gradual

1. Provisione dois segredos aleatórios independentes de 32 bytes ou mais, codificados em base64url. Distribua por cofre apenas aos servidores. `HiMarshall__JobsKey` identifica HiMarshall no Monburan para `jobs.read`. `HiMarshall__IntrospectionKey` identifica Monburan no HiMarshall exclusivamente para introspecção. No HiMarshall use respectivamente `Integrations__JobsKey` e `Integrations__IntrospectionKey`. Rotacione em conjunto, com o feed suspenso. Nunca registre cabeçalhos nem corpos.
2. Configure `HiMarshall__BaseUrl` e `App__PublicBaseUrl` como origens HTTPS do serviço de retorno e do site Monburan. HTTP só em loopback. Preserve os anéis de chaves dos aplicativos fora do banco.
3. Em `/admin/funcionalidades`, habilite por grupo `integracao-himarshall`, `integracao-himarshall-feed-internacional`, `vagas-internacionais` e `integracao-himarshall-consentimento`. A última começa desligada. O titular precisa de plano com vagas internacionais.
4. Em `/conta/integracoes`, emita nova credencial de vagas e anexe no HiMarshall com consentimento pessoal `career.jobs`. O escopo `readiness:read` é independente. Credenciais antigas não recebem novos direitos. Revogue as antigas ao concluir a troca.

## Fronteira

- `GET /api/v1/integrations/token-info` verifica a credencial pessoal sem consultar vagas. `GET /api/v1/integrations/readiness-summary` mantém o escopo próprio.
- `GET /api/v1/integrations/jobs?limit=25` exige Bearer pessoal com `jobs.read`, `X-HiMarshall-Service`, `X-Consent-Id` UUID e `X-Consent-Proof` opaco e temporário. O perfil legado `jobs:read` continua separado com page/size. Emissão mista, downgrade e upgrade implícito são recusados.
- Antes de consultar o banco, o Monburan remete a prova ao `POST /api/v1/integrations/monburan/consents/{id}/introspect`, com Bearer de serviço e corpo `{"scope":"jobs.read"}`. Confere atividade, versão, validade e referência derivada da credencial pessoal com domínio próprio. Nenhum identificador da família, currículo ou dado da jornada circula em claro. Sem cache positivo, gravação de projeções ou atualização de último uso na leitura de vagas.
- Só vagas internacionais ativas e vigentes. A resposta traz `jobs` com id, title, location, detailUrl e expiresAt, além de nextCursor. O cursor protegido por dez minutos só vale para a mesma concessão, versão, titular e limite de 1 a 100. A paginação lê dados vivos e pode refletir mudanças no catálogo.
- Entrada inválida retorna 400, credencial inválida 401, vínculo ou direito negado 403, pressão 429 e falha de introspecção 503. Sem repetição automática no perfil legado.

## Reversão e prova

Desative a flag de consentimento, suspenda a leitura no HiMarshall e revogue os tokens afetados. Sem alteração de esquema nesta entrega. A reconciliação prévia de IntegrationTokens não admite Down destrutivo. IntegrationUpgradeTests percorre o banco legado e o histórico dev no PostgreSQL descartável, preserva a credencial válida e restaura a cópia anterior em banco isolado. IntegrationTokenContractApiTests verifica emissão, isolamento dos perfis e prontidão. MonburanLiveContractTests no HiMarshall é o teste HTTP dos dois produtos.
