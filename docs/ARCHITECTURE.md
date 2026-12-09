# Arquitetura — SAURU Flutter

## Direção
Aplicação Flutter independente, tendo o protótipo React da branch `reference/react-prototype` como referência de produto e experiência. O código React não é dependência desta aplicação.

## Camadas
- **Domain** (`lib/domain`): modelos e conceitos centrais, sem dependência de Flutter.
- **Application** (`lib/application`): serviços e regras de previsão exploratória e planejamento de alocação.
- **Data** (`lib/data`): persistência local SQLite/Drift, importadores CSV, repositórios e fixtures demonstrativas. Fontes reais entram por importadores com mapeamento explícito.
- **Presentation** (`lib/pages`, `lib/widgets`, `lib/presentation`): páginas, componentes visuais, tema e navegação.
- **Composition** (`lib/main.dart`, `lib/app_shell.dart`, `lib/state.dart`): inicialização, composição e estado da aplicação.

## Regras de dependência
A apresentação pode chamar a camada de aplicação. A aplicação depende do domínio e de contratos, não de widgets. A camada de dados implementa os contratos consumidos pela aplicação. Evitar lógica de negócio dentro de widgets e páginas.

## Referência React
Consultar a branch `reference/react-prototype` para conferir:
- estrutura e conteúdo das telas;
- navegação e hierarquia de informação;
- indicadores e visualizações;
- linguagem visual e comportamento dos filtros.

A referência não deve ser tratada como fonte de dados nem como especificação técnica incontestável. Em caso de conflito, prevalecem o escopo e o contrato de dados documentados neste repositório.

## Dados e limitações
O banco local SQLite/Drift é inicializado na abertura do app. O importador CSV de observações já existe, mas os dados atuais das telas continuam sendo fixtures demonstrativas até os arquivos reais serem mapeados e conectados aos repositórios. A previsão é heurística e não equivale a modelo de machine learning validado. A simulação de alocação não modela compatibilidade clínica, transporte, regulação, contratos ou disponibilidade confirmada. Valores desconhecidos devem continuar desconhecidos.
