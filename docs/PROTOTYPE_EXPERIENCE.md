# Experiência demonstrativa do SAURU

Esta entrega amplia a experiência do protótipo sem transformá-lo em sistema operacional de regulação ou gestão hospitalar.

## Visão executiva

A página inicial reúne:
- Internações históricas agregadas a partir da base municipal local.
- Cobertura de municípios com registros na série.
- Indicadores hospitalares calculados separadamente a partir das fixtures fictícias.
- Alertas demonstrativos e atalhos para os módulos.
- Comparação descritiva de internações por região de saúde.
- Relatório imprimível pelo navegador.

Os números de internação e de ocupação não são somados nem interpretados como a mesma dimensão. A comparação regional descreve apenas os registros SIH/SUS disponíveis; não é índice de risco, incidência, pressão assistencial ou desempenho.

## Mapa hospitalar

O mapa usa a geometria estadual de Santa Catarina e os marcadores das fixtures locais. Os nomes exibidos correspondem a hospitais reais de Blumenau: Hospital Santa Isabel, Hospital Santo Antônio, Hospital Unimed Blumenau e Hospital Misericórdia. O usuário pode alternar entre leitos clínicos e UTI adulto, filtrar por situação, selecionar hospitais no mapa ou na lista e consultar os indicadores do cenário.

Somente os nomes institucionais são referências reais. A fixture atual contém quatro registros demonstrativos, todos associados a Blumenau; ela não é uma relação estadual de hospitais e não deve ser apresentada como cobertura completa de Santa Catarina. Identificadores internos, coordenadas, região, capacidades, quantidades de leitos e ocupações são fictícios e servem exclusivamente para demonstrar a interface e as regras do protótipo. Os marcadores não representam a localização real dos estabelecimentos, disponibilidade operacional ou rotas rodoviárias. Os indicadores devem ser interpretados como simulação, não como dados oficiais dos hospitais. A cobertura estadual será habilitada somente após importar, deduplicar e validar os estabelecimentos e leitos da base oficial CNES.

## Central de alertas

Os alertas são derivados localmente dos limites já usados pelo protótipo:
- Normal: abaixo de 75%.
- Atenção: de 75% até 85%.
- Crítico: acima de 85%.

A central permite filtrar por gravidade e tipo de leito. Não há notificação em tempo real nem fonte externa de disponibilidade hospitalar.

## Assistente de planejamento

A entrada em linguagem natural usa um parser determinístico local que reconhece, de forma limitada, o tipo de leito e a meta de ocupação. A tela apresenta os sinais identificados e uma classificação de confiança para que a pessoa revise a interpretação antes de abrir o planejador.

Não há modelo de linguagem externo conectado. O parser não interpreta contexto clínico, não identifica compatibilidade de pacientes, não decide origem/destino e não executa transferências. Pedidos vagos são marcados com baixa confiança e exigem revisão.

## Planejamento e cenários

O planejador preserva os modos manual e assistido existentes e acrescenta perfis demonstrativos:
- Cenário-base.
- Pressão regional.
- Capacidade limitada.

Os perfis alteram apenas as ocupações fictícias; os campos continuam editáveis. Permanecem as regras de mesma região de saúde, mesmo tipo de leito, destino Normal antes do recebimento, ocupação final estritamente abaixo de 85%, no máximo três destinos e quantidade transferida limitada à ocupação da origem.

A comparação de cenários, o histórico local das últimas dez simulações, a exportação CSV e a impressão/PDF permanecem disponíveis. O histórico fica no navegador atual e não é sincronizado.

## Previsões e metodologia

A interface explica por que a previsão de sete dias permanece indisponível: a série disponível é mensal e não atende aos requisitos da metodologia diária. A previsão não é fabricada a partir de valores mensais. Quando houver série diária adequada, o protocolo documentado exige janelas comparáveis de anos anteriores e uma janela recente para ajuste de tendência.

## Tour guiado

O tour percorre os módulos e explica o propósito e as limitações de cada área. Ele não altera os dados nem executa ações operacionais.

## Relatório executivo

O botão de relatório usa a impressão do navegador, que permite salvar a página em PDF. Não há serviço de geração de documentos nem armazenamento remoto.

## Limites gerais

- Aplicação demonstrativa; dados, hospitais e ocupações do módulo hospitalar são fictícios.
- A base histórica municipal não equivale à disponibilidade operacional de leitos.
- O protótipo não consulta capacidade em tempo real.
- As regras não contemplam regulação, transporte, compatibilidade clínica, equipe, aceite do destino ou autorização humana.
- Nenhuma sugestão deve ser tratada como ordem de transferência ou decisão assistencial.
