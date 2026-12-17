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

# For each culture, find missing keys and print them with English values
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
    print(f'\n{c} missing ({len(missing)}):')
    for m in sorted(missing):
        print(f'  {m}: {base_data[m]}')
