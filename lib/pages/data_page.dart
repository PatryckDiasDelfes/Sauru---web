import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../data.dart';
import '../widgets/common.dart';

class DataPage extends StatefulWidget {
  const DataPage({super.key});

  @override
  State<DataPage> createState() => _DataPageState();
}

class _DataPageState extends State<DataPage> {
  late final _data = rootBundle
      .loadString('assets/desafio11.json')
      .then((source) async {
        final data = jsonDecode(source) as Map<String, dynamic>;
        final catalog = await rootBundle.loadString('assets/catalogo_desafio11.json');
        data['sources'] = jsonDecode(catalog);
        return data;
      });
  String? _selectedCode;

  @override
  Widget build(BuildContext context) {
    return FutureBuilder<Map<String, dynamic>>(
      future: _data,
      builder: (context, snapshot) {
        if (snapshot.hasError) {
          return const Text('Não foi possível carregar a base local.');
        }
        final data = snapshot.data;
        if (data == null) {
          return const Center(child: CircularProgressIndicator());
        }

        final cities = (data['cities'] as List).cast<Map<String, dynamic>>();
        final selected = cities.firstWhere(
          (city) => city['code'] == (_selectedCode ?? '420930'),
          orElse: () => cities.first,
        );
        final admissions = Map<String, int>.from(selected['admissions'] as Map);
        final months = admissions.keys.toList()..sort();
        final reference = data['lastMonth'] as String;
        final sources = (data['sources'] as List).cast<Map<String, dynamic>>();

        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'BASE LOCAL · DESAFIO 11',
              title: 'Dados e indicadores',
              subtitle: '${cities.length} municípios de Santa Catarina · '
                  '${data['firstMonth']} a $reference',
            ),
            const Note(
              strong: 'Dados históricos do SUS.',
              text: 'Internações por município do hospital (SIH/SUS). '
                  'Leitos e equipamentos vinculados ao SUS (CNES). '
                  'As competências recentes do SIH foram excluídas por defasagem.',
            ),
            Panel(child: DropdownButtonFormField<String>(
              initialValue: selected['code'] as String,
              isExpanded: true,
              decoration: const InputDecoration(labelText: 'Município'),
              items: [
                for (final city in cities)
                  DropdownMenuItem(
                    value: city['code'] as String,
                    child: Text(city['name'] as String),
                  ),
              ],
              onChanged: (value) => setState(() => _selectedCode = value),
            )),
            const SizedBox(height: 16),
            ResponsiveGrid(minItemWidth: 220, children: [
              StatTile(label: 'INTERNAÇÕES SUS', value: _format(admissions[reference]), foot: reference),
              StatTile(label: 'LEITOS SUS', value: _format(selected['beds'] as int?), foot: reference),
              StatTile(label: 'EQUIPAMENTOS SUS', value: _format(selected['equipment'] as int?), foot: reference),
            ]),
            const SizedBox(height: 16),
            Panel(child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                PanelHead('Histórico de internações SUS', subtitle: selected['region'] as String),
                if (months.isEmpty)
                  const Text('Sem registros nesta série municipal.'),
                for (final month in months.reversed)
                  ListTile(
                    dense: true,
                    contentPadding: EdgeInsets.zero,
                    title: Text(month),
                    trailing: Text(_format(admissions[month])),
                  ),
              ],
            )),
            const SizedBox(height: 16),
            Panel(
              child: ExpansionTile(
                title: Text('Catálogo da base local · ${sources.length} fontes'),
                subtitle: const Text('Registros e campos do kit original'),
                children: [
                  for (final source in sources)
                    ListTile(
                      title: Text(source['file'] as String),
                      subtitle: Text((source['columns'] as List).join(', ')),
                      trailing: Text(_format(source['records'] as int)),
                    ),
                ],
              ),
            ),
          ],
        );
      },
    );
  }

  String _format(int? value) => value == null ? '—' : fmtInt(value);
}
