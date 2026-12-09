# Fontes oficiais e pipeline de dados — SAURU

Atualizado em 09/12/2026. O MVP prioriza dengue e indicadores municipais de capacidade. As fontes abaixo são catálogos oficiais ou documentação institucional; a importação deve registrar sempre a data de extração e a competência original.

## Fontes e uso

| Domínio | Fonte | Conteúdo | Uso no SAURU | Limite conhecido |
|---|---|---|---|---|
| Epidemiologia | SINAN / DATASUS | Notificações de dengue e outros agravos, em microdados anonimizados | Série municipal por semana epidemiológica ou competência | Dados preliminares podem ser revisados; respeitar o menor nível de desagregação publicado e não tentar reidentificação |
| Capacidade instalada | CNES — Relação dos Leitos Cadastrados | Tipo de leito, quantidade cadastrada e quantidade SUS | Estrutura instalada por estabelecimento/município | Cadastro não comprova leito operacional, livre ou disponível |
| Rede de serviços | CNES — Hospitais e Leitos | Estabelecimentos, leitos e contatos institucionais | Contexto territorial e inventário de serviços | Informações dependem do envio/atualização dos gestores locais |
| Geografia | IBGE — Localidades | Código e nome oficial dos municípios | Dimensão municipal e validação dos códigos | Usar código IBGE de 7 dígitos; não usar nome como chave |

## Endereços oficiais

- SINAN / agravos de notificação: https://www.gov.br/saude/pt-br/acesso-a-informacao/sic/dados-em-transparencia-ativa/svsa/agravos-de-notificacoes/agravos-de-notificacoes
- Portal de Dados Abertos do SUS — CNES Leitos: https://dadosabertos.saude.gov.br/dataset/cnes_leitos_cadastrados
- Recurso CSV CNES Leitos 2026: https://s3.sa-east-1.amazonaws.com/ckan.saude.gov.br/saes/drac/CNES_Leito/csv/cnes_leitos_cadastrados_2026_csv.zip
- Portal de Dados Abertos do SUS — Hospitais e Leitos: https://dadosabertos.saude.gov.br/dataset/hospitais-e-leitos
- IBGE — códigos municipais: https://www.ibge.gov.br/explica/codigos-dos-municipios.php
- API IBGE — municípios de Santa Catarina: https://servicodados.ibge.gov.br/api/v1/localidades/estados/42/municipios

## Contrato mínimo de importação CSV

A dimensão territorial é consultada em `https://servicodados.ibge.gov.br/api/v1/localidades/estados/42/municipios`, filtrando códigos da UF 42 e deduplicando pelo código IBGE. A lista oficial ainda não alimenta os indicadores ou os mapas do dashboard.

A primeira versão do importador web aceita CSV agregado com cabeçalhos equivalentes a:

- `codigo_ibge`: código IBGE de 7 dígitos (obrigatório).
- `indicador`: nome do indicador/agravo (obrigatório).
- `valor`: número não negativo (obrigatório; aceita decimal brasileiro).
- `competencia`: competência, data ou semana epidemiológica (obrigatório).
- `unidade`: unidade de medida (opcional; padrão `registros`).
- `fonte`: fonte declarada (opcional).
- `dataset`: conjunto de dados (opcional).

O importador:
1. identifica vírgula, ponto e vírgula ou tabulação;
2. trata aspas, delimitadores dentro de campos e aspas escapadas;
3. valida o código IBGE, valor e competência;
4. rejeita duplicatas por município + indicador + período;
5. mantém proveniência por arquivo, fonte, dataset, data de extração e competência;
6. apresenta erros por linha sem descartar silenciosamente os registros rejeitados.

## Regras de governança

- Nunca tratar ausência de dado como zero.
- Nunca converter leitos cadastrados/instalados em leitos operacionais ou disponíveis.
- Não agregar semanas epidemiológicas diferentes como se fossem a mesma competência.
- Preservar o ano e a semana epidemiológica de origem; validar regras de virada do ano.
- Separar dados observados, estimados e simulados.
- Não carregar dados pessoais ou tentar reidentificar pessoas. Usar apenas bases públicas agregadas/anonimizadas.
- Toda recomendação de redistribuição é apoio à decisão e exige validação humana, clínica, regulatória e logística.

## Próxima etapa de dados

Os arquivos oficiais devem ser baixados e inspecionados antes de configurar mapeamentos específicos de colunas do SINAN/CNES. O importador genérico não declara compatibilidade automática com todos os layouts anuais desses sistemas. O carregamento dos dados validados para os painéis e para o modelo preditivo permanece condicionado a esses arquivos e à homologação do mapeamento.
