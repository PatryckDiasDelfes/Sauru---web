class City {
  final String name;
  final String region;
  final String risk;
  final int pressure;
  final int demand;
  final int capacity;
  final int trend;
  final int beds;
  final int occupancy;
  final int professionals;
  final int equipment;
  final String? ibgeCode;
  final double? latitude;
  final double? longitude;

  const City(
    this.name, this.region, this.pressure, this.demand, this.capacity,
    this.trend, this.risk, this.beds, this.occupancy, this.professionals,
    this.equipment, {
    this.ibgeCode,
    this.latitude,
    this.longitude,
  });
}
