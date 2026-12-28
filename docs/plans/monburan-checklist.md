# Monburan — ledger de execução do programa Gambs

> Retomada multi-agente. Estado vive no git. Protocolo: `Gambs.Plan`
> `PASSAGEM-DE-SESSAO.md` + Issue #10.

## Estado atual

| Campo | Valor |
|---|---|
| Fase atual | MO-BASE parcial. [#130 integrado](https://github.com/RondineleG/Monburan/pull/130#issuecomment-8135697361). [Reconciliação #122](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8135701401) validada em bancada. |
| Último SHA de código | `eb18d6826fd4a7642b1263e294bcda3fad33bb07` sobre `d884b608fd7e75910077c55367703256e7506025` |
| Branch | `feat/integracao-himarshall-vagas-int` → `dev` |
| Provider | Bancada local Windows · 28/12/2026 UTC |
| Próxima ação | Conferir o [registro pós-merge](https://github.com/RondineleG/Gambs.Plan/issues/10), reconciliar #133/#134 e validar vigência da busca pública antes do processamento periódico. |
| Bloqueios | GitHub Actions com bloqueio por faturamento. O mantenedor aceita evidências locais nesse caso. #127 (imagem) e #129 (consentimento) continuam pendentes. |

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
