import 'package:flutter/material.dart';

import '../../data/territory_repository.dart';
import '../../domain/territory.dart';

class LocalTerritory extends StatelessWidget {
  const LocalTerritory({super.key, required this.builder});

  final Widget Function(TerritoryData) builder;

  @override
  Widget build(BuildContext context) => FutureBuilder(
        future: localTerritoryData,
        builder: (context, snapshot) {
          if (snapshot.hasError) {
            return const Text('Não foi possível carregar a base territorial.');
          }
          final data = snapshot.data;
          return data == null
              ? const Center(child: CircularProgressIndicator())
              : builder(data);
        },
      );
}

class MunicipalityPicker extends StatelessWidget {
  const MunicipalityPicker({
    super.key,
    required this.data,
    required this.selected,
    required this.onChanged,
  });

  final TerritoryData data;
  final String selected;
  final ValueChanged<String> onChanged;

  @override
  Widget build(BuildContext context) => DropdownButton<String>(
        isExpanded: true,
        value: selected,
        items: [
          for (final city in data.cities)
            DropdownMenuItem(value: city.code, child: Text(city.name)),
        ],
        onChanged: (value) {
          if (value != null) onChanged(value);
        },
      );
}
