# MO-BASE · Homologação de M01 a M07

Bancada de 28/12/2026 sobre a [importação privada integrada no #140](https://github.com/RondineleG/Monburan/pull/140). [Atribuição e limites](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8145131977). A [decisão de produto #127](https://github.com/RondineleG/Monburan/issues/127#issuecomment-8137109893) separa os dois caminhos. Vaga de imagem usa o canal externo aprovado pelo moderador. A candidatura com currículo e histórico exige outra vaga, publicada diretamente pelo anunciante.

| Jornada | Evidência e critério verificado |
|---|---|
| M01 | `MobileClientContractTests`, `CandidateFlowTests` e jornada HTTP. Cadastro, perfil, currículo, upload e edição. Outro candidato recebe 403 ao consultar o currículo privado. |
| M02 | `JobRepositoryPostgresTests` e jornada HTTP. O anunciante publica e encerra. Outra empresa recebe 404. A resposta ao encerramento reflete o estado gravado. A vaga deixa a busca. |
| M03 | `SubmissionVisionTests`, `SubmissionImportApiTests` e `SubmissionImportPostgresTests`. O modelo leu “Orion Azul” apenas nos pixels. O anúncio sem prazo e contato manteve campos incertos, origem e digest. Repetir a extração preservou o rascunho. Sem vaga na versão 0. O moderador preencheu os dados faltantes, confirmou a origem pública e aprovou na interface. A versão 2 trouxe o ID da vaga. Concorrência, reuso de chave, acesso indevido e revisão obsoleta são cobertos separadamente. |
| M04 | `InternalApplicationJourneyTests` e repositório PostgreSQL. Recomendações com perfil incompleto, pontuação e fatores após informar o cargo. A ordem se repetiu. Empates usam o ID antes de limitar o conjunto. |
| M05 | Jornada HTTP e `ApplicationRepositoryPostgresTests`. Criação 201, reenvio 200 com o mesmo ID, quatro envios concorrentes com uma inscrição e currículo original preservado após edição. Transição inválida e nova candidatura após encerramento deram 409, com o histórico intacto. |
| M06 | `NotifyJobAlertsOnJobCreatedUseCaseTests`, testes de moderação e contratos móveis. Regras de alerta e deduplicação, notificações, bloqueio de republicação vencida e exclusão de vagas invisíveis. O instante UTC de vencimento vale mesmo antes da rotina de expiração. |
| M07 | Chromium e Appium com o cliente anterior de `dev`. Busca, detalhe e candidatura. `MobileClientContractTests` exercita os DTOs, conflito com mensagem do servidor, renovação e erro não JSON. Sem mudança de rotas, campos obrigatórios ou versão mínima. |

## Como reproduzir

Use somente dados sintéticos. Reserve bancos PostgreSQL 16 descartáveis distintos para a regressão web, para o app e para as jornadas com flags. Use Kestrel em loopback, seed de desenvolvimento e chaves de proteção e arquivos privados temporários. Configure `E2E_BASE_URL` para a instância correspondente. Os dois testes explícitos recusam hosts fora do loopback.

```powershell
dotnet build Monburan.sln -c Release -warnaserror
dotnet list Monburan.sln package --vulnerable --include-transitive --no-restore
foreach ($suite in 'UnitTests','ApiTests','IntegrationTests') {
    dotnet test "tests/Monburan.$suite" -c Release --no-build --no-restore
    if ($LASTEXITCODE) { throw $suite }
}
dotnet test tests/Monburan.E2ETests -c Release --no-build --filter 'FullyQualifiedName!~SubmissionVisionTests&FullyQualifiedName!~InternalApplicationJourneyTests'
```

1. **Extração**. Habilite `importacao-privada-vagas` e `proveniencia-rascunho-vaga` e configure um provedor padrão com visão, protocolo `OpenAiCompatible`, temperatura zero, JSON, 1.200 tokens de saída e timeout de 250 s. Use apenas no laboratório um servidor llama.cpp local em loopback, com `Ai__AllowPrivateNetworks=true` no processo de teste. Forneça a chave efêmera pela variável indicada no cadastro. Não reutilize credenciais ou anúncios reais. Execute com Chromium e verifique uma resposta do modelo nos logs da instância nova para as duas solicitações.
2. **Candidatura**. Habilite `recomendacao-explicavel`, `snapshot-curriculo-candidatura`, `encerramento-vaga` e `gestao-status-vaga-api`. Publique uma vaga interna e use contas distintas, criadas pelo próprio teste.
3. **Android**. Use APK Debug autocontido x86_64 com WebView depurável, emulador API 34 (1080 × 2400, 420 dpi), Appium com UiAutomator2, ChromeDriver compatível e `adb reverse` da API. Defina `MOBILE_DEVICE`, `ANDROID_SERIAL`, `MOBILE_API_URL` e `MOBILE_APK` para o emulador e o laboratório. A API deve conter uma vaga interna ativa.

```powershell
$env:MO_BASE_VISION='1'
dotnet test tests/Monburan.E2ETests -c Release --no-build --filter FullyQualifiedName~SubmissionVisionTests
$env:MO_BASE_ATS='1'
dotnet test tests/Monburan.E2ETests -c Release --no-build --filter FullyQualifiedName~InternalApplicationJourneyTests
$env:MOBILE_UI='1'
dotnet test tests/Monburan.MobileUiTests -c Release --no-build
```

| Artefato local de visão | SHA-256 |
|---|---|
| Qwen3-VL-2B-Instruct-Q8_0.gguf | `b7802e29f71a9e5b5e3f83f613df898a2204342dcea71a231ea501d481813c39` |
| mmproj-Qwen3-VL-2B-Instruct-Q8_0.gguf | `69066c8f279ec85ff48ab4059f6ebba0d2932ca57667f2bbdac7d9805bca9e7b` |

## Resultados e limites do laboratório

- A inferência de referência consumiu 435 tokens de entrada e 134 de saída em 22,82 s no servidor local. Na repetição com as dependências atualizadas, a aplicação registrou uma única resposta em 32,55 s, com a mesma contagem de tokens. A proteção independe da estimativa de confiança do modelo. A aprovação é sempre humana.
- Na bancada anterior ao ajuste, o toque de navegação se perdeu com teclado e a tela de detalhes não conteve um título sem espaços. O APK corrigido quebra o texto e o Appium confere a largura da página, o destino ativo e o resultado da candidatura sem repetir o envio do formulário.
- O emulador x86_64 com WebView 113 registrou SIGSEGV intermitente na abertura. Uma pilha nativa apontou para `libart.so` e `HardwareRendererObserver.notifyDataAvailable`. A suíte recuperou a WebView ao relançar o app. A espera pela primeira tela acessível antes de anexar o ChromeDriver não eliminou todas as ocorrências. Essa bancada não certifica estabilidade de renderização em aparelhos físicos.
- Os três PRs de atualização entraram na mesma árvore. O build de testes usa o opt-out de instalação auxiliar do FluentAssertions. A suíte de navegador exige o Chromium da versão instalada do Playwright. A repetição usou Playwright 1.66.1 e a revisão 1260 do Chromium. No Android, o teste compara o valor recebido pela WebView antes de enviar os formulários, inclusive no login.

## Confirmação em 360 dp

O [smoke integrado de #144](https://github.com/RondineleG/Monburan/pull/144#issuecomment-8147373720) reproduziu o bloqueio do link após enviar a candidatura. O aviso temporário repetia o estado de sucesso e interceptava o toque. A partir de `83d2439`, o aplicativo preserva a confirmação com `role="status"` e os avisos de erro. Para reproduzir, use 720 × 1280 a 320 dpi e rode o teste abaixo com o APK atualizado. O teste envia uma única candidatura, exige a confirmação sem sobreposição e encontra o título em “Minhas candidaturas”.

```powershell
dotnet test tests/Monburan.MobileUiTests -c Release --no-build --filter FullyQualifiedName~Apply_ToAnOpenJob
```

## Alcance e reversão

O ensaio de uma imagem comprova o fluxo de revisão. Precisão em um acervo representativo, aparelho físico, operação em produção, migração Recruiva, integração HiMarshall e adoção do gateway têm aceites próprios. Esta alteração não introduz migração de esquema. Em regressão, suspenda novas entradas pelas flags do piloto, preserve inscrições, evidências e revisões e reverta o PR na `dev`. Veja [retenção e retomada M03](M03.md). Consulte o SHA integrado, o smoke e a decisão na [fila do programa](https://github.com/RondineleG/Gambs.Plan/issues/10).
