# Monburan — ledger de execução do programa Gambs

> Retomada multi-agente. Estado vive no git. Protocolo: `Gambs.Plan`
> `PASSAGEM-DE-SESSAO.md` + Issue #10.

## Estado atual

| Campo | Valor |
|---|---|
| Fase atual | **Reconciliação de PRs empilhados** → MO-BASE |
| Último SHA | clone `main` 26/12 — conferir HEAD real |
| Branch | trabalho a partir de **`dev`** (nunca `main`); PRs sempre com base `dev` |
| Autor commits | `RondineleG <rondineleg@outlook.com>` — configurar no repo, nunca global |
| Feature flags | funcionalidade nova entra atrás de flag (`/admin/funcionalidades`) — regra permanente do AGENTS.md |
| Próxima ação | Reconciliar #122–#126 (sobreposição/empilhamento) e investigar CI sem build (jobs remotos com 0 etapas) |
| Bloqueios | CI remoto sem build/test; branches empilhadas |
| PRs abertos | #122, #123 (base de #125/#126), #124, #125, #126 |

## Backlog do programa (DAG `produtos/monburan`)

- [ ] **MO-BASE** — vaga por imagem, revisão, matching, candidatura e contrato web/mobile (deps: ADR-ESCOPO). Aceite: baixa confiança ou vaga encerrada bloqueia avanço
- [ ] **MO-MIGRAR** — dry-run de dados e arquivos Recruiva com mapa de IDs e versão (deps: MO-BASE, CONTRATOS; repo `Recruiva`)
- [ ] **HI-MO** — consulta de vagas com vínculo e consentimento revogável (deps: HI-BASE, MO-BASE, CONTRATOS) — compartilhada com HiMarshall
- [ ] **MO-GA** — adapter de extração multimodal por configuração (deps: MO-BASE, GA-MIN)
- [ ] **HI-MO-STATUS** — sincronização mínima de status (deps: HI-MO, CONTRATOS)

## Convenções

- Conventional Commits pt-BR, testes no mesmo commit.
- Recruiva é repo separado — migração cruza os dois.
