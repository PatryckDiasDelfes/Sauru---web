# SAURU — Inteligência Territorial em Saúde (Flutter)

Port do protótipo React/Figma Make para Flutter. Todos os dados são fictícios.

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
