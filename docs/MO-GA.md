# MO-GA · Extração assistida de vagas

[Atribuição](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8147874324) · [MO-BASE](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8147597347) · [GA-MIN](https://github.com/RondineleG/Gambs.Plan/issues/10#issuecomment-8098217453) · [Smoke do gateway](https://github.com/RondineleG/AiGatewayMultiProvider/pull/6#issuecomment-8147869244).

## Ativação por grupo

1. Provisione o [perfil de visão do gateway](https://github.com/RondineleG/AiGatewayMultiProvider/blob/0af1e909b5e48b945a234c4f6eb2ef0d59ad1379/docs/MO-GA.md). Use uma aplicação exclusiva com `chat chat.vision`. A credencial do modelo fica no gateway.
2. No servidor Monburan, configure `Ai__JobDraftGateway__BaseUrl` com a URL HTTPS do gateway na porta 443 e caminho `/v1`. Injete `Ai__JobDraftGateway__ApplicationKey` pelo cofre de segredos. A chave de aplicação fica fora do catálogo editável de provedores. Não a inclua no cliente ou nos logs.
3. Mantenha a flag ausente até homologar. Em `/admin/funcionalidades`, crie `gateway-rascunho-vaga` para o grupo autorizado de moderadores. Para a jornada de importação privada, habilite também `importacao-privada-vagas` e `proveniencia-rascunho-vaga` no laboratório.
4. Em `/admin/sugestoes`, confira a origem do rascunho e todos os campos incertos antes de registrar a decisão. Gerar o rascunho preserva a pendência de revisão.

O servidor consulta a flag para a conta atual ao apresentar o botão e antes de gerar um rascunho novo. O modo desligado mantém o provedor padrão. O modo ligado usa exclusivamente `POST /v1/chat/completions` com Bearer, alias `monburan-vision`, temperatura zero, JSON e até 1.200 tokens de saída. O prazo do consumidor é 135 s e o do gateway é 120 s.

Somente as instruções fixas e as imagens seguem para o gateway. A chamada não inclui a referência privada, o nome de arquivo, os identificadores da conta, o currículo ou os dados de candidatura. Imagens podem conter dados pessoais visíveis. Restrinja o uso a material autorizado. O perfil admite de uma a quatro imagens PNG, JPEG ou WebP de até 2 MiB cada e 5 MiB no total. A impressão digital das evidências evita reenviar um rascunho válido e preserva seu provedor original, inclusive após mudança de grupo.

## Reprodução

Use PostgreSQL 16 descartável, Kestrel em loopback, dados sintéticos e Chromium. Siga a [preparação de M03](MO-BASE.md). Apenas no laboratório de desenvolvimento, o servidor aceita HTTP em `127.0.0.1` com `Ai__AllowPrivateNetworks=true`. Mantenha essa exceção desligada fora do laboratório.

```powershell
dotnet build Monburan.sln -c Release -warnaserror
dotnet test tests/Monburan.UnitTests -c Release --no-build --filter 'FullyQualifiedName~JobDraftGatewayTests|FullyQualifiedName~ExtractJobDraftUseCaseTests'
$env:E2E_BASE_URL = 'http://127.0.0.1:5095'
$env:MO_GA_VISION = '1'
dotnet test tests/Monburan.E2ETests -c Release --no-build --filter FullyQualifiedName~SubmissionVisionTests
```

| Ensaio | Resultado em 28/12/2026 UTC |
|---|---|
| Gateway #6 em main, SQLite isolado e llama.cpp com Qwen3-VL-2B-Instruct Q8_0 | HTTP 403 para operador sem escopo e 200 para o consumidor com perfil de visão. |
| Monburan sem provedor padrão e flag apenas para admin | O Chromium gerou o anúncio incompleto, enviou a imagem e recuperou “Orion Azul” só dos pixels. Duas solicitações produziram uma inferência de 435 tokens de entrada e 134 de saída. A tela exibiu o provedor e os campos a revisar. |
| Moderação | Antes da confirmação, versão 0 sem vaga publicada e com revisão pendente. Depois da decisão humana, versão 2 aprovada com identificador da vaga. |
| Reversão em banco novo | Com a flag ausente, o provedor direto Local M03 processou a mesma imagem. Nenhum registro adicional de uso no gateway. |
| Erros | Fixtures cobrem limites, configuração inválida, bloqueio por grupo, cancelamento, 403, 429, 502 e resposta incompatível. Nenhum reenvio automático ao padrão após falha do perfil selecionado. |

## Reversão e limites

Se a configuração estiver incompleta ou a inferência falhar, use o preenchimento manual. Para voltar ao caminho anterior, retire os grupos da flag e confira o provedor padrão autorizado. Para operar somente com revisão manual, desative também o padrão. Recarregue a tela. Para repetir o ensaio direto, use outro banco, configure o provedor conforme M03 e execute o mesmo teste com `MO_BASE_VISION=1` e `MO_GA_VISION=0`. Confira o contador de uso antes e depois. Desabilite o perfil e revogue as chaves de laboratório ao encerrar.

Sem alteração de esquema ou de API pública. O escopo é M03. Matching, candidaturas, migração de dados e integração com HiMarshall permanecem independentes. A homologação local não autoriza ativação em produção.
