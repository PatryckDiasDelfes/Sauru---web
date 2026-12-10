import { useEffect, useMemo, useState } from "react";
import type { ReactNode } from "react";
import stateBoundaries from "../data/ibge/states.json";
import { Icon } from "../components/Icon";
import {
  classifyOccupancy,
  occupancyPercent,
  distributePatientsAcrossHospitals,
  type BedType,
  type HospitalOccupancy,
  type HospitalRegistration,
} from "../application/healthNetwork/healthNetworkRules";
import { planningDemoHospitals, type PlanningDemoHospital } from "../data/healthNetwork/planningDemoData";
import type { PlanningIntent } from "../application/healthNetwork/prototypeInsights";
import { buildPlanningReportCsv, calculateAutomaticTransferQuantity, validatePlanningInputs } from "../application/healthNetwork/planningPresentation";
import {
  getAdmissionsSeries,
  getDesafio11Coverage,
  getDesafio11Municipalities,
  getDesafio11Municipality,
  getDesafio11Period,
  getMunicipalityGeometry,
  type Desafio11City,
  type MunicipalityGeometry,
} from "../data/desafio11/desafio11Repository";

const cities = getDesafio11Municipalities();
const period = getDesafio11Period();
const coverage = getDesafio11Coverage();
const latestMonth = period.lastMonth;
const formatNumber = (value: number) => value.toLocaleString("pt-BR");
const monthLabel = (value: string) => {
  const [year, month] = value.split("-");
  return new Date(Number(year), Number(month) - 1, 1).toLocaleDateString("pt-BR", { month: "short", year: "2-digit" });
};
export const cityTotalAdmissions = (city: Desafio11City) =>
  Object.values(city.admissions).reduce((sum, value) => sum + value, 0);
export const cityLatestAdmissions = (city: Desafio11City) =>
  Object.prototype.hasOwnProperty.call(city.admissions, latestMonth) ? city.admissions[latestMonth] : null;

function Metric({ label, value, note }: { label: string; value: string; note: string }) {
  return <article className="metric-card"><div className="metric-top"><span>{label}</span></div><div className="metric-value">{value}</div><div className="metric-foot">{note}</div></article>;
}
function SectionHeading({ eyebrow, title, description, action }: { eyebrow: string; title: string; description: string; action?: ReactNode }) {
  return <section className="page-heading compact"><div><p className="eyebrow">{eyebrow}</p><h1>{title}</h1><p>{description}</p></div>{action}</section>;
}
function Note({ children }: { children: ReactNode }) {
  return <div className="demo-note"><Icon name="info" /><span>{children}</span></div>;
}

function geometryPath(geometry: MunicipalityGeometry, bounds: { minX: number; maxX: number; minY: number; maxY: number }) {
  const project = (point: number[]) => {
    const x = 12 + ((point[0] - bounds.minX) / (bounds.maxX - bounds.minX)) * 576;
    const y = 12 + ((bounds.maxY - point[1]) / (bounds.maxY - bounds.minY)) * 656;
    return [x, y] as const;
  };
  const polygons: number[][][][] = geometry.type === "Polygon"
    ? [geometry.coordinates as number[][][]]
    : geometry.coordinates as number[][][][];
  return polygons.flatMap((polygon) => polygon.map((ring) =>
    ring.map((point, index) => {
      const [x, y] = project(point);
      return `${index === 0 ? "M" : "L"}${x.toFixed(2)},${y.toFixed(2)}`;
    }).join(" ") + " Z",
  )).join(" ");
}
type GeoBounds = { minX: number; maxX: number; minY: number; maxY: number };
type StateFeature = {
  type: "Feature";
  properties: { cd_geocuf: string; nome: string; sigla: string; "hc-key": string };
  geometry: MunicipalityGeometry;
};
const stateFeatures = (stateBoundaries as { features: StateFeature[] }).features;
function getGeometryBounds(geometries: MunicipalityGeometry[]): GeoBounds {
  let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
  for (const geometry of geometries) {
    const polygons: number[][][][] = geometry.type === "Polygon"
      ? [geometry.coordinates as number[][][]]
      : geometry.coordinates as number[][][][];
    for (const polygon of polygons) for (const ring of polygon) for (const point of ring) {
      minX = Math.min(minX, point[0]); maxX = Math.max(maxX, point[0]);
      minY = Math.min(minY, point[1]); maxY = Math.max(maxY, point[1]);
    }
  }
  return { minX, maxX, minY, maxY };
}
const allBounds = getGeometryBounds(cities.flatMap((city) => {
  const geometry = getMunicipalityGeometry(city.code);
  return geometry ? [geometry] : [];
}));
function admissionsColor(value: number | null, maximum: number) {
  if (value === null) return "#e8e7e1";
  const ratio = maximum > 0 ? value / maximum : 0;
  if (ratio >= .75) return "#b94a16";
  if (ratio >= .5) return "#d77a35";
  if (ratio >= .25) return "#e7b66e";
  return "#9db5a3";
}

export function Desafio11Map({ selectedCode, onSelect, large = false, geographicScope = "SC", onSelectScope }: { selectedCode: string; onSelect: (code: string) => void; large?: boolean; geographicScope?: string; onSelectScope?: (scope: string) => void }) {
  if (geographicScope !== "SC") {
    if (geographicScope !== "BR") return null;
    const features = stateFeatures;
    const bounds = getGeometryBounds(features.map((feature) => feature.geometry));
    return <svg viewBox="0 0 600 680" role="img" aria-label="Mapa territorial do Brasil" style={{ width: "100%", height: large ? "min(72vh, 720px)" : 300, display: "block" }}>
      {features.map((feature) => {
        const hasData = feature.properties.sigla === "SC";
        const selected = feature.properties.sigla === selectedCode;
        return <path
          key={feature.properties.sigla}
          d={geometryPath(feature.geometry, bounds)}
          fill={selected ? "#203d30" : hasData ? "#9db5a3" : "#e8e7e1"}
          stroke={selected ? "#ff5f00" : "#fff"}
          strokeWidth={selected ? 2 : 1.1}
          vectorEffect="non-scaling-stroke"
          style={{ cursor: "pointer" }}
          onClick={() => onSelectScope?.(feature.properties.sigla)}
          tabIndex={0}
          role="button"
          aria-label={`${feature.properties.nome}: ${hasData ? "dados integrados" : "sem dados assistenciais integrados"}`}
          onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") onSelectScope?.(feature.properties.sigla); }}
        />;
      })}
    </svg>;
  }
  const maximum = Math.max(1, ...cities.map(cityLatestAdmissions).filter((value): value is number => value !== null));
  return <svg viewBox="0 0 600 680" role="img" aria-label="Mapa oficial dos 295 municípios de Santa Catarina" style={{ width: "100%", height: large ? "min(72vh, 720px)" : 300, display: "block" }}>
    {cities.map((city) => {
      const geometry = getMunicipalityGeometry(city.code);
      if (!geometry) return null;
      const value = cityLatestAdmissions(city);
      const selected = city.code === selectedCode;
      return <path key={city.code} d={geometryPath(geometry, allBounds)} fill={selected ? "#203d30" : admissionsColor(value, maximum)} stroke={selected ? "#ff5f00" : "#fff"} strokeWidth={selected ? 1.5 : .55} vectorEffect="non-scaling-stroke" style={{ cursor: "pointer" }} onClick={() => onSelect(city.code)} tabIndex={0} role="button" aria-label={`${city.name}: ${value === null ? "sem registro na última competência" : formatNumber(value) + " internações"}`} onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") onSelect(city.code); }} />
    })}
  </svg>;
}

const geographicScopes = [
  { value: "BR", label: "Brasil" },
  { value: "AC", label: "Acre" }, { value: "AL", label: "Alagoas" }, { value: "AP", label: "Amapá" },
  { value: "AM", label: "Amazonas" }, { value: "BA", label: "Bahia" }, { value: "CE", label: "Ceará" },
  { value: "DF", label: "Distrito Federal" }, { value: "ES", label: "Espírito Santo" }, { value: "GO", label: "Goiás" },
  { value: "MA", label: "Maranhão" }, { value: "MT", label: "Mato Grosso" }, { value: "MS", label: "Mato Grosso do Sul" },
  { value: "MG", label: "Minas Gerais" }, { value: "PA", label: "Pará" }, { value: "PB", label: "Paraíba" },
  { value: "PR", label: "Paraná" }, { value: "PE", label: "Pernambuco" }, { value: "PI", label: "Piauí" },
  { value: "RJ", label: "Rio de Janeiro" }, { value: "RN", label: "Rio Grande do Norte" }, { value: "RS", label: "Rio Grande do Sul" },
  { value: "RO", label: "Rondônia" }, { value: "RR", label: "Roraima" }, { value: "SC", label: "Santa Catarina" },
  { value: "SP", label: "São Paulo" }, { value: "SE", label: "Sergipe" }, { value: "TO", label: "Tocantins" },
] as const;

export function Desafio11OverviewPage({ selectedCode, openCity, setPage }: { selectedCode: string; openCity: (code: string, page?: "cities" | "map") => void; setPage: (page: "map" | "forecasts" | "cities" | "planning") => void }) {
  const [geographicScope, setGeographicScope] = useState("SC");
  const isSantaCatarina = geographicScope === "SC";
  const isBrazil = geographicScope === "BR";
  const selectedScopeLabel = geographicScopes.find((scope) => scope.value === geographicScope)?.label ?? "Santa Catarina";
  const total = cities.reduce((sum, city) => sum + cityTotalAdmissions(city), 0);
  const latest = cities.reduce((sum, city) => sum + (cityLatestAdmissions(city) ?? 0), 0);
  const topCities = [...cities].filter((city) => cityTotalAdmissions(city) > 0).sort((a, b) => cityTotalAdmissions(b) - cityTotalAdmissions(a)).slice(0, 8);
  return <>
    <SectionHeading eyebrow="CENTRO DE INTELIGÊNCIA TERRITORIAL" title="Visão geral da rede" description="Selecione o país ou uma unidade federativa para atualizar a distribuição territorial." action={<label className="select-wrap" style={{ minWidth: 220 }}><span>Abrangência geográfica</span><select value={geographicScope} onChange={(event) => setGeographicScope(event.target.value)}>{geographicScopes.filter((scope) => scope.value === "BR" || scope.value === "SC").map((scope) => <option key={scope.value} value={scope.value}>{scope.label}</option>)}</select></label>} />
    <Note>{isSantaCatarina
      ? <><strong>Base histórica integrada · Santa Catarina.</strong> SIH/SUS e CNES conforme extração local, período de {period.firstMonth} a {period.lastMonth}. Não representa atualização em tempo real nem disponibilidade operacional.</>
      : isBrazil
        ? <>Visão nacional da malha territorial. Selecione uma unidade federativa no mapa para consultar sua cobertura de dados.</>
        : <><strong>Sem dados integrados para {selectedScopeLabel}.</strong> Essa UF não possui dados SIH/SUS e CNES nesta base; selecione Brasil ou Santa Catarina. Nenhum indicador será estimado ou substituído por dados de outra UF.</>}</Note>
    <section className="dashboard-grid">
      <article className="panel map-panel">
        <div className="panel-head"><div><h2>Distribuição territorial</h2><p>{geographicScope === "SC" ? "Limites municipais · cor pela última competência" : geographicScope === "BR" ? "Limites das 27 unidades federativas · visão nacional" : `Limite territorial de ${selectedScopeLabel} · geometria estadual`}</p></div>{isSantaCatarina && <button className="text-btn" onClick={() => setPage("map")}>Abrir mapa</button>}</div>
        {isBrazil
          ? <Desafio11Map geographicScope={geographicScope} selectedCode={selectedCode} onSelect={(code) => openCity(code, "map")} onSelectScope={setGeographicScope} />
          : isSantaCatarina
            ? <Desafio11Map geographicScope={geographicScope} selectedCode={selectedCode} onSelect={(code) => openCity(code, "map")} />
            : <div role="status" style={{ minHeight: 300, display: "grid", placeItems: "center", padding: 24, textAlign: "center", color: "#68736c" }}><div><Icon name="info" /><h3>Sem dados para {selectedScopeLabel}</h3><p>Esta unidade federativa não possui dados assistenciais integrados nesta base.</p></div></div>}
        {isSantaCatarina
          ? <div className="map-scale"><span>Menor volume</span><i /><i /><i /><i /><span>Maior volume</span></div>
          : isBrazil
            ? <div className="map-scale"><span>Verde · dados integrados</span><span>Clique em uma UF para consultar</span></div>
            : <div className="map-scale"><span>{selectedScopeLabel}</span><span>Sem dados assistenciais integrados</span></div>}
      </article>
      {isSantaCatarina
        ? <article className="panel risk-panel"><div className="panel-head"><div><h2>Maiores volumes registrados</h2><p>Internações acumuladas no período disponível</p></div><button className="text-btn" onClick={() => setPage("cities")}>Todos</button></div><div className="risk-list">{topCities.map((city, index) => <button key={city.code} onClick={() => openCity(city.code)}><span className="rank">{String(index + 1).padStart(2, "0")}</span><span className="risk-name"><b>{city.name}</b><small>{city.region}</small></span><span className="risk-score">{formatNumber(cityTotalAdmissions(city))}</span><Icon name="chevron" /></button>)}</div></article>
        : <article className="panel risk-panel"><div className="panel-head"><div><h2>Indicadores da abrangência</h2><p>{selectedScopeLabel}</p></div></div><div style={{ padding: 20, color: "#68736c", lineHeight: 1.6 }}><Icon name="info" /><p>A malha geográfica já acompanha a seleção. Para colorir municípios por internações e exibir ranking, leitos e equipamentos, ainda é necessário integrar os dados SIH/SUS e CNES desta abrangência.</p></div></article>}
    </section>
    {isSantaCatarina
      ? <div className="data-disclaimer"><div><Icon name="info" /></div><span><h3>Interpretação responsável</h3><p>Os totais representam registros agregados de internação, não incidência populacional, demanda futura ou pressão assistencial. Valores ausentes não foram convertidos em zero.</p></span></div>
      : <div className="data-disclaimer"><div><Icon name="info" /></div><span><h3>Geometria não é indicador assistencial</h3><p>O mapa representa limites territoriais. A ausência de dados epidemiológicos ou cadastrais nesta abrangência não deve ser interpretada como zero atendimento ou ausência de estrutura.</p></span></div>}
  </>
}

export function Desafio11MapPage({ selectedCode, selectCity, openCity }: { selectedCode: string; selectCity: (code: string) => void; openCity: (code: string) => void }) {
  const city = getDesafio11Municipality(selectedCode) ?? cities[0];
  const latest = cityLatestAdmissions(city);
  return <>
    <SectionHeading eyebrow="ANÁLISE TERRITORIAL" title="Mapa de saúde" description="Malha geográfica dos 295 municípios de Santa Catarina, vinculada aos agregados locais." />
    <Note>Cor representa o volume de internações na competência {latestMonth}. Municípios sem registro nessa competência aparecem em cinza; isso não significa ausência de atendimento.</Note>
    <section className="map-layout">
      <article className="panel map-workspace"><div className="map-meta"><span>Santa Catarina · 295 municípios</span><small>Fonte geométrica: malha municipal local do Desafio 11</small></div><Desafio11Map large selectedCode={selectedCode} onSelect={selectCity} /><div className="map-legend"><b>Internações · {latestMonth}</b><span>Menor</span><i className="gradient" /><span>Maior</span></div></article>
      <aside className="panel city-diagnostic"><div className="diag-top"><small>CÓDIGO IBGE</small><strong style={{ fontSize: 28 }}>{city.code}</strong></div><h2>{city.name}</h2><p>{city.region}</p><div className="diag-stat"><span><small>INTERNAÇÕES NA COMPETÊNCIA</small><b>{latest === null ? "Sem registro" : formatNumber(latest)}</b></span><span><small>ACUMULADO DO PERÍODO</small><b>{formatNumber(cityTotalAdmissions(city))}</b></span></div><p style={{ padding: 16, fontSize: 12, color: "#777" }}>Selecione outro município diretamente no mapa ou abra o diagnóstico completo.</p><button className="primary-btn full" onClick={() => openCity(city.code)}>Abrir diagnóstico municipal <Icon name="arrow" /></button></aside>
    </section>
  </>;
}

export function Desafio11CitiesPage({ selectedCode, selectCity, openCity }: { selectedCode: string; selectCity: (code: string) => void; openCity: (code: string) => void }) {
  const [query, setQuery] = useState("");
  const filtered = useMemo(() => cities.filter((city) => city.name.toLocaleLowerCase("pt-BR").includes(query.toLocaleLowerCase("pt-BR")) || city.code.includes(query)).sort((a, b) => a.name.localeCompare(b.name, "pt-BR")), [query]);
  return <>
    <SectionHeading eyebrow="DIMENSÃO TERRITORIAL" title="Municípios" description="Catálogo municipal completo, com cobertura e indicadores disponíveis na base local." />
    <section className="filter-bar"><label className="select-wrap"><span>Buscar município ou código IBGE</span><input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Ex.: Blumenau ou 420240" /></label><span>{filtered.length} de 295 municípios</span></section>
    <section className="panel"><div className="data-table"><div className="table-head"><span>MUNICÍPIO</span><span>CÓDIGO IBGE</span><span>INTERNAÇÕES</span><span>LEITOS CADASTRADOS</span><span>EQUIPAMENTOS</span></div>{filtered.map((city) => <button className="table-row" key={city.code} onClick={() => { selectCity(city.code); openCity(city.code); }} style={{ width: "100%", textAlign: "left", border: 0, background: city.code === selectedCode ? "#f4f2ea" : "white", cursor: "pointer" }}><span data-label="Município"><b>{city.name}</b><small>{city.region}</small></span><span data-label="Código IBGE">{city.code}</span><span data-label="Internações">{cityTotalAdmissions(city) ? formatNumber(cityTotalAdmissions(city)) : "Sem registro"}</span><span data-label="Leitos cadastrados">{city.beds === null ? "Não informado" : formatNumber(city.beds)}</span><span data-label="Equipamentos">{city.equipment === null ? "Não informado" : formatNumber(city.equipment)}</span></button>)}</div></section>
  </>;
}

export function Desafio11CityPage({ selectedCode, selectCity, setPage, backToList }: { selectedCode: string; selectCity: (code: string) => void; setPage: (page: "planning") => void; backToList: () => void }) {
  const city = getDesafio11Municipality(selectedCode) ?? cities[0];
  const series = getAdmissionsSeries(city.code);
  const maximum = Math.max(1, ...series.map((point) => point.value ?? 0));
  const equipment = city.equipment;
  return <>
    <SectionHeading eyebrow="DIAGNÓSTICO MUNICIPAL" title={city.name} description={`${city.region} · código IBGE ${city.code} · série SIH/SUS de ${period.firstMonth} a ${period.lastMonth}`} action={<div style={{ display: "flex", gap: 8, alignItems: "center" }}><button className="outline-btn" onClick={backToList}>Voltar à lista</button><select value={city.code} onChange={(event) => selectCity(event.target.value)}>{[...cities].sort((a,b)=>a.name.localeCompare(b.name,"pt-BR")).map((item) => <option key={item.code} value={item.code}>{item.name}</option>)}</select></div>} />
    <Note>Perfil baseado nos registros disponíveis. O SIH/SUS registra internações hospitalares; não deve ser interpretado isoladamente como incidência ou demanda total. Cadastro de leitos/equipamentos não informa vagas livres.</Note>
    <section className="metric-grid"><Metric label="Internações no período" value={formatNumber(cityTotalAdmissions(city))} note="Soma das competências com registro" /><Metric label={`Internações · ${latestMonth}`} value={cityLatestAdmissions(city) === null ? "Sem registro" : formatNumber(cityLatestAdmissions(city)!)} note="Última competência da extração" /><Metric label="Leitos cadastrados" value={city.beds === null ? "Não informado" : formatNumber(city.beds)} note="CNES · estrutura cadastrada" /><Metric label="Equipamentos" value={equipment === null ? "Não informado" : formatNumber(equipment)} note="CNES · estrutura cadastrada" /></section>
    <section className="dashboard-grid"><article className="panel chart-panel"><div className="panel-head"><div><h2>Série histórica de internações</h2><p>Valores mensais disponíveis · lacunas preservadas</p></div></div><svg viewBox="0 0 600 220" style={{ width: "100%", padding: 18 }}><line x1="25" y1="180" x2="575" y2="180" stroke="#ddd" />{series.map((point,index)=>point.value===null?<circle key={point.month} cx={30+index*48} cy="190" r="4" fill="#bbb" />:null)}<polyline points={series.filter(point=>point.value!==null).map(point=>{const index=series.indexOf(point);return `${30+index*48},${180-(point.value!/maximum)*145}`}).join(" ")} fill="none" stroke="#ff5f00" strokeWidth="3" strokeLinejoin="round" strokeLinecap="round" />{series.map((point,index)=><text key={point.month} x={30+index*48} y="205" textAnchor="middle" fontSize="9" fill="#777">{point.month.slice(5)}</text>)}</svg><div className="chart-footer"><span>Competências: {series.filter(point=>point.value!==null).length}/12 com registro</span><span>— lacuna = sem registro</span></div></article><article className="panel"><div className="panel-head"><div><h2>Estrutura cadastrada</h2><p>CNES · não representa disponibilidade atual</p></div></div><div className="capacity-row"><span>Leitos</span><b>{city.beds === null ? "—" : formatNumber(city.beds)}</b><em>{city.beds === null ? "Sem dado" : "Cadastrados"}</em></div><div className="capacity-row"><span>Equipamentos</span><b>{equipment === null ? "—" : formatNumber(equipment)}</b><em>{equipment === null ? "Sem dado" : "Cadastrados"}</em></div><button className="primary-btn full" onClick={() => setPage("planning")}>Consultar fluxos e distâncias <Icon name="arrow" /></button></article></section>
  </>;
}

export function Desafio11ForecastPage({ selectedCode, selectCity }: { selectedCode: string; selectCity: (code: string) => void }) {
  const city = getDesafio11Municipality(selectedCode) ?? cities[0];
  const series = getAdmissionsSeries(city.code);
  const valid = series.filter(point => point.value !== null);
  const maximum = Math.max(1, ...valid.map(point => point.value ?? 0));
  return <>
    <SectionHeading eyebrow="INTELIGÊNCIA PREDITIVA" title="Previsão de 7 dias" description="A previsão municipal seguirá a média dos mesmos sete dias nos anos anteriores, ajustada pela tendência recente." action={<select value={city.code} onChange={(event) => selectCity(event.target.value)}>{[...cities].sort((a,b)=>a.name.localeCompare(b.name,"pt-BR")).map((item)=><option key={item.code} value={item.code}>{item.name}</option>)}</select>} />
    <Note><strong>Previsão de sete dias ainda indisponível.</strong> A base atual contém competências mensais, não a série diária de pelo menos dois anos exigida pela RN-05. O motor não gera estimativas substitutas nem reaproveita os dados mensais como se fossem diários.</Note>
    <section className="forecast-readiness-panel">
      <div className="forecast-readiness-heading"><div><span className="forecast-readiness-icon"><Icon name="info" /></span><div><h2>Por que a previsão ainda não está disponível?</h2><p>O sistema mantém a indisponibilidade explícita em vez de produzir uma estimativa sem base temporal adequada.</p></div></div><span className="forecast-readiness-status">Dados insuficientes</span></div>
      <div className="forecast-readiness-grid">
        <article><small>GRANULARIDADE ATUAL</small><b>Mensal</b><span>Competências observadas na série municipal.</span></article>
        <article><small>GRANULARIDADE NECESSÁRIA</small><b>Diária</b><span>Histórico diário comparável para o horizonte de sete dias.</span></article>
        <article><small>HISTÓRICO MÍNIMO</small><b>2 anos</b><span>Janelas equivalentes e dados recentes para calcular tendência.</span></article>
      </div>
      <div className="forecast-method-steps"><b>Metodologia prevista quando houver cobertura adequada</b><ol><li>Selecionar os mesmos sete dias em pelo menos dois anos anteriores.</li><li>Calcular a média histórica desses períodos comparáveis.</li><li>Ajustar a média pela razão entre as internações dos últimos 28 dias e dos 28 dias anteriores.</li><li>Exibir o resultado com data de cálculo, cobertura e limitações.</li></ol></div>
      <p className="forecast-methodology">A série mensal abaixo é descritiva e não é convertida em uma previsão diária. Valores ausentes permanecem como lacunas, não como zero.</p>
    </section>
    <section className="metric-grid"><Metric label="Município" value={city.name} note={city.code} /><Metric label="Competências com registro" value={`${valid.length}/12`} note="Jul/2025 a jun/2026" /><Metric label="Total no período" value={formatNumber(cityTotalAdmissions(city))} note="Internações observadas" /><Metric label="Última competência" value={cityLatestAdmissions(city) === null ? "Sem registro" : formatNumber(cityLatestAdmissions(city)!)} note={latestMonth} /></section>
    <article className="panel forecast-panel"><div className="panel-head"><div><h2>Internações mensais · {city.name}</h2><p>SIH/SUS · série observada</p></div></div><svg viewBox="0 0 720 280" style={{ width: "100%", padding: 20 }}><line x1="35" y1="220" x2="690" y2="220" stroke="#ddd" />{series.map((point,index)=>{const x=40+index*58;const y=point.value===null?220:220-(point.value/maximum)*175;return <g key={point.month}><rect x={x-12} y={y} width="24" height={point.value===null?0:220-y} rx="3" fill={point.value===null?"#ddd":"#315845"} /><text x={x} y="242" textAnchor="middle" fontSize="10" fill="#777">{point.month.slice(5)}</text>{point.value!==null&&<text x={x} y={y-7} textAnchor="middle" fontSize="9" fill="#555">{point.value}</text>}</g>})}</svg><div className="chart-footer"><span>{period.firstMonth} — {period.lastMonth}</span><span>{valid.length} competências preenchidas</span></div></article>
  </>;
}




type PlanningHistoryEntry = {
  id: string;
  createdAt: string;
  bedType: BedType;
  sourceOccupied: number;
  incomingBeds: number;
  allocations: { hospitalName: string; incomingBeds: number; distanceKm: number; occupancyPercentAfter: number }[];
  unallocatedBeds: number;
};

function occupancyTone(status: "normal" | "attention" | "critical" | null) {
  if (status === "normal") return { color: "#24734a", background: "#e8f5ec", border: "#b9dfc6", label: "Normal" };
  if (status === "attention") return { color: "#946200", background: "#fff5d9", border: "#f0d98d", label: "Atenção" };
  if (status === "critical") return { color: "#b42318", background: "#fff0ee", border: "#f2c2bd", label: "Crítico" };
  return { color: "#68736c", background: "#f2f3f1", border: "#d9ddda", label: "Inválido" };
}

function OccupancyVisual({ occupied, total, compact = false }: { occupied: number; total: number; compact?: boolean }) {
  const valid = Number.isInteger(occupied) && occupied >= 0 && occupied <= total && total > 0;
  const status = valid ? classifyOccupancy(occupied, total) : null;
  const tone = occupancyTone(status);
  const percent = valid ? occupancyPercent(occupied, total) : 0;
  return <div style={{ minWidth: compact ? 90 : 130 }}>
    <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 8, marginBottom: 7 }}>
      <strong style={{ color: tone.color, fontSize: compact ? 12 : 14 }}>{valid ? percent.toFixed(1).replace(".", ",") + "%" : "—"}</strong>
      <span style={{ display: "inline-flex", alignItems: "center", gap: 5, borderRadius: 999, padding: "4px 8px", background: tone.background, border: "1px solid " + tone.border, color: tone.color, fontSize: 10, fontWeight: 700 }}>
        <span style={{ width: 6, height: 6, borderRadius: "50%", background: tone.color }} />{tone.label}
      </span>
    </div>
    <div role="meter" aria-label="Ocupação de leitos" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent} style={{ height: 8, borderRadius: 99, background: "linear-gradient(to right, #e8f5ec 0%, #e8f5ec 75%, #fff5d9 75%, #fff5d9 85%, #fff0ee 85%)", overflow: "hidden" }}>
      <div style={{ width: Math.min(100, percent) + "%", height: "100%", borderRadius: 99, background: tone.color, transition: "width .2s ease" }} />
    </div>
    {!compact && <div style={{ display: "flex", justifyContent: "space-between", color: "#89918a", fontSize: 9, marginTop: 4 }}><span>0%</span><span>75%</span><span>85%</span><span>100%</span></div>}
  </div>;
}

function buildDemoOccupancy(demo: PlanningDemoHospital, bedType: BedType, occupiedBeds: number): HospitalOccupancy {
  return { hospital: demo.hospital, bedType, occupiedBeds, observedAt: "2026-12-09T12:00:00-03:00" };
}

function DistributionMap({ allocations }: { allocations: ReturnType<typeof distributePatientsAcrossHospitals>["allocations"] }) {
  const state = stateFeatures.find((feature) => feature.properties.sigla === "SC");
  if (!state) return <div role="status" className="demo-note">A geometria estadual de Santa Catarina não está disponível.</div>;
  // Corrige a longitude pela latitude média para preservar a proporção geográfica.
  const bounds = getGeometryBounds([state.geometry]);
  const width = 460, height = 560, padding = 34;
  const longitudeFactor = Math.cos(((bounds.minY + bounds.maxY) / 2) * Math.PI / 180);
  const geographicWidth = (bounds.maxX - bounds.minX) * longitudeFactor;
  const geographicHeight = bounds.maxY - bounds.minY;
  const scale = Math.min((width - padding * 2) / geographicWidth, (height - padding * 2) / geographicHeight);
  const offsetX = (width - geographicWidth * scale) / 2;
  const offsetY = (height - geographicHeight * scale) / 2;
  const project = (longitude: number, latitude: number) => ({
    x: offsetX + (longitude - bounds.minX) * longitudeFactor * scale,
    y: height - offsetY - (latitude - bounds.minY) * scale,
  });
  const polygons: number[][][][] = state.geometry.type === "Polygon" ? [state.geometry.coordinates as number[][][]] : state.geometry.coordinates as number[][][][];
  const outline = polygons.flatMap((polygon) => polygon.map((ring) => ring.map((coordinate, index) => {
    const point = project(coordinate[0], coordinate[1]);
    return `${index === 0 ? "M" : "L"}${point.x.toFixed(2)},${point.y.toFixed(2)}`;
  }).join(" ") + " Z")).join(" ");
  const source = planningDemoHospitals[0].hospital;
  const origin = project(source.longitude, source.latitude);
  const destinations = allocations.map((allocation) => ({
    allocation,
    hospital: planningDemoHospitals.find((item) => item.hospital.cnesCode === allocation.hospital.cnesCode)?.hospital,
  })).filter((item): item is { allocation: typeof allocations[number]; hospital: HospitalRegistration } => Boolean(item.hospital));
  return <div className="planning-map-frame">
    <svg viewBox={`0 0 ${width} ${height}`} role="img" aria-label="Mapa geográfico de Santa Catarina com marcadores ilustrativos dos hospitais do cenário" preserveAspectRatio="xMidYMid meet">
      <defs><linearGradient id="planning-map-fill" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stopColor="#edf3ed" /><stop offset="100%" stopColor="#dce8dd" /></linearGradient></defs>
      <path d={outline} fill="url(#planning-map-fill)" stroke="#78917e" strokeWidth="2.2" fillRule="evenodd" strokeLinejoin="round" />
      <text x={width / 2} y="22" textAnchor="middle" fill="#53675a" fontSize="11" fontWeight="800" letterSpacing="2">SANTA CATARINA</text>
      {destinations.map(({ allocation, hospital }) => {
        const target = project(hospital.longitude, hospital.latitude);
        const anchor = target.x > width * .68 ? "end" : "start";
        const labelX = anchor === "end" ? target.x - 15 : target.x + 15;
        return <g key={hospital.cnesCode}>
          <line x1={origin.x} y1={origin.y} x2={target.x} y2={target.y} stroke="#6f927c" strokeWidth="2" strokeDasharray="5 6" opacity=".9" />
          <circle cx={target.x} cy={target.y} r="13" fill="#24734a" stroke="#fff" strokeWidth="3" />
          <text x={target.x} y={target.y + 4} textAnchor="middle" fill="#fff" fontSize="10" fontWeight="800">{allocation.incomingBeds}</text>
          <text x={labelX} y={target.y - 15} textAnchor={anchor} fill="#294533" fontSize="10" fontWeight="700">{hospital.name.replace("Hospital receptor · ", "")}</text>
        </g>;
      })}
      <circle cx={origin.x} cy={origin.y} r="15" fill="#b42318" stroke="#fff" strokeWidth="3" />
      <text x={origin.x} y={origin.y + 4} textAnchor="middle" fill="#fff" fontSize="10" fontWeight="800">O</text>
      <text x={origin.x + 18} y={origin.y + 25} fill="#8f251d" fontSize="11" fontWeight="800">Origem</text>
    </svg>
    <div className="planning-map-legend"><span><i className="planning-map-dot origin" /> Origem</span><span><i className="planning-map-dot destination" /> Destinos</span><span className="planning-map-distance">Linhas indicam distância em linha reta</span></div>
    <p className="planning-map-caption">Hospitais e coordenadas fictícios, usados somente para demonstrar a distribuição. O mapa não representa unidades reais nem rotas rodoviárias.</p>
  </div>;
}

function PlanningVisualReport({ allocations, sourceOccupied, sourceTotal, distributed, bedTypeLabel }: {
  allocations: ReturnType<typeof distributePatientsAcrossHospitals>["allocations"];
  sourceOccupied: number;
  sourceTotal: number;
  distributed: number;
  bedTypeLabel: string;
}) {
  const rows = [
    { name: "Hospital de origem", before: sourceOccupied, after: sourceOccupied - distributed, total: sourceTotal },
    ...allocations.map((item) => ({ name: item.hospital.name.replace("Hospital receptor · ", ""), before: item.occupiedBedsBefore, after: item.occupiedBedsAfter, total: item.hospital.beds[item.bedType] })),
  ];
  return <article style={{ marginTop: 18, padding: 16, border: "1px solid #e5e9e4", borderRadius: 12 }}>
    <div className="panel-head" style={{ padding: 0, marginBottom: 14 }}><div><h3 style={{ margin: 0 }}>Relatório visual do cenário</h3><p>{bedTypeLabel} · ocupação comparada antes e depois da simulação.</p></div></div>
    <div style={{ display: "grid", gap: 14 }}>
      {rows.map((row) => <div key={row.name} style={{ display: "grid", gap: 6 }}>
        <div style={{ display: "flex", justifyContent: "space-between", gap: 8, fontSize: 12 }}><b>{row.name}</b><span style={{ color: "#657168" }}>{row.before}/{row.total} → {row.after}/{row.total}</span></div>
        <div style={{ display: "grid", gridTemplateColumns: "minmax(0, 1fr) 48px", alignItems: "center", gap: 8 }}>
          <div aria-label={`${row.name}: ocupação antes ${(row.before / row.total * 100).toFixed(1)}%, depois ${(row.after / row.total * 100).toFixed(1)}%`} style={{ display: "grid", gap: 4 }}>
            <div style={{ height: 9, borderRadius: 99, background: "#edf0ec", overflow: "hidden" }}><div style={{ width: Math.min(100, row.before / row.total * 100) + "%", height: "100%", background: "#a8b2aa", borderRadius: 99 }} /></div>
            <div style={{ height: 9, borderRadius: 99, background: "#edf0ec", overflow: "hidden" }}><div style={{ width: Math.min(100, row.after / row.total * 100) + "%", height: "100%", background: row.after / row.total > .85 ? "#b42318" : row.after / row.total >= .75 ? "#bd8500" : "#24734a", borderRadius: 99 }} /></div>
          </div>
          <span style={{ color: "#657168", fontSize: 10 }}>Antes<br/>Depois</span>
        </div>
      </div>)}
    </div>
    <div style={{ display: "flex", flexWrap: "wrap", gap: 12, marginTop: 12, fontSize: 10, color: "#68736c" }}><span>■ Antes</span><span style={{ color: "#24734a" }}>■ Depois: Normal</span><span style={{ color: "#bd8500" }}>■ Atenção</span><span style={{ color: "#b42318" }}>■ Crítico</span></div>
  </article>;
}

const PLANNING_HISTORY_KEY = "sauru.planning.simulation-history.v1";

export function Desafio11PlanningPage({ initialIntent = null, onClearIntent }: { initialIntent?: PlanningIntent | null; onClearIntent?: () => void }) {
  const [bedType, setBedType] = useState<BedType>(initialIntent?.bedType ?? "clinical");
  const [incomingBeds, setIncomingBeds] = useState(20);
  const [planningMode, setPlanningMode] = useState<"manual" | "assisted">(initialIntent ? "assisted" : "manual");
  const [planningGoal, setPlanningGoal] = useState<"below_85" | "at_75">(initialIntent?.goal ?? "below_85");
  const [scenarioPreset, setScenarioPreset] = useState<"baseline" | "pressure" | "limited">("baseline");
  const [sourceOccupied, setSourceOccupied] = useState(90);
  const [candidateOccupancies, setCandidateOccupancies] = useState([50, 70, 65]);
  const [distribution, setDistribution] = useState<ReturnType<typeof distributePatientsAcrossHospitals> | null>(null);
  const [error, setError] = useState("");
  const [planningNotice, setPlanningNotice] = useState("");
  const [history, setHistory] = useState<PlanningHistoryEntry[]>(() => {
    try { const stored = localStorage.getItem(PLANNING_HISTORY_KEY); return stored ? (JSON.parse(stored) as PlanningHistoryEntry[]).slice(0, 10) : []; }
    catch { return []; }
  });

  useEffect(() => {
    try { localStorage.setItem(PLANNING_HISTORY_KEY, JSON.stringify(history)); } catch { /* Storage may be unavailable. */ }
  }, [history]);

  useEffect(() => {
    if (!initialIntent) return;
    setBedType(initialIntent.bedType);
    setPlanningMode("assisted");
    setPlanningGoal(initialIntent.goal);
    setDistribution(null);
    setError("");
    setPlanningNotice("");
  }, [initialIntent]);

  const applyScenarioPreset = (preset: "baseline" | "pressure" | "limited", selectedBedType: BedType = bedType) => {
    const values = {
      baseline: { clinical: { source: 90, candidates: [50, 70, 65], incoming: 20 }, adult_icu: { source: 18, candidates: [8, 14, 13], incoming: 10 } },
      pressure: { clinical: { source: 96, candidates: [78, 80, 82], incoming: 20 }, adult_icu: { source: 19, candidates: [15, 16, 17], incoming: 5 } },
      limited: { clinical: { source: 92, candidates: [80, 78, 76], incoming: 20 }, adult_icu: { source: 18, candidates: [16, 15, 15], incoming: 10 } },
    }[preset][selectedBedType];
    setScenarioPreset(preset);
    setSourceOccupied(values.source);
    setCandidateOccupancies(values.candidates);
    setIncomingBeds(values.incoming);
    setDistribution(null);
    setError("");
    setPlanningNotice("");
  };

  const source = planningDemoHospitals[0];
  const totalBeds = source.hospital.beds[bedType];
  const sourceStatus = Number.isInteger(sourceOccupied) && sourceOccupied >= 0 && sourceOccupied <= totalBeds ? classifyOccupancy(sourceOccupied, totalBeds) : null;
  const bedTypeLabel = bedType === "clinical" ? "Leitos clínicos" : "UTI adulto";
  const candidates = planningDemoHospitals.slice(1).map((demo, index) => buildDemoOccupancy(demo, bedType, candidateOccupancies[index]));
  const origin = buildDemoOccupancy(source, bedType, sourceOccupied);
  const candidateStatusCounts = candidateOccupancies.reduce((counts, occupied, index) => {
    const total = planningDemoHospitals[index + 1].hospital.beds[bedType];
    if (!Number.isInteger(occupied) || occupied < 0 || occupied > total) counts.invalid += 1;
    else counts[classifyOccupancy(occupied, total)] += 1;
    return counts;
  }, { normal: 0, attention: 0, critical: 0, invalid: 0 });
  const calculateDistribution = (quantity: number) => distributePatientsAcrossHospitals({ alert: origin, candidates, incomingBeds: quantity, limit: 3 });

  const runSimulation = () => {
    setPlanningMode("manual");
    setError("");
    setPlanningNotice("");
    setDistribution(null);
    try {
      const validationError = validatePlanningInputs({
        bedType, incomingBeds, sourceOccupied, sourceTotal: totalBeds,
        candidateOccupancies,
        candidateTotals: planningDemoHospitals.slice(1).map((demo) => demo.hospital.beds[bedType]),
      });
      if (validationError) throw new Error(validationError);
      const result = calculateDistribution(incomingBeds);
      setDistribution(result);
      const entry: PlanningHistoryEntry = {
        id: String(Date.now()), createdAt: new Date().toISOString(), bedType, sourceOccupied, incomingBeds,
        allocations: result.allocations.map((item) => ({ hospitalName: item.hospital.name, incomingBeds: item.incomingBeds, distanceKm: item.distanceKm, occupancyPercentAfter: item.occupancyPercentAfter })),
        unallocatedBeds: result.unallocatedBeds,
      };
      setHistory((current) => [entry, ...current].slice(0, 10));
      if (result.unallocatedBeds > 0) setError(result.unallocatedBeds + " paciente(s) não puderam ser distribuídos sem violar os critérios de capacidade.");
      else if (result.allocations.length === 0) setError("Nenhum hospital elegível foi encontrado para este cenário.");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "Não foi possível calcular a distribuição.");
    }
  };

  const runAutomaticPlanning = () => {
    setError("");
    setPlanningNotice("");
    setDistribution(null);
    try {
      if (sourceStatus !== "critical") throw new Error("O planejamento automático é acionado para uma origem em situação Crítica, acima de 85% de ocupação.");
      const recommendedTransfers = calculateAutomaticTransferQuantity(sourceOccupied, totalBeds, planningGoal);
      if (recommendedTransfers === 0) throw new Error("A origem já está dentro da faixa escolhida. Não há transferência automática necessária.");
      const validationError = validatePlanningInputs({
        bedType, incomingBeds: recommendedTransfers, sourceOccupied, sourceTotal: totalBeds,
        candidateOccupancies, candidateTotals: planningDemoHospitals.slice(1).map((demo) => demo.hospital.beds[bedType]),
      });
      if (validationError) throw new Error(validationError);
      const result = calculateDistribution(recommendedTransfers);
      setPlanningMode("assisted");
      setIncomingBeds(recommendedTransfers);
      setDistribution(result);
      const entry: PlanningHistoryEntry = {
        id: String(Date.now()), createdAt: new Date().toISOString(), bedType, sourceOccupied, incomingBeds: recommendedTransfers,
        allocations: result.allocations.map((item) => ({ hospitalName: item.hospital.name, incomingBeds: item.incomingBeds, distanceKm: item.distanceKm, occupancyPercentAfter: item.occupancyPercentAfter })),
        unallocatedBeds: result.unallocatedBeds,
      };
      setHistory((current) => [entry, ...current].slice(0, 10));
      if (result.unallocatedBeds > 0) setError(`O plano identificou ${recommendedTransfers} transferência(s) necessárias, mas ${result.unallocatedBeds} não encontraram destino elegível. Nenhuma regra de segurança foi flexibilizada.`);
      else setPlanningNotice("Plano automático gerado. Revise os destinos, as justificativas e o impacto antes de considerar qualquer decisão.");
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "Não foi possível gerar o planejamento automático.");
    }
  };

  const resetSimulation = () => {
    setPlanningMode("manual"); setPlanningGoal("below_85"); setScenarioPreset("baseline"); setPlanningNotice("");
    setBedType("clinical"); setSourceOccupied(90); setCandidateOccupancies([50, 70, 65]); setIncomingBeds(20); setDistribution(null); setError(""); onClearIntent?.();
  };

  const exportCsv = () => {
    if (!distribution) return;
    const rows = distribution.allocations.map((item) => ({
      hospital: item.hospital.name, received: item.incomingBeds, before: item.occupiedBedsBefore,
      after: item.occupiedBedsAfter, total: item.hospital.beds[bedType], distanceKm: item.distanceKm,
    }));
    const csv = buildPlanningReportCsv(rows, bedTypeLabel, distribution.unallocatedBeds);
    const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
    const anchor = document.createElement("a"); anchor.href = url; anchor.download = "sauru-planejamento-realocacao.csv"; anchor.click(); URL.revokeObjectURL(url);
  };

  const scenarioComparisons = [10, 20, 30].map((quantity) => {
    try { return { quantity, result: calculateDistribution(quantity) }; }
    catch { return { quantity, result: null }; }
  });

  return <div className="planning-workspace">
    <style>{ "@media print { .sidebar, header, .mobile-menu, button { display: none !important; } .app-shell > main { margin: 0 !important; width: 100% !important; } .page-content { padding: 0 !important; } .panel { break-inside: avoid; box-shadow: none !important; } body { background: #fff !important; } }" }</style>
    <SectionHeading eyebrow="PLANEJAMENTO DA REDE" title="Realocação de leitos" description="Planeje cenários de transferência, distribua pacientes entre hospitais elegíveis e compare o impacto na capacidade da rede." action={<div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}><button className="outline-btn" onClick={() => window.print()}>Imprimir / PDF</button><button className="outline-btn" onClick={resetSimulation}>Restaurar</button></div>} />
    <Note><strong>Modo demonstrativo.</strong> Hospitais, CNES, capacidades, ocupações e coordenadas são fictícios. O histórico fica salvo somente neste navegador. Nenhuma simulação consulta disponibilidade real, substitui regulação ou autoriza transferências.</Note>
    {initialIntent && <div className="planning-intent-banner"><Icon name="activity" /><div><b>Pedido recebido do assistente</b><p>{initialIntent.interpretation}</p><small>Confiança da interpretação: {initialIntent.confidence === "high" ? "alta" : initialIntent.confidence === "medium" ? "média" : "baixa"}. Revise os parâmetros e os hospitais antes de calcular.</small></div></div>}

    <section className="metric-grid">
      <Metric label="Hospitais no cenário" value="4" note="1 origem e 3 candidatos" />
      <Metric label="Tipos de leito" value="2" note="Clínico e UTI adulto" />
      <Metric label="Limite de recebimento" value="< 85%" note="Obrigatório após alocação" />
      <Metric label="Destinos por cenário" value="Até 3" note="Mais próximos elegíveis" />
    </section>

    <section className="panel" style={{ padding: 22, marginBottom: 20 }}>
      <div className="planning-preset-row"><label className="select-wrap"><span>Perfil demonstrativo</span><select value={scenarioPreset} onChange={(event) => applyScenarioPreset(event.target.value as "baseline" | "pressure" | "limited")}><option value="baseline">Cenário-base</option><option value="pressure">Pressão regional</option><option value="limited">Capacidade limitada</option></select></label><p>Os perfis alteram apenas as ocupações fictícias. Todos os valores continuam editáveis.</p></div>
      <div className="panel-head"><div><h2>Configurar cenário de transferência</h2><p>Os resultados e indicadores são recalculados conforme os parâmetros escolhidos.</p></div><span className="eyebrow">SIMULAÇÃO</span></div>
      <div className="planning-mode-switch" role="group" aria-label="Modo de planejamento">
        <button type="button" className={planningMode === "manual" ? "active" : ""} aria-pressed={planningMode === "manual"} onClick={() => { setPlanningMode("manual"); setDistribution(null); setError(""); setPlanningNotice(""); }}>
          <span className="planning-mode-icon">M</span><span><b>Planejamento manual</b><small>Defina a quantidade e simule</small></span>
        </button>
        <button type="button" className={planningMode === "assisted" ? "active" : ""} aria-pressed={planningMode === "assisted"} onClick={() => { setPlanningMode("assisted"); setDistribution(null); setError(""); setPlanningNotice(""); }}>
          <span className="planning-mode-icon ai">✦</span><span><b>Planejamento com IA</b><small>Gere uma proposta automaticamente</small></span>
        </button>
      </div>
      {planningMode === "assisted" && <div className="planning-assistant-intro">
        <div><span className="planning-ai-kicker">ASSISTENTE DE PLANEJAMENTO · DEMONSTRAÇÃO</span><h3>Qual resultado a proposta deve buscar?</h3><p>O sistema calcula o volume necessário, aplica as regras de elegibilidade e apresenta uma proposta explicável para sua revisão. Neste protótipo, a “IA” é um motor demonstrativo determinístico, sem conexão com um modelo externo.</p><ul className="planning-assistant-rules"><li>Prioriza hospitais da mesma região de saúde e do mesmo tipo de leito.</li><li>Somente destinos em status Normal, mantendo ocupação abaixo de 85% após receber pacientes.</li><li>Ordena por distância em linha reta, usa até três destinos e explica pacientes não alocados.</li></ul></div>
        <label><span>Objetivo da distribuição</span><select value={planningGoal} onChange={(event) => { setPlanningGoal(event.target.value as "below_85" | "at_75"); setDistribution(null); setError(""); }}><option value="below_85">Reduzir a origem para abaixo de 85%</option><option value="at_75">Buscar ocupação de até 75% na origem</option></select></label>
      </div>}
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 14, marginTop: 18 }}>
        <label style={{ display: "grid", gap: 9, padding: 16, border: "1px solid #e4e8e2", borderRadius: 14, background: "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>Tipo de leito</span>
          <select value={bedType} onChange={(event) => { const next = event.target.value as BedType; setBedType(next); applyScenarioPreset(scenarioPreset, next); }} style={{ width: "100%", minHeight: 44, border: "1px solid #d9dfd8", borderRadius: 9, padding: "0 12px", background: "#fff", color: "#203d30", fontWeight: 600 }}><option value="clinical">Leitos clínicos</option><option value="adult_icu">UTI adulto</option></select>
        </label>
        <div style={{ display: "grid", gap: 9, padding: 16, border: "1px solid #e4e8e2", borderRadius: 14, background: "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>Pacientes a transferir</span>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <button type="button" aria-label="Diminuir pacientes" className="outline-btn" disabled={incomingBeds <= 1} onClick={() => { setIncomingBeds((value) => Math.max(1, value - 1)); setDistribution(null); }} style={{ width: 42, height: 42, padding: 0, fontSize: 20 }}>−</button>
            <input aria-label="Pacientes a transferir" type="number" min="1" max={sourceOccupied} step="1" value={incomingBeds} onChange={(event) => { setIncomingBeds(Number(event.target.value)); setDistribution(null); }} style={{ width: "100%", minWidth: 0, height: 48, border: "1px solid #d9dfd8", borderRadius: 10, background: "#fff", color: "#203d30", fontSize: 24, fontWeight: 750, textAlign: "center" }} />
            <button type="button" aria-label="Aumentar pacientes" className="outline-btn" disabled={incomingBeds >= sourceOccupied} onClick={() => { setIncomingBeds((value) => Math.min(sourceOccupied, value + 1)); setDistribution(null); }} style={{ width: 42, height: 42, padding: 0, fontSize: 20 }}>+</button>
          </div>
          <span style={{ color: "#68736c", fontSize: 12 }}>Pacientes que sairão do hospital de origem.</span>
        </div>
        <div style={{ display: "grid", gap: 9, padding: 16, border: "1px solid " + (sourceStatus ? occupancyTone(sourceStatus).border : "#e4e8e2"), borderRadius: 14, background: sourceStatus ? occupancyTone(sourceStatus).background : "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, textTransform: "uppercase" }}>Ocupação na origem</span>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <input aria-label={"Leitos ocupados na origem de " + totalBeds + " leitos"} type="number" min="0" max={totalBeds} step="1" value={sourceOccupied} onChange={(event) => { setSourceOccupied(Number(event.target.value)); setDistribution(null); }} style={{ width: 104, height: 46, border: "1px solid " + (sourceStatus ? occupancyTone(sourceStatus).border : "#d9dfd8"), borderRadius: 9, padding: "0 10px", background: "#fff", color: "#203d30", fontSize: 20, fontWeight: 750, textAlign: "center" }} />
            <span style={{ color: "#68736c", fontSize: 13 }}>de {totalBeds} leitos</span>
          </div>
          <OccupancyVisual occupied={sourceOccupied} total={totalBeds} />
        </div>
      </div>

      <div style={{ marginTop: 24 }}>
        <div className="panel-head" style={{ padding: 0, marginBottom: 10 }}><div><h2>Hospitais candidatos</h2><p>Edite a ocupação para recalcular a capacidade residual.</p></div></div>
        <div style={{ display: "flex", flexWrap: "wrap", gap: 8, marginBottom: 12 }}>
          <span style={{ padding: "5px 9px", borderRadius: 20, background: "#e8f5ec", color: "#24734a", fontSize: 11, fontWeight: 700 }}>{candidateStatusCounts.normal} Normal</span>
          <span style={{ padding: "5px 9px", borderRadius: 20, background: "#fff5d9", color: "#946200", fontSize: 11, fontWeight: 700 }}>{candidateStatusCounts.attention} Atenção</span>
          <span style={{ padding: "5px 9px", borderRadius: 20, background: "#fff0ee", color: "#b42318", fontSize: 11, fontWeight: 700 }}>{candidateStatusCounts.critical} Crítico</span>
          {candidateStatusCounts.invalid > 0 && <span style={{ padding: "5px 9px", borderRadius: 20, background: "#f2f3f1", color: "#68736c", fontSize: 11, fontWeight: 700 }}>{candidateStatusCounts.invalid} Inválido</span>}
        </div>
        {(candidateStatusCounts.attention > 0 || candidateStatusCounts.critical > 0) && <div role="status" style={{ padding: 11, borderRadius: 9, background: "#fff5d9", color: "#805c12", fontSize: 11, marginBottom: 12 }}>Atenção: hospitais em Atenção ou Crítico não podem receber pacientes neste cenário. A capacidade residual deles é considerada zero.</div>}
        <div style={{ display: "grid", gap: 10 }}>
          {planningDemoHospitals.slice(1).map((demo, index) => {
            const total = demo.hospital.beds[bedType], occupied = candidateOccupancies[index];
            const valid = Number.isInteger(occupied) && occupied >= 0 && occupied <= total;
            const status = valid ? classifyOccupancy(occupied, total) : null;
            const maxReceivable = status === "normal" ? Math.max(0, Math.ceil(total * .85) - 1 - occupied) : 0;
            return <div key={demo.hospital.cnesCode} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(145px, 1fr))", gap: 14, alignItems: "center", padding: 14, border: "1px solid #e8ebe6", borderRadius: 12, background: "#fff" }}>
              <div><b style={{ color: "#263c30", fontSize: 13 }}>{demo.hospital.name}</b><small style={{ display: "block", color: "#879087", marginTop: 4 }}>CNES demonstrativo · {demo.hospital.cnesCode}</small></div>
              <label style={{ display: "grid", gap: 5, color: "#68736c", fontSize: 11 }}>Leitos ocupados<input aria-label={"Leitos ocupados em " + demo.hospital.name} type="number" min="0" max={total} value={occupied} onChange={(event) => { setCandidateOccupancies((current) => current.map((value, itemIndex) => itemIndex === index ? Number(event.target.value) : value)); setDistribution(null); }} style={{ width: 88, height: 38, padding: "0 8px", border: "1px solid " + (status ? occupancyTone(status).border : "#d9ddda"), borderRadius: 8, background: "#fff", color: "#203d30", fontWeight: 700 }} /></label>
              <OccupancyVisual occupied={occupied} total={total} compact />
              <div style={{ textAlign: "right" }}><small style={{ display: "block", color: "#89918a", fontSize: 10 }}>Pode receber até</small><b style={{ color: maxReceivable > 0 ? "#24734a" : "#b42318", fontSize: 18 }}>{maxReceivable}</b><small style={{ display: "block", color: "#89918a", fontSize: 10 }}>pacientes</small></div>
            </div>;
          })}
        </div>
      </div>
      <div className="planning-actions" style={{ display: "flex", flexWrap: "wrap", gap: 10, marginTop: 20 }}><button className="primary-btn" onClick={planningMode === "manual" ? runSimulation : runAutomaticPlanning}>{planningMode === "manual" ? "Calcular distribuição" : "Gerar plano automático"} <Icon name="arrow" /></button><button className="outline-btn" onClick={resetSimulation}>Restaurar cenário</button></div>
      {error && <div role="alert" className="demo-note" style={{ marginTop: 16 }}><Icon name="info" /><span>{error}</span></div>}
      {planningNotice && <div role="status" className="planning-success-note">{planningNotice}</div>}
    </section>

    <section className="panel" style={{ padding: 22, marginBottom: 20 }}>
      <div className="panel-head"><div><h2>Comparação de cenários</h2><p>Compare volumes diferentes com os parâmetros atuais.</p></div></div>
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(190px, 1fr))", gap: 12, marginTop: 12 }}>
        {scenarioComparisons.map(({ quantity, result }) => <article key={quantity} style={{ padding: 16, border: "1px solid #e5e9e4", borderRadius: 12, background: "#fbfcfa" }}>
          <small style={{ color: "#7c877e", fontWeight: 700 }}>CENÁRIO · {quantity} PACIENTES</small>
          {result ? <><div style={{ fontSize: 25, fontWeight: 800, color: result.unallocatedBeds === 0 ? "#24734a" : "#b42318", margin: "8px 0" }}>{quantity - result.unallocatedBeds}/{quantity}</div><p style={{ color: "#68736c", fontSize: 11 }}>Pacientes distribuídos</p><div style={{ display: "flex", flexWrap: "wrap", gap: 5, marginTop: 10 }}>{result.allocations.map((item) => <span key={item.hospital.cnesCode} style={{ padding: "4px 7px", borderRadius: 6, background: "#e8f5ec", color: "#24734a", fontSize: 10 }}>{item.hospital.name.split("· ")[1]}: {item.incomingBeds}</span>)}</div>{result.unallocatedBeds > 0 && <small style={{ color: "#b42318", display: "block", marginTop: 8 }}>{result.unallocatedBeds} sem destino</small>}</> : <p style={{ color: "#b42318", fontSize: 11, marginTop: 10 }}>Cenário inválido para a ocupação informada.</p>}
          <button className="outline-btn" style={{ marginTop: 12 }} onClick={() => { setIncomingBeds(quantity); setDistribution(null); setError(""); }}>Usar cenário</button>
        </article>)}
      </div>
    </section>

    {distribution && <section className="scenario-results" style={{ marginBottom: 20 }}>
      <article className="panel" style={{ padding: 22 }}>
        <div className="panel-head"><div><h2>{planningMode === "assisted" ? "Proposta automática de realocação" : "Plano de distribuição"}</h2><p>{planningMode === "assisted" ? (planningGoal === "at_75" ? "Objetivo: buscar até 75% de ocupação na origem." : "Objetivo: reduzir a ocupação da origem para abaixo de 85%.") + " Proposta determinística e demonstrativa; confira os critérios antes de revisar o cenário." : "Alocação pelos hospitais elegíveis mais próximos, respeitando o limite de 85%."}</p></div><div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}><button className="outline-btn" onClick={exportCsv}>Exportar CSV</button><button className="outline-btn" onClick={() => window.print()}>Imprimir / PDF</button></div></div>
        <div className="metric-grid" style={{ marginTop: 14 }}><Metric label="Pacientes solicitados" value={String(incomingBeds)} note="Transferência simulada" /><Metric label="Distribuídos" value={String(incomingBeds - distribution.unallocatedBeds)} note="Entre até 3 destinos" /><Metric label="Sem destino" value={String(distribution.unallocatedBeds)} note="Capacidade insuficiente" /><Metric label="Hospitais receptores" value={String(distribution.allocations.length)} note="Elegíveis por distância" /><Metric label="Ocupação da origem após" value={((sourceOccupied - (incomingBeds - distribution.unallocatedBeds)) / totalBeds * 100).toFixed(1).replace(".", ",") + "%"} note={(sourceOccupied - (incomingBeds - distribution.unallocatedBeds)) + " de " + totalBeds + " leitos ocupados"} /></div>
        <PlanningVisualReport allocations={distribution.allocations} sourceOccupied={sourceOccupied} sourceTotal={totalBeds} distributed={incomingBeds - distribution.unallocatedBeds} bedTypeLabel={bedTypeLabel} />
        <article style={{ marginTop: 18, padding: 16, border: "1px solid #dce5dc", borderRadius: 12, background: "#f8fbf8" }}>
          <div className="panel-head" style={{ padding: 0, marginBottom: 12 }}><div><h3 style={{ margin: 0 }}>Impacto da realocação</h3><p>Comparação da ocupação de cada unidade antes e depois da simulação.</p></div></div>
          <div style={{ display: "grid", gap: 10 }}>
            <div style={{ display: "grid", gridTemplateColumns: "minmax(150px, 1.4fr) repeat(2, minmax(100px, 1fr))", gap: 10, alignItems: "center", padding: 11, borderRadius: 9, background: "#fff" }}>
              <b>Origem · cenário A</b>
              <span style={{ color: "#68736c", fontSize: 12 }}>Antes: {sourceOccupied}/{totalBeds} ({(sourceOccupied / totalBeds * 100).toFixed(1).replace(".", ",")}%)</span>
              <b style={{ color: "#24734a", fontSize: 12 }}>Depois: {sourceOccupied - (incomingBeds - distribution.unallocatedBeds)}/{totalBeds} ({((sourceOccupied - (incomingBeds - distribution.unallocatedBeds)) / totalBeds * 100).toFixed(1).replace(".", ",")}%)</b>
            </div>
            {distribution.allocations.map((item) => <div key={item.hospital.cnesCode} style={{ display: "grid", gridTemplateColumns: "minmax(150px, 1.4fr) repeat(2, minmax(100px, 1fr))", gap: 10, alignItems: "center", padding: 11, borderRadius: 9, background: "#fff" }}>
              <b>{item.hospital.name.replace("Hospital receptor · ", "")}</b>
              <span style={{ color: "#68736c", fontSize: 12 }}>Antes: {item.occupiedBedsBefore}/{item.hospital.beds[bedType]}</span>
              <b style={{ color: "#24734a", fontSize: 12 }}>Depois: {item.occupiedBedsAfter}/{item.hospital.beds[bedType]} ({item.occupancyPercentAfter.toFixed(1).replace(".", ",")}%)</b>
            </div>)}
          </div>
          {distribution.unallocatedBeds > 0 && <p style={{ margin: "12px 0 0", color: "#9d2c22", fontSize: 12 }}>{distribution.unallocatedBeds} pacientes permanecem sem destino elegível; eles não foram subtraídos da ocupação da origem.</p>}
        </article>
        {distribution.allocations.length > 0 ? <div style={{ display: "grid", gap: 12, marginTop: 18 }}>
          {distribution.allocations.map((item) => <div key={item.hospital.cnesCode} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(160px, 1fr))", gap: 14, alignItems: "center", padding: 15, border: "1px solid #e4eae4", borderRadius: 12 }}>
            <div><b>{item.hospital.name}</b><small style={{ display: "block", color: "#89918a", marginTop: 4 }}>{item.distanceKm.toFixed(1).replace(".", ",")} km · {item.incomingBeds} pacientes recebidos</small><small style={{ display: "block", color: "#53675a", marginTop: 5 }}>Justificativa: destino na mesma região e com o mesmo tipo de leito, status Normal antes do recebimento, capacidade para permanecer abaixo de 85% e menor distância entre os elegíveis selecionados.</small></div>
            <div><small style={{ display: "block", color: "#89918a", marginBottom: 5 }}>Ocupação após transferência</small><OccupancyVisual occupied={item.occupiedBedsAfter} total={item.hospital.beds[bedType]} compact /></div>
            <div style={{ textAlign: "right" }}><small style={{ color: "#89918a" }}>Antes → depois</small><b style={{ display: "block", fontSize: 17 }}>{item.occupiedBedsBefore} → {item.occupiedBedsAfter}</b><small style={{ color: "#24734a" }}>+{item.incomingBeds} leitos</small></div>
          </div>)}
        </div> : <div className="demo-note" style={{ marginTop: 16 }}>Nenhum hospital atende aos critérios de elegibilidade.</div>}
        <div style={{ marginTop: 18, padding: 14, border: "1px solid #e5e9e4", borderRadius: 12 }}>
          <b style={{ fontSize: 13 }}>Justificativa dos demais candidatos</b>
          <div style={{ display: "grid", gap: 8, marginTop: 10 }}>
            {planningDemoHospitals.slice(1).filter((demo) => !distribution.allocations.some((item) => item.hospital.cnesCode === demo.hospital.cnesCode)).map((demo) => {
              const originalIndex = planningDemoHospitals.findIndex((item) => item.hospital.cnesCode === demo.hospital.cnesCode) - 1;
              const occupied = candidateOccupancies[originalIndex];
              const total = demo.hospital.beds[bedType];
              const valid = Number.isInteger(occupied) && occupied >= 0 && occupied <= total;
              const status = valid ? classifyOccupancy(occupied, total) : null;
              const capacity = status === "normal" ? Math.max(0, Math.ceil(total * .85) - 1 - occupied) : 0;
              const reason = !valid ? "Ocupação inválida para a capacidade cadastrada."
                : status !== "normal" ? "Não elegível: o hospital não está em status Normal."
                : capacity === 0 ? "Não elegível: não há capacidade para receber pacientes e permanecer abaixo de 85%."
                : distribution.allocations.length >= 3 ? "Fora do limite de três destinos."
                : "Não recebeu pacientes porque a demanda foi atendida pelos destinos mais próximos.";
              return <div key={demo.hospital.cnesCode} style={{ display: "flex", justifyContent: "space-between", gap: 12, padding: 9, borderRadius: 8, background: "#fafbf9", fontSize: 11 }}>
                <b>{demo.hospital.name.replace("Hospital receptor · ", "")}</b><span style={{ color: "#68736c", textAlign: "right" }}>{reason}</span>
              </div>;
            })}
          </div>
        </div>
        {distribution.unallocatedBeds > 0 && <div role="alert" style={{ marginTop: 14, padding: 14, borderRadius: 10, background: "#fff0ee", color: "#9d2c22" }}><b>Capacidade insuficiente:</b> {distribution.unallocatedBeds} pacientes não puderam ser distribuídos sem relaxar os critérios.</div>}
      </article>
      {distribution.allocations.length > 0 && <article className="panel planning-map-panel" style={{ padding: 22 }}><div className="panel-head"><div><h2>Mapa de Santa Catarina · cenário ilustrativo</h2><p>Contorno geográfico estadual e posições fictícias dos hospitais.</p></div></div><DistributionMap allocations={distribution.allocations} /></article>}
    </section>}

    <section className="panel" style={{ padding: 22, marginBottom: 20 }}>
      <div className="panel-head"><div><h2>Histórico de simulações</h2><p>Últimos 10 cenários, salvos localmente neste navegador.</p></div><button className="text-btn" onClick={() => setHistory([])} disabled={history.length === 0}>Limpar histórico</button></div>
      {history.length === 0 ? <p style={{ color: "#7c877e", padding: 14 }}>Nenhuma simulação salva ainda.</p> : <div style={{ display: "grid", gap: 8, marginTop: 12 }}>
        {history.map((entry) => <div key={entry.id} style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(145px, 1fr))", gap: 10, alignItems: "center", padding: 12, border: "1px solid #e8ebe6", borderRadius: 10 }}>
          <div><b style={{ fontSize: 12 }}>{entry.incomingBeds} pacientes · {entry.bedType === "clinical" ? "Clínico" : "UTI adulto"}</b><small style={{ display: "block", color: "#89918a", marginTop: 3 }}>{new Date(entry.createdAt).toLocaleString("pt-BR")}</small></div>
          <span style={{ fontSize: 11, color: "#68736c" }}>Origem: {entry.sourceOccupied} ocupados</span>
          <span style={{ fontSize: 11, color: entry.unallocatedBeds ? "#b42318" : "#24734a" }}>{entry.incomingBeds - entry.unallocatedBeds}/{entry.incomingBeds} distribuídos</span>
          <span style={{ fontSize: 11, color: "#68736c" }}>{entry.allocations.map((item) => item.hospitalName.split("· ")[1] + ": " + item.incomingBeds).join(" · ") || "Sem destinos"}</span>
        </div>)}
      </div>}
    </section>

    <section className="data-disclaimer" style={{ marginTop: 20 }}><div><Icon name="info" /></div><span><h3>Critérios, limitações e uso responsável</h3><p>A distribuição considera hospitais da mesma região, mesmo tipo de leito, status Normal antes de receber pacientes, distância em linha reta e ocupação estritamente abaixo de 85% depois da alocação. O algoritmo prioriza o destino mais próximo e utiliza até três hospitais. Cenários, mapa e histórico são demonstrativos; a execução real depende de cadastro e ocupação validados, compatibilidade clínica, regulação, equipe, transporte, aceite do hospital receptor e autorização humana.</p></span></section>
  </div>;
}
