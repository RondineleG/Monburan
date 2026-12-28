# Monburan — ledger de execução do programa Gambs

> Retomada multi-agente. Estado vive no git. Protocolo: `Gambs.Plan`
> `PASSAGEM-DE-SESSAO.md` + Issue #10.

## Estado atual

| Campo | Valor |
|---|---|
| Fase atual | MO-BASE em validação no [PR #130](https://github.com/RondineleG/Monburan/pull/130). [Atribuição](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8135248417) |
| Último SHA de código e CI | `448159690ce5483a3e22c5cc48a3a09d86958018` sobre `d7a2e739b7ae2424192336923ae26b97f56c111f` |
| Branch | `docs/plano-execucao-monburan` → `dev` |
| Provider | Bancada local Windows · 28/12/2026 UTC |
| Autor | `RondineleG <rondineleg@outlook.com>` |
| Flags | Habilitar funcionalidade nova em `/admin/funcionalidades` somente para o grupo autorizado. |
| Próxima ação | Reexecutar os três checks de dev quando o GitHub liberar a conta. Conferir o SHA, integrar o #130 e repetir o smoke. Preservar o trabalho exclusivo do #122 antes de encerrar o original. |
| Bloqueios | [Actions sem etapas por faturamento](https://github.com/RondineleG/Monburan/actions/runs/52016900554/job/160831949395). #122 tem conflitos de código e esquema. #127 e #129 ainda pendentes. |

## Reconciliação de 28/12/2026 UTC

- #123 e #124 integrados em `dev`. #125 e #126 chegaram pela pilha do #123.
- `git merge-tree --write-tree --name-only origin/dev origin/pr-122` em `c750707` reproduz nove conflitos. Quatro em criação, edição, cartão e repositório de vagas. Cinco em token, mapeamento EF, serviço, rotas e snapshot. A tabela IntegrationTokens já existe em dev. Evitar reaplicar a criação e testar migração incremental com histórico de ambos os lados.
- #130 preserva o feed legado sob flag, as verificações de token e prontidão, o direito por plano e a moderação transacional. Não cobre a totalidade da interface e dos coletores de #122. [Plano de reconciliação](../PLANO-EXECUCAO-MONBURAN-HIMARSHALL.md).
- A proteção de dev exige `build-and-test`, `security-scan` e `e2e`. O workflow agora executa o navegador nos PRs para dev e main. A busca de segredos só mostra os nomes de arquivos e falha em erros do Git.
- Validação local de Release em PostgreSQL 16 descartável. Passaram 1.358 testes unitários, 291 de API, 83 de integração e 102 em Chromium, sem falha ou salto. O ajuste posterior de dependências ficou restrito ao projeto Android. Auditoria transitiva dos dez projetos sem alerta conhecido. Actionlint, busca de segredos, testes de scripts e verificação de canais externos passaram.
- `dotnet build Monburan.sln -m:2 --no-restore -c Release` com zero erros e avisos, incluindo o Android. Validação local com SDK 11.0.101 e alvos .NET 10. Sem publicação ou ensaio em aparelho físico.
- A confirmação do merge, o smoke no integrado e o aceite de MO-BASE dependem dos checks da branch e da cobertura de imagem, matching e candidatura. Sem promoção para produção. Em caso de regressão, desativar a flag e reverter o PR preservando os registros existentes.

## Backlog do programa (DAG `produtos/monburan`)

- [~] **MO-BASE** — vaga por imagem, revisão, matching, candidatura e contrato web/mobile (deps: ADR-ESCOPO). Aceite: baixa confiança ou vaga encerrada bloqueia avanço
- [ ] **MO-MIGRAR** — dry-run de dados e arquivos Recruiva com mapa de IDs e versão (deps: MO-BASE, CONTRATOS; repo `Recruiva`)
- [ ] **HI-MO** — consulta de vagas com vínculo e consentimento revogável (deps: HI-BASE, MO-BASE, CONTRATOS) — compartilhada com HiMarshall
- [ ] **MO-GA** — adapter de extração multimodal por configuração (deps: MO-BASE, GA-MIN)
- [ ] **HI-MO-STATUS** — sincronização mínima de status (deps: HI-MO, CONTRATOS)

## Convenções

- Conventional Commits pt-BR, testes no mesmo commit.
- Recruiva é repo separado — migração cruza os dois.
