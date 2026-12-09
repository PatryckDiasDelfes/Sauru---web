import 'package:flutter/material.dart';

import 'application/forecasting/forecast_service.dart';
import 'application/planning/allocation_service.dart';
import 'data.dart';
import 'data/local/sauru_database.dart';

/// Estado de apresentação. Regras de negócio vivem nos serviços de application.
class AppState extends ChangeNotifier {
  AppState({
    SauruDatabase? database,
    ForecastService forecastService = const ForecastService(),
    AllocationService allocationService = const AllocationService(),
  })  : database = database ?? SauruDatabase(),
        _forecastService = forecastService,
        _allocationService = allocationService;

  final SauruDatabase database;
  final ForecastService _forecastService;
  final AllocationService _allocationService;

  PageId page = PageId.overview;
  String selectedCity = 'Lages';
  String disease = diseases.first;
  String period = periods.first;
  String horizon = '12 semanas';
  String destination = 'Florianópolis';
  double transfer = 42;
  double maxDistanceKm = 250;
  bool respectCapacity = true;
  bool keepSafetyReserve = true;

  City get city => cityByName(selectedCity);
  City get destinationCity => cityByName(destination);

  int get horizonWeeks => switch (horizon) {
        '8 semanas' => 8,
        '24 semanas' => 24,
        _ => 12,
      };

  ForecastResult get forecast => _forecastService.project(
        city: city,
        horizonWeeks: horizonWeeks,
      );

  List<AllocationScenario> get allocationScenarios =>
      _allocationService.rankDestinations(
        origin: city,
        candidates: cities,
        requestedTransfer: transfer.round(),
        constraints: AllocationConstraints(
          respectCapacity: respectCapacity,
          keepSafetyReserve: keepSafetyReserve,
          maxDistanceKm: maxDistanceKm,
        ),
      );

  AllocationScenario? get selectedScenario {
    for (final scenario in allocationScenarios) {
      if (scenario.destination.name == destination) return scenario;
    }
    return allocationScenarios.isEmpty ? null : allocationScenarios.first;
  }

  void go(PageId value) {
    page = value;
    notifyListeners();
  }

  void openCity(String name, [PageId target = PageId.cities]) {
    selectedCity = name;
    _fixDestination();
    page = target;
    notifyListeners();
  }

  void setCity(String value) {
    selectedCity = value;
    _fixDestination();
    notifyListeners();
  }

  void setDisease(String value) {
    disease = value;
    notifyListeners();
  }

  void setPeriod(String value) {
    period = value;
    notifyListeners();
  }

  void setHorizon(String value) {
    horizon = value;
    notifyListeners();
  }

  void setDestination(String value) {
    destination = value;
    notifyListeners();
  }

  void setTransfer(double value) {
    transfer = value;
    notifyListeners();
  }

  void setMaxDistance(double value) {
    maxDistanceKm = value;
    notifyListeners();
  }

  void setRespectCapacity(bool value) {
    respectCapacity = value;
    notifyListeners();
  }

  void setSafetyReserve(bool value) {
    keepSafetyReserve = value;
    notifyListeners();
  }

  void _fixDestination() {
    if (destination == selectedCity) {
      destination = cities.firstWhere((city) => city.name != selectedCity).name;
    }
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child})
      : super(notifier: state);

  static AppState of(BuildContext context) =>
      context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
