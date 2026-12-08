import '../domain/models/city.dart';
export '../domain/models/city.dart';

/// Dados fictícios usados somente para demonstrar o protótipo.
const cities = [
  City('Lages', 'Serra', 91, 284, 350, 18, 'Crítico', 210, 94, 1260, 87, latitude: -27.815, longitude: -50.326),
  City('Chapecó', 'Oeste', 78, 312, 400, 11, 'Alto', 276, 86, 1498, 112, latitude: -27.100, longitude: -52.615),
  City('Joinville', 'Norte', 72, 510, 620, 8, 'Alto', 468, 83, 2841, 194, latitude: -26.304, longitude: -48.848),
  City('Blumenau', 'Vale', 64, 340, 420, 4, 'Atenção', 329, 78, 1832, 136, latitude: -26.919, longitude: -49.066),
  City('Florianópolis', 'Grande Florianópolis', 48, 386, 560, -3, 'Estável', 438, 71, 3204, 228, latitude: -27.595, longitude: -48.548),
  City('Criciúma', 'Sul', 57, 236, 320, 2, 'Atenção', 248, 76, 1344, 105, latitude: -28.677, longitude: -49.369),
];

City cityByName(String name) => cities.firstWhere((city) => city.name == name);
const diseases = ['Síndromes respiratórias', 'Dengue', 'Trauma'];
const periods = ['Últimos 90 dias', 'Últimos 30 dias', 'Últimos 12 meses'];
const horizons = ['8 semanas', '12 semanas', '24 semanas'];

String fmtInt(int value) {
  final source = value.toString();
  final buffer = StringBuffer();
  for (var i = 0; i < source.length; i++) {
    if (i > 0 && (source.length - i) % 3 == 0) buffer.write('.');
    buffer.write(source[i]);
  }
  return buffer.toString();
}
