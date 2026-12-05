"""Import the Family Feud XLSX table into the game's local JSON format."""
import argparse
import json
import posixpath
import re
import sys
import unicodedata
import zipfile
import xml.etree.ElementTree as ET
from collections import OrderedDict
from pathlib import Path

NS = {'x': 'http://schemas.openxmlformats.org/spreadsheetml/2006/main',
      'r': 'http://schemas.openxmlformats.org/officeDocument/2006/relationships',
      'p': 'http://schemas.openxmlformats.org/package/2006/relationships'}
HEADERS = ('ronde', 'vraag', 'antwoord', 'punten')


def slug(value):
    value = unicodedata.normalize('NFKD', value).encode('ascii', 'ignore').decode().lower()
    return re.sub(r'[^a-z0-9]+', '-', value).strip('-')


def convert(path):
    with zipfile.ZipFile(path) as book:
        workbook = ET.fromstring(book.read('xl/workbook.xml'))
        sheet = workbook.find('x:sheets/x:sheet', NS)
        if sheet is None:
            raise ValueError('Het werkboek bevat geen werkblad.')
        rels = ET.fromstring(book.read('xl/_rels/workbook.xml.rels'))
        rel = next((r for r in rels if r.get('Id') == sheet.get('{%s}id' % NS['r'])), None)
        if rel is None or rel.get('TargetMode') == 'External':
            raise ValueError('Het eerste werkblad kan niet worden geopend.')
        target = rel.get('Target', '')
        sheet_path = target.lstrip('/') if target.startswith('/') else posixpath.normpath(posixpath.join('xl', target))
        strings = []
        if 'xl/sharedStrings.xml' in book.namelist():
            strings = [''.join(t.text or '' for t in s.findall('.//x:t', NS)) for s in ET.fromstring(book.read('xl/sharedStrings.xml')).findall('x:si', NS)]
        root = ET.fromstring(book.read(sheet_path))
        rows = []
        for row in root.findall('x:sheetData/x:row', NS):
            cells = {}
            for cell in row.findall('x:c', NS):
                ref = cell.get('r', '')
                column = re.match(r'[A-Za-z]+', ref)
                if column is None:
                    raise ValueError('Cel zonder geldige verwijzing.')
                if cell.find('x:f', NS) is not None:
                    raise ValueError(f'Formules worden niet ondersteund ({ref}).')
                kind = cell.get('t')
                v = cell.find('x:v', NS)
                value = v.text if v is not None and v.text is not None else ''
                if kind == 's':
                    value = strings[int(value)]
                elif kind == 'inlineStr':
                    value = ''.join(t.text or '' for t in cell.findall('.//x:t', NS))
                elif kind in ('b', 'e'):
                    raise ValueError(f'Ongeldig celtype ({ref}).')
                cells[column.group().upper()] = value.strip()
            rows.append((row.get('r', '?'), cells))
    header_index = None
    columns = None
    for i, (_, cells) in enumerate(rows):
        names = {value.casefold(): key for key, value in cells.items() if value}
        if all(h in names for h in HEADERS):
            header_index, columns = i, [names[h] for h in HEADERS]
            break
    if columns is None:
        raise ValueError('Kolommen Ronde, Vraag, Antwoord en Punten ontbreken.')
    rounds = OrderedDict()
    used_ids = set()
    for number, cells in rows[header_index + 1:]:
        values = [cells.get(c, '') for c in columns]
        if not any(values):
            continue
        label, question, answer, points = values
        if not all(values):
            raise ValueError(f'Rij {number}: alle vier de velden zijn verplicht.')
        if not re.fullmatch(r'\d+', points) or int(points) > 2147483647:
            raise ValueError(f'Rij {number}: punten moeten een niet-negatief geheel getal zijn.')
        if label not in rounds:
            identifier = slug(label)
            if not identifier or identifier in used_ids:
                raise ValueError(f'Rij {number}: ronde heeft geen unieke bruikbare naam.')
            used_ids.add(identifier)
            rounds[label] = {'id': identifier, 'question': question, 'multiplier': 1, 'maxStrikes': 3, 'answers': []}
        current = rounds[label]
        if current['question'] != question:
            raise ValueError(f'Rij {number}: tegenstrijdige vraag voor {label}.')
        if any(a['text'].casefold() == answer.casefold() for a in current['answers']):
            raise ValueError(f'Rij {number}: dubbel antwoord voor {label}.')
        current['answers'].append({'id': f"answer-{len(current['answers']) + 1}", 'text': answer, 'points': int(points)})
    if not rounds:
        raise ValueError('Geen vragen gevonden.')
    return {'rounds': list(rounds.values())}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('input', type=Path, help='Excelbestand (.xlsx)')
    parser.add_argument('output', type=Path, help='Doelbestand (.json)')
    args = parser.parse_args()
    try:
        result = convert(args.input)
        args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    except (OSError, ValueError, KeyError, IndexError, ET.ParseError, zipfile.BadZipFile) as exc:
        print(f'Import mislukt: {exc}', file=sys.stderr)
        return 1
    print(f"{len(result['rounds'])} ronde(s) geschreven naar {args.output}")
    return 0


if __name__ == '__main__':
    sys.exit(main())
