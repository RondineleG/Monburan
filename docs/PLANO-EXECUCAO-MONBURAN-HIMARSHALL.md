# Plano de execução Monburan e HiMarshall

> Atualização de 28/12/2026 UTC. [#130](https://github.com/RondineleG/Monburan/pull/130#issuecomment-8135697361) e [#122](https://github.com/RondineleG/Monburan/pull/122#issuecomment-8135991602) entraram em dev. O smoke com HiMarshall confirma o feed legado sob flag. O ensaio com vagas identificou espaços de preenchimento no país, corrigidos em `0b3a367`. A [decisão #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-8137109893) definiu os campos e o canal externo. O [M03](M03.md) entrou na `dev` pelo [#140](https://github.com/RondineleG/Monburan/pull/140). Veja a [matriz M01 a M07](MO-BASE.md). A consulta consentida HI-MO aguarda #129. Ver [ledger](plans/monburan-checklist.md) para a vigência, o histórico de migração e as restrições. Produção continua bloqueada.

**Estado inicial: NO-GO para produção.** Este plano cobre o fechamento do Monburan #122, do contrato HI-MO e do M03, a homologação de MO-BASE e MO-MIGRAR e a promoção do candidato final. A execução segue a ordem das etapas abaixo. As tarefas de preparação podem ser registradas enquanto houver uma dependência aberta. O aceite de uma etapa exige as evidências indicadas antes de iniciar a implementação da etapa seguinte.

## 1. Ponto de partida

| Referência | SHA conhecido | Estado observado |
| --- | --- | --- |
| Monburan `main` | `775373cef3d7e957a153b71119a861c8290e9619` | Versão publicada na branch principal. |
| Monburan `dev` | `4e1cf47b337dbdcda00be087025e2c2002047747` | Inclui #123 e #124. Os smokes pós-merge e os três testes PostgreSQL de migração passaram. |
| Monburan #122 | `c750707abc8aa5fdc19d2504e0c36286a84f2b43` | Aberto para `dev`. Dos nove conflitos com a base, quatro de vagas já foram preparados localmente. Cinco de tokens, endpoints e snapshot EF permanecem. |
| HiMarshall `main` | `e1b947941663d3fb67d063a946e82489b43dcbd5` | Inclui #247. Após o merge passaram 12 testes de API e o contrato HTTP contra uma instância isolada do Monburan #122. |
| Gambs.Plan / Gambs.Docs | `552e5958b3af4c2865122591ae63dbeab512854e` / `5218b7de55aea9c60494436c551169a5bdd9c16e` | Par publicado v1.0.7 observado. Conferir a publicação vigente antes de executar. |

A `dev` do Monburan emite tokens e retorna vagas, mas `token-info` e `readiness-summary` devolvem `404`. O #122 isolado atende ao consumidor legado. O ensaio de atualização de um banco já migrado pelo #122 para o #123 falhou com `42P07` em `IntegrationTokens` após aplicar cinco migrações anteriores. A restauração em outra base recuperou o estado pré-upgrade. O histórico dos ambientes reais ainda precisa ser inventariado. Os dois POSTs de M03 foram caracterizados com `405` no #123 integrado. A exceção do mantenedor permitiu as três integrações operacionais já registradas, com validação local. O CI remoto continua pendente e nenhum deploy foi feito.

[Registro dos SHAs integrados e smokes](https://github.com/RondineleG/Gambs.Docs/issues/147#issuecomment-7249965411) · [Monburan #122](https://github.com/RondineleG/Monburan/pull/122) · [Contrato HI-MO e ensaio de migração](https://github.com/RondineleG/Monburan/issues/129#issuecomment-7248946106)

### Estado da implementação na branch deste plano

- A compatibilidade adiciona `value` à emissão e traz `token-info` e `readiness-summary` para o modelo de tokens já integrado na `dev`. A flag `integracao-himarshall-feed-internacional` permite testar o feed legado, com escopo, direito no plano, filtro de vagas vigentes e envelope `data`. Desligada, preserva o formato de sucesso da `dev`. A migração de direito de plano é aditiva. O contrato de cursor, a introspecção no HiMarshall e o vínculo de titular entre os dois serviços ainda precisam ser fechados no #129.
- A moderação existente grava na mesma unidade de trabalho a decisão, a vaga aprovada e sua revisão inicial. A guarda de transição do PostgreSQL impede publicar uma vaga da aprovação concorrente que perdeu a decisão. O contrato M03 ainda exige a aprovação do upload privado e dos campos de revisão. O OpenAPI de destino aceita apenas `version` e `decision` na revisão, mas o fluxo precisa de justificativa e dados de publicação confirmados conforme a decisão. As rotas M03 permanecem na etapa 4.
- A entrega desta branch tem destino `dev` no Monburan. A implementação do provedor de introspecção no HiMarshall, a publicação do contrato Gambs e a promoção `dev` → `main` têm destinos próprios. O aceite conjunto continua condicionado ao teste dos dois SHAs candidatos.

[Proposta de revisão M03](https://github.com/RondineleG/Monburan/issues/127#issuecomment-7248608981) · [Compatibilidade HI-MO](https://github.com/RondineleG/Monburan/issues/129)

## 2. Etapa 0 — preparar e fixar a execução

**Responsáveis:** mantenedores de Monburan e HiMarshall. A coordenação registra a atribuição e o aceite conforme o pacote Gambs vigente.

- [ ] **0.1 — Fixar as bases.** Consultar `origin/dev` e `origin/main` do Monburan, `origin/main` do HiMarshall e os heads de PR. Se algum SHA mudou, comparar as alterações desde a referência acima e refazer o ensaio de merge antes de editar. Registrar o SHA de cada produto e o par publicado do Gambs na evidência da tarefa.
- [ ] **0.2 — Separar worktrees e configuração.** Abrir um worktree limpo por fatia. Os PRs de trabalho do Monburan apontam para `dev`. O PR de promoção vem da própria `dev`. Fixar SDKs e workloads pelo projeto. Verificar Docker, PostgreSQL, Playwright e acesso ao dispositivo Android/Appium. Trabalhar com bancos separados, dados sintéticos, portas locais e segredos de teste injetados no ambiente. Manter o cofre de tokens do HiMarshall em caminho absoluto; conferir autorização de acesso e persistência quando houver mais de uma instância.
- [ ] **0.3 — Verificar governança e exceção.** Executar o preflight do par publicado. Para preparação local, usar `--modo local` conforme o bootstrap; para publicação, registrar o caminho formal ou a autorização operacional vigente para os PRs e os SHAs envolvidos. Quando houver exceção de CI, anotar a execução remota indisponível, os testes locais equivalentes, seu resultado e a autorização do mantenedor. Registrar separadamente qualquer verificação que continue pendente.
- [ ] **0.4 — Reproduzir a baseline.** No Monburan, rodar os comandos da matriz da seção 9 com a base fixada. No HiMarshall, rodar a suíte de servidor e o contrato HTTP com o #122 isolado. Guardar os estados esperados, inclusive `404` nas duas rotas de integração que faltam na `dev` do Monburan e `405` nos POSTs de M03. Distinguir as falhas conhecidas das regressões que aparecerem durante a execução.

```bash
# Executar dentro de cada repositório, usando a referência de destino aplicável.
git status --short --branch
git fetch --no-tags origin
git rev-parse HEAD
git rev-parse --verify refs/remotes/origin/dev    # Monburan
git rev-parse --verify refs/remotes/origin/main
```

**Saída da etapa:** baseline, atribuições, ambientes e bloqueios anotados com evidência rastreável. Se a referência do clone for parcial, buscar explicitamente só as branches necessárias.

[Bootstrap Gambs v1.0.7](https://github.com/RondineleG/Gambs.Plan/blob/552e5958b3af4c2865122591ae63dbeab512854e/docs/programa-integrado/prompts/BOOTSTRAP-VM.md) · [Política de flags](FEATURE-FLAGS.md) · [Configuração](CONFIGURACAO.md)

## 3. Etapa 1 — fechar as decisões de contrato

**Responsáveis:** coordenação de `CONTRATOS` e mantenedores dos dois produtos. Registrar as decisões nas issues antes de implementar os pontos que dependem delas.

- [ ] **1.1 — Inventariar consumidores.** Comparar as configurações e contratos efetivamente usados por HiMarshall, Web, Android e clientes de integração. Verificar `id`/`value` na emissão, `data`/`jobs` no feed e `page`/`size` frente a `cursor`/`limit`. Para cada consumidor, registrar rota, campos lidos, paginação, códigos de erro e versão mínima que será preservada. Identificar a fonte do contrato do status e separar o escopo opcional `HI-MO-STATUS`.
- [ ] **1.2 — Fechar o protocolo HI-MO.** Aprovar versionamento ou compatibilidade explícita da API de vagas. A fronteira publicada usa `X-Consent-Id`, titular mapeado, escopo ativo e introspecção pelo serviço autenticado. A consulta consentida usa a projeção publicada de `id`, `title`, `location`, `detailUrl` e `expiresAt`. Definir onde o HiMarshall obtém o consentimento, a identificação do titular partilhada entre os serviços, a audiência da credencial de serviço e o comportamento em revogação e indisponibilidade. Documentar quais endpoints de token e prontidão continuam no contrato de compatibilidade.
- [x] **1.3 — Fechar o protocolo M03.** Aprovar a origem de `uploadId`, escopo, digest, MIME, tamanho, retenção, expiração e acesso privado. Definir estados e autoria do rascunho e da revisão, bem como a consulta do resultado assíncrono. Decidir se a vaga por imagem publica em canal externo ou entra no ATS interno. Para ATS interno, fixar como o moderador comprova o anunciante responsável e a permissão de publicação.
- [ ] **1.4 — Publicar a decisão.** Atualizar OpenAPIs dos produtos, matriz de contratos e critérios de aceite no par autoritativo. Fixar versão, links das decisões e fixtures positivas e negativas. Registrar a compatibilidade pretendida, a estratégia de expansão e rollback e o aceite de `CONTRATOS` no checkpoint.

**Saída da etapa:** decisões consumíveis pelo código e por testes automatizados. A evidência de schema existente do M03 passa a ser entrada para testes reais de API e persistência.

[HI-MO #129](https://github.com/RondineleG/Monburan/issues/129) · [M03 #127](https://github.com/RondineleG/Monburan/issues/127) · [Matriz Gambs de contratos](https://github.com/RondineleG/Gambs.Plan/blob/552e5958b3af4c2865122591ae63dbeab512854e/docs/programa-integrado/arquitetura/CONTRATOS.md)

## 4. Etapa 2 — reconciliar o #122 e estabilizar o esquema

**Responsável:** mantenedor do Monburan. Reaproveitar a branch do #122 enquanto os commits pertencentes ao PR puderem ser reconciliados e revisados. Se o recorte precisar ser dividido, registrar em PRs vinculados o destino das mudanças de interface, dependências, ferramentas e CI antes de encerrar o PR original.

- [ ] **2.1 — Reproduzir e classificar o merge.** Gerar `git merge-tree` com `origin/dev` e o head do #122. Reaplicar os quatro trechos de `CreateJobUseCase`, `UpdateJobUseCase`, `JobCard` e `JobRepository`. Preservar flag de rascunho, auditoria de edição, normalização dos campos internacionais, filtro de país e ordenação pela data de publicação. Validar busca pública e resultados invisíveis ou expirados.
- [ ] **2.2 — Unificar os cinco pontos restantes.** Usar a `IntegrationToken`, a configuração EF, o serviço e o mapa de rotas já integrados na `dev` como base. Portar os campos, o comportamento de replay e as operações do #122 aprovados na etapa 1. Usar um serviço de token e um registro por método/rota. Preservar tokens ativos compatíveis e a revogação dos já emitidos. Registrar uma decisão de reconexão caso um token legado precise ser invalidado. Conservar a persistência de hash e a apresentação única do segredo na emissão.
- [ ] **2.3 — Fazer a migração incremental.** Conferir `__EFMigrationsHistory` nas bases autorizadas. Para bancos da `dev`, partir da tabela já criada pelo #123 e acrescentar os campos do contrato aprovado. Para cada histórico de #122 encontrado, ensaiar transformação, preservação de dados ou reconexão em uma cópia autorizada. Validar snapshot com o modelo EF e inspecionar o SQL antes de aplicá-lo. Testar execução repetida e comparar histórico, linhas e índices. Verificar instalação limpa e upgrade de cada base suportada.
- [ ] **2.4 — Validar os fluxos impactados.** Rodar build Release, testes de emissão, uso de token, filtro de vagas, permissões e migrações. Comparar contratos legados e novos. Executar rollback da feature flag, leitura do banco migrado pelo binário anterior quando suportada e restauração de backup em outro banco. Registrar divergências concretas no PR e no checkpoint.

**Aceite:** zero arquivos sem resolver, aplicação inicia após cada upgrade suportado, existe uma única tabela de tokens e a migração preserva a base. `GET` de vagas respeita estado de publicação, ordenação e filtros. A `dev` só recebe a reconciliação depois dos testes cruzados da etapa 3, se o mesmo PR levar a API HI-MO.

[PR #122](https://github.com/RondineleG/Monburan/pull/122) · [Evidência PostgreSQL no #124](https://github.com/RondineleG/Monburan/pull/124#issuecomment-7249245038) · [Política de flags](FEATURE-FLAGS.md)

## 5. Etapa 3 — entregar e verificar HI-MO entre os dois produtos

**Responsáveis:** mantenedores de Monburan e HiMarshall. Usar o #247 integrado como baseline do HiMarshall. Abrir uma fatia nova nesse produto para as adaptações de contrato que ainda forem necessárias.

- [ ] **3.1 — Restabelecer validação e prontidão.** No Monburan, entregar `token-info` e `readiness-summary` conforme a versão aprovada. Validar a credencial sem consultar vagas. O plano sem vagas ou a falta de `jobs:read` deve deixar o resumo disponível quando autorizado por `readiness:read`. Provar revogação, expiração, novo vínculo e ausência de segredos em respostas de listagem e logs.
- [ ] **3.2 — Implementar consulta e introspecção.** HiMarshall resolve e envia o `X-Consent-Id` do titular autenticado. Monburan valida bearer, escopo, titular, consentimento e retorno da introspecção antes de devolver vagas. A introspecção do HiMarshall valida credencial de serviço, audiência e escopo. Consentimento ausente, revogado, vencido ou de outro titular impede leitura. Indisponibilidade resulta em `503` sem dados. O retorno paginado contém somente a projeção do contrato aprovado. Usar flag por grupo em ambos os lados.
- [ ] **3.3 — Cobrir corrida e degradação.** Testar outra pessoa no mesmo household, troca de papel depois de resposta remota, revogação entre chamadas, tentativa de replay e limpeza de projeção ou cache. Verificar que o fluxo local do HiMarshall permanece utilizável com o provider desligado ou indisponível. Testar duas páginas sem perda ou repetição de itens estáveis.
- [ ] **3.4 — Integrar o par de candidatos.** Rodar contrato legado e OpenAPI publicado em execuções distintas, com processos e bancos descartáveis. Registrar SHA de cada produto, resultados `T-M09-P/N` e `T-H07-P/N`, comandos, revisão e rollout. Após cada merge, confirmar o SHA e a árvore efetiva. Com os dois lados integrados, repetir o smoke com os binários dos SHAs de destino. Fixar na validação de contrato o par de SHAs que será usado para promover.

**Aceite:** o par aprovado em consulta consentida, revogação e degradação é o mesmo par a ser homologado. O desligamento da integração corta o acesso consentido e mantém as jornadas locais.

[Monburan #129](https://github.com/RondineleG/Monburan/issues/129) · [HiMarshall #247](https://github.com/RondineleG/HiMarshall/pull/247) · [Aceite HiMarshall](https://github.com/RondineleG/Gambs.Plan/blob/552e5958b3af4c2865122591ae63dbeab512854e/docs/programa-integrado/produtos/himarshall/10_TEST_ACCEPTANCE.md)

## 6. Etapa 4 — implementar M03 e testar a jornada real

> Em 28/12/2026, o ensaio com imagens sintéticas incluiu HTTP, PostgreSQL e aprovação pelo site. O fluxo de recebimento deixa toda imagem pendente de confirmação humana. A extração continua sob demanda na tela de moderação. O Qwen3-VL local leu o nome da empresa no PNG. A falta de dados para publicação manteve o rascunho em revisão até a intervenção do moderador. O POST apenas registra a evidência e o rascunho, conforme [decisão #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-8137109893). Ver [contrato e reprodução](M03.md).

**Responsáveis:** mantenedor do Monburan e responsável pelo fluxo de moderação. Abrir branch própria a partir da `dev` vigente quando iniciar a implementação.

- [x] **4.1 — Entregar upload privado.** Usar armazenamento privado autorizado com finalidade, titular, digest e validade. Validar conteúdo, tamanho e formato pelo contrato aprovado. Testar identificador de outro titular, digest incorreto, objeto expirado e retentativa após indisponibilidade do armazenamento. Definir limpeza de órfãos e retenção de evidência aprovada.
- [x] **4.2 — Entregar o POST de importação.** Conectar `/api/v1/imports/job-submissions` ao armazenamento e permitir a extração sob demanda na revisão. Vincular `Idempotency-Key` a titular, operação e conteúdo. Persistir origem, confiança, hash e estado do processamento. Expor a consulta de estado conforme o contrato. Testar reenvio simultâneo, chave reaproveitada com payload diferente, fornecedor indisponível e baixa confiança.
- [x] **4.3 — Entregar o POST de revisão.** Conectar `/api/v1/imports/job-submissions/{id}/review` ao fluxo existente de moderação. Validar papel, versão e transição na gravação. Registrar revisão e publicação com autoria e sem efeitos duplicados. Implementar o canal de candidatura decidido na etapa 1 e ligar a publicação ao ATS apenas quando houver anunciante autorizado. Ativar pela flag de grupo na interface e no servidor.
- [x] **4.4 — Testar e integrar.** Executar `T-M03-P/N` por HTTP e navegador. Confirmar um único rascunho para a mesma importação, `409` para revisão obsoleta sem nova publicação, acesso restrito e ausência de publicação automática em baixa confiança. Validar a regressão de criação manual de vaga e candidatura. No rollback, desligar o recurso para novos envios e preservar a evidência e o histórico dos já registrados. Confirmar smoke após o merge na `dev`.

**Aceite:** criação e revisão têm caminhos completos de sucesso, recusa, retomada e rollback. Os `405` da baseline deixam de ocorrer nos dois POSTs contratados.

[Proposta M03 #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-7248608981) · [Estratégia de testes](../TEST_STRATEGY.md)

## 7. Etapa 5 — homologar o candidato de release

**Responsáveis:** mantenedores, operação e responsável pela migração Recruiva. Fixar um SHA por produto e usar um ambiente descartável autorizado com configuração equivalente à produção.

- [~] **5.1 — Rodar a matriz de jornadas.** M01/M02/M04/M05/M06 cobrem currículo privado, empresa e publicação, ranking, busca, candidatura com snapshot, transição ATS e alerta único. Cobrir isolamento entre candidatos e empresas, vaga expirada, concorrência, queda de dependências e recuperação. Repetir M03 e HI-MO no par de release. Para M07, executar Playwright, Appium e verificar que o cliente anterior mantém métodos, payloads e códigos da API.
> Os testes de [MO-BASE](MO-BASE.md) cobrem M01 a M07. A homologação conjunta do par de release com HI-MO continua dependente do vínculo consentido em [#129](https://github.com/RondineleG/Monburan/issues/129).

- [ ] **5.2 — Homologar M08.** Exportar lote sintético de Recruiva, efetuar dry-run, comparar contagens, IDs e hashes, testar colisão, arquivo ausente e ator sem permissão. Executar apply e rollback numa base descartável. Confirmar que registros e arquivos criados após o lote são preservados e que referências dependentes impedem uma reversão insegura. Registrar a decisão operacional sobre vínculo conta/perfil e o procedimento de corte antes de qualquer uso de dados reais.
- [ ] **5.3 — Validar dependências e operação.** Verificar emissão e envio de e-mail no SMTP autorizado, health/readiness sob perda e recuperação do banco, disponibilidade do armazenamento privado, configuração de segredos e de chaves persistentes, tráfego TLS e rastreabilidade. Repetir a carga de busca na baseline e no candidato com a mesma fixture. Registrar p50/p95/p99, erro, duração e o limite operacional aceito pelo responsável do ambiente.
- [ ] **5.4 — Demonstrar recuperação.** Guardar referência da imagem/binário e do backup de banco e uploads. Restaurar em base separada e verificar dados, contagens, hashes, leitura e navegação. Ensaiar primeiro o desligamento das flags, depois o retorno ao binário anterior quando o esquema permitir. Registrar a ordem de recuperação, o critério de acionamento, o responsável e a confirmação da saúde após cada passo.

**Aceite:** todas as jornadas obrigatórias passam no mesmo par de SHAs. Cada skip e indisponibilidade tem impacto e tratamento registrado. O relatório inclui evidência de recuperação e o resultado de GO ou NO-GO, com as condições exatas para resolver cada pendência.

[Ensaio Recruiva](auditorias/mo-migrar/Ensaio-Cruzado.md) · [Regras de segurança e backup](SEGURANCA.md) · [Gates Gambs](https://github.com/RondineleG/Gambs.Plan/blob/552e5958b3af4c2865122591ae63dbeab512854e/docs/programa-integrado/governanca/GATES.md)

## 8. Etapa 6 — promover, verificar o SHA integrado e encerrar

**Responsáveis:** mantenedor autorizado para merge e operação autorizada para publicação.

- [ ] **6.1 — Preparar a promoção.** Confirmar branch de destino e SHA exato de origem. No Monburan, abrir promoção `dev` → `main` depois do aceite. Conferir tags, imagem, APK/iOS conforme o canal e os efeitos dos workflows de `main`. Quando o merge puder acionar publicação ou deploy, confirmar a autorização correspondente antes de prosseguir.
- [ ] **6.2 — Conferir gates e integrar.** Registrar parecer, evidências e resultado de CI/CD, CodeQL e jobs exigidos em cada produto. Se o Actions estiver indisponível, usar somente a exceção operacional vigente no escopo autorizado e anexar a equivalência dos testes locais. Verificar se o head e a base continuam iguais aos revisados. Fazer merge e consultar o SHA e a árvore integrados pelo GitHub.
- [ ] **6.3 — Repetir smoke pós-merge.** Obter checkout do SHA integrado, comparar a árvore com a validada e reexecutar as jornadas críticas em ambiente descartável equivalente. Registrar `/health/live`, `/health/ready`, login, busca, candidatura/ATS, M03, emissão/revogação, consulta HI-MO e o resultado de migração quando aplicável. Se o smoke falhar, interromper a promoção ou publicação seguinte, registrar o incidente e usar o rollback ensaiado.
- [ ] **6.4 — Encerrar com evidência.** Publicar referência aos PRs, SHAs, comandos e resultados, gates e riscos. Identificar em qual ambiente a operação foi demonstrada. Para cada pendência, registrar responsável, ação que libera a continuidade e evidência. Deploy de produção tem autorização própria e o aceite do release é publicado conforme a governança vigente.

[Evidências dos merges anteriores](https://github.com/RondineleG/Gambs.Docs/issues/147#issuecomment-7249965411) · [CI Monburan #128](https://github.com/RondineleG/Monburan/issues/128) · [CI HiMarshall #252](https://github.com/RondineleG/HiMarshall/issues/252) · [Rotina de promoção e rollback](CI-CD.md)

## 9. Comandos para a evidência

Executar na raiz do produto indicado, com o SDK do repositório e os serviços descartáveis preparados. Usar `--no-build` apenas após comprovar que os binários correspondem à árvore registrada. Configurações de ambiente sensíveis devem ser injetadas fora do repositório.

**Monburan — build, testes e smoke Web**

```bash
git rev-parse HEAD
git rev-parse 'HEAD^{tree}'
dotnet build src/Monburan.Web/Monburan.Web.csproj -c Release
dotnet test tests/Monburan.UnitTests -c Release
dotnet test tests/Monburan.ApiTests -c Release
dotnet test tests/Monburan.IntegrationTests -c Release
# Com a aplicação de teste já rodando e os navegadores instalados:
E2E_BASE_URL=http://127.0.0.1:5095 dotnet test tests/Monburan.E2ETests -c Release
curl --fail --silent --show-error http://127.0.0.1:5095/health/live
curl --fail --silent --show-error http://127.0.0.1:5095/health/ready
```

**Monburan — migração Recruiva e Android**

```bash
dotnet test tests/Monburan.IntegrationTests -c Release \
  --filter FullyQualifiedName~RecruivaMigrationApplierPostgresTests
dotnet run --project tools/Monburan.RecruivaMigration -c Release -- \
  --input fixtures/mo-migrar/recruiva-export.valid.json --output /tmp/monburan-dryrun-valid.json
dotnet build src/Monburan.Mobile/Monburan.Mobile.csproj -c Debug
# Com Appium, dispositivo/emulador e API configurados:
MOBILE_UI=1 MOBILE_APK=src/Monburan.Mobile/bin/Debug/net10.0-android/com.monburan.app-Signed.apk \
  dotnet test tests/Monburan.MobileUiTests
```

Exercitar também `fixtures/mo-migrar/recruiva-export.invalid.json`, com arquivo de saída separado. O ensaio sintético anterior reconciliou sete registros no caso válido e retornou exit `2` com quatro problemas no inválido.

**HiMarshall — servidor e contrato real**

```bash
git rev-parse HEAD
git rev-parse 'HEAD^{tree}'
dotnet build HiMarshall.Server.slnf -c Release
dotnet test HiMarshall.Server.slnf -c Release --no-build
# Injetar HIMARSHALL_TEST_POSTGRES, MONBURAN_CONTRACT_POSTGRES e MONBURAN_CONTRACT_URL.
# Rodar com o Monburan candidato no ar e um PostgreSQL descartável.
dotnet test test/HiMarshall.Api.Tests -c Release --no-build \
  --filter FullyQualifiedName~MonburanLiveContractTests
```

[Setup de CI e E2E](CI-CD.md) · [Setup de Appium](../tests/Monburan.MobileUiTests/README.md) · [Workflow de contrato HiMarshall](https://github.com/RondineleG/HiMarshall/blob/e1b947941663d3fb67d063a946e82489b43dcbd5/.github/workflows/ci.yml)

## 10. Registro por etapa

Preencher antes de mudar de etapa, abrir PR, integrar ou encerrar. Guardar logs completos no local autorizado e publicar a versão sanitizada com links duráveis.

| Campo | Valor a registrar |
| --- | --- |
| Etapa, tarefa e tentativa | Número da seção, tarefa Gambs, issues, PR e ID ou data da tentativa |
| Escopo e responsáveis | Produto, branch, autor, revisor, ambiente e autorização vigente |
| Revisões | Base, candidate/head, árvore testada e SHA integrado quando houver |
| Verificação | Comando, exit code, duração, contagem de passes/falhas/skips e links dos artefatos |
| Banco e recuperação | Origem do schema, migrations adicionadas, backup, resultado de restauração e rollback |
| Saída | Aceite confirmado ou bloqueio exato, evidência, responsável e próxima ação |
