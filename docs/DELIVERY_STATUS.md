# Matriz de entregas — SAURU

Atualizado em 09/12/2026. Esta matriz separa o que existe no protótipo, o que foi acrescentado nesta branch e o que depende de dados ou validação externa.

| Entrega | Estado | Evidência / limite |
|---|---|---|
| Protótipo web com seis módulos | Implementado | Visão geral, mapa, previsão, município, planejamento e dados |
| Arquitetura React/TypeScript em camadas | Implementado na branch de fundação | Domain, Application, Data, Presentation |
| Fontes públicas documentadas | Implementado nesta branch | SINAN/DATASUS, CNES e IBGE |
| Validação de CSV agregado | Implementado nesta branch | Importador genérico, cabeçalhos documentados, erros por linha e deduplicação |
| Prévia de importação na interface | Implementado nesta branch | Executa no navegador; ainda não persiste nem alimenta os painéis |
| Catálogo oficial dos 295 municípios | Parcial implementado | A tela Dados consulta a API IBGE e carrega a dimensão territorial; filtros/mapas ainda usam apenas seis fixtures |
| Diagnóstico estadual real | Pendente | Seis municípios existentes são fixtures e não representam cobertura estadual |
| Série histórica municipal de dengue | Pendente | Requer extração oficial SINAN/DATASUS e inspeção do layout anual |
| CNES de capacidade instalada | Pendente de ingestão | Fonte oficial localizada; arquivos ainda não foram carregados |
| Capacidade operacional e disponibilidade | Pendente | CNES não informa necessariamente leito operacional/livre; precisa de fonte/validação do gestor |
| Backtesting temporal | Infraestrutura implementada nesta branch | Métricas MAE/RMSE/WAPE/viés; aguarda séries reais |
| Modelo ML treinado e validado | Pendente | Não é correto treinar ou declarar acurácia sem dados históricos reais e protocolo homologado |
| Simulação regional | Protótipo demonstrativo | Não considera regulação, transporte, compatibilidade clínica ou disponibilidade real |
| Região-piloto | Pendente de definição operacional | Não fixar município/região sem concordância da equipe e dados compatíveis |
| Recomendações operacionais | Pendente | Exigem dados verificados e validação humana, clínica, regulatória e logística |

## Próximos insumos necessários

1. Arquivos oficiais agregados/anonimizados do SINAN dengue por município e semana epidemiológica, incluindo ano, data de extração e indicação de preliminar/final.
2. Arquivos CNES de leitos e estabelecimentos com competência identificável.
3. Layout/dicionário de cada arquivo e decisão de quais indicadores entram no MVP.
4. Fonte confirmada de capacidade operacional/disponibilidade ou declaração explícita de que esses campos não serão exibidos.
5. Definição da região-piloto pela equipe do projeto.

## Segurança de interpretação

A aplicação é apoio à análise e planejamento. Não é sistema de regulação de leitos, não realiza triagem clínica e não deve emitir ordem automática de transferência. Ausência de informação é desconhecida, não zero.
