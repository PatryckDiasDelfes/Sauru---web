# Matriz de entregas — SAURU

Atualizado em 09/12/2026. Esta matriz separa o que existe no protótipo, o que foi acrescentado nesta branch e o que depende de dados ou validação externa.

| Entrega | Estado | Evidência / limite |
|---|---|---|
| Protótipo web com módulos integrados | Implementado | Visão executiva, mapa, previsões, municípios, planejamento, assistente, alertas e dados |
| Arquitetura React/TypeScript em camadas | Implementado na branch de fundação | Domain, Application, Data, Presentation |
| Fontes públicas documentadas | Implementado nesta branch | SINAN/DATASUS, CNES e IBGE |
| Validação de CSV agregado | Implementado nesta branch | Importador genérico, cabeçalhos documentados, erros por linha e deduplicação |
| Prévia de importação na interface | Implementado nesta branch | Executa no navegador; ainda não persiste nem alimenta os painéis |
| Catálogo territorial de 295 municípios | Implementado | Malha municipal local; a série histórica disponível contém registros para 144 municípios no período atual |
| Diagnóstico estadual completo | Parcial / pendente de validação | Há registros para 144/295 municípios; cobertura, linhagem e atualização precisam ser verificadas antes de qualquer interpretação operacional |
| Série histórica municipal de dengue | Pendente | Requer extração oficial SINAN/DATASUS e inspeção do layout anual |
| CNES de capacidade instalada | Pendente de ingestão | Fonte oficial localizada; arquivos ainda não foram carregados |
| Capacidade operacional e disponibilidade | Pendente | CNES não informa necessariamente leito operacional/livre; precisa de fonte/validação do gestor |
| Backtesting temporal | Infraestrutura implementada nesta branch | Métricas MAE/RMSE/WAPE/viés; aguarda séries reais |
| Modelo ML treinado e validado | Pendente | Não é correto treinar ou declarar acurácia sem dados históricos reais e protocolo homologado |
| Simulação regional | Protótipo demonstrativo | Não considera regulação, transporte, compatibilidade clínica ou disponibilidade real |\n| Visão executiva | Implementado nesta branch | Separa indicadores SIH/SUS e ocupação hospitalar fictícia; inclui alertas, mapa e comparação regional descritiva |\n| Mapa hospitalar interativo | Implementado nesta branch | Marcadores fictícios, filtro por tipo de leito e painel de detalhes; não representa CNES real |\n| Central de alertas | Implementado nesta branch | Filtros locais por gravidade e tipo de leito, derivados das fixtures |\n| Assistente em linguagem natural | Protótipo determinístico | Parser local por palavras-chave; sem LLM externo e com revisão humana obrigatória |\n| Perfis de cenários | Implementado nesta branch | Cenário-base, pressão regional e capacidade limitada; valores continuam editáveis |\n| Tour guiado | Implementado nesta branch | Percorre os módulos e apresenta finalidade e limites |\n| Relatório executivo | Implementado nesta branch | Impressão do navegador para salvar em PDF; sem serviço externo |\n| Explicação de previsão | Implementado nesta branch | Expõe requisitos de dados diários e mantém previsão indisponível sem cobertura adequada |
| Visão executiva | Implementado nesta branch | Separa indicadores SIH/SUS e ocupação hospitalar fictícia; inclui alertas, mapa e comparação regional descritiva |\n| Mapa hospitalar interativo | Implementado nesta branch | Marcadores fictícios, filtro por tipo de leito e painel de detalhes; não representa CNES real |\n| Central de alertas | Implementado nesta branch | Filtros locais por gravidade e tipo de leito, derivados das fixtures |\n| Assistente em linguagem natural | Protótipo determinístico | Parser local por palavras-chave; sem LLM externo e com revisão humana obrigatória |\n| Perfis de cenários | Implementado nesta branch | Cenário-base, pressão regional e capacidade limitada; valores continuam editáveis |\n| Tour guiado | Implementado nesta branch | Percorre os módulos e apresenta finalidade e limites |\n| Relatório executivo | Implementado nesta branch | Impressão do navegador para salvar em PDF; sem serviço externo |\n| Explicação de previsão | Implementado nesta branch | Expõe requisitos de dados diários e mantém previsão indisponível sem cobertura adequada |\n| Região-piloto | Pendente de definição operacional | Não fixar município/região sem concordância da equipe e dados compatíveis |
| Recomendações operacionais | Pendente | Exigem dados verificados e validação humana, clínica, regulatória e logística |

## Próximos insumos necessários

1. Arquivos oficiais agregados/anonimizados do SINAN dengue por município e semana epidemiológica, incluindo ano, data de extração e indicação de preliminar/final.
2. Arquivos CNES de leitos e estabelecimentos com competência identificável.
3. Layout/dicionário de cada arquivo e decisão de quais indicadores entram no MVP.
4. Fonte confirmada de capacidade operacional/disponibilidade ou declaração explícita de que esses campos não serão exibidos.
5. Definição da região-piloto pela equipe do projeto.

## Segurança de interpretação

A aplicação é apoio à análise e planejamento. Não é sistema de regulação de leitos, não realiza triagem clínica e não deve emitir ordem automática de transferência. Ausência de informação é desconhecida, não zero.


Detalhes das novas experiências e limites: [docs/PROTOTYPE_EXPERIENCE.md](PROTOTYPE_EXPERIENCE.md).
