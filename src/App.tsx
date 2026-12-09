import { useState } from "react";
import { forecastDemand } from "./application/forecasting/forecastService";
import {
  distanceKm,
  rankAllocationAlternatives,
  simulateAllocation,
} from "./application/planning/allocationService";
import { municipalityRepository } from "./data/repositories/municipalityRepository";
import type { ForecastHorizonWeeks } from "./domain/models/municipality";
import { AppShell } from "./layout/AppShell";
import { nav, type Page } from "./layout/navigation";
import { OverviewPage } from "./pages/OverviewPage";
import { MapPage } from "./pages/MapPage";
import { ForecastPage } from "./pages/ForecastPage";
import { CityPage } from "./pages/CityPage";
import { PlanningPage } from "./pages/PlanningPage";
import { DataPage } from "./pages/DataPage";

const cities = municipalityRepository.getAll();

function App() {
  const [page, setPage] = useState<Page>("overview");
  const [selectedCity, setSelectedCity] = useState("Lages");
  const [horizon, setHorizon] = useState("12 semanas");
  const [mobileNav, setMobileNav] = useState(false);
  const [destination, setDestination] = useState("Florianópolis");
  const [transfer, setTransfer] = useState(42);
  const [maxDistanceKm, setMaxDistanceKm] = useState(250);
  const [respectCapacity, setRespectCapacity] = useState(true);
  const [keepSafetyReserve, setKeepSafetyReserve] = useState(true);

  const city = municipalityRepository.getByName(selectedCity);
  const destinationCity = municipalityRepository.getByName(destination);
  const horizonWeeks: ForecastHorizonWeeks = horizon.startsWith("8")
    ? 8
    : horizon.startsWith("24")
      ? 24
      : 12;
  const forecast = forecastDemand(city, horizonWeeks);
  const constraints = { respectCapacity, keepSafetyReserve, maxDistanceKm };
  const scenario = simulateAllocation(city, destinationCity, transfer, constraints);
  const alternatives = rankAllocationAlternatives(city, cities, transfer, constraints);
  const nearestMunicipalities = cities
    .filter((candidate) => candidate.name !== city.name)
    .map((candidate) => ({ municipality: candidate, distance: distanceKm(city, candidate) }))
    .sort((a, b) => a.distance - b.distance)
    .slice(0, 3);

  const selectCity = (name: string) => {
    setSelectedCity(name);
    if (name === destination) {
      const replacement = cities.find((candidate) => candidate.name !== name);
      if (replacement) setDestination(replacement.name);
    }
  };

  const openCity = (name: string, target: Page = "cities") => {
    selectCity(name);
    setPage(target);
  };

  const title = nav.find((item) => item.id === page)?.label;
  const averagePressure = Math.round(cities.reduce((sum, item) => sum + item.pressure, 0) / cities.length);
  const averageOccupancy = (cities.reduce((sum, item) => sum + item.occupancy, 0) / cities.length).toFixed(1);
  const highRiskCount = cities.filter((item) => item.risk === "Crítico" || item.risk === "Alto").length;
  const projectedRiskCount = cities.filter((item) => forecastDemand(item, 8).firstPressureWeek !== null).length;

  const content = (() => {
    switch (page) {
      case "overview":
        return <OverviewPage averagePressure={averagePressure} averageOccupancy={averageOccupancy} highRiskCount={highRiskCount} projectedRiskCount={projectedRiskCount} selectedCity={selectedCity} openCity={openCity} setPage={setPage} />;
      case "map":
        return <MapPage city={city} selectedCity={selectedCity} nearestMunicipalities={nearestMunicipalities} selectCity={selectCity} setPage={setPage} />;
      case "forecasts":
        return <ForecastPage forecast={forecast} selectedCity={selectedCity} horizon={horizon} selectCity={selectCity} setHorizon={setHorizon} setPage={setPage} />;
      case "cities":
        return <CityPage city={city} selectedCity={selectedCity} selectCity={selectCity} setPage={setPage} />;
      case "planning":
        return <PlanningPage city={city} destinationCity={destinationCity} selectedCity={selectedCity} destination={destination} transfer={transfer} maxDistanceKm={maxDistanceKm} respectCapacity={respectCapacity} keepSafetyReserve={keepSafetyReserve} scenario={scenario} alternatives={alternatives} selectCity={selectCity} setDestination={setDestination} setTransfer={setTransfer} setMaxDistanceKm={setMaxDistanceKm} setRespectCapacity={setRespectCapacity} setKeepSafetyReserve={setKeepSafetyReserve} />;
      case "data":
        return <DataPage />;
    }
  })();

  return (
    <AppShell
      page={page}
      title={title}
      mobileNav={mobileNav}
      alertCount={projectedRiskCount}
      onNavigate={(nextPage) => { setPage(nextPage); setMobileNav(false); }}
      onToggleMobileNav={() => setMobileNav((current) => !current)}
    >
      {content}
    </AppShell>
  );
}

export default App;
