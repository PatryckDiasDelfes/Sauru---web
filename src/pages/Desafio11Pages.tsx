import { useMemo, useState } from "react";
import type { ReactNode } from "react";
import stateBoundaries from "../data/ibge/states.json";
import { Icon } from "../components/Icon";
import {
  classifyOccupancy,
  occupancyPercent,
  suggestHospitalDestinations,
  type BedType,
  type HospitalOccupancy,
  type HospitalRegistration,
} from "../application/healthNetwork/healthNetworkRules";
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
    <section className="metric-grid"><Metric label="Município" value={city.name} note={city.code} /><Metric label="Competências com registro" value={`${valid.length}/12`} note="Jul/2025 a jun/2026" /><Metric label="Total no período" value={formatNumber(cityTotalAdmissions(city))} note="Internações observadas" /><Metric label="Última competência" value={cityLatestAdmissions(city) === null ? "Sem registro" : formatNumber(cityLatestAdmissions(city)!)} note={latestMonth} /></section>
    <article className="panel forecast-panel"><div className="panel-head"><div><h2>Internações mensais · {city.name}</h2><p>SIH/SUS · série observada</p></div></div><svg viewBox="0 0 720 280" style={{ width: "100%", padding: 20 }}><line x1="35" y1="220" x2="690" y2="220" stroke="#ddd" />{series.map((point,index)=>{const x=40+index*58;const y=point.value===null?220:220-(point.value/maximum)*175;return <g key={point.month}><rect x={x-12} y={y} width="24" height={point.value===null?0:220-y} rx="3" fill={point.value===null?"#ddd":"#315845"} /><text x={x} y="242" textAnchor="middle" fontSize="10" fill="#777">{point.month.slice(5)}</text>{point.value!==null&&<text x={x} y={y-7} textAnchor="middle" fontSize="9" fill="#555">{point.value}</text>}</g>})}</svg><div className="chart-footer"><span>{period.firstMonth} — {period.lastMonth}</span><span>{valid.length} competências preenchidas</span></div></article>
  </>;
}


function occupancyTone(status: "normal" | "attention" | "critical" | null) {
  if (status === "normal") return { color: "#24734a", background: "#e8f5ec", border: "#b9dfc6", label: "Normal" };
  if (status === "attention") return { color: "#946200", background: "#fff5d9", border: "#f0d98d", label: "Atenção" };
  if (status === "critical") return { color: "#b42318", background: "#fff0ee", border: "#f2c2bd", label: "Crítico" };
  return { color: "#68736c", background: "#f2f3f1", border: "#d9ddda", label: "Inválido" };
}

function OccupancyVisual({ occupied, total }: { occupied: number; total: number }) {
  const valid = Number.isInteger(occupied) && occupied >= 0 && occupied <= total && total > 0;
  const status = valid ? classifyOccupancy(occupied, total) : null;
  const tone = occupancyTone(status);
  const percent = valid ? occupancyPercent(occupied, total) : 0;
  return <div style={{ minWidth: 118 }}>
    <div style={{ display: "flex", alignItems: "center", justifyContent: "space-between", gap: 8, marginBottom: 7 }}>
      <strong style={{ color: tone.color, fontSize: 13 }}>{valid ? percent.toFixed(0) + "%" : "—"}</strong>
      <span style={{ display: "inline-flex", alignItems: "center", gap: 5, borderRadius: 999, padding: "4px 8px", background: tone.background, border: "1px solid " + tone.border, color: tone.color, fontSize: 11, fontWeight: 700 }}>
        <span style={{ width: 6, height: 6, borderRadius: "50%", background: tone.color }} />{tone.label}
      </span>
    </div>
    <div role="meter" aria-label="Ocupação de leitos" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent} style={{ height: 7, borderRadius: 99, background: "#edf0ec", overflow: "hidden" }}>
      <div style={{ width: Math.min(100, percent) + "%", height: "100%", borderRadius: 99, background: tone.color, transition: "width .2s ease" }} />
    </div>
  </div>;
}

type PlanningDemoHospital = {
  hospital: HospitalRegistration;
  clinicalOccupied: number;
  icuOccupied: number;
};

const planningDemoHospitals: PlanningDemoHospital[] = [
  {
    hospital: {
      cnesCode: "9990001", municipalityCodeIbge: "4202404", healthRegionCode: "R1",
      healthRegionName: "Vale do Itajaí", name: "Hospital de origem · cenário A",
      latitude: -26.9194, longitude: -49.0661,
      beds: { clinical: 100, adult_icu: 20 },
    },
    clinicalOccupied: 90, icuOccupied: 18,
  },
  {
    hospital: {
      cnesCode: "9990002", municipalityCodeIbge: "4202404", healthRegionCode: "R1",
      healthRegionName: "Vale do Itajaí", name: "Hospital receptor · cenário B",
      latitude: -26.9000, longitude: -49.0500,
      beds: { clinical: 100, adult_icu: 20 },
    },
    clinicalOccupied: 50, icuOccupied: 8,
  },
  {
    hospital: {
      cnesCode: "9990003", municipalityCodeIbge: "4202404", healthRegionCode: "R1",
      healthRegionName: "Vale do Itajaí", name: "Hospital receptor · cenário C",
      latitude: -27.0000, longitude: -49.1000,
      beds: { clinical: 100, adult_icu: 20 },
    },
    clinicalOccupied: 70, icuOccupied: 14,
  },
  {
    hospital: {
      cnesCode: "9990004", municipalityCodeIbge: "4202404", healthRegionCode: "R1",
      healthRegionName: "Vale do Itajaí", name: "Hospital receptor · cenário D",
      latitude: -27.0800, longitude: -49.1500,
      beds: { clinical: 100, adult_icu: 20 },
    },
    clinicalOccupied: 75, icuOccupied: 15,
  },
];

function occupancyStatusLabel(status: "normal" | "attention" | "critical") {
  if (status === "normal") return "Normal";
  if (status === "attention") return "Atenção";
  return "Crítico";
}

export function Desafio11PlanningPage() {
  const [bedType, setBedType] = useState<BedType>("clinical");
  const [incomingBeds, setIncomingBeds] = useState(10);
  const [sourceOccupied, setSourceOccupied] = useState(90);
  const [candidateOccupancies, setCandidateOccupancies] = useState([50, 70, 75]);
  const [suggestions, setSuggestions] = useState<ReturnType<typeof suggestHospitalDestinations> | null>(null);
  const [error, setError] = useState("");
  const [appliedDestination, setAppliedDestination] = useState<string | null>(null);
  const [appliedSourceOccupied, setAppliedSourceOccupied] = useState<number | null>(null);
  const [appliedDestinationOccupied, setAppliedDestinationOccupied] = useState<number | null>(null);

  const source = planningDemoHospitals[0];
  const totalBeds = source.hospital.beds[bedType];
  const effectiveSourceOccupied = appliedSourceOccupied ?? sourceOccupied;
  const sourceOccupancyValid = Number.isInteger(effectiveSourceOccupied) && effectiveSourceOccupied >= 0 && effectiveSourceOccupied <= totalBeds && totalBeds > 0;
  const effectiveSourceStatus = sourceOccupancyValid ? classifyOccupancy(effectiveSourceOccupied, totalBeds) : null;
  const observedAt = "2026-12-09T12:00:00-03:00";
  const bedTypeLabel = bedType === "clinical" ? "Leitos clínicos" : "UTI adulto";

  const buildOccupancy = (demo: PlanningDemoHospital, occupied: number): HospitalOccupancy => ({
    hospital: demo.hospital,
    bedType,
    occupiedBeds: occupied,
    observedAt,
  });

  const runSimulation = () => {
    setError("");
    setAppliedDestination(null);
    setAppliedSourceOccupied(null);
    setAppliedDestinationOccupied(null);
    try {
      const origin = buildOccupancy(source, sourceOccupied);
      const candidates = planningDemoHospitals.slice(1).map((demo, index) =>
        buildOccupancy(demo, candidateOccupancies[index]),
      );
      const result = suggestHospitalDestinations({ alert: origin, candidates, incomingBeds });
      setSuggestions(result);
      if (result.length === 0) setError("Nenhum hospital atende simultaneamente aos critérios RN-07 e RN-08 para esta quantidade.");
    } catch (cause) {
      setSuggestions(null);
      setError(cause instanceof Error ? cause.message : "Não foi possível calcular a simulação.");
    }
  };

  const applyDemoTransfer = (cnesCode: string) => {
    const destination = suggestions?.find((item) => item.hospital.cnesCode === cnesCode);
    if (!destination) return;
    setAppliedDestination(cnesCode);
    setAppliedSourceOccupied(sourceOccupied - incomingBeds);
    setAppliedDestinationOccupied(destination.occupiedBedsAfter);
  };

  const resetSimulation = () => {
    setSourceOccupied(bedType === "clinical" ? 90 : 18);
    setCandidateOccupancies(bedType === "clinical" ? [50, 70, 75] : [8, 14, 15]);
    setIncomingBeds(10);
    setSuggestions(null);
    setError("");
    setAppliedDestination(null);
    setAppliedSourceOccupied(null);
    setAppliedDestinationOccupied(null);
  };

  return <>
    <SectionHeading eyebrow="PLANEJAMENTO DA REDE" title="Realocação de leitos" description="Simule a transferência entre hospitais da mesma região, com validação automática de capacidade, criticidade e distância." />
    <Note><strong>Modo demonstrativo.</strong> Os hospitais, códigos CNES, ocupações e capacidades desta tela são fictícios e servem apenas para testar as regras. A simulação não consulta disponibilidade em tempo real, não substitui regulação e não registra uma transferência real.</Note>

    <section className="metric-grid">
      <Metric label="Tipos de leito" value="2" note="Clínico e UTI adulto" />
      <Metric label="Status normal" value="< 75%" note="Ocupação atual" />
      <Metric label="Status atenção" value="75–85%" note="Inclui 75% e 85%" />
      <Metric label="Status crítico" value="> 85%" note="Gera alerta" />
    </section>

    <section className="panel" style={{ padding: 22, marginBottom: 20 }}>
      <div className="panel-head">
        <div><h2>Configurar cenário de transferência</h2><p>Altere o tipo de leito, a ocupação e a quantidade de pacientes para recalcular os destinos.</p></div>
        <span className="eyebrow">SIMULAÇÃO</span>
      </div>
      <div style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(220px, 1fr))", gap: 14, marginTop: 18 }}>
        <label style={{ display: "grid", gap: 9, padding: 16, border: "1px solid #e4e8e2", borderRadius: 14, background: "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, letterSpacing: ".04em", textTransform: "uppercase" }}>Tipo de leito</span>
          <select value={bedType} onChange={(event) => { setBedType(event.target.value as BedType); setSuggestions(null); setError(""); setAppliedDestination(null); setAppliedSourceOccupied(null); setAppliedDestinationOccupied(null); setSourceOccupied(event.target.value === "clinical" ? 90 : 18); setCandidateOccupancies(event.target.value === "clinical" ? [50, 70, 75] : [8, 14, 15]); }} style={{ width: "100%", minHeight: 44, border: "1px solid #d9dfd8", borderRadius: 9, padding: "0 12px", background: "#fff", color: "#203d30", fontWeight: 600 }}><option value="clinical">Leitos clínicos</option><option value="adult_icu">UTI adulto</option></select>
        </label>
        <div style={{ display: "grid", gap: 9, padding: 16, border: "1px solid #e4e8e2", borderRadius: 14, background: "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, letterSpacing: ".04em", textTransform: "uppercase" }}>Pacientes a transferir</span>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <button type="button" aria-label="Diminuir pacientes" className="outline-btn" disabled={incomingBeds <= 1} onClick={() => { setIncomingBeds((value) => Math.max(1, value - 1)); setSuggestions(null); }} style={{ width: 42, height: 42, padding: 0, fontSize: 20 }}>−</button>
            <input aria-label="Pacientes a transferir" type="number" min="1" max={Math.max(1, sourceOccupied)} step="1" value={incomingBeds} onChange={(event) => { setIncomingBeds(Number(event.target.value)); setSuggestions(null); }} style={{ width: "100%", minWidth: 0, height: 48, border: "1px solid #d9dfd8", borderRadius: 10, background: "#fff", color: "#203d30", fontSize: 24, fontWeight: 750, textAlign: "center" }} />
            <button type="button" aria-label="Aumentar pacientes" className="outline-btn" disabled={incomingBeds >= sourceOccupied} onClick={() => { setIncomingBeds((value) => Math.min(sourceOccupied, value + 1)); setSuggestions(null); }} style={{ width: 42, height: 42, padding: 0, fontSize: 20 }}>+</button>
          </div>
          <span style={{ color: "#68736c", fontSize: 12 }}>Quantidade de pacientes que sairão da origem.</span>
        </div>
        <div style={{ display: "grid", gap: 9, padding: 16, border: "1px solid " + (effectiveSourceStatus ? occupancyTone(effectiveSourceStatus).border : "#e4e8e2"), borderRadius: 14, background: effectiveSourceStatus ? occupancyTone(effectiveSourceStatus).background : "#fbfcfa" }}>
          <span style={{ color: "#58645c", fontSize: 12, fontWeight: 700, letterSpacing: ".04em", textTransform: "uppercase" }}>Ocupação na origem</span>
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <input aria-label={"Leitos ocupados na origem de " + totalBeds + " leitos"} type="number" min="0" max={totalBeds} step="1" value={sourceOccupied} onChange={(event) => { setSourceOccupied(Number(event.target.value)); setSuggestions(null); setAppliedDestination(null); setAppliedSourceOccupied(null); }} style={{ width: 104, height: 46, border: "1px solid " + (effectiveSourceStatus ? occupancyTone(effectiveSourceStatus).border : "#d9dfd8"), borderRadius: 9, padding: "0 10px", background: "#fff", color: "#203d30", fontSize: 20, fontWeight: 750, textAlign: "center" }} />
            <span style={{ color: "#68736c", fontSize: 13 }}>de {totalBeds} leitos</span>
          </div>
          <OccupancyVisual occupied={sourceOccupied} total={totalBeds} />
        </div>
      </div>
      <div style={{ marginTop: 22 }}>
        <h3 style={{ marginBottom: 10 }}>Hospitais candidatos · mesma região de saúde</h3>
        <div className="data-table">
          <div className="table-head"><span>HOSPITAL</span><span>OCUPADOS</span><span>CAPACIDADE</span><span>STATUS</span></div>
          {planningDemoHospitals.slice(1).map((demo, index) => {
            const total = demo.hospital.beds[bedType];
            const occupied = candidateOccupancies[index];
            const status = Number.isInteger(occupied) && occupied >= 0 && occupied <= total && total > 0 ? classifyOccupancy(occupied, total) : null;
            return <div className="table-row" key={demo.hospital.cnesCode}>
              <span data-label="Hospital"><b>{demo.hospital.name}</b><small>CNES demonstrativo · {demo.hospital.cnesCode}</small></span>
              <span data-label="Leitos ocupados"><div style={{ display: "grid", gap: 6, minWidth: 100 }}><input aria-label={"Leitos ocupados em " + demo.hospital.name} type="number" min="0" max={total} value={occupied} onChange={(event) => { setCandidateOccupancies((current) => current.map((value, itemIndex) => itemIndex === index ? Number(event.target.value) : value)); setSuggestions(null); setAppliedDestination(null); }} style={{ width: 88, height: 38, padding: "0 8px", border: "1px solid " + (status ? occupancyTone(status).border : "#d9ddda"), borderRadius: 8, background: "#fff", color: "#203d30", fontWeight: 700 }} /><small style={{ color: "#68736c" }}>de {total} leitos</small></div></span>
              <span data-label="Capacidade">{total}</span>
              <span data-label="Status"><OccupancyVisual occupied={occupied} total={total} /></span>
            </div>;
          })}
        </div>
      </div>
      <div style={{ display: "flex", flexWrap: "wrap", gap: 10, marginTop: 20 }}>
        <button className="primary-btn" onClick={runSimulation}>Calcular destinos elegíveis <Icon name="arrow" /></button>
        <button className="outline-btn" onClick={resetSimulation}>Restaurar cenário</button>
      </div>
      {error && <div role="alert" className="demo-note" style={{ marginTop: 16 }}><Icon name="info" /><span>{error}</span></div>}
    </section>

    <section className="dashboard-grid">
      <article className="panel risk-panel">
        <div className="panel-head"><div><h2>Hospital de origem</h2><p>Alerta e capacidade atual</p></div><span className="eyebrow">{effectiveSourceStatus ? occupancyStatusLabel(effectiveSourceStatus) : "Valor inválido"}</span></div>
        <div style={{ padding: 20 }}>
          <h3>{source.hospital.name}</h3>
          <p style={{ color: "#68736c" }}>{bedTypeLabel} · Região de Saúde {source.hospital.healthRegionName}</p>
          <div className="metric-value">{sourceOccupancyValid ? occupancyPercent(effectiveSourceOccupied, totalBeds).toFixed(1).replace(".", ",") + "%" : "—"}</div>
          <p>{effectiveSourceOccupied} de {totalBeds} leitos ocupados</p>
          <p style={{ color: "#68736c", fontSize: 12 }}>Ocupação observada demonstrativa · 09/12/2026</p>
          {appliedDestination && <p role="status" style={{ color: "#315845", fontWeight: 600 }}>Cenário atualizado: {incomingBeds} pacientes simulados como transferidos.</p>}
        </div>
      </article>
      <article className="panel risk-panel">
        <div className="panel-head"><div><h2>Regras aplicadas</h2><p>Validação automática RN-03 a RN-08</p></div></div>
        <div style={{ padding: 20, lineHeight: 1.7, color: "#68736c" }}>
          <p>1. A origem precisa estar Crítica (&gt; 85%) antes da transferência.</p>
          <p>2. O destino precisa estar Normal (&lt; 75%) antes de receber pacientes.</p>
          <p>3. Região de saúde e tipo de leito devem ser iguais.</p>
          <p>4. A ocupação resultante deve permanecer estritamente abaixo de 85%.</p>
          <p>5. São exibidos no máximo três destinos, ordenados por distância em linha reta.</p>
        </div>
      </article>
    </section>

    {suggestions && <section className="panel" style={{ padding: 22, marginTop: 20 }}>
      <div className="panel-head"><div><h2>Destinos elegíveis</h2><p>{suggestions.length} alternativa(s) aprovada(s) pelos critérios da simulação</p></div></div>
      {suggestions.length === 0 ? <p>Nenhum destino elegível para os parâmetros informados.</p> : <div className="data-table">
        <div className="table-head"><span>DESTINO</span><span>DISTÂNCIA</span><span>OCUPAÇÃO APÓS</span><span>AÇÃO</span></div>
        {suggestions.map((item) => <div className="table-row" key={item.hospital.cnesCode}>
          <span data-label="Destino"><b>{item.hospital.name}</b><small>CNES demonstrativo · {item.hospital.cnesCode}</small></span>
          <span data-label="Distância">{item.distanceKm.toFixed(1).replace(".", ",")} km</span>
          <span data-label="Ocupação após"><b>{item.occupancyPercentAfter.toFixed(1).replace(".", ",")}%</b><small>{item.occupiedBedsAfter}/{item.hospital.beds[bedType]} leitos · Normal</small></span>
          <span data-label="Ação"><button className="outline-btn" disabled={Boolean(appliedDestination)} onClick={() => applyDemoTransfer(item.hospital.cnesCode)}>{appliedDestination === item.hospital.cnesCode ? "Aplicado à simulação" : "Simular destino"}</button></span>
        </div>)}
      </div>}
      {appliedDestination && <div className="demo-note" role="status" style={{ marginTop: 18 }}><Icon name="check" /><span>Transferência simulada para {suggestions.find((item) => item.hospital.cnesCode === appliedDestination)?.hospital.name}. A ocupação foi recalculada apenas neste cenário local; nenhum dado foi persistido ou enviado à rede hospitalar.</span></div>}
    </section>}

    <div className="data-disclaimer" style={{ marginTop: 20 }}><div><Icon name="info" /></div><span><h3>O que falta para operar com dados reais</h3><p>Integrar cadastro CNES individualizado, região de saúde validada, capacidade por tipo de leito, ocupação hospitalar com data de referência e coordenadas verificadas. A execução de uma transferência real também depende de regulação, compatibilidade clínica, equipe, transporte, aceite do hospital receptor e autorização humana. O botão de simulação não executa essas ações.</p></span></div>
  </>;
}
