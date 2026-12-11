# SAURU — Inteligência Territorial em Saúde

Painel em Flutter com API ASP.NET Core e banco PostgreSQL.

## Instalação e primeira execução

No Windows, execute na raiz do SAURU.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\setup.ps1
```

O setup prepara o WSL 2 e instala o Docker Desktop quando necessário. Em uma
primeira instalação, o Windows pode solicitar permissão administrativa ou uma
reinicialização. Conclua a configuração inicial do Docker Desktop se ela
aparecer. Após reiniciar, execute o mesmo comando.

O Docker Compose baixa as imagens e instala as dependências de Flutter, .NET
e PostgreSQL. O primeiro build precisa de acesso à internet. A execução padrão
sobe a demonstração com dados sintéticos em um projeto e volume próprios,
confere a carga pela API e imprime o endereço do painel.

Use o login `gestor.regional` e a senha `Sauru@2026` na demonstração.
[Abrir a demonstração](http://127.0.0.1:18080)

Para usar as configurações e os dados locais ou rodar as suítes de testes,
execute o modo correspondente.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\setup.ps1 -Mode Local
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\setup.ps1 -Mode Test
```

O modo `Test` executa as suítes da API e do Flutter em contêineres. Os testes
da API usam um PostgreSQL temporário, sem portas publicadas no host.

## Executar diretamente com Docker Compose

Com o Docker Desktop ou Docker Engine ativo para contêineres Linux e o Docker
Compose instalado, execute na raiz do repositório.

```bash
docker compose up --build -d --wait
docker compose ps
```

Use o login local `gestor.regional` e a senha `Sauru@2026`, ou os valores de
`MANAGER_LOGIN` e `MANAGER_PASSWORD` definidos no seu `.env`.
[Abrir o painel](http://127.0.0.1:8080)

O endpoint de saúde verifica a API e o banco pelo proxy do frontend.
O PostgreSQL e a API também ficam acessíveis no próprio host pelas portas
`5441` e `5080`, respectivamente.
[Consultar a saúde da stack](http://127.0.0.1:8080/api/health)

### Configuração local

Para personalizar portas, credenciais ou o provedor do agente, copie
`.env.example` para `.env` antes de subir o Compose. No PowerShell, use
`Copy-Item .env.example .env`. Os valores do exemplo são para desenvolvimento
local. A chave do provedor LLM é opcional. Sem ela, o agente usa o modo
determinístico.

O banco fica no volume `sauru-data` do projeto. Para um volume existente,
use a senha configurada no PostgreSQL ou altere-a no banco antes de mudar
`POSTGRES_PASSWORD`.

### Carregar dados SUS

A primeira subida cria o esquema e a conta inicial. Com o diretório de
dados vazio, `/api/health` informa `data_loaded: false` e os painéis
históricos ficam sem os dados importados.

Para carregar o histórico, coloque o kit completo de CSVs em `DADOS/dados/`
ou defina `SAURU_DATA_PATH` no `.env` com o caminho de um diretório
existente. A API importa o kit na próxima inicialização. Depois de copiar
os arquivos para um diretório já montado, execute `docker compose restart api`.
Se mudar `SAURU_DATA_PATH`, execute `docker compose up -d --wait` para aplicar
a nova configuração. Defina `SAURU_AUTO_INGEST=false` para desativar a carga
automática.

A carga exige o kit completo e verifica a presença e o cabeçalho de cada CSV.
Use CSV UTF-8 separado por vírgulas, com as colunas na ordem esperada pelo importador.
A importação confirma as tabelas e os registros de carga em uma única transação.

Um `manifest.json` opcional ao lado dos CSVs declara a origem por arquivo.

```json
{
  "datasets": {
    "municipios.csv": {
      "kind": "synthetic",
      "source": "Cenário sintético SAURU",
      "period": "2026-06",
      "expected_records": 2
    }
  }
}
```

Use `kind: official` com a referência da publicação em `source` ou `kind: synthetic`
para cenários de teste. CSVs sem metadados aparecem com origem não documentada.
`expected_records` é opcional. Quando informada, uma divergência cancela a carga.
Períodos presentes nas linhas são computados a partir dos próprios dados.

### Competências e estimativas de ocupação

O seletor de competência usa `GET /api/regions/{regionCode}/months?bedType=uti_adulto`.
Uma competência aparece quando ao menos um município da CIR tem leitos SUS do
tipo selecionado e registros de internação na mesma competência. A API retorna
os meses em ordem decrescente.

A ocupação mensal é estimada com as diárias do SIH/SUS e os leitos do CNES.
Nos hospitais, a estimativa municipal é rateada conforme a capacidade SUS.
Quando faltam dados, o painel exibe **Sem dados**. Uma estimativa de zero aparece
como **0,0%**. A taxa consolidada exige dados de internação em todos os
municípios do recorte que têm leitos SUS do tipo selecionado.

### Demanda projetada e capacidade

A aba **Previsões** compara a demanda estimada com a capacidade do município
e do tipo de leito ao longo do mês seguinte à competência selecionada. A
capacidade de referência é o total de leitos SUS dessa competência multiplicado
pelos dias da janela projetada.

Para estimar a demanda por tipo de leito, a API usa a participação dos leitos
adultos nas UTIs cadastradas para ratear as diárias de UTI do SIH/SUS. Para
leitos clínicos, aplica sua participação na capacidade de internação fora da UTI
às diárias que ocorreram fora da UTI. A projeção usa até três observações do
mesmo mês nos anos anteriores. Quando há dados comparáveis, ajusta a média
sazonal pela variação dos meses recentes em relação aos mesmos meses do ano
anterior. Sem observações sazonais, usa a média diária dos meses recentes
disponíveis. A projeção mensal exige uma competência-base com registros de
internação e leitos do tipo escolhido.

O alerta crítico começa acima de **85%** de pressão. Acima de **100%**, a
diferença entre demanda e capacidade é o déficit em leitos-dia. O endpoint
de previsões retorna a janela, a capacidade, a pressão e o saldo em
`demanda_capacidade`.

### Receptores e remanejamento

O Planejamento simula o remanejamento na mesma janela mensal da previsão. A
quantidade informada em leitos equivalentes é multiplicada pelos dias da
janela. Os leitos-dia saem da demanda projetada da origem e entram na demanda
do destino. A comparação mostra se a origem sai da faixa crítica e se o
destino permanece estritamente abaixo de **85%**.

Os receptores sugeridos pertencem à mesma CIR, estão em faixa Normal na
projeção e têm folga para pelo menos um leito equivalente. A ordem considera
a média observada de internações da origem para o destino nas últimas três
competências. A distância e a pressão projetada desempatarão valores iguais.
Um par sem histórico de fluxo é identificado na lista e pode ser elegível.

A aprovação revalida a folga do destino com as decisões já registradas no
mesmo recorte. O histórico identifica o mês dos cenários com projeção e a
competência-base nos demais registros.

### Ensaio com dados sintéticos

O kit em `tests/Sauru.Api.Tests/Fixtures/DemoData` contém dois municípios
da CIR `42008` com dados fictícios para junho de 2026. Para subir o mesmo
cenário diretamente pelo Docker Compose, execute na raiz do repositório.

```bash
docker compose --env-file compose.demo.env -p suro-demo up --build -d --wait
```

Abra o painel e consulte a aba **Dados**. O recorte mostra cobertura mínima
quando tem pelo menos dois municípios com leitos SUS do tipo escolhido e
dados de internação no mês, além de fluxo positivo entre eles no mês ou nos
dois anteriores. A aba também destaca a origem sintética do kit.
[Painel do ensaio](http://127.0.0.1:18080)

`/api/health` verifica a conectividade e a existência de registros carregados.
Para conferir a cobertura do cenário, use a aba **Dados** com o recorte selecionado.
Se o volume já contiver uma carga e você precisar substituir os CSVs, use o
comando de reimportação no projeto que deve receber a nova base.

```powershell
docker compose --env-file compose.demo.env -p suro-demo exec api dotnet Sauru.Api.dll --ingest --force-ingest
```

Para parar a demonstração e manter o volume, execute o comando abaixo.

```bash
docker compose --env-file compose.demo.env -p suro-demo down
```

### Logs e desligamento

Use `docker compose logs -f` para acompanhar os logs e `docker compose down`
para parar os serviços.

O volume do PostgreSQL persiste entre execuções de `docker compose down`
e `docker compose up`. Para usar outra sub-rede Docker, execute
`docker compose down`, ajuste `SAURU_DOCKER_SUBNET` e suba o projeto novamente.

## Estrutura

- `lib/data.dart` — municípios, listas e helpers
- `lib/state.dart` — `AppState` (ChangeNotifier) + `AppScope` (InheritedNotifier)
- `lib/app_shell.dart` — sidebar (fixa ≥1000px, drawer no mobile) e header
- `lib/widgets/charts.dart` — sparkline, gráficos e mapa via `CustomPainter` (com parser dos paths SVG originais)
- `lib/widgets/common.dart` — painéis, dropdowns, grade responsiva etc.
- `lib/pages/` — as 6 telas

## Publicação na AWS

O workflow **Deploy na AWS** usa os mesmos Dockerfiles da execução local e
publica as duas imagens no ECR. O script executado pelo SSM em
`/opt/sauru` lê os parâmetros abaixo no Parameter Store da região `us-east-1`.

- `/sauru/prod/DB_HOST`, `/sauru/prod/DB_NAME`, `/sauru/prod/DB_USER` e
  `/sauru/prod/DB_PASSWORD` configuram o PostgreSQL.
- `/sauru/prod/JWT_KEY` é a chave de assinatura da API e precisa ter pelo
  menos 32 bytes.
- `/sauru/prod/MANAGER_PASSWORD` define a senha inicial de `gestor.regional`.

A instância que executa o SSM precisa poder ler esses parâmetros, descriptografar
os valores protegidos e baixar ambas as imagens do ECR. O usuário do PostgreSQL
precisa ter permissão para aplicar as migrações do esquema `sauru`. A carga
automática de arquivos fica desativada na configuração da AWS.

O workflow **Validar deploy do SAURU** roda nos pull requests para `main`. Ele
constrói as mesmas imagens, sobe a configuração de produção com PostgreSQL
temporário e confere a carga sintética, o painel e os cenários de remanejamento.
Para repetir a verificação em uma máquina com Docker, Bash e Python 3, execute
na raiz do repositório.

```bash
bash deploy/verify-deploy.sh
```
