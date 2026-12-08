# SAURU — Inteligência Territorial em Saúde

Aplicação demonstrativa em Flutter, preparada para evolução como aplicação web de apoio à gestão pública de saúde em Santa Catarina.

> **Aviso:** os dados atuais são fictícios. As projeções são heurísticas demonstrativas, não constituem modelo de IA treinado nem previsão validada. As simulações não representam disponibilidade hospitalar ou autorização de transferência.

## Executar localmente
Requer Flutter estável compatível com Dart >=3.3.

```bash
flutter create . --platforms=web
flutter pub get
flutter run -d chrome
```

## Validar
```bash
dart format lib test
flutter analyze
flutter test
flutter build web --release
```

## Organização
- `lib/domain/`: modelos de negócio independentes da interface.
- `lib/application/`: regras de aplicação testáveis.
- `lib/data/`: repositórios e fontes de dados.
- `lib/presentation/`: navegação e apresentação.
- `lib/pages/` e `lib/widgets/`: interface atual.
- `lib/state.dart`: estado de interface e fachada dos serviços.
- `docs/ARCHITECTURE.md`: decisões e evolução arquitetural.
- `docs/MVP_SCOPE.md`: escopo e critérios de dados.

## Situação atual
A interface possui seis municípios fictícios para demonstrar o fluxo. Ainda não há ingestão CSV, integração DATASUS/OpenDataSUS, backend, banco de dados ou modelo de machine learning. Não apresentar números demonstrativos como estatísticas oficiais.
