import 'package:flutter/material.dart';
import 'data.dart';

/// Estado global simples (equivalente aos useState do App.tsx).
class AppState extends ChangeNotifier {
  PageId page = PageId.overview;
  String territoryCode = '420930';
  String selectedCity = 'Lages';
  String disease = diseases.first;
  String period = periods.first;
  String horizon = '12 semanas';
  String destination = 'Florianópolis';
  double transfer = 42;
  double distanceWeight = 65;

  City get city => cityByName(selectedCity);
  City get destinationCity => cityByName(destination);
  int get improvement => (transfer / 4).round().clamp(0, 18);

  void selectTerritory(String code, {PageId? target}) {
    territoryCode = code;
    if (target != null) page = target;
    notifyListeners();
  }

  void go(PageId p) { page = p; notifyListeners(); }
  void openCity(String name, [PageId target = PageId.cities]) { selectedCity = name; _fixDest(); page = target; notifyListeners(); }
  void setCity(String n) { selectedCity = n; _fixDest(); notifyListeners(); }
  void setDisease(String v) { disease = v; notifyListeners(); }
  void setPeriod(String v) { period = v; notifyListeners(); }
  void setHorizon(String v) { horizon = v; notifyListeners(); }
  void setDestination(String v) { destination = v; notifyListeners(); }
  void setTransfer(double v) { transfer = v; notifyListeners(); }
  void setDistanceWeight(double v) { distanceWeight = v; notifyListeners(); }

  void _fixDest() {
    if (destination == selectedCity) {
      destination = cities.firstWhere((c) => c.name != selectedCity).name;
    }
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);
  static AppState of(BuildContext ctx) => ctx.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
