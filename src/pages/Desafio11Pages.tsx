import { useMemo, useState } from "react";
import type { ReactNode } from "react";
import stateBoundaries from "../data/ibge/states.json";
import { Icon } from "../components/Icon";
import {
  getAdmissionsSeries,
  getDesafio11Coverage,
  getDesafio11Municipalities,
  getDesafio11Municipality,
  getDesafio11Period,
  getDistanceKm,
  getHistoricalPatientFlows,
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
    <SectionHeading eyebrow="ANÁLISE TEMPORAL" title="Série histórica" description="Evolução observada das internações na base local. Não é uma previsão futura." action={<select value={city.code} onChange={(event) => selectCity(event.target.value)}>{[...cities].sort((a,b)=>a.name.localeCompare(b.name,"pt-BR")).map((item)=><option key={item.code} value={item.code}>{item.name}</option>)}</select>} />
    <Note><strong>Previsão futura desativada para esta base.</strong> A extração contém até 12 competências e lacunas municipais. Antes de publicar projeções, será necessário validar completude, sazonalidade, variáveis explicativas e desempenho fora da amostra.</Note>
    <section className="metric-grid"><Metric label="Município" value={city.name} note={city.code} /><Metric label="Competências com registro" value={`${valid.length}/12`} note="Jul/2025 a jun/2026" /><Metric label="Total no período" value={formatNumber(cityTotalAdmissions(city))} note="Internações observadas" /><Metric label="Última competência" value={cityLatestAdmissions(city) === null ? "Sem registro" : formatNumber(cityLatestAdmissions(city)!)} note={latestMonth} /></section>
    <article className="panel forecast-panel"><div className="panel-head"><div><h2>Internações mensais · {city.name}</h2><p>SIH/SUS · série observada</p></div></div><svg viewBox="0 0 720 280" style={{ width: "100%", padding: 20 }}><line x1="35" y1="220" x2="690" y2="220" stroke="#ddd" />{series.map((point,index)=>{const x=40+index*58;const y=point.value===null?220:220-(point.value/maximum)*175;return <g key={point.month}><rect x={x-12} y={y} width="24" height={point.value===null?0:220-y} rx="3" fill={point.value===null?"#ddd":"#315845"} /><text x={x} y="242" textAnchor="middle" fontSize="10" fill="#777">{point.month.slice(5)}</text>{point.value!==null&&<text x={x} y={y-7} textAnchor="middle" fontSize="9" fill="#555">{point.value}</text>}</g>})}</svg><div className="chart-footer"><span>{period.firstMonth} — {period.lastMonth}</span><span>{valid.length} competências preenchidas</span></div></article>
  </>;
}

export function Desafio11PlanningPage({ selectedCode, selectCity }: { selectedCode: string; selectCity: (code: string) => void }) {
  const [destinationCode, setDestinationCode] = useState(cities.find(city=>city.code!==selectedCode)?.code ?? cities[0].code);
  const origin = getDesafio11Municipality(selectedCode) ?? cities[0];
  const destination = getDesafio11Municipality(destinationCode) ?? cities[1];
  const distance = getDistanceKm(origin.code, destination.code);
  const flows = getHistoricalPatientFlows(origin.code);
  const historicalFlow = flows[destination.code];
  const nearest = cities.filter(city=>city.code!==origin.code).map(city=>({city,distance:getDistanceKm(origin.code,city.code)})).filter(item=>item.distance!==null).sort((a,b)=>(a.distance??Infinity)-(b.distance??Infinity)).slice(0,8);
  return <>
    <SectionHeading eyebrow="PLANEJAMENTO TERRITORIAL" title="Fluxos e distâncias" description="Consulta às matrizes históricas de deslocamento e distância entre municípios." />
    <Note>Esta tela apresenta relações históricas e distâncias em linha reta. Não calcula transferência recomendada, capacidade disponível ou compatibilidade clínica e não autoriza deslocamentos.</Note>
    <section className="planning-layout"><aside className="panel simulator"><div className="panel-head"><div><h2>Municípios de referência</h2><p>Selecione origem e destino</p></div></div><label className="select-wrap"><span>Município de origem</span><select value={origin.code} onChange={event=>selectCity(event.target.value)}>{[...cities].sort((a,b)=>a.name.localeCompare(b.name,"pt-BR")).map(city=><option key={city.code} value={city.code}>{city.name}</option>)}</select></label><label className="select-wrap"><span>Município de destino</span><select value={destination.code} onChange={event=>setDestinationCode(event.target.value)}>{[...cities].filter(city=>city.code!==origin.code).sort((a,b)=>a.name.localeCompare(b.name,"pt-BR")).map(city=><option key={city.code} value={city.code}>{city.name}</option>)}</select></label><p className="simulation-footnote">Mês de referência das matrizes: {period.planningMonth}.</p></aside><div className="scenario-results"><article className="recommendation"><div className="route-visual"><div><i>O</i><span><small>ORIGEM</small><b>{origin.name}</b><em>{origin.code}</em></span></div><span className="route-line"><b>{distance===null?"—":`${distance.toFixed(1)} km`}</b><Icon name="arrow" /></span><div><i>D</i><span><small>DESTINO</small><b>{destination.name}</b><em>{destination.code}</em></span></div></div><div className="rec-impact"><span><small>FLUXO HISTÓRICO</small><b>{historicalFlow===undefined?"Sem registro":formatNumber(historicalFlow)}<em> pessoas</em></b></span><span><small>REFERÊNCIA</small><b>{period.planningMonth}</b></span></div><div className="rationale"><h3>Como interpretar</h3><p>O fluxo representa registros históricos de origem-residência para município de internação no conjunto de dados local.</p><p>A distância é uma aproximação em linha reta, não tempo de viagem nem rota rodoviária.</p><p>Ausência de fluxo cadastrado não significa inexistência de deslocamentos.</p></div></article><div className="comparison-title"><h2>Municípios mais próximos</h2><span>Distância em linha reta a partir de {origin.name}</span></div><div className="scenario-cards">{nearest.map(({city,distance},index)=><button key={city.code} onClick={()=>setDestinationCode(city.code)}><span className="scenario-rank">{String(index+1).padStart(2,"0")}</span><span><b>{city.name}</b><small>{city.region}</small></span><span><small>DISTÂNCIA</small><b>{distance?.toFixed(1)} km</b></span><span><small>FLUXO</small><b>{flows[city.code]===undefined?"—":formatNumber(flows[city.code])}</b></span><Icon name="chevron" /></button>)}</div></div></section>
  </>;
}
