# Banco de dados local — SAURU

## Objetivo

O SAURU passa a usar SQLite com Drift como camada de persistência local. A mesma API de banco atende Android, iOS, desktop e Flutter Web. No navegador, o SQLite é executado via WebAssembly e persistido pelo mecanismo de armazenamento local disponibilizado pelo Drift; no mobile/desktop, o arquivo SQLite fica no diretório de documentos do aplicativo.

O banco local não é o banco central compartilhado entre gestores. Cada instalação/navegador mantém sua própria cópia. Sincronização entre usuários, publicação de dados e atualização remota são etapas separadas.

## Estrutura inicial

- `municipalities`: municípios identificados pelo código IBGE de sete dígitos.
- `dataset_imports`: histórico de arquivos importados, checksum, contagem de linhas, status e relatório de validação.
- `health_observations`: indicadores por município, unidade, período, status e origem.
- `resource_capacity_snapshots`: retratos de capacidade instalada, operacional e disponível, preservando valores desconhecidos como NULL.

O schema está na versão 1. Alterações futuras devem incrementar `schemaVersion` e incluir migração explícita; não apagar o banco do usuário para atualizar o aplicativo.

## Importação CSV

O importador atual é deliberadamente orientado a mapeamento explícito. Quem configura a importação informa o nome exato de cada cabeçalho do arquivo. Assim, o código não presume que os CSVs do DATASUS ou de outra fonte usem determinado nome, unidade ou formato.

A importação:
1. valida cabeçalhos e campos obrigatórios;
2. exige código IBGE com sete dígitos;
3. valida status `observed`, `estimated` ou `simulated`;
4. preserva unidade e período de referência;
5. aceita completude apenas entre 0 e 1;
6. registra linhas rejeitadas e o motivo;
7. grava o lote e os dados em uma transação;
8. usa chave determinística para evitar duplicação de linhas idênticas em reimportações.

O importador implementado nesta etapa cobre observações assistenciais. A tabela de capacidade de recursos já existe, mas seu importador só deve ser criado após definir os cabeçalhos e as regras dos arquivos reais.

## Preparação do projeto

Depois de alterar dependências:

```bash
flutter pub get
dart run build_runner build --delete-conflicting-outputs
bash tooling/prepare_drift_web.sh
flutter analyze
flutter test
flutter build web --release
```

No PowerShell:

```powershell
flutter pub get
dart run build_runner build --delete-conflicting-outputs
.\tooling\prepare_drift_web.ps1
flutter analyze
flutter test
flutter build web --release
```

Os arquivos Web `sqlite3.wasm` e `drift_worker.js` são obtidos da release Drift 2.35.4. O script baixa os assets oficiais para `web/`; eles não são gerados pelo build_runner.

## Limites desta entrega

- A base e o importador estão implementados, mas os CSVs reais ainda não foram fornecidos nem mapeados.
- As telas existentes ainda usam fixtures demonstrativas. Não apresentar seus números como dados oficiais.
- A importação ainda não tem tela de seleção/preview de arquivo.
- Não há sincronização remota nem compartilhamento de banco entre instalações.
- O importador de capacidade de recursos e a validação semântica específica de cada dataset dependem dos arquivos reais.
