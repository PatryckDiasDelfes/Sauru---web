# SAURU — Inteligência Territorial em Saúde (Flutter)

Port do protótipo React/Figma Make para Flutter. As telas originais são demonstrativas. A tela Dados e indicadores usa a base histórica local do Desafio 11.

```bash
flutter create . --platforms=web,android,ios,windows,macos,linux   # gera as pastas de plataforma
flutter pub get
flutter run -d chrome
```

Estrutura:
- `lib/data.dart` — municípios, listas e helpers
- `lib/state.dart` — `AppState` (ChangeNotifier) + `AppScope` (InheritedNotifier)
- `lib/app_shell.dart` — sidebar (fixa ≥1000px, drawer no mobile) e header
- `lib/widgets/charts.dart` — sparkline, gráficos e mapa via `CustomPainter` (com parser dos paths SVG originais)
- `lib/widgets/common.dart` — painéis, dropdowns, grade responsiva etc.
- `lib/pages/` — as 6 telas

## Base local do Desafio 11

A tela **Dados e indicadores** lê o asset `assets/desafio11.json` do
aplicativo, com dados agregados do SIH/SUS e do CNES para os 295 municípios
de Santa Catarina. A série de internações cobre julho de 2025 a junho de
2026, por município do hospital. Leitos e equipamentos SUS usam a
competência de junho de 2026. Um traço indica ausência de registro.

Para regenerar o asset, execute `python3 tool/importar_desafio.py "/caminho/desafio.zip"`
com o ZIP remontado. O importador usa as tabelas municipais e agregadas.
As telas de cenário e previsão continuam demonstrativas.
