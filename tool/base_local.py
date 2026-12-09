"""Catalogação e consulta dos arquivos originais do Desafio 11."""
import argparse
import csv
import io
import json
import sys
from pathlib import Path
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
ARCHIVE = ROOT / 'data' / 'desafio11.zip'
PREFIX = 'Nova pasta/dados/'


def catalog(archive):
    sources = []
    for member in archive.infolist():
        if member.is_dir() or not member.filename.startswith(PREFIX):
            continue
        with archive.open(member) as binary:
            if member.filename.endswith('.csv'):
                reader = csv.reader(io.TextIOWrapper(binary, encoding='utf-8-sig'))
                columns = next(reader)
                records = 0
                for line, row in enumerate(reader, start=2):
                    if len(row) != len(columns):
                        raise ValueError(f'{member.filename}:{line}: número de colunas inválido')
                    records += 1
            else:
                columns = []
                records = len(json.load(binary)['features'])
        sources.append({
            'file': member.filename.removeprefix(PREFIX),
            'records': records,
            'columns': columns,
            'crc32': f'{member.CRC:08x}',
        })
    if len(sources) != 23:
        raise ValueError(f'Esperadas 23 fontes, encontradas {len(sources)}')
    return sources


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest='command', required=True)
    commands.add_parser('validar')
    commands.add_parser('catalogar')
    export = commands.add_parser('exportar')
    export.add_argument('arquivo')
    export.add_argument('--coluna')
    export.add_argument('--valor')
    args = parser.parse_args()

    with ZipFile(ARCHIVE) as archive:
        if args.command != 'exportar':
            sources = catalog(archive)
            target = ROOT / 'assets' / 'catalogo_desafio11.json'
            if args.command == 'catalogar':
                target.write_text(json.dumps(sources, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
            expected = json.loads(target.read_text(encoding='utf-8'))
            if sources != expected:
                raise ValueError('O catálogo diverge da base local.')
            print(f'{len(sources)} fontes validadas, incluindo CRC e contagem.')
            return

        if (args.coluna is None) != (args.valor is None):
            parser.error('--coluna e --valor devem ser usados juntos.')
        with archive.open(PREFIX + args.arquivo) as member:
            if args.coluna is None:
                import shutil
                shutil.copyfileobj(member, sys.stdout.buffer)
                return
            reader = csv.DictReader(io.TextIOWrapper(member, encoding='utf-8-sig'))
            if args.coluna not in (reader.fieldnames or []):
                parser.error(f'Coluna inexistente: {args.coluna}')
            writer = csv.DictWriter(sys.stdout, fieldnames=reader.fieldnames)
            writer.writeheader()
            for row in reader:
                if row[args.coluna] == args.valor:
                    writer.writerow(row)


if __name__ == '__main__':
    main()
