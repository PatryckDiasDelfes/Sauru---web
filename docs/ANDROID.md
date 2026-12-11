# Distribuição Android do SAURU

Esta branch prepara exclusivamente a distribuição Android. A aplicação continua
sendo Flutter; o workflow gera a estrutura nativa Android durante a compilação,
sem criar ou alterar projetos iOS.

## O que o workflow entrega

O workflow `.github/workflows/android-build.yml` executa:

1. Flutter `pub get`.
2. `flutter analyze`.
3. `flutter test`.
4. Geração da plataforma Android com `tooling/android/prepare-android.sh`.
5. Build de APK release.
6. Geração de SHA-256 e publicação do APK como artefato do GitHub Actions.

Quando a variável da API estiver configurada, o artefato fica disponível por
30 dias na execução do workflow. Sem essa variável, o pipeline executa os testes
e a compilação de validação usando um endereço reservado inválido, mas não
publica o APK. Isso evita entregar um instalador que não consegue acessar a API.
O artefato de CI não é uma release pública permanente.

## Configurar a URL da API

Aplicativos Android não podem usar a URL relativa `/api`. Eles precisam de uma
URL HTTPS absoluta e acessível pelo aparelho.

Para liberar o download do APK funcional, abra **Settings → Secrets and
variables → Actions → Variables** e crie a variável:

- Nome: `SAURU_API_BASE_URL`
- Valor: URL pública da API, incluindo o prefixo `/api`, por exemplo
  `https://api.seudominio.com/api`.

Não utilize `localhost`, `127.0.0.1` ou um endereço privado da rede local
para um APK que será instalado em outros aparelhos. O domínio precisa ter TLS
válido e a API precisa estar acessível externamente.

Também é possível executar o workflow manualmente e informar
`api_base_url` na tela **Actions → SAURU Android → Run workflow**.

## Gerar e baixar o APK

1. Abra a aba **Actions** do repositório.
2. Selecione **SAURU Android**.
3. Execute **Run workflow** ou envie alterações para esta branch.
4. Aguarde os passos de análise, testes e compilação.
5. Abra a execução concluída.
6. Na seção **Artifacts**, baixe `SAURU-Android-APK-<commit>`.

O APK pode ser instalado por sideload em dispositivos Android, habilitando a
permissão de instalação para a origem utilizada. O checksum SHA-256 está no
mesmo artefato.

## Assinatura e publicação na Google Play

O APK produzido pelo template Flutter sem uma chave de upload própria utiliza
a configuração de assinatura de debug do template para permitir testes e
instalação interna. Ele **não deve ser publicado na Google Play**.

Antes de uma publicação ou distribuição de produção, crie uma chave de upload
Android e configure o Gradle para usar essa chave por meio de GitHub Secrets.
A chave privada e suas senhas nunca devem ser commitadas no repositório.

A publicação na Google Play normalmente utiliza um Android App Bundle (AAB),
que será adicionado quando a assinatura de release estiver configurada.

## Identificador do aplicativo

A geração inicial usa a organização `br.com.sauru` e o projeto Flutter
`sauru`, resultando no identificador Android padrão
`br.com.sauru.sauru`. Confirme que esse identificador pertence ao SAURU e
não está sendo utilizado por outro aplicativo antes de qualquer publicação.
Depois de publicado, evite alterá-lo.

## Limitações conhecidas

- A estrutura `android/` é gerada no runner durante o workflow; ela não é
  commitada nesta etapa. O script é a fonte reproduzível dessa geração.
- O APK só terá comunicação funcional se a URL HTTPS informada apontar para
  uma API real, compatível com os endpoints consumidos pelo aplicativo.
- A conclusão do build não substitui o teste de instalação e operação em um
  aparelho Android físico.
- O workflow não publica automaticamente na Google Play.
