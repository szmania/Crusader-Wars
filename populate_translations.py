import xml.etree.ElementTree as ET
import os

base = 'CrusaderWars/client/Strings.resx'
cultures = ['pl','pt','ru','tr','zh-CN']

# Parse base file to get all keys and English values
base_tree = ET.parse(base)
base_root = base_tree.getroot()
base_data = {}
for data in base_root.findall('.//data'):
    name = data.get('name')
    if name:
        value_elem = data.find('value')
        if value_elem is not None and value_elem.text:
            base_data[name] = value_elem.text

print(f'Base keys: {len(base_data)}')

# Translations for the 81 missing keys per language
# Format: key -> {lang: translation}
translations = {
    'AppTitle': {'pl': 'Crusader Conflicts', 'pt': 'Crusader Conflicts', 'ru': 'Crusader Conflicts', 'tr': 'Crusader Conflicts', 'zh-CN': 'Crusader Conflicts'},
    'AppTitlePreparingBattle': {'pl': 'Crusader Conflicts (Przygotowanie bitwy {0}...)', 'pt': 'Crusader Conflicts (Preparando batalha de {0}...)', 'ru': 'Crusader Conflicts (Подготовка битвы {0}...)', 'tr': 'Crusader Conflicts ({0} savaşı hazırlanıyor...)', 'zh-CN': 'Crusader Conflicts (正在准备{0}战斗...)'}
}

# For each culture, find missing keys and add them
for c in cultures:
    file = f'CrusaderWars/client/Strings.{c}.resx'
    tree = ET.parse(file)
    root = tree.getroot()
    c_keys = set()
    for data in root.findall('.//data'):
        name = data.get('name')
        if name:
            c_keys.add(name)
    missing = set(base_data.keys()) - c_keys
    print(f'{c}: {len(c_keys)} keys, missing: {len(missing)}')
    for m in sorted(missing):
        print(f'  {m}')
