# SAURU — Arquitetura do MVP

## Decisão tecnológica
Manter Flutter/Dart nesta etapa. O repositório já contém uma interface Flutter e migrar para React/TypeScript agora duplicaria esforço sem resolver o principal gargalo: a ausência de uma camada de domínio e de dados confiável. A aplicação será preparada para Flutter Web. Uma migração de frontend só deve ser considerada mediante decisão explícita de produto.

## Camadas
- `lib/domain/models/`: modelos de negócio independentes de widgets.
- `lib/application/`: casos de uso e regras de aplicação testáveis.
- `lib/data/`: fixtures e contratos de repositório; futuros adaptadores CSV/API ficam aqui.
- `lib/presentation/`: navegação e elementos de apresentação.
- `lib/pages/` e `lib/widgets/`: telas atuais, em migração incremental.
- `lib/state.dart`: estado de apresentação e fachada dos serviços.
- `lib/data.dart`: barrel temporário de compatibilidade; novos módulos devem importar diretamente suas camadas.

## Fluxo
1. Uma origem de dados entrega registros com fonte, competência, granularidade e qualidade.
2. Repositórios validam e normalizam os registros.
3. Serviços calculam indicadores, projeções e cenários.
4. A interface apresenta resultados e recolhe parâmetros.
5. Toda recomendação permanece sujeita à validação humana e operacional.

## Limites atuais
- Os seis municípios no código são fixtures demonstrativas, não cobertura estadual.
- Não há importação CSV nem integração DATASUS/OpenDataSUS.
- A previsão atual é heurística, não é machine learning, não foi treinada nem validada.
- A simulação usa capacidade e demanda fictícias. Não representa leitos livres confirmados, compatibilidade clínica, regulação ou transporte real.
- Coordenadas usadas na demonstração são aproximadas.
- O índice de pontuação de destinos é uma ordenação heurística, não uma probabilidade de sucesso.

## Próximas decisões
- Definir dicionário de dados a partir dos CSVs oficiais fornecidos.
- Adotar códigos IBGE como chave municipal, nunca nome como identificador.
- Separar capacidade instalada, operacional e disponibilidade em tempo real.
- Registrar unidade, período, fonte, data de extração e completude de cada indicador.
- Validar modelos com divisão temporal e métricas adequadas antes de publicar previsões.
- Implementar otimização com restrições explícitas e dados operacionais verificados.
