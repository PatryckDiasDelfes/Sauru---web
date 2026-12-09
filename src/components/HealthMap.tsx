import { municipalityRepository } from "../data/repositories/municipalityRepository";
const cities = municipalityRepository.getAll();
export const HealthMap = ({ selected, onSelect, large = false }: { selected: string; onSelect: (name: string) => void; large?: boolean }) => {
  const shapes = [
    ["Chapecó", "M35 132 L105 70 L190 78 L205 142 L143 183 L69 174Z"],
    ["Lages", "M205 142 L290 111 L360 146 L337 213 L255 232 L143 183Z"],
    ["Joinville", "M290 40 L393 31 L445 69 L390 120 L290 111Z"],
    ["Blumenau", "M290 111 L390 120 L415 175 L337 213 L360 146Z"],
    ["Florianópolis", "M337 213 L415 175 L450 236 L400 270 L330 260Z"],
    ["Criciúma", "M255 232 L337 213 L330 260 L285 302 L215 278Z"],
  ];
  return (
    <svg className={large ? "health-map large" : "health-map"} viewBox="0 0 490 330">
      <path d="M31 127 98 66 183 67 263 29 391 20 458 65 399 124 466 233 410 282 330 279 285 315 207 287 181 213 59 184Z" fill="#E7E4DB" stroke="#D3D0C8" strokeWidth="3" />
      {shapes.map(([name, d]) => {
        const city = cities.find((c) => c.name === name)!;
        const active = selected === name;
        return <path key={name} d={d} fill={active ? "#203D30" : city.color} opacity={active ? 1 : .8} stroke="#F4F2EA" strokeWidth="4" className="map-region" onClick={() => onSelect(name)} />;
      })}
      {large && shapes.map(([name]) => {
        const pos: Record<string, [number, number]> = { Chapecó: [112, 131], Lages: [270, 180], Joinville: [365, 72], Blumenau: [370, 152], Florianópolis: [392, 230], Criciúma: [285, 265] };
        return <g key={name} className="map-label" onClick={() => onSelect(name)}><circle cx={pos[name][0]} cy={pos[name][1]} r="4" /><text x={pos[name][0] + 8} y={pos[name][1] + 4}>{name}</text></g>;
      })}
    </svg>
  );
};

