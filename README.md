# SAURU — Inteligência Territorial em Saúde (Flutter)

Port do protótipo React/Figma Make para Flutter. O painel usa a base histórica local do Desafio 11.

```bash
flutter create . --platforms=web,android,ios,windows,macos,linux   # gera as pastas de plataforma
flutter pub get
flutter run -d chrome
```

Requer Flutter 3.47 ou posterior e Dart 3.13 ou posterior para o pacote Material UI.

## Estrutura do código

- `lib/app/` gerencia navegação, estado compartilhado e a estrutura do aplicativo.
- `lib/domain/` define os modelos territoriais e os cálculos de previsão e planejamento em Dart.
- `lib/data/` carrega os arquivos locais e converte os dados para os tipos usados pelo aplicativo.
- `lib/presentation/` reúne telas, widgets compartilhados, tema e formatação para exibição.
- `assets/` contém os agregados e a malha usados pelo Flutter. `tool/` contém os scripts de importação e validação.

```sh
dart format --output=none --set-exit-if-changed lib
flutter analyze
```

## Base local do Desafio 11

A tela **Dados e indicadores** lê o asset `assets/desafio11.json` do
aplicativo, com dados agregados do SIH/SUS e do CNES para os 295 municípios
de Santa Catarina. A série de internações cobre julho de 2025 a junho de
2026, por município do hospital. Leitos e equipamentos SUS usam a
competência de junho de 2026. Um traço indica ausência de registro.

Para regenerar o asset, execute `python3 tool/importar_desafio.py "/caminho/desafio.zip"`
com o ZIP remontado. O importador usa as tabelas municipais e agregadas.
A previsão usa a média arredondada das três competências mais recentes por
município do hospital, repetida por 1, 3 ou 6 meses. O erro de referência usa
uma previsão retrospectiva para a última competência, com os três meses
anteriores. Uma série com mês ausente não gera estimativa.

O planejamento combina leitos SUS do CNES, internações e pacientes-dia do
SIH/SUS na competência de referência. O limite por destino é a margem em
leitos-dia, limitada a zero quando negativa, dividida pela permanência média
na origem, arredondada para baixo e limitada às internações da origem.
Os fluxos são históricos, por município de residência e hospital. As distâncias
são em linha reta. A margem é uma aproximação mensal, pois pacientes-dia
são atribuídos ao mês de entrada. O cenário não mede disponibilidade em tempo
real nem compatibilidade de especialidades.

### Base integral e restauração local

A branch versiona o catálogo das 23 fontes e os indicadores usados no painel.
O ZIP integral fica em `data/desafio11.zip` no ambiente local. Ele é ignorado
pelo Git e não é empacotado no aplicativo web. Contém inclusive os registros
individuais de internações e SRAG.

Com os volumes originais na mesma pasta, a base pode ser reproduzida com:

```sh
mkdir -p data
python3 tool/remontar_desafio.py "/caminho/Nova pasta.zip" data/desafio11.zip
python3 tool/base_local.py validar
```

O catálogo informa nome, número de registros, colunas e CRC de cada fonte.
A malha geográfica é contada por feição. Para regenerar o catálogo a partir
de uma nova versão do ZIP, rode `python3 tool/base_local.py catalogar`.

Exporte qualquer tabela preservando os campos originais, ou filtre por igualdade:

```sh
python3 tool/base_local.py exportar populacao.csv --coluna cod_ibge6 --valor 420930
```

A visão geral soma os registros municipais por competência. O mapa usa a
malha do IBGE e colore cada município pelo total de leitos SUS. Os perfis
mostram os mesmos indicadores da visão geral, desagregados pelo código IBGE.
Ausência de registro municipal é exibida como traço, e não como zero.
