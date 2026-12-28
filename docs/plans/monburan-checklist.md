# Monburan — ledger de execução do programa Gambs

> Retomada multi-agente. Estado vive no git. Protocolo: `Gambs.Plan`
> `PASSAGEM-DE-SESSAO.md` + Issue #10.

## Estado atual

| Campo | Valor |
|---|---|
| Fase atual | MO-129 · produtor de HI-MO. [Atribuição](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8149413414) e [publicação 1.1.6](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8149366633). |
| Último SHA de código | `8ce19ddf2bf3b03fa0971d9835e6601471cf4217` sobre `ef309b720f340aa9244ab5028c0521b8fe780546` |
| Branch | `feat/hi-mo-consentimento` → `dev` |
| Provider | Windows, PostgreSQL 16 e Docker locais · 28/12/2026 UTC |
| Próxima ação | Fixar o merge no teste HTTP de HiMarshall e anexar o smoke dos dois produtos ao [gate #129](https://github.com/RondineleG/Monburan/issues/129). |
| Limites | Ativação desligada. Status de candidatura pertence a HI-MO-STATUS. [M08 aceito em laboratório](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8148809609), sem corte real. |

## MO-129 · [Contrato consentido M09 / H07](../HI-MO.md)

- [x] Preflight 1.1.6 com CONTRATOS, MO-BASE e HI-BASE reconfirmados.
- [x] Vínculo pessoal, serviço distinto por direção, introspecção por leitura, cursor protegido e projeção mínima.
- [x] Upgrade dos históricos dev e legado, restauração de cópia PostgreSQL e isolamento da prontidão.
- A comprovação cruzada e os SHAs integrados ficam no gate #129 e no [checkpoint do programa](https://github.com/RondineleG/Gambs.Plan/issues/10).

## MO-MIGRAR · [Ensaio M08, hashes e restauração](../auditorias/mo-migrar/M08.md)

- [x] **Dependências** · [MO-BASE](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8147597347) e [CONTRATOS](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8098047092) aceitos. Preflight 1.1.5 sem pendências para ambos os repositórios.
- [x] **Origem** · [Recruiva #1](https://github.com/RondineleG/Recruiva/pull/1#issuecomment-8148531982) integrado em main `bda7580cc852495b37f272f4a39743c9af878124`. Exportação PostgreSQL em leitura com autorização por tenant, titular e arquivo. 130 testes aprovados e [checkpoint](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8148532729).
- [x] **T-M08-P** · Dois relatórios idênticos, oito entidades com contagem, hash e ID mapeado. Logo verificado por tamanho e SHA-256. Conferidos IDs, datas, histórico e vínculos no destino isolado. O rollback restaurou dados e arquivos e preservou a sentinela.
- [x] **T-M08-N** · Nove recortes inválidos bloqueados. Sem escrita no banco ou nos uploads durante o dry-run. A falta de permissão impede a exportação. O histórico anterior à candidatura, o arquivo divergente e o relatório obsoleto impedem confirmação.
- [x] **Regressão** · Release com Android e build direto do utilitário em Release sem avisos. 1.544 unitários, 316 de API, 95 de integração e 102 de Chromium. Auditoria NuGet, Actionlint e scripts de CI. O parecer G7 e os resultados no SHA integrado ficam no PR e na Issue #10.

## MO-GA · [Ativação, ensaios e reversão](../MO-GA.md)

- [x] **Dependências e reserva** · [GA-MIN](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8098217453) e MO-BASE aceitos. Preflight 1.1.5 sem gates pendentes. [Checkpoint do gateway](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8147870056).
- [x] **A10** · [Gateway #6](https://github.com/RondineleG/AiGatewayMultiProvider/pull/6#issuecomment-8147869244) em main `0af1e909b5e48b945a234c4f6eb2ef0d59ad1379`. 56 testes e smoke com Qwen3-VL. Perfil dedicado sem fallback e flag `gateway-rascunho-vaga` desligada por padrão no consumidor.
- [x] **M03** · PostgreSQL 16 sem provedor padrão, perfil restrito a admin e uma inferência de 569 tokens para dois pedidos. Imagem sintética, campos incertos e decisão humana obrigatória. Reversão confirmada com Local M03 sem consumo adicional no gateway.
- [x] **Regressão** · Release com Android, 1.539 testes unitários, 316 de API, 94 de integração e 102 E2E web. Duas jornadas reais adicionais, com e sem gateway. Auditoria transitiva de dez projetos, Actionlint e scripts de CI. Sem alteração de esquema ou contrato público. G7 e smoke do merge ficam no PR e na Issue #10.

## MO-BASE · [Matriz, reprodução e reversão](../MO-BASE.md)

- [x] **Smoke de #144** · A dev recebeu os quatro PRs #141 a #144 no SHA `414ad3d`. Passaram 67 testes de API, 38 PostgreSQL, 218 unitários, extração real, matching e ATS. Em 360 dp o filtro remoto passou, mas a notificação de sucesso cobriu o link da candidatura. [Checkpoint](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8147374430).
- [x] **Correção de 360 dp** · A confirmação acessível permanece na página. Removido o aviso duplicado e preservado o tratamento de erros. O APK novo passou no mesmo emulador de 720 × 1280 a 320 dpi, inclusive o toque em “Ver minhas candidaturas” e a conferência da vaga inscrita. Builds Release do app e dos testes e APK Debug sem erros ou avisos. Passaram 20 testes de API e 64 unitários de regressão.
- [x] **G2** · Release com Android sem erros nem avisos. 1.513 unitários, 316 de API, 94 de integração, 102 E2E Chromium, um E2E com modelo real e uma jornada HTTP de candidatura. 24 casos distintos de interface Android aprovados. A primeira rodada completa passou em 22 de 24. A repetição de busca e candidatura no APK corrigido passou em 5 de 5, incluindo os dois cenários interrompidos.
- [x] **Dependências** · Os commits dos PRs #141 (`8cd96bf`), #142 (`e5c8b42`) e #143 (`32c5155`) entram na mesma árvore de homologação, preservando a autoria. A árvore combinada em `417a410` usa as 14 atualizações do grupo NuGet, Microsoft.Bcl.Cryptography e Microsoft.EntityFrameworkCore.Tools 11.0.1. O pacote de testes tentava instalar arquivos em `.agents` e falhava com MSB4086 em cópia sem metadados Git. A opção `FluentAssertionsSkill=false` evita essa escrita.
- [x] **G3 e G4** · O EF confirmou ausência de mudanças pendentes. Sem alteração de contrato público. Cliente anterior validado contra a API. Currículo privado, isolamento de empresas e origem preservados. Dez projetos sem vulnerabilidade NuGet conhecida na auditoria transitiva. Actionlint, testes dos scripts e busca de segredos passaram.
- [x] **G5** · Qwen3-VL-2B local leu dados presentes só na imagem. Uma inferência para duas solicitações. Sem publicação antes da revisão. Em outra vaga, ranking explicável, reenvio idempotente, currículo original, transição inválida e bloqueio após encerramento. O PostgreSQL serializa inscrição e encerramento. A resposta e a revisão usam o estado relido após a atualização.
- [x] **G6** · Health local, flags de laboratório e reversão por PR. **G7**, SHA de merge e smoke ficam no PR e na [Issue #10](https://github.com/RondineleG/Gambs.Plan/issues/10). Sem promoção para produção, migração ou aceite de integração entre produtos.

## Histórico do #140 · Importação privada e decisão humana

- [x] **G2** · `dotnet build Monburan.sln -c Release --no-restore -warnaserror` sem erros ou avisos. Em Release, `dotnet test --no-build --no-restore` por projeto. 1.509 unitários, 316 de API, 89 de integração e 102 E2E Chromium. Total de 2.016, sem falhas ou saltos. A compilação inclui Android. A suíte de interface em aparelho não está nessa contagem.
- [x] **G3** · [Decisão #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-8137109893) e [rotas, campos e limites](../M03.md). A migração PostgreSQL adiciona três tabelas e índices. EF sem mudanças pendentes. O POST de revisão continua aceitando apenas `version` e `decision`.
- [x] **G4** · Acesso por titular, bloqueio de autorrevisão, revogação do papel com token ativo, filtro por grupo, limites de bytes e pixels, validação de tipo e digest. A auditoria NuGet direta e transitiva não encontrou pacotes vulneráveis nos dez projetos avaliados.
- [x] **G5** · `SubmissionImportApiTests` e `SubmissionImportPostgresTests`. Quatro importações e quatro decisões concorrentes preservam o recibo, uma vaga e uma auditoria. Cobertos versão obsoleta, mudança de conteúdo, digest repetido, expiração, limpeza, falha de leitura e retomada. No ensaio adicional com PostgreSQL descartável e Chromium, o remetente recebeu 403 e o moderador leu a imagem sem cache. A aprovação pela página mudou a versão de 0 para 2 e vinculou a vaga. A imagem não foi entregue a anônimo.
- [x] **G6 e G7** · [Entrega #140](https://github.com/RondineleG/Monburan/pull/140). Health local e desativação por flag. [Procedimento de reversão](../M03.md) preserva evidências. Parecer sobre o SHA da entrega no PR e smoke pós-merge na fila. Sem restauração de ambiente real nem promoção para produção.
- [x] A etapa seguinte exercitou o extrator multimodal local, a incerteza e a publicação manual. Ver [matriz](../MO-BASE.md).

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
- A homologação posterior está na matriz MO-BASE. Sem promoção para produção. Em caso de regressão, desativar a flag e reverter o PR preservando os registros existentes.

## Backlog do programa (DAG `produtos/monburan`)

- [x] **MO-BASE** — vaga por imagem, revisão, matching, candidatura e contrato web/mobile (deps: ADR-ESCOPO). Aceite: baixa confiança ou vaga encerrada bloqueia avanço
- [x] **MO-MIGRAR** — dry-run de dados e arquivos Recruiva com mapa de IDs e versão (deps: MO-BASE, CONTRATOS; repo `Recruiva`)
- [ ] **HI-MO** — consulta de vagas com vínculo e consentimento revogável (deps: HI-BASE, MO-BASE, CONTRATOS) — compartilhada com HiMarshall
- [x] **MO-GA** — adapter de extração multimodal por configuração (deps: MO-BASE, GA-MIN)
- [ ] **HI-MO-STATUS** — sincronização mínima de status (deps: HI-MO, CONTRATOS)

## Convenções

- Conventional Commits pt-BR, testes no mesmo commit.
- Recruiva é repo separado — migração cruza os dois.
