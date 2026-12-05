import importlib.util
import io
import unittest
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('import_family_feud', ROOT / 'tools/import_family_feud.py')
importer = importlib.util.module_from_spec(spec)
spec.loader.exec_module(importer)
SOURCE = ROOT / 'question_raw/Family_Feud_Quiz - KF.xlsx'


class ImportTests(unittest.TestCase):
    def test_example(self):
        content = importer.convert(SOURCE)
        self.assertEqual(len(content['rounds']), 1)
        round_ = content['rounds'][0]
        self.assertEqual(round_['question'], 'Noem iets wat je in een kerstboom kunt hangen.')
        self.assertEqual([a['points'] for a in round_['answers']], [35, 25, 15, 10, 8, 7])
        self.assertEqual(round_['answers'][0]['text'], 'Kerstballen')
        self.assertEqual(content, importer.convert(SOURCE))

    def test_invalid_points_and_conflicting_question(self):
        with zipfile.ZipFile(SOURCE) as source:
            for old, new in [(b'<v>35</v>', b'<v>-1</v>'),
                             (b'<c r="B6" s="5" t="s"><v>7</v></c>', b'<c r="B6" s="5" t="s"><v>8</v></c>')]:
                path = io.BytesIO()
                with zipfile.ZipFile(path, 'w') as target:
                    for entry in source.infolist():
                        data = source.read(entry.filename)
                        if entry.filename == 'xl/worksheets/sheet1.xml':
                            self.assertIn(old, data)
                            data = data.replace(old, new)
                        target.writestr(entry.filename, data)
                path.seek(0)
                with self.assertRaises(ValueError):
                    importer.convert(path)


if __name__ == '__main__':
    unittest.main()


