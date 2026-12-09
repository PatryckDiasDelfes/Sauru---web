import type { ForecastResult } from "../application/forecasting/forecastService";
export const ForecastChart = ({ result }: { result: ForecastResult }) => {
  const values = [result.currentDemand, ...result.points.map((point) => point.expected)];
  const upper = [result.currentDemand, ...result.points.map((point) => point.upperBound)];
  const lower = [result.currentDemand, ...result.points.map((point) => point.lowerBound)];
  const maximum = Math.max(result.capacity, ...upper, 1) * 1.12;
  const x = (index: number) => (index / Math.max(1, values.length - 1)) * 900;
  const y = (value: number) => 290 - (value / maximum) * 250;
  const linePath = values.map((value, index) => `${index === 0 ? "M" : "L"}${x(index)} ${y(value)}`).join(" ");
  const upperPath = upper.map((value, index) => `${index === 0 ? "M" : "L"}${x(index)} ${y(value)}`).join(" ");
  const lowerPath = lower.map((value, index) => `L${x(lower.length - 1 - index)} ${y(lower[lower.length - 1 - index])}`).join(" ");
  const capacityY = y(result.capacity);
  const peakX = x(result.peakWeek);
  const peakY = y(result.peakDemand);

  return (
    <div className="forecast-chart">
      <svg viewBox="0 0 900 330" preserveAspectRatio="none" role="img" aria-label="Projeção heurística de demanda e faixa de sensibilidade">
        {[35, 95, 155, 215, 275].map((lineY) => <line key={lineY} x1="0" x2="900" y1={lineY} y2={lineY} stroke="#E5E3DB" />)}
        <path d={`${upperPath} ${lowerPath} Z`} fill="#FF5F001A" />
        <line x1="0" x2="900" y1={capacityY} y2={capacityY} stroke="#769082" strokeWidth="2" strokeDasharray="7 6" />
        <path d={linePath} fill="none" stroke="#FF5F00" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" />
        <circle cx={peakX} cy={peakY} r="6" fill="#FF5F00" stroke="white" strokeWidth="3" />
        <text x={Math.min(peakX + 10, 790)} y={Math.max(peakY - 12, 22)} fill="#9B4113" fontSize="12" fontWeight="700">Pico: {Math.ceil(result.peakDemand)}</text>
        <text x="8" y="315" fill="#8C8278" fontSize="12">Atual</text>
        <text x="810" y="315" fill="#8C8278" fontSize="12">Semana {result.points.length}</text>
      </svg>
      <div className="chart-legend">
        <span><i className="observed" /> Demanda atual</span>
        <span><i className="projected" /> Projeção heurística</span>
        <span><i className="interval" /> Faixa de sensibilidade</span>
        <span><i className="capacity" /> Capacidade informada</span>
      </div>
    </div>
  );
};

