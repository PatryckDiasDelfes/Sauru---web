import { useEffect, useState } from "react";
import type { ChangeEvent } from "react";
import { Icon } from "../components/Icon";
import { getDesafio11Coverage, getDesafio11Period, getDesafio11SourceCatalog } from "../data/desafio11/desafio11Repository";
import {
  importObservationsCsv,
  type CsvImportResult,
} from "../application/data/csvImportService";
import {
  fetchSantaCatarinaMunicipalities,
  type IbgeMunicipality,
} from "../data/ibge/municipalityDirectory";

const desafio11Coverage = getDesafio11Coverage();
const desafio11Period = getDesafio11Period();
const desafio11Sources = getDesafio11SourceCatalog();

const sources = [
  {
    name: "SINAN / DATASUS",
    dataset: "Notificações de dengue",
    cadence: "Por semana epidemiológica",
    purpose: "Incidência e tendência municipal",
    url: "https://www.gov.br/saude/pt-br/acesso-a-informacao/sic/dados-em-transparencia-ativa/svsa/agravos-de-notificacoes/agravos-de-notificacoes",
  },
  {
    name: "CNES",
    dataset: "Relação dos leitos cadastrados",
    cadence: "Mensal",
    purpose: "Capacidade instalada",
    url: "https://dadosabertos.saude.gov.br/dataset/cnes_leitos_cadastrados",
  },
  {
    name: "CNES",
    dataset: "Hospitais e leitos",
    cadence: "Mensal/anual",
    purpose: "Estabelecimentos e estrutura hospitalar",
    url: "https://dadosabertos.saude.gov.br/dataset/hospitais-e-leitos",
  },
  {
    name: "IBGE",
    dataset: "Localidades de Santa Catarina",
    cadence: "Conforme atualização territorial",
    purpose: "Dimensão municipal e código IBGE",
    url: "https://servicodados.ibge.gov.br/api/v1/localidades/estados/42/municipios",
  },
];

export function DataPage() {
  const [fileName, setFileName] = useState("");
  const [result, setResult] = useState<CsvImportResult | null>(null);
  const [reading, setReading] = useState(false);
  const [municipalities, setMunicipalities] = useState<IbgeMunicipality[]>([]);
  const [ibgeStatus, setIbgeStatus] = useState<"loading" | "ready" | "error">("loading");

  useEffect(() => {
    let active = true;
    void fetchSantaCatarinaMunicipalities()
      .then((items) => {
        if (!active) return;
        setMunicipalities(items);
        setIbgeStatus("ready");
      })
      .catch(() => {
        if (active) setIbgeStatus("error");
      });
    return () => { active = false; };
  }, []);

  async function handleFileChange(event: ChangeEvent<HTMLInputElement>) {
    const input = event.currentTarget;
    const file = input.files?.[0];
    if (!file) return;

    setReading(true);
    setFileName(file.name);
    setResult(null);
    try {
      const content = await file.text();
      setResult(importObservationsCsv(content, file.name));
    } catch {
      setResult({
        observations: [],
        issues: [{ row: 0, reason: "Não foi possível ler o arquivo selecionado." }],
        headers: [],
        delimiter: ",",
      });
    } finally {
      setReading(false);
      input.value = "";
    }
  }

  return (
    <>
      <section className="page-heading compact">
        <div>
          <p className="eyebrow">GOVERNANÇA E TRANSPARÊNCIA</p>
          <h1>Dados e indicadores</h1>
          <p>Fontes oficiais, validação de arquivos e rastreabilidade dos indicadores.</p>
        </div>
      </section>

      <div className="data-disclaimer">
        <div><Icon name="database" /></div>
        <span>
          <h3>Base local do Desafio 11 carregada</h3>
          <p>Os agregados municipais, a malha geográfica, as matrizes históricas de distância/fluxo e o catálogo das 23 fontes estão disponíveis nesta aplicação. Os painéis executivos que ainda usam fixtures permanecem identificados como demonstrativos; a base carregada não é tratada como disponibilidade operacional.</p>
        </span>
      </div>

      <section className="panel import-panel">
        <div className="panel-head">
          <div>
            <h2>Validar arquivo CSV</h2>
            <p>Importe uma extração agregada para verificar o contrato de dados antes da homologação.</p>
          </div>
          <label className="outline-btn import-select">
            <Icon name="download" /> Selecionar CSV
            <input type="file" accept=".csv,.txt,text/csv,text/plain" onChange={handleFileChange} />
          </label>
        </div>
        <div className="import-contract">
          <b>Cabeçalhos obrigatórios (aceita aliases documentados):</b>
          <code>codigo_ibge;indicador;valor;competencia</code>
          <span>Opcionais: unidade, fonte e dataset. Use somente dados agregados/anonimizados.</span>
        </div>
        {reading && <p className="import-status">Lendo e validando arquivo…</p>}
        {result && (
          <div className="import-result" aria-live="polite">
            <div className="import-result-head">
              <b>{fileName}</b>
              <span>{result.delimiter === "\t" ? "TAB" : result.delimiter === ";" ? "Ponto e vírgula" : "Vírgula"}</span>
            </div>
            <div className="import-summary">
              <article><small>LINHAS VÁLIDAS</small><b>{result.observations.length}</b></article>
              <article><small>LINHAS REJEITADAS</small><b>{result.issues.length}</b></article>
              <article><small>CABEÇALHOS DETECTADOS</small><b>{result.headers.length}</b></article>
            </div>
            {result.observations.length > 0 && (
              <div className="import-preview">
                <b>Prévia normalizada</b>
                <div className="data-table">
                  <div className="table-head"><span>CÓDIGO IBGE</span><span>INDICADOR</span><span>VALOR</span><span>UNIDADE</span><span>COMPETÊNCIA</span></div>
                  {result.observations.slice(0, 8).map((item, index) => (
                    <div className="table-row" key={`${item.municipalityCodeIbge}-${item.indicatorCode}-${item.provenance.referencePeriod}-${index}`}>
                      <span data-label="Código IBGE">{item.municipalityCodeIbge}</span>
                      <span data-label="Indicador">{item.indicatorName}</span>
                      <span data-label="Valor">{item.value.toLocaleString("pt-BR")}</span>
                      <span data-label="Unidade">{item.unit}</span>
                      <span data-label="Competência">{item.provenance.referencePeriod}</span>
                    </div>
                  ))}
                </div>
              </div>
            )}
            {result.issues.length > 0 && (
              <div className="import-errors">
                <b>Problemas encontrados</b>
                {result.issues.slice(0, 10).map((issue, index) => (
                  <p key={index}>Linha {issue.row}: {issue.reason}</p>
                ))}
                {result.issues.length > 10 && <small>Mais {result.issues.length - 10} ocorrências não exibidas.</small>}
              </div>
            )}
          </div>
        )}
      </section>


      <section className="data-metrics" aria-label="Cobertura da base local do Desafio 11">
        <article><small>MUNICÍPIOS NA BASE</small><b>{desafio11Coverage.municipalities}</b><span>Santa Catarina · códigos IBGE</span></article>
        <article><small>COM SÉRIE DE INTERNAÇÕES</small><b>{desafio11Coverage.municipalitiesWithAdmissions}</b><span>de {desafio11Coverage.municipalities} municípios</span></article>
        <article><small>FONTES CATALOGADAS</small><b>{desafio11Coverage.sources}</b><span>{desafio11Coverage.sourceRecords.toLocaleString("pt-BR")} registros inventariados</span></article>
        <article><small>PERÍODO DOS AGREGADOS</small><b>{desafio11Period.firstMonth} – {desafio11Period.lastMonth}</b><span>referência de planejamento: {desafio11Period.planningMonth}</span></article>
      </section>
      <article className="panel data-table-panel">
        <div className="panel-head"><div><h2>Catálogo local do Desafio 11</h2><p>23 arquivos inventariados com contagem de registros, colunas e CRC32 para rastreabilidade.</p></div></div>
        <div className="data-table source-table">
          <div className="table-head"><span>ARQUIVO</span><span>REGISTROS</span><span>COLUNAS</span><span>CRC32</span></div>
          {desafio11Sources.map((source) => (
            <div className="table-row" key={source.file}>
              <span data-label="Arquivo">{source.file}</span>
              <span data-label="Registros">{source.records.toLocaleString("pt-BR")}</span>
              <span data-label="Colunas">{source.columns.length || "Feições geográficas"}</span>
              <span data-label="CRC32"><code>{source.crc32}</code></span>
            </div>
          ))}
        </div>
      </article>
      <div className="demo-note small"><Icon name="info" /><span>Leitos e equipamentos representam estrutura cadastrada/instalada; não equivalem a capacidade operacional ou vagas livres. Ausência de registro é preservada como dado desconhecido, nunca convertida em zero. Distâncias são em linha reta e fluxos são históricos.</span></div>

      <section className="data-metrics">
        <article><small>ARQUIVOS VALIDADOS NESTA SESSÃO</small><b>{result ? 1 : 0}</b><span>prévia local, sem persistência</span></article>
        <article><small>REGISTROS ACEITOS</small><b>{result?.observations.length ?? 0}</b><span>após validação estrutural</span></article>
        <article><small>MUNICÍPIOS NO CADASTRO IBGE</small><b>{ibgeStatus === "ready" ? municipalities.length : "—"}</b><span>{ibgeStatus === "ready" ? "cadastro territorial oficial carregado" : ibgeStatus === "loading" ? "consultando API do IBGE" : "consulta indisponível"}</span></article>
        <article><small>MODELOS VALIDADOS</small><b>0</b><span>backtesting depende das séries oficiais</span></article>
      </section>

      <div className="demo-note small">
        <Icon name={ibgeStatus === "ready" ? "check" : "info"} />
        <span>
          {ibgeStatus === "ready"
            ? `Dimensão territorial do IBGE carregada: ${municipalities.length} municípios de Santa Catarina, com códigos oficiais. Os indicadores de saúde continuam indisponíveis até a importação e homologação das bases.`
            : ibgeStatus === "loading"
              ? "Carregando a dimensão territorial oficial do IBGE."
              : "Não foi possível consultar o IBGE agora. A dimensão territorial não foi carregada nesta sessão."}
        </span>
      </div>

      <article className="panel data-table-panel">
        <div className="panel-head">
          <div><h2>Fontes oficiais mapeadas</h2><p>Links para obtenção dos dados; nenhuma conexão automática está ativa.</p></div>
        </div>
        <div className="data-table source-table">
          <div className="table-head"><span>FONTE</span><span>CONJUNTO</span><span>PERIODICIDADE</span><span>USO NO SAURU</span><span>ACESSO</span></div>
          {sources.map((source) => (
            <div className="table-row" key={source.name + source.dataset}>
              <span data-label="Fonte">{source.name}</span>
              <span data-label="Conjunto">{source.dataset}</span>
              <span data-label="Periodicidade">{source.cadence}</span>
              <span data-label="Uso">{source.purpose}</span>
              <span data-label="Acesso"><a href={source.url} target="_blank" rel="noreferrer">Abrir fonte ↗</a></span>
            </div>
          ))}
        </div>
      </article>

      <section className="method-grid">
        <article><Icon name="check" /><div><h3>Observado × estimado × simulado</h3><p>O importador registra a origem e o período; a interface não promove fixture a dado oficial.</p></div></article>
        <article><Icon name="trend" /><div><h3>Previsão ainda não validada</h3><p>O método atual permanece heurístico. Treino e backtesting exigem série histórica real, contínua e revisada.</p></div></article>
        <article><Icon name="clock" /><div><h3>Capacidade não é disponibilidade</h3><p>Leitos cadastrados pelo CNES representam estrutura instalada, não leitos operacionais, livres ou compatíveis.</p></div></article>
      </section>
    </>
  );
}
