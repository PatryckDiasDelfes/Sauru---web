# Validação de previsões — SAURU

## Estado atual

O forecast existente no dashboard é uma heurística demonstrativa baseada na tendência dos fixtures. Não é machine learning, não está calibrado e não deve orientar decisões operacionais.

Foi adicionada uma infraestrutura de backtesting temporal expanding-window para avaliar previsões de um passo à frente. Ela calcula MAE, RMSE, WAPE e viés e inclui uma baseline de média móvel. O serviço avalia previsores; não treina um modelo nem cria uma alegação de acurácia.

## Protocolo obrigatório antes de produção

1. Obter série municipal de dengue por semana epidemiológica, com data de extração, versão/preliminaridade e código IBGE.
2. Validar semanas ausentes, revisões, duplicatas, mudanças de definição e municípios sem notificação.
3. Preservar a ordem temporal; não embaralhar observações.
4. Separar treino, validação e teste por tempo. O teste final deve ser posterior ao período usado na escolha do modelo.
5. Comparar qualquer candidato com pelo menos uma baseline simples (média móvel e/ou sazonal ingênua quando houver histórico anual suficiente).
6. Reportar MAE, RMSE, WAPE, viés, tamanho da amostra e desempenho por município/horizonte. WAPE não é definido quando a soma dos valores reais é zero.
7. Fazer análise de resíduos e intervalos de previsão; não usar faixas arbitrárias de sensibilidade como intervalos de confiança.
8. Registrar versão do dataset, código, parâmetros, janela de treino, janela de teste e data de execução.
9. Homologar com vigilância epidemiológica e gestores antes de exibir alertas operacionais.

## Critérios de não promoção

Não promover o modelo se não superar a baseline no teste temporal, se houver vazamento de informação futura, se a série não for comparável, ou se a qualidade/cobertura dos dados for insuficiente. Os limiares de erro aceitáveis devem ser definidos com a área técnica responsável; não há um número universal adequado a todos os municípios e horizontes.

## Limitação que permanece

Ainda não foram entregues arquivos oficiais SINAN/DATASUS de dengue com série histórica municipal e semanas epidemiológicas. Portanto, nenhum modelo foi treinado ou validado com dados reais nesta entrega.
