import type { Municipality } from "../../domain/models/municipality";
import { demoMunicipalities, getMunicipalityByName } from "../demo/municipalities";

/** Contrato para leitura de municípios. A UI não depende da fonte concreta. */
export interface MunicipalityRepository {
  getAll(): readonly Municipality[];
  getByName(name: string): Municipality;
}

/** Implementação temporária; será substituída por adaptador CSV validado. */
export const municipalityRepository: MunicipalityRepository = {
  getAll: () => demoMunicipalities,
  getByName: getMunicipalityByName,
};
