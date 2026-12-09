import 'territory.dart';

(int? observed, int? forecast, int? error) estimateAdmissions(
  Municipality city,
  List<String> months,
  String referenceMonth,
) {
  final latest = months.reversed
      .take(3)
      .map((m) => city.admissions[m])
      .toList();
  final prior = months.reversed
      .skip(1)
      .take(3)
      .map((m) => city.admissions[m])
      .toList();
  final forecast = _mean(latest);
  final historicalEstimate = _mean(prior);
  final observed = city.admissions[referenceMonth];
  final error = historicalEstimate == null || observed == null
      ? null
      : (historicalEstimate - observed).abs();
  return (observed, forecast, error);
}

int? _mean(List<int?> values) {
  final observed = values.whereType<int>().toList();
  if (observed.length != 3) return null;
  return (observed.reduce((a, b) => a + b) / 3).round();
}
