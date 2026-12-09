# Regras de negócio — rede hospitalar SAURU

Este documento especifica as regras RN-01 a RN-08 implementadas em \`src/application/healthNetwork/healthNetworkRules.ts\`.

## RN-01 — Identificação e vínculo territorial
Hospital é identificado por CNES com sete dígitos; município, pelo código IBGE de sete dígitos. O cadastro exige vínculo explícito a uma região de saúde e coordenadas geográficas válidas.

## RN-02 — Recursos do MVP
A capacidade considerada é exclusivamente a quantidade de leitos cadastrados no CNES, separada em \`clinical\` e \`adult_icu\`. Equipamentos, profissionais e outros recursos não entram no cálculo de capacidade.

## RN-03 e RN-04 — Ocupação e status
A ocupação usa leitos ocupados divididos por leitos totais do mesmo tipo. Dados atuais inválidos (ocupados acima do total ou total igual a zero) são rejeitados. Limites:
- Normal: abaixo de 75%.
- Atenção: de 75% até 85%, inclusive.
- Crítico: acima de 85%.

## RN-05 — Previsão municipal de sete dias
A função recebe os sete valores diários do mesmo período de pelo menos dois anos anteriores e calcula a média dos totais desses períodos. O ajuste de tendência é a razão entre internações dos últimos 28 dias e dos 28 dias imediatamente anteriores. O resultado contém total esperado, janela prevista e data/hora do cálculo.

A previsão não é publicada se houver menos de dois anos comparáveis ou se a tendência não puder ser calculada (por exemplo, período anterior igual a zero com período recente positivo). Esta fórmula é uma operacionalização explícita da regra e deve ser homologada com a área técnica antes de uso assistencial.

## RN-06 — Alertas hospitalares
Um hospital entra na lista de alertas quando sua ocupação atual ou uma projeção hospitalar fornecida para o mesmo tipo de leito superar 85%. Os alertas são ordenados pela maior pressão percentual. A previsão municipal RN-05 não é convertida automaticamente em ocupação hospitalar: essa conversão exige uma metodologia validada de distribuição das internações entre hospitais e duração média de permanência.

## RN-07 e RN-08 — Destinos sugeridos
São considerados somente hospitais distintos do hospital em alerta, na mesma região de saúde, com o mesmo tipo de leito e status atual Normal. A quantidade recebida é somada aos leitos ocupados; o destino só é aceito se a ocupação resultante ficar estritamente abaixo de 85%. Os resultados são ordenados por distância geográfica em linha reta e limitados a três.

A sugestão é apoio à análise, não ordem de transferência. Compatibilidade clínica, regulação, disponibilidade operacional, equipe, transporte e aceite do hospital continuam exigindo confirmação externa e validação humana.

## Dados necessários para ativar os painéis com informação real
- Cadastro CNES por estabelecimento, município IBGE e coordenadas.
- De/para oficial de municípios para regiões de saúde.
- Leitos CNES por hospital e tipo, com competência e data de extração.
- Ocupação observada por hospital e tipo de leito, com fonte, competência e horário de atualização.
- Série diária municipal SIH/SUS com ao menos dois anos comparáveis e atualização documentada.
- Metodologia validada para converter previsão municipal em projeção de ocupação hospitalar por tipo de leito.

Enquanto esses dados não estiverem integrados, as funções permanecem prontas para receber dados válidos, mas não devem ser alimentadas com os fixtures demonstrativos do dashboard para produzir alertas ou destinos apresentados como reais.
