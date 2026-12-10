import { useMemo, useState } from "react";
import stateBoundaries from "../data/ibge/states.json";
import { getDemoHospitalSnapshots, type DemoHospitalSnapshot } from "../application/healthNetwork/prototypeInsights";
import type { BedType, OccupancyStatus } from "../application/healthNetwork/healthNetworkRules";

type Geometry = { type: "Polygon" | "MultiPolygon"; coordinates: number[][][] | number[][][][] };
type StateFeature = { properties: { sigla: string }; geometry: Geometry };
const state = (stateBoundaries as { features: StateFeature[] }).features.find((feature) => feature.properties.sigla === "SC");
const palette = {
  normal: { fill: "#2f8054", label: "Normal" },
  attention: { fill: "#bd8500", label: "Atenção" },
  critical: { fill: "#b42318", label: "Crítico" },
};
const markerOffsets = [{ x: -18, y: -18 }, { x: 18, y: -18 }, { x: -18, y: 18 }, { x: 18, y: 18 }];

function getBounds(geometry: Geometry) {
  let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
  const polygons: number[][][][] = geometry.type === "Polygon" ? [geometry.coordinates as number[][][]] : geometry.coordinates as number[][][][];
  for (const polygon of polygons) for (const ring of polygon) for (const point of ring) {
    minX = Math.min(minX, point[0]); maxX = Math.max(maxX, point[0]);
    minY = Math.min(minY, point[1]); maxY = Math.max(maxY, point[1]);
  }
  return { minX, maxX, minY, maxY };
}

function makeOutline(geometry: Geometry, bounds: ReturnType<typeof getBounds>) {
  const width = 440, height = 520, padding = 28;
  const longitudeFactor = Math.cos(((bounds.minY + bounds.maxY) / 2) * Math.PI / 180);
  const geoWidth = (bounds.maxX - bounds.minX) * longitudeFactor;
  const geoHeight = bounds.maxY - bounds.minY;
  const scale = Math.min((width - padding * 2) / geoWidth, (height - padding * 2) / geoHeight);
  const offsetX = (width - geoWidth * scale) / 2;
  const offsetY = (height - geoHeight * scale) / 2;
  const project = (longitude: number, latitude: number) => ({
    x: offsetX + (longitude - bounds.minX) * longitudeFactor * scale,
    y: height - offsetY - (latitude - bounds.minY) * scale,
  });
  const polygons: number[][][][] = geometry.type === "Polygon" ? [geometry.coordinates as number[][][]] : geometry.coordinates as number[][][][];
  const path = polygons.flatMap((polygon) => polygon.map((ring) =>
    ring.map((point, index) => {
      const projected = project(point[0], point[1]);
      return (index === 0 ? "M" : "L") + projected.x.toFixed(2) + "," + projected.y.toFixed(2);
    }).join(" ") + " Z",
  )).join(" ");
  return { path, project };
}

function HospitalDetails({ hospital }: { hospital: DemoHospitalSnapshot }) {
  const tone = palette[hospital.status];
  return <div className="hospital-map-detail" style={{ borderColor: tone.fill }}>
    <div className="hospital-map-detail-top"><span className="hospital-status-dot" style={{ background: tone.fill }} /><span>{tone.label}</span><small>{hospital.healthRegionName}</small></div>
    <h3>{hospital.name}</h3>
    <div className="hospital-map-kpis">
      <span><small>OCUPAÇÃO</small><b>{hospital.occupancyPercent.toFixed(1).replace(".", ",")}%</b></span>
      <span><small>OCUPADOS</small><b>{hospital.occupiedBeds}/{hospital.totalBeds}</b></span>
      <span><small>DISPONÍVEIS</small><b>{hospital.availableBeds}</b></span>
    </div>
    <p>Nome institucional real usado como referência. Identificador, localização, capacidade e ocupação são simulados; não representam disponibilidade operacional.</p>
  </div>;
}

export function HospitalNetworkMap({ bedType: initialBedType = "clinical" }: { bedType?: BedType }) {
  const [bedType, setBedType] = useState<BedType>(initialBedType);
  const [statusFilter, setStatusFilter] = useState<"all" | OccupancyStatus>("all");
  const hospitals = useMemo(() => getDemoHospitalSnapshots(bedType), [bedType]);
  const visibleHospitals = hospitals.filter((hospital) => statusFilter === "all" || hospital.status === statusFilter);
  const [selectedCode, setSelectedCode] = useState(hospitals[0]?.cnesCode ?? "");
  const selected = visibleHospitals.find((hospital) => hospital.cnesCode === selectedCode) ?? visibleHospitals[0];
  const geometry = state?.geometry;
  const bounds = geometry ? getBounds(geometry) : null;
  const map = geometry && bounds ? makeOutline(geometry, bounds) : null;

  return <section className="hospital-network-layout">
    <div className="hospital-network-main">
      <div className="hospital-network-controls">
        <div><h3>Rede hospitalar demonstrativa</h3><p>{hospitals.length} registros de demonstração, atualmente concentrados em Blumenau. Filtre por tipo e situação. Nomes institucionais reais; identificadores, coordenadas e indicadores simulados. A rede estadual completa depende da importação e validação da base CNES.</p></div>
        <div className="hospital-map-filters">
          <label className="select-wrap"><span>Tipo de leito</span><select value={bedType} onChange={(event) => { setBedType(event.target.value as BedType); setSelectedCode(hospitals[0]?.cnesCode ?? ""); }}><option value="clinical">Leitos clínicos</option><option value="adult_icu">UTI adulto</option></select></label>
          <label className="select-wrap"><span>Situação</span><select value={statusFilter} onChange={(event) => setStatusFilter(event.target.value as "all" | OccupancyStatus)}><option value="all">Todas</option><option value="normal">Normal</option><option value="attention">Atenção</option><option value="critical">Crítico</option></select></label>
        </div>
      </div>
      <div className="hospital-network-map-frame">
        {map ? <svg viewBox="0 0 440 520" preserveAspectRatio="xMidYMid meet" role="img" aria-label="Mapa ilustrativo de Santa Catarina com nomes de hospitais reais e dados operacionais simulados">
          <defs><linearGradient id="hospital-state-fill" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stopColor="#edf3ed" /><stop offset="100%" stopColor="#dce8dd" /></linearGradient></defs>
          <path d={map.path} fill="url(#hospital-state-fill)" stroke="#78917e" strokeWidth="2.2" fillRule="evenodd" strokeLinejoin="round" />
          <text x="220" y="22" textAnchor="middle" fill="#53675a" fontSize="10" fontWeight="800" letterSpacing="2">SANTA CATARINA</text>
          {visibleHospitals.map((hospital, index) => {
            const actualPoint = map.project(hospital.longitude, hospital.latitude);
            const offset = markerOffsets[index % markerOffsets.length];
            const point = { x: actualPoint.x + offset.x, y: actualPoint.y + offset.y };
            const color = palette[hospital.status].fill;
            const active = hospital.cnesCode === selected?.cnesCode;
            return <g key={hospital.cnesCode}>
              <line x1={actualPoint.x} y1={actualPoint.y} x2={point.x} y2={point.y} stroke="#7f9182" strokeWidth="1.4" strokeDasharray="3 3" />
              <g role="button" tabIndex={0} aria-label={hospital.name + ", " + hospital.occupancyPercent.toFixed(1) + "% de ocupação"} aria-pressed={active} onClick={() => setSelectedCode(hospital.cnesCode)} onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") setSelectedCode(hospital.cnesCode); }} style={{ cursor: "pointer", outline: "none" }}>
                <circle cx={point.x} cy={point.y} r={active ? 16 : 12} fill={color} stroke="#fff" strokeWidth={active ? 4 : 3} />
                {active && <circle cx={point.x} cy={point.y} r="21" fill="none" stroke="#ff5f00" strokeWidth="2" />}
                <text x={point.x} y={point.y + 4} textAnchor="middle" fill="#fff" fontSize="10" fontWeight="800">{hospital.cnesCode.slice(-1)}</text>
              </g>
            </g>;
          })}
        </svg> : <div className="demo-note">Geometria de Santa Catarina indisponível.</div>}
        <div className="hospital-map-legend">{Object.entries(palette).map(([key, tone]) => <span key={key}><i style={{ background: tone.fill }} />{tone.label}</span>)}</div>
      </div>
      {visibleHospitals.length ? <div className="hospital-map-list">
        {visibleHospitals.map((hospital) => <button key={hospital.cnesCode} className={hospital.cnesCode === selected?.cnesCode ? "selected" : ""} onClick={() => setSelectedCode(hospital.cnesCode)}>
          <span className="hospital-status-dot" style={{ background: palette[hospital.status].fill }} />
          <span><b>{hospital.name}</b><small>{hospital.occupiedBeds}/{hospital.totalBeds} ocupados</small></span>
          <strong>{hospital.occupancyPercent.toFixed(0)}%</strong>
        </button>)}
      </div> : <div className="empty-state">Nenhum hospital corresponde a esse filtro.</div>}
    </div>
    {selected && <HospitalDetails hospital={selected} />}
  </section>;
}
