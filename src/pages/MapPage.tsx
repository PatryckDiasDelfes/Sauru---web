import { Icon } from "../components/Icon";
import { Select } from "../components/Select";
import { Sparkline } from "../components/Sparkline";
import { CapacityChart } from "../components/CapacityChart";
import { ForecastChart } from "../components/ForecastChart";
import { HealthMap } from "../components/HealthMap";
import { demoMunicipalities as cities } from "../data/demo/municipalities";
import type { Municipality } from "../domain/models/municipality";
interface MapPageProps {
  city: Municipality;
  selectedCity: string;
  nearestMunicipalities: { municipality: Municipality; distance: number }[];
  selectCity: (name: string) => void;
  setPage: (page: "cities") => void;
}
export function MapPage({ city, selectedCity, nearestMunicipalities, selectCity, setPage }: MapPageProps) {
  return (
      <>
        <section className="page-heading compact">
          <div><p className="eyebrow">ANÁLISE TERRITORIAL</p><h1>Mapa de saúde</h1><p>Explore os seis municípios ilustrativos e compare seus indicadores.</p></div>
        </section>
        <div className="demo-note"><Icon name="info" /><span><strong>Mapa esquemático demonstrativo.</strong> A representação não corresponde aos limites geográficos oficiais nem cobre todos os municípios catarinenses.</span></div>
        <section className="map-layout">
          <article className="panel map-workspace">
            <div className="map-meta"><span>Santa Catarina</span><small>6 municípios de demonstração • sem cobertura estadual</small></div>
            <HealthMap large selected={selectedCity} onSelect={selectCity} />
            <div className="map-legend"><b>Índice demonstrativo de pressão</b><span>Baixa</span><i className="gradient" /><span>Crítica</span></div>
          </article>
          <aside className="panel city-diagnostic">
            <div className="diag-top"><span className="status critical">{city.risk}</span><small>ÍNDICE DE PRESSÃO</small><strong>{city.pressure}<em>/100</em></strong></div>
            <h2>{city.name}</h2><p>{city.region} • cenário demonstrativo</p>
            <div className="diag-bars">
              <div><span>Demanda semanal <b>{city.demand}</b></span><i><u style={{ width: `${Math.min(100, (city.demand / Math.max(city.capacity, city.demand)) * 100)}%` }} /></i></div>
              <div><span>Capacidade semanal <b>{city.capacity}</b></span><i><u className="green" style={{ width: `${Math.min(100, (city.capacity / Math.max(city.capacity, city.demand)) * 100)}%` }} /></i></div>
            </div>
            <div className="diag-stat">
              <span><small>OCUPAÇÃO FIXTURE</small><b>{city.occupancy}%</b></span>
              <span><small>TENDÊNCIA MENSAL</small><b className="orange">{city.trend > 0 ? "+" : ""}{city.trend}%</b></span>
              <span><small>PRÓXIMOS MUNICÍPIOS</small><b>{nearestMunicipalities.length}</b></span>
            </div>
            <div className="neighbors">
              <h3>Municípios geograficamente próximos</h3>
              {nearestMunicipalities.map(({ municipality, distance }) => (
                <button key={municipality.name} onClick={() => selectCity(municipality.name)}>
                  <span><b>{municipality.name}</b><small>{municipality.region}</small></span>
                  <span>{distance.toFixed(0)} km</span>
                </button>
              ))}
            </div>
            <button className="primary-btn full" onClick={() => setPage("cities")}>Abrir diagnóstico municipal <Icon name="arrow" /></button>
          </aside>
        </section>
      </>
    );

    }
