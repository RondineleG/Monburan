# Monburan — ledger de execução do programa Gambs

> Retomada multi-agente. Estado vive no git. Protocolo: `Gambs.Plan`
> `PASSAGEM-DE-SESSAO.md` + Issue #10.

## Estado atual

| Campo | Valor |
|---|---|
| Fase atual | MO-BASE parcial. [#139 integrado](https://github.com/RondineleG/Monburan/pull/139#issuecomment-8136503618) e [atribuição M03](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8137174030). |
| Último SHA de código | `d4af24fcd56739e9ff7fee68f64fb9fd83a8e9ae` sobre `2f3da05115819bb19e149681e786188bfde6efa8` |
| Branch | `feat/m03-importacao-privada` → `dev` |
| Provider | Bancada local Windows · 28/12/2026 UTC |
| Próxima ação | Conferir [smoke e checkpoint](https://github.com/RondineleG/Gambs.Plan/issues/10). Homologar confiança do extrator, matching, candidatura e contrato web/mobile na base integrada. |
| Bloqueios | CI anterior impedido por faturamento. Exceção local autorizada somente com evidência. O vínculo consentido continua dependente de [#129](https://github.com/RondineleG/Monburan/issues/129). |

## M03 · Importação privada e decisão humana

- [x] **G2** · `dotnet build Monburan.sln -c Release --no-restore -warnaserror` sem erros ou avisos. Em Release, `dotnet test --no-build --no-restore` por projeto. 1.509 unitários, 316 de API, 89 de integração e 102 E2E Chromium. Total de 2.016, sem falhas ou saltos. A compilação inclui Android. A suíte de interface em aparelho não está nessa contagem.
- [x] **G3** · [Decisão #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-8137109893) e [rotas, campos e limites](../M03.md). A migração PostgreSQL adiciona três tabelas e índices. EF sem mudanças pendentes. O POST de revisão continua aceitando apenas `version` e `decision`.
- [x] **G4** · Acesso por titular, bloqueio de autorrevisão, revogação do papel com token ativo, filtro por grupo, limites de bytes e pixels, validação de tipo e digest. A auditoria NuGet direta e transitiva não encontrou pacotes vulneráveis nos dez projetos avaliados.
- [x] **G5** · `SubmissionImportApiTests` e `SubmissionImportPostgresTests`. Quatro importações e quatro decisões concorrentes preservam o recibo, uma vaga e uma auditoria. Cobertos versão obsoleta, mudança de conteúdo, digest repetido, expiração, limpeza, falha de leitura e retomada. No ensaio adicional com PostgreSQL descartável e Chromium, o remetente recebeu 403 e o moderador leu a imagem sem cache. A aprovação pela página mudou a versão de 0 para 2 e vinculou a vaga. A imagem não foi entregue a anônimo.
- [~] **G6 e G7** · Health local e desativação por flag. [Procedimento de reversão](../M03.md) preserva evidências. Parecer sobre o SHA da entrega no PR e smoke pós-merge na fila. Sem restauração de ambiente real nem promoção para produção.
- [~] O envio exige revisão mesmo sem análise automática. Na página, o moderador pode acionar o extrator existente. A bancada não usou provedor de IA real, dados reais ou ATS para vagas externas. A validação de baixa confiança com provedor e o aceite integral de MO-BASE continuam pendentes.

## Projeção do país para HiMarshall

- [x] Release sem erros ou avisos, 1.509 unitários, 315 de API, 87 de integração e 102 em Chromium. Nenhuma falha ou salto.
- [x] O PostgreSQL completa `LocationCountry` até cinco caracteres. O teste com vaga internacional ativa falhou em dev ao comparar o país recebido com `PT`. O feed sob flag remove os espaços finais. A regressão de API exige `ES` com a entrada preenchida até cinco posições.
- [x] Ensaio HTTP local com HiMarshall, bancos PostgreSQL 16 e 18.7 descartáveis. Página vazia e três vagas sintéticas, das quais só a de Lisboa chegou, com ID, título, país, empresa e link corretos. Revogação bloqueou prontidão e vagas. Reversão pelo PR, sem migration. O exercício do feed legado não concede aceite do contrato #129.
- [x] #137 encerrado por equivalência das três dependências em #138. [Smoke de #122](https://github.com/RondineleG/Monburan/pull/122#issuecomment-8135991602) e [smoke de #133](https://github.com/RondineleG/Monburan/pull/133#issuecomment-8136045709).

## Vigência e dependências

- [x] Após #122 (`c35da65`), 99 testes e o contrato vivo passaram. Após #133 (`055e1c7`), 15 testes passaram. [Atribuição](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8136047742).
- [x] A busca pública e as listagens de ativas exigem prazo futuro. O anunciante conserva a visão administrativa. Regressão em PostgreSQL antes da varredura de expiração.
- [x] #137 substituiu #134. As três versões de Serilog foram reaplicadas sobre #133 em `677ebea`, com System.Text.Json 11.0.1 para resolver dois NU1903. Auditoria transitiva sem alertas nos dez projetos da solução.
- Release sem erros ou avisos. Passaram 1.509 testes unitários, 315 de API, 87 de integração e 102 em Chromium, sem saltos. Reversão pelo PR, sem alteração de esquema.

## Convergência do #122

- #130 entrou em dev com smoke 56/56. O #135 foi encerrado porque a única atualização, Identity.EntityFrameworkCore 10.0.16, já estava nessa integração. Não promover direto para main.
- Os nove conflitos originais e as dez sobreposições adicionais foram resolvidos sem reescrever a branch. Preservadas as flags, revisão de vagas, autoria de edição, filtro por país, ordenação e data de publicação. Um serviço para emitir, listar e revogar tokens, uma página por rota e índice único de reenvio.
- PostgreSQL 16 descartável. Instalação limpa, upgrades da dev e do esquema experimental, repetição e índice único. Tokens de dev mantêm a identidade e a validade. Tokens de 24/11 sem candidato histórico exigem reconexão e mantêm hash, revogação e identificadores. Fazer backup antes da migração. Em regressão, desligar as flags e reverter a aplicação mantendo o esquema. Para retorno de esquema, restaurar o backup.
- Release completo incluindo Android sem avisos. 1.509 testes unitários, 315 de API, 86 de integração e 102 em Chromium aprovados, zero ignorados. A URL pública da bancada acompanha a porta do servidor. Auditoria transitiva, verificação de segredos, actionlint e snapshot EF sem pendências.
- `MonburanLiveContractTests` do HiMarshall 1/1 com HTTP real, bancos distintos e `integracao-himarshall-feed-internacional` ligada na bancada. Exercitados `token-info`, plano, prontidão, resposta `data`, revogação e reconexão. O contrato com `jobs.read`, `X-Consent-Id` e introspecção permanece separado em #129.

## Histórico do #130 antes da integração

- #123 e #124 integrados em `dev`. #125 e #126 chegaram pela pilha do #123.
- `git merge-tree --write-tree --name-only origin/dev origin/pr-122` em `c750707` reproduz nove conflitos. Quatro em criação, edição, cartão e repositório de vagas. Cinco em token, mapeamento EF, serviço, rotas e snapshot. A tabela IntegrationTokens já existe em dev. Evitar reaplicar a criação e testar migração incremental com histórico de ambos os lados.
- #130 preserva o feed legado sob flag, as verificações de token e prontidão, o direito por plano e a moderação transacional. Não cobre a totalidade da interface e dos coletores de #122. [Plano de reconciliação](../PLANO-EXECUCAO-MONBURAN-HIMARSHALL.md).
- A proteção de dev exige `build-and-test`, `security-scan` e `e2e`. O workflow agora executa o navegador nos PRs para dev e main. A busca de segredos só mostra os nomes de arquivos e falha em erros do Git.
- Validação local de Release em PostgreSQL 16 descartável. Passaram 1.358 testes unitários, 291 de API, 83 de integração e 102 em Chromium, sem falha ou salto. O ajuste posterior de dependências ficou restrito ao projeto Android. Auditoria transitiva dos dez projetos sem alerta conhecido. Actionlint, busca de segredos, testes de scripts e verificação de canais externos passaram.
- `dotnet build Monburan.sln -m:2 --no-restore -c Release` com zero erros e avisos, incluindo o Android. Validação local com SDK 11.0.101 e alvos .NET 10. Sem publicação ou ensaio em aparelho físico.
- O aceite completo de MO-BASE exige cobertura de imagem, matching e candidatura. Sem promoção para produção. Em caso de regressão, desativar a flag e reverter o PR preservando os registros existentes.

## Backlog do programa (DAG `produtos/monburan`)

- [~] **MO-BASE** — vaga por imagem, revisão, matching, candidatura e contrato web/mobile (deps: ADR-ESCOPO). Aceite: baixa confiança ou vaga encerrada bloqueia avanço
- [ ] **MO-MIGRAR** — dry-run de dados e arquivos Recruiva com mapa de IDs e versão (deps: MO-BASE, CONTRATOS; repo `Recruiva`)
- [ ] **HI-MO** — consulta de vagas com vínculo e consentimento revogável (deps: HI-BASE, MO-BASE, CONTRATOS) — compartilhada com HiMarshall
- [ ] **MO-GA** — adapter de extração multimodal por configuração (deps: MO-BASE, GA-MIN)
- [ ] **HI-MO-STATUS** — sincronização mínima de status (deps: HI-MO, CONTRATOS)

## Convenções

- Conventional Commits pt-BR, testes no mesmo commit.
- Recruiva é repo separado — migração cruza os dois.
