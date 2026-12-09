# SAURU — Flutter

Implementação Flutter do SAURU — Inteligência Territorial em Saúde.

> A aplicação React está preservada na branch `reference/react-prototype` e funciona como referência visual e funcional. Esta branch contém a implementação Flutter independente.

## Stack
- Flutter / Dart
- Material 3
- Flutter Web como primeiro alvo de execução
- Testes com `flutter test`

## Executar
```bash
flutter pub get
flutter run -d chrome
```

## Validar
```bash
flutter analyze
flutter test
flutter build web --release
```

## Estado atual
Esta branch parte do protótipo Flutter já existente e o promove para a raiz do repositório. Os dados exibidos são demonstrativos; não há ingestão de CSVs reais, integração ativa com DATASUS/OpenDataSUS ou modelo preditivo validado. Não interprete os cenários como recomendação clínica ou decisão operacional.

## Referências
- Protótipo React: [reference/react-prototype](https://github.com/PatryckDiasDelfes/Sauru---web/tree/reference/react-prototype)
- Escopo: [docs/MVP_SCOPE.md](docs/MVP_SCOPE.md)
- Contrato de dados: [docs/DATA_CONTRACT.md](docs/DATA_CONTRACT.md)
- Arquitetura Flutter: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
