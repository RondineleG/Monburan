# HI-MO-STATUS — avaliação de sincronização de status

Data UTC: 2026-11-26

## Decisão

`N/A` para produtor/consumidor de `ApplicationStatusChanged.v1` nesta fatia.

## Fundamento

A consulta consentida implementada em HI-MO cobre a jornada autorizada: HiMarshall recebe somente campos públicos mínimos da vaga e encaminha a candidatura ao Monburan pelo link de destino. Nenhuma funcionalidade autorizada do HiMarshall consome hoje o status da candidatura.

Emitir eventos agora criaria dados e acoplamento sem consumidor legítimo. Também faltaria uma decisão explícita de vínculo entre o consentimento local do HiMarshall e a candidatura do Monburan; o token `mbi_` autentica o titular, mas não foi concebido como identificador de consentimento transversal.

## Verificação operacional

- `GET /api/v1/integrations/jobs` respondeu 200 no ensaio local somente com `id`, `title`, `company`, `location` e `applyUrl`.
- O titular revogável/inativo é bloqueado antes da consulta.
- Nenhum evento `ApplicationStatusChanged` foi emitido e nenhuma projeção derivada existe para limpar.

### Revalidação de 29/12/2026

| Produto | Revisão publicada | Evidência Release |
| --- | --- | --- |
| Monburan | `dev@e09f15cec23198904b44221faa861abd6eff3539` | `ConsentedJobsTests`, 6 aprovados, zero falhas e zero ignorados |
| HiMarshall | `main@573331d026e6e5672b8214e68cd81ab33dcb27a7` | `MonburanIntegrationsApiTests`, 11 aprovados, zero falhas e zero ignorados |

Os casos verificaram os campos públicos do feed e o efeito da revogação, além de recusar a leitura ou importação por outro titular. O status interno do Monburan continua destinado à sua própria jornada de candidaturas. A integração HI-MO termina no encaminhamento pelo `applyUrl`. O recorte `HI-MO-STATUS` avalia somente a projeção do evento entre os produtos, conforme o [DAG v1.1.6](https://github.com/RondineleG/Gambs.Plan/blob/681ebbe5b3ff692e0eabbbacd06b80f04264d3f8/docs/programa-integrado/DAG.json).

```powershell
dotnet test tests/Monburan.ApiTests -c Release --filter 'FullyQualifiedName~ConsentedJobsTests'
dotnet test test/HiMarshall.Api.Tests -c Release --filter 'FullyQualifiedName~MonburanIntegrationsApiTests'
```

## Rollback

Não aplicável por ausência de produtor/consumidor. Se a fatia for autorizada futuramente, o rollback será parar o consumidor e limpar apenas dados derivados conforme retenção.

## Reabertura

Reabrir somente com requisito explícito de acompanhamento de candidatura na jornada. A implementação deve incluir consentId transversal, escopo `applications.status.read`, dedup, rejeição de versão fora de ordem e revogação terminal antes de qualquer projeção.
