import { Icon } from "../components/Icon";
import { Select } from "../components/Select";
import { Sparkline } from "../components/Sparkline";
import { CapacityChart } from "../components/CapacityChart";
import { ForecastChart } from "../components/ForecastChart";
import { HealthMap } from "../components/HealthMap";
import { demoMunicipalities as cities } from "../data/demo/municipalities";
import type { AllocationScenario } from "../application/planning/allocationService";
import type { Municipality } from "../domain/models/municipality";
interface PlanningPageProps {
  city: Municipality;
  destinationCity: Municipality;
  selectedCity: string;
  destination: string;
  transfer: number;
  maxDistanceKm: number;
  respectCapacity: boolean;
  keepSafetyReserve: boolean;
  scenario: AllocationScenario;
  alternatives: AllocationScenario[];
  selectCity: (name: string) => void;
  setDestination: (name: string) => void;
  setTransfer: (value: number) => void;
  setMaxDistanceKm: (value: number) => void;
  setRespectCapacity: (value: boolean) => void;
  setKeepSafetyReserve: (value: boolean) => void;
}
export function PlanningPage({
  city, destinationCity, selectedCity, destination, transfer, maxDistanceKm,
  respectCapacity, keepSafetyReserve, scenario, alternatives, selectCity,
  setDestination, setTransfer, setMaxDistanceKm, setRespectCapacity, setKeepSafetyReserve,
}: PlanningPageProps) {
  return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">PLANEJAMENTO OPERACIONAL</p><h1>Simulação de redistribuição</h1><p>Compare alternativas matemáticas entre municípios demonstrativos.</p></div></section>
        <div className="planning-note"><Icon name="alert" /><span><strong>Apoio à decisão, não autorização.</strong> A simulação não confirma leitos disponíveis, compatibilidade clínica, transporte ou regulação. Toda alternativa exige validação humana.</span></div>
        <section className="planning-layout">
          <aside className="panel simulator">
            <div className="panel-head"><div><h2>Parâmetros do cenário</h2><p>Os resultados são recalculados automaticamente.</p></div></div>
            <Select label="Município de origem" value={selectedCity} onChange={selectCity}>{cities.map((item) => <option key={item.name}>{item.name}</option>)}</Select>
            <Select label="Município de destino" value={destination} onChange={setDestination}>{cities.filter((item) => item.name !== selectedCity).map((item) => <option key={item.name}>{item.name}</option>)}</Select>
            <div className="range-control"><label><span>Atendimentos solicitados</span><b>{transfer}/semana</b></label><input type="range" min="0" max="100" value={transfer} onChange={(event) => setTransfer(Number(event.target.value))} /></div>
            <div className="range-control"><label><span>Distância máxima</span><b>{maxDistanceKm} km</b></label><input type="range" min="50" max="500" step="10" value={maxDistanceKm} onChange={(event) => setMaxDistanceKm(Number(event.target.value))} /></div>
            <div className="constraints">
              <h3>Restrições matemáticas</h3>
              <label><input type="checkbox" checked={respectCapacity} onChange={(event) => setRespectCapacity(event.target.checked)} /> Respeitar excedente de capacidade</label>
              <label><input type="checkbox" checked={keepSafetyReserve} onChange={(event) => setKeepSafetyReserve(event.target.checked)} /> Preservar reserva simulada de 20%</label>
            </div>
            <p className="simulation-footnote">A compatibilidade assistencial e a capacidade de transporte não estão representadas nos dados e devem ser verificadas fora do sistema.</p>
          </aside>
          <div className="scenario-results">
            <article className="recommendation">
              <div className="rec-badge"><Icon name={scenario.feasible ? "check" : "alert"} /> {scenario.feasible ? "CENÁRIO MATEMATICAMENTE VIÁVEL" : "CENÁRIO NÃO VIÁVEL COM AS RESTRIÇÕES"}</div>
              <div className="route-visual">
                <div><i>O</i><span><small>ORIGEM</small><b>{selectedCity}</b><em>{city.pressure}/100 índice fictício</em></span></div>
                <span className="route-line"><b>{scenario.distanceKm.toFixed(0)} km</b><Icon name="arrow" /></span>
                <div><i>D</i><span><small>DESTINO</small><b>{destination}</b><em>{destinationCity.pressure}/100 índice fictício</em></span></div>
              </div>
              <div className="rec-impact">
                <span><small>VOLUME CALCULADO</small><b>{scenario.proposedTransfer}<em>/sem</em></b></span>
                <span><small>PRESSÃO MATEMÁTICA NA ORIGEM</small><b>{scenario.sourcePressureAfter.toFixed(0)}<em>%</em></b></span>
                <span><small>PRESSÃO MATEMÁTICA NO DESTINO</small><b>{scenario.destinationPressureAfter.toFixed(0)}<em>%</em></b></span>
              </div>
              <div className="rationale"><h3>Critérios e limitações</h3>
                {scenario.reasons.map((reason) => <p key={reason}>{reason}</p>)}
                <p>Pontuação comparativa: {scenario.score.toFixed(0)}/100. Não representa probabilidade de sucesso.</p>
              </div>
            </article>
            <div className="comparison-title"><h2>Cenários comparativos</h2><span>Ordenados por viabilidade e pontuação</span></div>
            <div className="scenario-cards">
              {alternatives.filter((item) => item.destination.name !== destination).slice(0, 3).map((item, index) => (
                <button key={item.destination.name} onClick={() => setDestination(item.destination.name)}>
                  <span className="scenario-rank">0{index + 2}</span>
                  <span><b>{item.destination.name}</b><small>{item.destination.region}</small></span>
                  <span><small>DISTÂNCIA</small><b>{item.distanceKm.toFixed(0)} km</b></span>
                  <span><small>VOLUME SIMULADO</small><b>{item.proposedTransfer}</b></span>
                  <Icon name="chevron" />
                </button>
              ))}
            </div>
          </div>
        </section>
      </>
    );

}
